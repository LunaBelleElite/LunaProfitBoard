using System.Globalization;
using LunaProfitBoard.Core.Models;
// System.Globalization also has a SortKey.
using SortKey = LunaProfitBoard.Core.Models.SortKey;

namespace LunaProfitBoard.Core.Services;

/// <summary>Turns the window's search controls into a candidate filter and a refresh request, and decides what the controls allow.</summary>
public static class SearchBuilder
{
    /// <summary>The key of the "Any category" dropdown entry.</summary>
    public const string AnyCategoryKey = "any";

    /// <summary>How many rows are shown when nothing else was chosen.</summary>
    public const int DefaultShowTop = 30;

    /// <summary>The counts the "Show top" dropdown offers.</summary>
    public static readonly IReadOnlyList<int> ShowTopChoices = [10, 30, 50, 100];

    /// <summary>The sales a day minimum a newly added filter starts with.</summary>
    public const double DefaultMinSalesPerDay = 1.0;

    /// <summary>The highest sales a day minimum.</summary>
    public const double MaxMinSalesPerDay = 1000.0;

    /// <summary>The profit minimum a newly added filter starts with.</summary>
    public const int DefaultMinProfit = 1000;

    /// <summary>The highest profit minimum.</summary>
    public const int MaxMinProfit = 999_999_999;

    /// <summary>The margin minimum, in percent, a newly added filter starts with.</summary>
    public const double DefaultMinMarginPercent = 10.0;

    /// <summary>The highest margin minimum, in percent.</summary>
    public const double MaxMinMarginPercent = 100.0;

    internal const string PresetPrefix = "preset:";
    private const string CategoryPrefix = "cat:";
    private const int LowestLevel = 1;
    private const int HighestLevel = 999;
    private const int DefaultMaxLevel = 100;
    private const string LoginProblem = "Log in to a character: the board needs your home world.";
    private const string OptionsProblem = "Waiting for the job and category lists.";
    private const string RecipeListProblem = "Reading this character's recipe list. Try again in a moment.";

    /// <summary>Repairs saved values: missing text becomes empty text, a show-top count the dropdown does not offer becomes the default, and an unknown material scope becomes "My region". The minimums are kept in range (sales and margin at one decimal; a figure that is not a number becomes its default).</summary>
    /// <param name="controls">The loaded controls.</param>
    public static SearchControls Normalize(SearchControls controls) => controls with
    {
        CategoryKey = string.IsNullOrEmpty(controls.CategoryKey) ? AnyCategoryKey : controls.CategoryKey,
        JobName = controls.JobName ?? "",
        NameContains = controls.NameContains ?? "",
        ShowTop = ShowTopChoices.Contains(controls.ShowTop) ? controls.ShowTop : DefaultShowTop,
        MaterialScope = Enum.IsDefined(controls.MaterialScope) ? controls.MaterialScope : MaterialScope.MyRegion,
        MinSalesPerDay = Tenths(controls.MinSalesPerDay, DefaultMinSalesPerDay, MaxMinSalesPerDay),
        MinProfit = Math.Clamp(controls.MinProfit, 0, MaxMinProfit),
        MinMarginPercent = Tenths(controls.MinMarginPercent, DefaultMinMarginPercent, MaxMinMarginPercent),
    };

    // Rounded as a decimal, as the cells round, so 2.15 goes up to 2.2.
    private static double Tenths(double value, double fallback, double max)
        => double.IsFinite(value) ? (double)Math.Round((decimal)Math.Clamp(value, 0, max), 1, MidpointRounding.AwayFromZero) : fallback;

    /// <summary>The category dropdown: "Any category", the four presets, then every market category by name. A preset that matches no category says so.</summary>
    /// <param name="available">The categories the game data offers, in the order to show them.</param>
    public static IReadOnlyList<CategoryChoice> CategoryChoices(IReadOnlyList<CategoryOption> available)
    {
        var choices = new List<CategoryChoice> { new(AnyCategoryKey, "Any category") };
        foreach (var preset in Enum.GetValues<Preset>())
        {
            var label = PresetTable.CategoryIds(preset, available).Count == 0 ? $"{preset} (no matching categories)" : preset.ToString();
            choices.Add(new CategoryChoice(PresetPrefix + preset, label));
        }
        choices.AddRange(available.Select(c => new CategoryChoice(CategoryPrefix + c.Id.ToString(CultureInfo.InvariantCulture), c.Name)));
        return choices;
    }

    /// <summary>The dropdown entry for a saved key, or "Any category" when the key is not in the list.</summary>
    /// <param name="key">The saved key.</param>
    /// <param name="choices">The list from <see cref="CategoryChoices"/>.</param>
    public static CategoryChoice CategoryFor(string key, IReadOnlyList<CategoryChoice> choices)
        => choices.FirstOrDefault(c => c.Key == key) ?? choices[0];

