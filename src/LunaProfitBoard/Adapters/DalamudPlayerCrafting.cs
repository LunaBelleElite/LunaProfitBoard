using System.Threading;
using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Adapters;

/// <summary>
/// The character's crafter levels, owned master recipe books and recipe list, read through Dalamud's player and unlock
/// services. Every game read happens in the framework update; the recipe list is checked a few hundred recipes per frame.
/// The result is published as one immutable value that any thread may read.
/// </summary>
public sealed class DalamudPlayerCrafting : IPlayerCraftingSource, IDisposable
{
    // ClassJobCategory 33 holds exactly the eight crafters (ClassJob 8-15); their DohDolJobIndex is the CraftType row id.
    // Checked against the installed game data on 2026-12-07.
    private const uint CrafterCategory = 33;
    private const int RecipesPerFrame = 500;

    private readonly IFramework framework;
    private readonly IPlayerState player;
    private readonly IUnlockState unlock;
    private readonly IClientState client;
    private readonly Action<Exception, string> logError;
    private readonly ExcelSheet<Recipe> recipes;
    private readonly ExcelSheet<SecretRecipeBook> books;
    private readonly ExcelSheet<ClassJob> jobs;
    private readonly ExcelSheet<CraftType> craftTypes;
    private readonly IReadOnlyList<uint> recipeIds;

    private PlayerCrafting? current;
    private BatchScan? scan;
    private volatile bool stale = true;
    private bool faulted;
    private long version;

    public DalamudPlayerCrafting(IFramework framework, IPlayerState player, IUnlockState unlock, IClientState client,
        IDataManager data, Action<Exception, string> logError)
    {
        this.framework = framework;
        this.player = player;
        this.unlock = unlock;
        this.client = client;
        this.logError = logError;
        recipes = data.GetExcelSheet<Recipe>();
        books = data.GetExcelSheet<SecretRecipeBook>();
        jobs = data.GetExcelSheet<ClassJob>();
        craftTypes = data.GetExcelSheet<CraftType>();
        recipeIds = recipes.Where(r => r.ItemResult.RowId != 0).Select(r => r.RowId).ToList();

        framework.Update += OnUpdate;
        client.Login += OnLogin;
        client.Logout += OnLogout;
        client.LevelChanged += OnLevelChanged;
        unlock.Unlock += OnUnlock;
    }

    public PlayerCrafting? Current => Volatile.Read(ref current);

    // The board calls this when it opens: right after login Dalamud's recipe caches may not be ready, so the first
    // recipe-list read can come back short, and nothing else rescans until a level change or unlock.
    public void RequestRescan() => stale = true;

    // Handlers may run on any thread: they only mark the reading stale.
    private void OnLogin() => stale = true;

    private void OnLogout(int type, int code) => stale = true;

    private void OnLevelChanged(uint classJobId, uint level) => stale = true;

    private void OnUnlock(RowRef rowRef) => stale = true;

    private void OnUpdate(IFramework _)
    {
        if (faulted) return;
        try
        {
            if (!player.IsLoaded)
            {
                scan = null;
                stale = true;
                if (Current is not null) Volatile.Write(ref current, null);
                return;
            }

            if (stale)
            {
                stale = false;
                scan = new BatchScan(recipeIds);
                // Keep the last recipe list until the new one is complete; the first reading has none yet.
                Publish(ReadLevels(), ReadBooks(), Current?.LearnedRecipeIds);
            }

            if (scan is not null && scan.Step(IsLearned, RecipesPerFrame))
            {
                var done = scan.Result();
                scan = null;
                var now = Current;
                if (now is not null) Publish(now.LevelByJob, now.OwnedBookIds, done);
            }
        }
        catch (Exception ex)
        {
            faulted = true;
            scan = null;
            Volatile.Write(ref current, null);
            logError(ex, "Reading crafter levels and unlocks failed; reload the plugin to try again.");
        }
    }

    private bool IsLearned(uint recipeId) => recipes.TryGetRow(recipeId, out var row) && unlock.IsRecipeUnlocked(row);

    private Dictionary<string, int> ReadLevels()
    {
        var levels = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var job in jobs)
        {
            if (job.ClassJobCategory.RowId != CrafterCategory || job.DohDolJobIndex < 0) continue;
            if (!craftTypes.TryGetRow((uint)job.DohDolJobIndex, out var type)) continue;
            // The same string LuminaGameData writes into GameRecipe.CraftJob (the CraftType name).
            levels[type.Name.ToString()] = player.GetClassJobLevel(job);
        }
        return levels;
    }

    private HashSet<uint> ReadBooks()
    {
        var owned = new HashSet<uint>();
        foreach (var book in books)
        {
            if (book.RowId != 0 && unlock.IsSecretRecipeBookUnlocked(book)) owned.Add(book.RowId);
        }
        return owned;
    }

    private void Publish(IReadOnlyDictionary<string, int> levels, IReadOnlySet<uint> owned, IReadOnlySet<uint>? learned)
        => Volatile.Write(ref current, new PlayerCrafting(levels, owned, learned, ++version));

    public void Dispose()
    {
        framework.Update -= OnUpdate;
        client.Login -= OnLogin;
        client.Logout -= OnLogout;
        client.LevelChanged -= OnLevelChanged;
        unlock.Unlock -= OnUnlock;
    }
}
