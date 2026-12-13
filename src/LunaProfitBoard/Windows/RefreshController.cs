using System.Threading;
using System.Threading.Tasks;
using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Windows;

/// <summary>Where a search is.</summary>
internal enum RefreshPhase
{
    /// <summary>Nothing started, or the last run was cancelled.</summary>
    Idle,

    /// <summary>Reading the recipes and working out what to fetch, before any request is sent.</summary>
    Preparing,

    /// <summary>Fetching prices.</summary>
    Fetching,

    /// <summary>Rows are available.</summary>
    Done,

    /// <summary>The last run threw; <see cref="RefreshSnapshot.Message"/> says what.</summary>
    Failed,
}

/// <summary>An immutable copy of the controller's state, safe to read on the draw thread.</summary>
internal sealed record RefreshSnapshot(
    RefreshPhase Phase,
    string Message,
    int ItemCount,
    int RequestCount,
    int RequestsDone,
    RefreshResult? Result,
    IReadOnlyDictionary<uint, GameRecipe> RecipesById,
    long ResultVersion,
    FilterOptions? Options,
    bool OptionsLoading,
    string OptionsError,
    SearchSummary? Summary = null,
    long SummaryStamp = 0,
    string SummaryError = "")
{
    public static readonly RefreshSnapshot Initial = new(
        RefreshPhase.Idle, "", 0, 0, 0, null, new Dictionary<uint, GameRecipe>(), 0, null, false, "");
}

/// <summary>
/// Runs the search, the pre-search summary and the filter option scan on background tasks and hands the state to the draw thread as a snapshot taken
/// under a lock. Nothing here touches ImGui, and nothing is logged or published after <see cref="Dispose"/>.
/// </summary>
internal sealed class RefreshController : IDisposable
{
    private readonly Func<CancellationToken, IGameData> gameFactory;
    private readonly IAggregatedClient client;
    private readonly IListingsClient listings;
    private readonly IHistoryStore store;
    private readonly Action<Exception, string> logError;
    private readonly TimeSpan disposeWait;
    private readonly CancellationTokenSource lifetime = new();

    // One cache for the plugin's lifetime, so a repeat search within 15 minutes reuses prices instead of fetching again.
    private readonly MarketCache marketCache = new();
    private readonly ListingCache listingCache = new();

    // Guards every field below. Logging and publishing happen under it, and never once disposed is set.
    private readonly object gate = new();
    private bool disposed;
    private RefreshSnapshot state = RefreshSnapshot.Initial;
    private long generation;
    private CancellationTokenSource? jobCts;
    private Task? job;
    private Task? optionsJob;
    private CancellationTokenSource? summaryCts;
    private Task? summaryJob;

    public RefreshController(
        Func<CancellationToken, IGameData> gameFactory,
        IAggregatedClient client,
        IListingsClient listings,
        IHistoryStore store,
        Action<Exception, string> logError,
        TimeSpan disposeWait)
    {
        this.gameFactory = gameFactory;
        this.client = client;
        this.listings = listings;
        this.store = store;
        this.logError = logError;
        this.disposeWait = disposeWait;
    }

    /// <summary>The current state. Cheap; call each frame.</summary>
    public RefreshSnapshot Snapshot
    {
        get
        {
            lock (gate)
                return state;
        }
    }

    /// <summary>Starts reading the job and category lists, once. Does nothing while loading or when already loaded.</summary>
    public void LoadOptions()
    {
        lock (gate)
        {
            if (disposed || state.Options is not null || state.OptionsLoading)
                return;
            state = state with { OptionsLoading = true, OptionsError = "" };
            var token = lifetime.Token;
            optionsJob = Task.Run(() => RunOptions(token));
        }
    }

    private void RunOptions(CancellationToken token)
    {
        try
        {
            // Every sheet pass happens here, on a background thread.
            var options = FilterMapper.ReadOptions(new RecipeCachingGameData(gameFactory(token)), token);
            lock (gate)
            {
                if (!disposed)
                    state = state with { Options = options, OptionsLoading = false };
            }
        }
        catch (Exception ex)
        {
            lock (gate)
            {
                if (disposed) return;
                state = state with { OptionsLoading = false, OptionsError = "Could not read the job and category lists: " + Describe(ex) };
                logError(ex, "Reading the filter options failed");
            }
        }
    }

    /// <summary>
    /// Works out, in the background, what a search would do (the summary line), without fetching anything. A newer call replaces an
    /// older one; the answer is published with <paramref name="stamp"/> so the window can tell it from an older one.
    /// </summary>
    /// <param name="request">The request, built on the game thread.</param>
    /// <param name="stamp">Identifies this call; the window compares it with <see cref="RefreshSnapshot.SummaryStamp"/>.</param>
    public void RequestSummary(RefreshRequest request, long stamp)
    {
        lock (gate)
        {
            if (disposed)
                return;
            summaryCts?.Cancel();
            summaryCts = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            var token = summaryCts.Token;
            summaryJob = Task.Run(() => RunSummary(request, stamp, token));
        }
    }