    /// <summary>Builds the candidate filter. A job or category the game data does not offer counts as "any".</summary>
    /// <param name="controls">The controls.</param>
    /// <param name="options">What the game data offers.</param>
    /// <param name="player">The character's crafting reading, or null when none is loaded.</param>
    public static CandidateFilter ToFilter(SearchControls controls, FilterOptions options, PlayerCrafting? player = null)
    {
        var job = options.Jobs.FirstOrDefault(j => j.Name == controls.JobName);
        var jobs = job is null ? new Dictionary<string, int>() : new Dictionary<string, int> { [job.Name] = job.MaxLevel };

        var category = CategoryFor(controls.CategoryKey ?? "", CategoryChoices(options.Categories));
        var anyCategory = category.Key == AnyCategoryKey;
        var ids = new HashSet<uint>();
        if (category.Key.StartsWith(PresetPrefix, StringComparison.Ordinal))
            ids.UnionWith(PresetTable.CategoryIds(Enum.Parse<Preset>(category.Key[PresetPrefix.Length..]), options.Categories));
        else if (!anyCategory)
            ids.Add(uint.Parse(category.Key[CategoryPrefix.Length..], CultureInfo.InvariantCulture));

        int? min = null, max = null;
        if (controls.LevelRangeOn)
        {
            min = Math.Clamp(controls.MinLevel, LowestLevel, HighestLevel);
            max = Math.Max(min.Value, Math.Clamp(controls.MaxLevel, LowestLevel, HighestLevel));
        }

        var name = controls.NameOn && !string.IsNullOrWhiteSpace(controls.NameContains) ? controls.NameContains.Trim() : null;
        return new CandidateFilter(jobs, ids, job is null, anyCategory, min, max, controls.HideMasterBook, controls.HideExpert, name,
            player, controls.HideBookNotOwned, controls.OnlyCanCraft);
    }

    /// <summary>Builds the request. The cap is the plugin's fetch cap, or none when fetching every match.</summary>
    /// <param name="controls">The controls.</param>
    /// <param name="options">What the game data offers.</param>
    /// <param name="home">The home world, read on the game thread.</param>
    /// <param name="now">The current time.</param>
    /// <param name="fetchCap">The most ids to fetch in a normal search.</param>
    /// <param name="fetchAll">True to fetch every match.</param>
    /// <param name="player">The character's crafting reading, or null when none is loaded.</param>
    public static RefreshRequest ToRequest(SearchControls controls, FilterOptions options, WorldInfo home, DateTimeOffset now, int fetchCap, bool fetchAll = false, PlayerCrafting? player = null)
        => new(ToFilter(controls, options, player), home.Name, home.Id, now, fetchAll ? RefreshRequest.FetchAll : fetchCap, controls.ForceRefresh, controls.MaterialScope, home.DataCenter,
            MinSalesPerDay: controls.MinSalesOn ? Normalize(controls).MinSalesPerDay : null);

    /// <summary>True when the optional filter has been added.</summary>
    /// <param name="controls">The controls.</param>
    /// <param name="filter">The filter.</param>
    public static bool IsActive(SearchControls controls, OptionalFilter filter) => filter switch
    {
        OptionalFilter.LevelRange => controls.LevelRangeOn,
        OptionalFilter.HideMasterBook => controls.HideMasterBook,
        OptionalFilter.HideExpert => controls.HideExpert,
        OptionalFilter.HideBookNotOwned => controls.HideBookNotOwned,
        OptionalFilter.OnlyCanCraft => controls.OnlyCanCraft,
        OptionalFilter.NameContains => controls.NameOn,
        OptionalFilter.MinSalesPerDay => controls.MinSalesOn,
        OptionalFilter.MinProfit => controls.MinProfitOn,
        OptionalFilter.MinMargin => controls.MinMarginOn,
        OptionalFilter.ForceRefresh => controls.ForceRefresh,
        _ => false,
    };

    /// <summary>Adds the filter. A level range, text or minimum already set is kept.</summary>
    /// <param name="controls">The controls.</param>
    /// <param name="filter">The filter to add.</param>
    public static SearchControls Add(SearchControls controls, OptionalFilter filter) => filter switch
    {
        OptionalFilter.LevelRange => controls with { LevelRangeOn = true },
        OptionalFilter.HideMasterBook => controls with { HideMasterBook = true },
        OptionalFilter.HideExpert => controls with { HideExpert = true },
        OptionalFilter.HideBookNotOwned => controls with { HideBookNotOwned = true },
        OptionalFilter.OnlyCanCraft => controls with { OnlyCanCraft = true },
        OptionalFilter.NameContains => controls with { NameOn = true },
        OptionalFilter.MinSalesPerDay => controls with { MinSalesOn = true },
        OptionalFilter.MinProfit => controls with { MinProfitOn = true },
        OptionalFilter.MinMargin => controls with { MinMarginOn = true },
        OptionalFilter.ForceRefresh => controls with { ForceRefresh = true },
        _ => controls,
    };