    private void RunSummary(RefreshRequest request, long stamp, CancellationToken token)
    {
        try
        {
            var game = new RecipeCachingGameData(gameFactory(token));
            var prep = new RefreshService(game, client, store, marketCache, listings, listingCache).Prepare(request);
            token.ThrowIfCancellationRequested();
            lock (gate)
            {
                if (disposed || token.IsCancellationRequested || stamp < state.SummaryStamp) return;
                state = state with { Summary = prep.Summary, SummaryStamp = stamp, SummaryError = "" };
            }
        }
        catch (Exception ex)
        {
            lock (gate)
            {
                if (disposed || token.IsCancellationRequested || stamp < state.SummaryStamp) return;
                state = state with { Summary = null, SummaryStamp = stamp, SummaryError = "Could not count the matching items: " + Describe(ex) };
                logError(ex, "Counting the matching items failed");
            }
        }
    }

    /// <summary>Starts a search: works out what to fetch, fetches it and builds the board. Ignored while a search is already running.</summary>
    /// <param name="request">The request, built on the game thread.</param>
    public void Search(RefreshRequest request)
    {
        lock (gate)
        {
            if (disposed || state.Phase is RefreshPhase.Preparing or RefreshPhase.Fetching)
                return;
            var id = ++generation;
            jobCts?.Cancel();
            jobCts = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            var token = jobCts.Token;
            state = state with { Phase = RefreshPhase.Preparing, Message = "", ItemCount = 0, RequestCount = 0, RequestsDone = 0 };
            job = Task.Run(() => RunSearch(request, id, token));
        }
    }

    private async Task RunSearch(RefreshRequest request, long id, CancellationToken token)
    {
        try
        {
            var game = new RecipeCachingGameData(gameFactory(token));
            var service = new RefreshService(game, client, store, marketCache, listings, listingCache);
            var prep = service.Prepare(request);
            token.ThrowIfCancellationRequested();
            lock (gate)
            {
                if (disposed || id != generation) return;
                state = state with { Phase = RefreshPhase.Fetching, ItemCount = prep.ItemCount, RequestCount = prep.RequestCount, RequestsDone = 0 };
            }

            var progress = new Callback(p =>
            {
                lock (gate)
                {
                    if (!disposed && id == generation)
                    {
                        // With a sales minimum the total shrinks once the items under it are dropped.
                        state = state with
                        {
                            RequestsDone = p.RequestsDone,
                            RequestCount = request.MinSalesPerDay is not null ? p.RequestsTotal : state.RequestCount,
                        };
                    }
                }
            });
            var result = await service.RunAsync(request, prep, progress, token).ConfigureAwait(false);
            var recipes = prep.Candidates.RootRecipes.GroupBy(r => r.Id).ToDictionary(g => g.Key, g => g.First());
            lock (gate)
            {
                if (disposed || id != generation) return;
                state = state with
                {
                    Phase = RefreshPhase.Done,
                    Message = "",
                    Result = result,
                    RecipesById = recipes,
                    ResultVersion = state.ResultVersion + 1,
                };
            }
        }
        catch (Exception ex)
        {
            Fail(ex, id, token, "The search failed");
        }
    }

    /// <summary>Cancels a search in progress. The state goes back to idle with a note.</summary>
    public void Cancel()
    {
        lock (gate)
        {
            if (disposed || state.Phase is not (RefreshPhase.Preparing or RefreshPhase.Fetching))
                return;
            generation++;
            jobCts?.Cancel();
            state = state with { Phase = RefreshPhase.Idle, Message = "Cancelled. Nothing was changed.", RequestsDone = 0 };
        }
    }

    private void Fail(Exception ex, long id, CancellationToken token, string what)
    {
        lock (gate)
        {
            if (disposed || id != generation) return;
            if (ex is OperationCanceledException && token.IsCancellationRequested)
                return; // Cancel() already set the state.
            state = state with { Phase = RefreshPhase.Failed, Message = what + ": " + Describe(ex) };
            logError(ex, what);
        }
    }

    private static string Describe(Exception ex) => ex.GetType().Name + ": " + ex.Message;

    /// <summary>Cancels everything, waits briefly, and guarantees nothing is logged or published afterwards.</summary>
    public void Dispose()
    {
        Task?[] running;
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            jobCts?.Cancel();
            summaryCts?.Cancel();
            lifetime.Cancel();
            running = [job, optionsJob, summaryJob];
        }

        // Outside the lock so the work can finish. A task that outlives the wait only finds disposed set and stops.
        var live = running.OfType<Task>().Where(t => !t.IsCompleted).ToArray();
        try
        {
            if (live.Length > 0)
                Task.WaitAll(live, disposeWait);
        }
        catch (Exception)
        {
            // Shutting down: what the work ended with no longer matters.
        }

        // The sources are only released when nothing can still be using their tokens.
        if (live.All(t => t.IsCompleted))
        {
            jobCts?.Dispose();
            summaryCts?.Dispose();
            lifetime.Dispose();
        }
    }

    private sealed class Callback(Action<FetchProgress> action) : IProgress<FetchProgress>
    {
        public void Report(FetchProgress value) => action(value);
    }
}