    /// <summary>Removes the filter and clears what was typed into it.</summary>
    /// <param name="controls">The controls.</param>
    /// <param name="filter">The filter to remove.</param>
    public static SearchControls Remove(SearchControls controls, OptionalFilter filter) => filter switch
    {
        OptionalFilter.LevelRange => controls with { LevelRangeOn = false, MinLevel = LowestLevel, MaxLevel = DefaultMaxLevel },
        OptionalFilter.HideMasterBook => controls with { HideMasterBook = false },
        OptionalFilter.HideExpert => controls with { HideExpert = false },
        OptionalFilter.HideBookNotOwned => controls with { HideBookNotOwned = false },
        OptionalFilter.OnlyCanCraft => controls with { OnlyCanCraft = false },
        OptionalFilter.NameContains => controls with { NameOn = false, NameContains = "" },
        OptionalFilter.MinSalesPerDay => controls with { MinSalesOn = false, MinSalesPerDay = DefaultMinSalesPerDay },
        OptionalFilter.MinProfit => controls with { MinProfitOn = false, MinProfit = DefaultMinProfit },
        OptionalFilter.MinMargin => controls with { MinMarginOn = false, MinMarginPercent = DefaultMinMarginPercent },
        OptionalFilter.ForceRefresh => controls with { ForceRefresh = false },
        _ => controls,
    };

    /// <summary>Why a search cannot start yet (no home world, lists not loaded), or null.</summary>
    /// <param name="home">The home world, or null when no character is logged in.</param>
    /// <param name="optionsLoaded">True once the job and category lists have loaded.</param>
    public static string? Problem(WorldInfo? home, bool optionsLoaded)
        => home is null ? LoginProblem : optionsLoaded ? null : OptionsProblem;

    /// <summary>Why a search cannot start: no home world, lists not loaded, or a can-craft search while a reading exists but its recipe list is not read yet; or null.
    /// With no reading at all the can-craft filter has no effect, so it does not wait.</summary>
    /// <param name="home">The home world, or null when no character is logged in.</param>
    /// <param name="optionsLoaded">True once the job and category lists have loaded.</param>
    /// <param name="controls">The controls.</param>
    /// <param name="player">The character's crafting reading, or null when none is loaded.</param>
    public static string? Problem(WorldInfo? home, bool optionsLoaded, SearchControls controls, PlayerCrafting? player)
        => Problem(home, optionsLoaded) ?? (controls.OnlyCanCraft && player is not null && player.LearnedRecipeIds is null ? RecipeListProblem : null);

    /// <summary>True when the Search button may be pressed: no problem, and the summary (if there is one) says something matches.</summary>
    /// <param name="problem">The result of <see cref="Problem(WorldInfo?, bool, SearchControls, PlayerCrafting?)"/>.</param>
    /// <param name="summary">The summary for the current controls, or null while it is still being counted.</param>
    public static bool CanSearch(string? problem, SearchSummary? summary) => problem is null && summary is not { NothingMatches: true };

    /// <summary>The rows to show: hidden kinds and rows under a minimum dropped, then the best rows by the chosen sort.</summary>
    /// <param name="rows">The priced rows.</param>
    /// <param name="controls">The controls (hide and minimum filters, and show-top count).</param>
    /// <param name="column">The sort column.</param>
    /// <param name="ascending">True for lowest first.</param>
    /// <param name="player">The character's crafting reading, or null when none is loaded.</param>
    public static ResultView View(IReadOnlyList<BoardRow> rows, SearchControls controls, BoardColumn column, bool ascending, PlayerCrafting? player = null)
    {
        var visible = MinimumFilter.Visible(RowFilter.Visible(rows, controls.HideMasterBook, controls.HideExpert, player, controls.HideBookNotOwned, controls.OnlyCanCraft), controls);
        return new ResultView(BoardSort.Top(visible, column, ascending, controls.ShowTop), visible.Count);
    }

    /// <summary>The rows to show: hidden kinds and rows under a minimum dropped, then sorted by every key in turn, then the show-top cut.</summary>
    /// <param name="rows">The priced rows.</param>
    /// <param name="controls">The controls (hide and minimum filters, and show-top count).</param>
    /// <param name="keys">The sort levels, first is the main sort.</param>
    /// <param name="player">The character's crafting reading, or null when none is loaded.</param>
    public static ResultView View(IReadOnlyList<BoardRow> rows, SearchControls controls, IReadOnlyList<SortKey> keys, PlayerCrafting? player = null)
    {
        var visible = MinimumFilter.Visible(RowFilter.Visible(rows, controls.HideMasterBook, controls.HideExpert, player, controls.HideBookNotOwned, controls.OnlyCanCraft), controls);
        return new ResultView(BoardSort.Top(visible, keys, controls.ShowTop), visible.Count);
    }
}
