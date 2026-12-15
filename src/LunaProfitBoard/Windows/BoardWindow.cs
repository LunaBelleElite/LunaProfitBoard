using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using LunaPluginsLibrary.Ui;
using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;
using LunaProfitBoard.Core.Theme;

namespace LunaProfitBoard.Windows;

/// <summary>
/// The profit board: the search controls, the summary line, Search prices, the sortable table and the export buttons. Drawing only:
/// every decision that can be tested (filters, wording, the top cut, when to recount) is in <see cref="SearchBuilder"/>,
/// <see cref="SearchText"/> and <see cref="SummaryDebounce{TKey}"/>, and the scans, network and cost work run in
/// <see cref="RefreshController"/> on background tasks.
/// </summary>
internal sealed class BoardWindow : Window
{
    private const int FirstDataColumn = 1;
    private static readonly TimeSpan SummaryDelay = TimeSpan.FromMilliseconds(350);

    private static readonly BoardColumn[] Columns = Enum.GetValues<BoardColumn>();

    /// <summary>Everything the summary line depends on. Equal keys give the same summary.</summary>
    private sealed record SummaryKey(SearchControls Controls, uint WorldId, long ResultVersion, long PlayerVersion);

    private readonly Configuration config;
    private readonly RefreshController controller;
    private readonly IWorldData worlds;
    private readonly IPlayerCraftingSource crafting;
    private readonly ItemDetailsCache itemDetails;
    private readonly ITextureProvider textures;
    private readonly Action openSettings;

    // Draw-thread state only.
    // Pushed in PreDraw and popped in PostDraw; its palette is the one the whole frame is drawn with.
    private ThemeStyle.WindowScope? style;
    private SearchControls controls;
    // The character's crafting reading, taken once at the top of each Draw so every helper sees the same value all frame.
    private PlayerCrafting? player;
    private readonly SummaryDebounce<SummaryKey> debounce = new(SummaryDelay);
    private bool confirmFetchAll;
    private bool dirty;
    // The sort levels, "Sort by" first; never empty. Replaced, never changed in place.
    private IReadOnlyList<SortKey> sortKeys;
    // True when the levels changed from the sort row (or at start), so the table's header arrow must be set to the main sort.
    private bool syncHeaderSort = true;
    // The board columns hidden from the table; the saved settings are the source of truth (see SyncColumns). Replaced, never
    // changed in place.
    private HashSet<BoardColumn> hiddenColumns;
    // True when hiddenColumns must be put into ImGui's table: at start and after a choice from the Show columns list.
    private bool pushColumns = true;
    // Frames left in which a header sort reported by ImGui is not taken, because ImGui may move its own sort when a sorted
    // column is hidden or shown.
    private int settleFrames;
    private const int SettleFrameCount = 2;
    private const string ColumnsPopupId = "showColumns";
    // Whether the hovered Item cell is cut off, for the hover drawn when there is no item card.
    private bool nameCut;
    private readonly HashSet<(uint Recipe, Quality Quality)> ticked = new();
    private readonly Dictionary<(uint Recipe, Quality Quality), int> quantities = new();
    private string exportNote = "";
    private bool exportNoteIsError;
    private long shownVersion = -1;

    // Row menu: Luna Shopping List, checked through the session at most every few seconds while the menu is open.
    private readonly LslSession lsl;

    // Row menu: Luna Gil Tracker's watch list, checked the same way.
    private readonly GilSession gil;

    // The displayed rows, rebuilt only when one of the inputs below changes.
    private ResultView shown = new([], 0);
    private long cacheVersion = -1;
    private SearchControls? cacheControls;
    private IReadOnlyList<SortKey>? cacheSortKeys;
    private long cachePlayerVersion = -2;

    internal BoardWindow(Configuration config, RefreshController controller, IWorldData worlds, LslSession lsl, GilSession gil, IPlayerCraftingSource crafting, ItemDetailsCache itemDetails, ITextureProvider textures, Action openSettings)
        : base("Luna Profit Board###LunaProfitBoardMain")
    {
        this.config = config;
        this.controller = controller;
        this.worlds = worlds;
        this.lsl = lsl;
        this.gil = gil;
        this.crafting = crafting;
        this.itemDetails = itemDetails;
        this.textures = textures;
        this.openSettings = openSettings;
        // Resizable, like every window of this plugin: no resize-blocking flag, a first-use size, a minimum and a large maximum.
        Size = new Vector2(1150, 700);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(720, 420),
            MaximumSize = new Vector2(10000, 10000),
        };
        // A second way into Settings, next to Dalamud's own title bar buttons; the Settings button stays.
        SettingsGear.AddTo(this, openSettings, SettingsText.ButtonTooltip);
        sortKeys = SortKeys.Parse(config.SortOrder, config.SortColumn, config.SortDescending);
        hiddenColumns = BoardColumns.Hidden(config.HiddenColumns);
        controls = SearchBuilder.Normalize(new SearchControls(
            config.CategoryKey, config.JobName, config.ShowTop,
            config.LevelRangeOn, config.MinLevel, config.MaxLevel,
            config.HideMasterBook, config.HideExpert,
            config.NameFilterOn, config.NameContains, config.ForceRefresh, config.MaterialScope,
            config.HideBookNotOwned, config.OnlyCanCraft,
            config.MinSalesOn, config.MinSalesPerDay, config.MinProfitOn, config.MinProfit, config.MinMarginOn, config.MinMarginPercent));
    }

    public override void OnOpen()
    {
        controller.LoadOptions();
        crafting.RequestRescan();
    }

    public override void OnClose() => FlushUnsaved();

    public override void PreDraw() => style = ThemeStyle.PushWindow(ThemeStyle.PaletteFor(config.Theme));

    public override void PostDraw()
    {
        style?.Dispose();
        style = null;
    }

    private ThemePalette Palette => style!.Palette;

    private static void TextIn(uint colour, string text) => ImGui.TextColored(ThemeStyle.ToVector(colour), text);

    /// <summary>Writes the settings if a change is still waiting.</summary>
    public void FlushUnsaved()
    {
        if (!dirty) return;
        dirty = false;
        config.Save();
    }

    /// <summary>Takes new controls, copies them into the saved settings and marks them for saving.</summary>
    private void Apply(SearchControls next)
    {
        if (next == controls) return;
        controls = next;
        config.CategoryKey = next.CategoryKey;
        config.JobName = next.JobName;
        config.ShowTop = next.ShowTop;
        config.LevelRangeOn = next.LevelRangeOn;
        config.MinLevel = next.MinLevel;
        config.MaxLevel = next.MaxLevel;
        config.HideMasterBook = next.HideMasterBook;
        config.HideExpert = next.HideExpert;
        config.NameFilterOn = next.NameOn;
        config.NameContains = next.NameContains;
        config.ForceRefresh = next.ForceRefresh;
        config.MaterialScope = next.MaterialScope;
        config.HideBookNotOwned = next.HideBookNotOwned;
        config.OnlyCanCraft = next.OnlyCanCraft;
        config.MinSalesOn = next.MinSalesOn;
        config.MinSalesPerDay = next.MinSalesPerDay;
        config.MinProfitOn = next.MinProfitOn;
        config.MinProfit = next.MinProfit;
        config.MinMarginOn = next.MinMarginOn;
        config.MinMarginPercent = next.MinMarginPercent;
        dirty = true;
    }

    /// <summary>Takes new sort levels and saves them. A change from the sort row also moves the table's header arrow.</summary>
    private void SetSort(IReadOnlyList<SortKey> next, bool fromHeader)
    {
        if (next.SequenceEqual(sortKeys)) return;
        sortKeys = next;
        config.SortOrder = SortKeys.Format(next);
        config.SortColumn = next[0].Column.ToString();
        config.SortDescending = next[0].Descending;
        dirty = true;
        if (!fromHeader)
            syncHeaderSort = true;
    }

    public override void Draw()
    {
        using var body = style!.PushBody();
        var snap = controller.Snapshot;
        player = crafting.Current;
        // The home world is read here, on the game thread, and handed to the background tasks inside each request.
        var home = worlds.HomeWorld;

        ImGui.AlignTextToFramePadding();
        if (home is null)
            TextIn(Palette.Warning, SearchText.WorldLine(home));
        else
            ImGui.TextUnformatted(SearchText.WorldLine(home));
        DrawSettingsButton();
        ImGui.Spacing();

        DrawControls(snap, home);
        ThemeStyle.DoubleRule(Palette);
        DrawExport(snap);
        DrawTable(snap);

        // Settings are written once the mouse is released, not on every step of a slider drag.
        if (dirty && !ImGui.IsMouseDown(ImGuiMouseButton.Left))
            FlushUnsaved();
    }

    /// <summary>At the right end of the world line. With too little room it follows the text rather than covering it.</summary>
    private void DrawSettingsButton()
    {
        ImGui.SameLine();
        var width = ImGui.CalcTextSize(SettingsText.Button).X + (ImGui.GetStyle().FramePadding.X * 2f);
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Math.Max(0f, ImGui.GetContentRegionAvail().X - width));
        if (ImGui.Button(SettingsText.Button + "###openSettings"))
            openSettings();
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(SettingsText.ButtonTooltip);
    }

    private void DrawControls(RefreshSnapshot snap, WorldInfo? home)
    {
        var running = snap.Phase is RefreshPhase.Preparing or RefreshPhase.Fetching;
        var options = snap.Options;
        if (options is null)
        {
            if (snap.OptionsLoading)
                ImGui.TextDisabled("Reading jobs and categories from the game data...");
            else
            {
                TextIn(Palette.Loss, snap.OptionsError.Length > 0 ? snap.OptionsError : "The job and category lists are not loaded.");
                if (ImGui.Button("Try again###optionsRetry"))
                    controller.LoadOptions();
            }
            return;
        }

        // The summary is recounted in the background shortly after the controls stop changing, never per frame on this thread.
        // How many rows are shown, and the profit and margin minimums, do not change what a search will do, so they are left out
        // of the key. The sales minimum does change it, so it stays.
        var key = home is null ? null : new SummaryKey(controls with
        {
            ShowTop = SearchBuilder.DefaultShowTop,
            MinProfitOn = false,
            MinProfit = SearchBuilder.DefaultMinProfit,
            MinMarginOn = false,
            MinMarginPercent = SearchBuilder.DefaultMinMarginPercent,
        }, home.Id, snap.ResultVersion, player?.Version ?? -1);
        if (key is not null && !running && debounce.Poll(key, DateTimeOffset.UtcNow))
            controller.RequestSummary(SearchBuilder.ToRequest(controls, options, home!, DateTimeOffset.Now, config.FetchCap, player: player), debounce.Stamp);
        var summaryCurrent = key is not null && debounce.IsCurrent(key, snap.SummaryStamp);
        var summary = summaryCurrent ? snap.Summary : null;

        DrawMainRow(snap, home, options, running, summary);
        DrawAddedFilters();
        DrawSummary(snap, home, options, running, key is not null && summaryCurrent, summary);
        DrawResultLine(snap);
    }

    private void DrawMainRow(RefreshSnapshot snap, WorldInfo? home, FilterOptions options, bool running, SearchSummary? summary)
    {
        var scale = ImGuiHelpers.GlobalScale;
        var next = controls;

        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Category");
        ImGui.SameLine();
        var choices = SearchBuilder.CategoryChoices(options.Categories);
        var chosen = SearchBuilder.CategoryFor(controls.CategoryKey, choices);
        ImGui.SetNextItemWidth(200f * scale);
        if (ImGui.BeginCombo("##category", chosen.Label, ImGuiComboFlags.HeightLarge))
        {
            foreach (var choice in choices)
            {
                ImGui.PushID(choice.Key);
                if (ImGui.Selectable(choice.Label, choice.Key == chosen.Key))
                    next = next with { CategoryKey = choice.Key };
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip(SearchText.CategoryChoiceTooltip(choice, options.Categories));
                ImGui.PopID();
            }
            ImGui.EndCombo();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(SearchText.CategoryTooltip);

        ImGui.SameLine();
        ImGui.TextUnformatted("Job");
        ImGui.SameLine();
        var chosenJob = options.Jobs.FirstOrDefault(j => j.Name == controls.JobName);
        var jobLabel = chosenJob is null ? "Any job" : SearchText.JobChoiceLabel(chosenJob.Name, player);
        ImGui.SetNextItemWidth(140f * scale);
        if (ImGui.BeginCombo("##job", jobLabel))
        {
            if (ImGui.Selectable("Any job", chosenJob is null))
                next = next with { JobName = "" };
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(SearchText.AnyJobTooltip);
            foreach (var job in options.Jobs)
            {
                ImGui.PushID(job.Name);
                if (ImGui.Selectable(SearchText.JobChoiceLabel(job.Name, player), job.Name == chosenJob?.Name))
                    next = next with { JobName = job.Name };
                ImGui.PopID();
            }
            ImGui.EndCombo();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(SearchText.JobTooltip);

        ImGui.SameLine();
        ImGui.TextUnformatted("Show top");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(70f * scale);
        if (ImGui.BeginCombo("##top", controls.ShowTop.ToString()))
        {
            foreach (var count in SearchBuilder.ShowTopChoices)
            {
                if (ImGui.Selectable(count.ToString(), count == controls.ShowTop))
                    next = next with { ShowTop = count };
            }
            ImGui.EndCombo();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(SearchText.ShowTopTooltip);

        ImGui.SameLine();
        ImGui.TextUnformatted(SearchText.BuyMaterialsFrom);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(150f * scale);
        if (ImGui.BeginCombo("##materialScope", SearchText.MaterialScopeLabel(controls.MaterialScope)))
        {
            foreach (var scope in Enum.GetValues<MaterialScope>())
            {
                if (ImGui.Selectable(SearchText.MaterialScopeLabel(scope), scope == controls.MaterialScope))
                    next = next with { MaterialScope = scope };
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip(SearchText.MaterialScopeTooltip(scope, home?.DataCenter));
            }
            ImGui.EndCombo();
        }

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(SearchText.MaterialScopeTooltip(controls.MaterialScope, home?.DataCenter));

        ImGui.SameLine();
        var problem = SearchBuilder.Problem(home, true, controls, player);
        ImGui.BeginDisabled(running || !SearchBuilder.CanSearch(problem, summary));
        if (ImGui.Button("Search prices###search") && home is not null)
            controller.Search(SearchBuilder.ToRequest(controls, options, home, DateTimeOffset.Now, config.FetchCap, player: player));
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(SearchText.SearchButtonTooltip(config.FetchCap));

        ImGui.SameLine();
        if (ImGui.Button("+ Add filter###addFilter"))
            ImGui.OpenPopup("addFilterPopup");
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(SearchText.AddFilterTooltip);
        if (ImGui.BeginPopup("addFilterPopup"))
        {
            ImGui.TextDisabled("Add a filter");
            foreach (var kind in Enum.GetValues<OptionalFilter>())
            {
                var active = SearchBuilder.IsActive(next, kind);
                ImGui.BeginDisabled(active);
                if (ImGui.Selectable(FilterMenuLabel(kind) + "###add" + kind))
                    next = SearchBuilder.Add(next, kind);
                ImGui.EndDisabled();
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    ImGui.SetTooltip(SearchText.FilterTooltip(kind));
            }
            ImGui.EndPopup();
        }

        if (problem is not null)
            TextIn(Palette.Warning, problem);

        Apply(next);
    }

    private static string FilterMenuLabel(OptionalFilter kind) => kind switch
    {
        OptionalFilter.LevelRange => "Recipe level range",
        OptionalFilter.HideMasterBook => "Hide master-book recipes",
        OptionalFilter.HideExpert => "Hide expert recipes",
        OptionalFilter.HideBookNotOwned => "Hide recipes whose book I don't own",
        OptionalFilter.OnlyCanCraft => "Only what I can craft now",
        OptionalFilter.NameContains => "Item name contains",
        OptionalFilter.MinSalesPerDay => "Minimum sales/day",
        OptionalFilter.MinProfit => "Minimum profit",
        OptionalFilter.MinMargin => "Minimum margin %",
        _ => "Ignore recent prices (force refresh)",
    };

    private static void FilterRowTooltip(OptionalFilter kind)
    {
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(SearchText.FilterTooltip(kind));
    }

    /// <summary>One row per added filter, each with a small x that removes it and clears what was typed into it.</summary>
    private void DrawAddedFilters()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var next = controls;
        foreach (var kind in Enum.GetValues<OptionalFilter>())
        {
            if (!SearchBuilder.IsActive(controls, kind))
                continue;

            ImGui.PushID("filter" + kind);
            if (ImGui.SmallButton("x###remove"))
                next = SearchBuilder.Remove(next, kind);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(SearchText.RemoveFilterTooltip);
            ImGui.SameLine();
            switch (kind)
            {
                case OptionalFilter.LevelRange:
                    ImGui.TextUnformatted("Recipe level from");
                    FilterRowTooltip(kind);
                    ImGui.SameLine();
                    var min = controls.MinLevel;
                    ImGui.SetNextItemWidth(80f * scale);
                    if (ImGui.InputInt("##min", ref min, 0, 0))
                        next = next with { MinLevel = min };
                    ImGui.SameLine();
                    ImGui.TextUnformatted("to");
                    ImGui.SameLine();
                    var max = controls.MaxLevel;
                    ImGui.SetNextItemWidth(80f * scale);
                    if (ImGui.InputInt("##max", ref max, 0, 0))
                        next = next with { MaxLevel = max };
                    break;

                case OptionalFilter.NameContains:
                    ImGui.TextUnformatted("Item name contains");
                    FilterRowTooltip(kind);
                    ImGui.SameLine();
                    var name = controls.NameContains;
                    ImGui.SetNextItemWidth(240f * scale);
                    if (ImGui.InputText("##name", ref name, 64))
                        next = next with { NameContains = name };
                    break;

                case OptionalFilter.MinSalesPerDay:
                    ImGui.TextUnformatted("At least");
                    FilterRowTooltip(kind);
                    ImGui.SameLine();
                    var sales = controls.MinSalesPerDay;
                    ImGui.SetNextItemWidth(80f * scale);
                    if (ImGui.InputDouble("##minSales", ref sales, 0, 0, "%.1f"))
                        next = next with { MinSalesPerDay = sales };
                    ImGui.SameLine();
                    ImGui.TextUnformatted("sales a day");
                    break;

                case OptionalFilter.MinProfit:
                    ImGui.TextUnformatted("Profit at least");
                    FilterRowTooltip(kind);
                    ImGui.SameLine();
                    var profit = controls.MinProfit;
                    ImGui.SetNextItemWidth(100f * scale);
                    if (ImGui.InputInt("##minProfit", ref profit, 0, 0))
                        next = next with { MinProfit = profit };
                    ImGui.SameLine();
                    ImGui.TextUnformatted("gil");
                    break;

                case OptionalFilter.MinMargin:
                    ImGui.TextUnformatted("Margin at least");
                    FilterRowTooltip(kind);
                    ImGui.SameLine();
                    var margin = controls.MinMarginPercent;
                    ImGui.SetNextItemWidth(80f * scale);
                    if (ImGui.InputDouble("##minMargin", ref margin, 0, 0, "%.1f"))
                        next = next with { MinMarginPercent = margin };
                    ImGui.SameLine();
                    ImGui.TextUnformatted("%");
                    break;

                default:
                    ImGui.TextUnformatted(FilterMenuLabel(kind));
                    FilterRowTooltip(kind);
                    break;
            }
            ImGui.PopID();
        }
        // A typed minimum out of range is pulled back before it is saved.
        Apply(SearchBuilder.Normalize(next));
    }

    private void DrawSummary(RefreshSnapshot snap, WorldInfo? home, FilterOptions options, bool running, bool summaryCurrent, SearchSummary? summary)
    {
        if (running)
        {
            if (snap.Phase == RefreshPhase.Preparing)
                ImGui.TextUnformatted("Looking up the recipes...");
            else
            {
                ImGui.TextUnformatted(SearchText.ProgressText(snap.RequestsDone, snap.RequestCount));
                if (snap.RequestCount > 0)
                {
                    var fraction = Math.Clamp((float)snap.RequestsDone / snap.RequestCount, 0f, 1f);
                    ImGui.ProgressBar(fraction, new Vector2(320f * ImGuiHelpers.GlobalScale, 0), $"{snap.RequestsDone} / {snap.RequestCount} requests");
                    ImGui.SameLine();
                }
            }
            if (ImGui.Button("Cancel###cancel"))
                controller.Cancel();
            confirmFetchAll = false;
        }
        else if (home is not null)
        {
            if (summaryCurrent && snap.SummaryError.Length > 0)
                TextIn(Palette.Loss, snap.SummaryError);
            else if (summary is null)
                ImGui.TextDisabled(SearchText.Counting);
            else
            {
                if (summary.NothingMatches)
                    TextIn(Palette.Warning, SearchText.SummaryLine(summary));
                else
                    ImGui.TextUnformatted(SearchText.SummaryLine(summary));

                if (summary.IsCapped && !summary.NothingMatches)
                {
                    ImGui.SameLine();
                    if (ImGui.Button(SearchText.FetchAllLabel(summary) + "###fetchAll"))
                        confirmFetchAll = true;
                    if (ImGui.IsItemHovered())
                        ImGui.SetTooltip(SearchText.FetchAllTooltip);
                }
            }

            // The question is about the summary shown now; if the controls moved on, it no longer applies.
            if (confirmFetchAll && summary is { IsCapped: true, NothingMatches: false })
            {
                ImGui.PushTextWrapPos(0f);
                TextIn(Palette.Warning, SearchText.FetchAllConfirm(summary));
                ImGui.PopTextWrapPos();
                if (ImGui.Button("Yes, fetch all###fetchAllYes"))
                {
                    confirmFetchAll = false;
                    controller.Search(SearchBuilder.ToRequest(controls, options, home, DateTimeOffset.Now, config.FetchCap, fetchAll: true, player: player));
                }
                ImGui.SameLine();
                if (ImGui.Button("No###fetchAllNo"))
                    confirmFetchAll = false;
            }
            else
                confirmFetchAll = false;
        }

        if (snap.Message.Length > 0)
        {
            ImGui.PushTextWrapPos(0f);
            if (snap.Phase == RefreshPhase.Failed)
                TextIn(Palette.Loss, snap.Message);
            else
                ImGui.TextDisabled(snap.Message);
            ImGui.PopTextWrapPos();
        }
    }

    private void DrawResultLine(RefreshSnapshot snap)
    {
        if (snap.Result is not { } result)
            return;
        ImGui.TextDisabled(SearchText.ResultLine(result));
        if (result.HistoryWarning is { Length: > 0 } warning)
            TextIn(Palette.Warning, "Price history: " + warning);
    }

    private void DrawExport(RefreshSnapshot snap)
    {
        var rows = RowsFor(snap);
        var picks = rows
            .Where(r => ticked.Contains((r.RecipeId, r.Quality)))
            .Select(r => new ExportPick(r.RecipeId, QuantityOf(r)))
            .ToList();

        ImGui.BeginDisabled(picks.Count == 0);
        if (ImGui.Button("Copy Teamcraft link###exportTeamcraft"))
            ExportTeamcraft(snap, picks);
        // Read while disabled, shown after EndDisabled so the hover text is not drawn faded.
        var copyHovered = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);
        ImGui.SameLine();
        if (ImGui.Button("Untick all###untick"))
            ticked.Clear();
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(SearchText.UntickAllTooltip);
        else if (copyHovered)
            ImGui.SetTooltip(SearchText.CopyTeamcraftTooltip);
        ImGui.SameLine();
        ImGui.TextDisabled($"{picks.Count:N0} ticked.");
        if (exportNote.Length > 0)
            TextIn(exportNoteIsError ? Palette.Loss : Palette.Warning, exportNote);
    }

    private int QuantityOf(BoardRow row) => quantities.GetValueOrDefault((row.RecipeId, row.Quality), 1);

    private void ExportTeamcraft(RefreshSnapshot snap, IReadOnlyList<ExportPick> picks)
    {
        var selection = ExportSelection.Build(picks, id => snap.RecipesById.GetValueOrDefault(id));
        var link = BoardExport.BuildTeamcraft(selection.Crafts);
        if (link is null)
            SetNote("Nothing to export.", true);
        else
        {
            ImGui.SetClipboardText(link);
            SetNote($"Copied a Teamcraft link for {selection.Crafts.Count:N0} crafts." + MissingText(selection), false);
        }
    }

    private static string MissingText(ExportSelectionResult selection)
        => selection.MissingRecipeIds.Count == 0 ? "" : $" {selection.MissingRecipeIds.Count:N0} ticked rows had no recipe and were left out.";

    private void SetNote(string text, bool isError)
    {
        exportNote = text;
        exportNoteIsError = isError;
    }

    /// <summary>The rows to show: hidden kinds dropped, then the best rows by the chosen sort. Rebuilt only when an input changed.</summary>
    private IReadOnlyList<BoardRow> RowsFor(RefreshSnapshot snap)
    {
        if (snap.ResultVersion != shownVersion)
        {
            // A new result: ticks and quantities of the old rows no longer mean anything.
            shownVersion = snap.ResultVersion;
            ticked.Clear();
            quantities.Clear();
            exportNote = "";
        }

        var playerVersion = player?.Version ?? -1;
        if (cacheVersion != snap.ResultVersion || cacheControls != controls || cacheSortKeys is null || !cacheSortKeys.SequenceEqual(sortKeys)
            || cachePlayerVersion != playerVersion)
        {
            shown = SearchBuilder.View(snap.Result?.Rows ?? [], controls, sortKeys, player);
            cachePlayerVersion = playerVersion;
            cacheVersion = snap.ResultVersion;
            cacheControls = controls;
            cacheSortKeys = sortKeys;
        }
        return shown.Rows;
    }

    private void DrawTable(RefreshSnapshot snap)
    {
        var rows = RowsFor(snap);
        if (snap.Result is null)
        {
            ImGui.TextDisabled("No board yet. Press Search prices.");
            return;
        }
        // The Show columns button is drawn even with no rows, so columns hidden by mistake can always be brought back.
        ImGui.AlignTextToFramePadding();
        ImGui.TextDisabled(SearchText.ShownLine(rows.Count, shown.Total));
        ImGui.SameLine();
        DrawColumnsButton();
        DrawSortRow();
        if (rows.Count == 0)
            return;

        // Fill the rest of the window, so a taller window shows more lines.
        var avail = ImGui.GetContentRegionAvail();
        var outer = new Vector2(0f, Math.Max(avail.Y, 120f * ImGuiHelpers.GlobalScale));
        var flags = ImGuiTableFlags.RowBg | ImGuiTableFlags.ScrollX | ImGuiTableFlags.ScrollY | ImGuiTableFlags.Resizable
            | ImGuiTableFlags.Sortable | ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.Hideable;
        var open = ImGui.BeginTable("##board", Columns.Length + 2, flags, outer);
        try
        {
            if (!open) return;
            ImGui.TableSetupScrollFreeze(0, 1);
            // The tick and Crafts columns always show: ticking feeds the exports and the Crafts count.
            ImGui.TableSetupColumn("Export", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoSort | ImGuiTableColumnFlags.NoHide);
            foreach (var column in Columns)
            {
                var columnFlags = ImGuiTableColumnFlags.None;
                if (column == BoardColumn.Name)
                    columnFlags |= ImGuiTableColumnFlags.WidthFixed;
                var isMain = column == sortKeys[0].Column;
                if (isMain)
                    columnFlags |= ImGuiTableColumnFlags.DefaultSort;
                // A first header click starts the same way as a dropdown pick: numbers highest first, Item and Job A to Z.
                if (isMain ? sortKeys[0].Descending : SortKeys.DefaultDescending(column))
                    columnFlags |= ImGuiTableColumnFlags.PreferSortDescending;
                ImGui.TableSetupColumn(RowFormat.Header(column), columnFlags, column == BoardColumn.Name ? 220f * ImGuiHelpers.GlobalScale : 0f);
            }
            ImGui.TableSetupColumn("Crafts", ImGuiTableColumnFlags.WidthFixed | ImGuiTableColumnFlags.NoSort | ImGuiTableColumnFlags.NoHide, 90f * ImGuiHelpers.GlobalScale);
            // DefaultSort only applies the first time ImGui sees the table, and ImGui keeps its own saved header sort, so the
            // arrow is set from the main sort here whenever the sort row (or loading, or a column choice) changed it. ReadSort
            // then sees a dirty spec equal to the main sort, which SortKeys.FromHeader treats as no click. While the main sort's
            // column is hidden the arrow has nowhere to go, so the sync waits until it shows again, and until a choice from the
            // Show columns list has been put into the table: ImGui drops the sort of a column it still has disabled.
            if (BoardColumns.SyncHeaderSortNow(syncHeaderSort, pushColumns, hiddenColumns, sortKeys[0].Column))
            {
                ImGuiP.TableSetColumnSortDirection(FirstDataColumn + Array.IndexOf(Columns, sortKeys[0].Column),
                    sortKeys[0].Descending ? ImGuiSortDirection.Descending : ImGuiSortDirection.Ascending, false);
                syncHeaderSort = false;
            }
            DrawHeaderRow();
            // Before ReadSort, so a visibility change made from ImGui's heading menu starts the settling frames first.
            SyncColumns();
            ReadSort();
            // Counted only on frames the table is drawn, the only frames ImGui reports a sort.
            if (settleFrames > 0)
                settleFrames--;

            foreach (var row in rows)
                DrawRow(row, snap);
        }
        finally
        {
            if (open)
                ImGui.EndTable();
        }
    }

    /// <summary>
    /// The header row, drawn the way ImGui's own header row draws it (a headers row, then each column's header under its index as
    /// the ID), so clicking a header still sorts; drawing it here is what lets each header show hover text.
    /// </summary>
    private void DrawHeaderRow()
    {
        var count = Columns.Length + 2;
        ImGui.TableNextRow(ImGuiTableRowFlags.Headers);
        for (var i = 0; i < count; i++)
        {
            if (!ImGui.TableSetColumnIndex(i))
                continue;
            ImGui.PushID(i);
            var name = ImGui.TableGetColumnName(i);
            var metrics = ImGui.GetStyle();
            var nameWidth = ImGui.CalcTextSize(name).X;
            // ImGui keeps room for the sort arrow beside every sortable heading, and the board columns are the sortable ones. A
            // heading may also use the cell padding before ImGui cuts it with "...".
            var arrow = i >= FirstDataColumn && i - FirstDataColumn < Columns.Length
                ? CutOffText.SortArrowWidth(ImGui.GetFontSize(), metrics.FramePadding.X)
                : 0f;
            var available = ImGui.GetContentRegionAvail().X;
            var headingCut = CutOffText.IsCut(nameWidth + arrow, available + metrics.CellPadding.X,
                ImGui.GetCursorScreenPos().X + nameWidth, VisibleRight());
            // Popped before the tooltip below, which is drawn on the popup background.
            using (ThemeStyle.PushHeaderRow(Palette))
                ImGui.TableHeader(name);
            ImGui.PopID();
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(CutOffText.WithName(name, i < FirstDataColumn ? RowFormat.ExportHeaderTooltip
                    : i - FirstDataColumn < Columns.Length ? RowFormat.HeaderTooltip(Columns[i - FirstDataColumn])
                    : RowFormat.CraftsHeaderTooltip, headingCut));
        }
    }

    // The right edge of what the table shows; inside the table, the window is the table's own scrolling area.
    private static float VisibleRight() => ImGui.GetWindowPos().X + ImGui.GetWindowSize().X;

    // True for the cell text just drawn when it did not fit its column, or ran past the visible edge.
    private static bool CutNow(float available)
        => CutOffText.IsCut(ImGui.GetItemRectSize().X, available, ImGui.GetItemRectMax().X, VisibleRight());

    // All of a cut-off cell, wrapped. Unformatted, so a percent sign in game text is only a percent sign.
    private static void ShowFullText(string text)
    {
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(360f * ImGuiHelpers.GlobalScale);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }

    /// <summary>
    /// Takes a header click: a click on the main column's header flips its direction and keeps the then-by levels; any other
    /// header becomes the only sort level. Read only when ImGui marks the sort changed. Right after columns are hidden or shown,
    /// and for a hidden column, the sort ImGui reports is its own adjustment rather than a click, so it is cleared and not taken.
    /// </summary>
    private void ReadSort()
    {
        var specs = ImGui.TableGetSortSpecs();
        if (specs.IsNull || !specs.SpecsDirty)
            return;
        if (specs.SpecsCount >= 1)
        {
            var spec = specs.Specs;
            var index = spec.ColumnIndex - FirstDataColumn;
            BoardColumn? reported = index >= 0 && index < Columns.Length ? Columns[index] : null;
            if (BoardColumns.TakeHeaderSpec(reported, hiddenColumns, settleFrames > 0))
                SetSort(SortKeys.FromHeader(sortKeys, Columns[index], spec.SortDirection == ImGuiSortDirection.Descending), fromHeader: true);
        }
        specs.SpecsDirty = false;
    }

    /// <summary>
    /// Keeps ImGui's table visibility and the saved choice in step. Called inside the table, after its header row. A choice from
    /// the Show columns list (or the saved one, at start) is pushed into ImGui; otherwise ImGui's own state is read back, which
    /// takes a change made from its heading menu, and saved. At least one board column stays shown.
    /// </summary>
    private void SyncColumns()
    {
        if (pushColumns)
        {
            for (var i = 0; i < Columns.Length; i++)
                ImGui.TableSetColumnEnabled(FirstDataColumn + i, !hiddenColumns.Contains(Columns[i]));
            pushColumns = false;
            // ImGui applies this next frame and may move its own sort then.
            settleFrames = SettleFrameCount;
            return;
        }

        var reported = Columns
            .Where((c, i) => (ImGui.TableGetColumnFlags(FirstDataColumn + i) & ImGuiTableColumnFlags.IsEnabled) == 0)
            .ToHashSet();
        var next = BoardColumns.Normalize(reported);
        if (!next.SetEquals(hiddenColumns))
            ChooseColumns(next, fromTable: true);
        // Every board column was hidden from ImGui's menu; put the item back.
        if (next.Count != reported.Count)
            pushColumns = true;
    }

    /// <summary>Takes a new set of hidden columns, saves it, and holds header sorts back while ImGui settles.</summary>
    private void ChooseColumns(HashSet<BoardColumn> next, bool fromTable)
    {
        hiddenColumns = next;
        config.HiddenColumns = BoardColumns.Names(next);
        dirty = true;
        settleFrames = SettleFrameCount;
        syncHeaderSort = true;
        if (!fromTable)
            pushColumns = true;
    }

    /// <summary>The Show columns button on the shown line, and the list of ticks it opens.</summary>
    private void DrawColumnsButton()
    {
        if (ColumnsListButton())
            ImGui.OpenPopup(ColumnsPopupId);
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip(BoardColumns.ButtonTooltip);
        if (!ImGui.BeginPopup(ColumnsPopupId))
            return;

        try
        {
            ImGui.TextDisabled(BoardColumns.ListHeading);
            ImGui.Separator();
            foreach (var column in BoardColumns.Hideable)
            {
                var shownNow = !hiddenColumns.Contains(column);
                if (ImGui.Checkbox(RowFormat.Header(column) + "##col" + (int)column, ref shownNow))
                    ChooseColumns(BoardColumns.Toggle(hiddenColumns, column, shownNow), fromTable: false);
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip(RowFormat.HeaderTooltip(column));
            }

            if (ImGui.Button(BoardColumns.ShowAll + "###showAllColumns"))
                ChooseColumns(new HashSet<BoardColumn>(), fromTable: false);
            if (ImGui.IsItemHovered())
                ImGui.SetTooltip(BoardColumns.ShowAllTooltip);
        }
        finally
        {
            ImGui.EndPopup();
        }
    }

    // A columns icon, the button words and a down arrow, outlined in the accent colour while any column is hidden. The icons come
    // from another font than the words, so all three are drawn over an unlabelled button. Ported from Luna Gil Tracker (same
    // author, AGPL-3.0).
    private bool ColumnsListButton()
    {
        var text = BoardColumns.ButtonText(hiddenColumns.Count);
        var icon = FontAwesomeIcon.Columns.ToIconString();
        var caret = FontAwesomeIcon.CaretDown.ToIconString();
        ImGui.PushFont(UiBuilder.IconFont);
        var iconWidth = ImGui.CalcTextSize(icon).X;
        var caretWidth = ImGui.CalcTextSize(caret).X;
        ImGui.PopFont();

        var padding = ImGui.GetStyle().FramePadding;
        var gap = ImGui.GetStyle().ItemInnerSpacing.X;
        var width = (padding.X * 2f) + iconWidth + gap + ImGui.CalcTextSize(text).X + gap + caretWidth;
        var start = ImGui.GetCursorScreenPos();

        bool pressed;
        using (hiddenColumns.Count > 0 ? ThemeStyle.PushOutline(Palette) : null)
            pressed = ImGui.Button("##showColumns", new Vector2(width, ImGui.GetFrameHeight()));

        var draw = ImGui.GetWindowDrawList();
        var colour = ImGui.GetColorU32(ImGuiCol.Text);
        var at = start + padding;
        ImGui.PushFont(UiBuilder.IconFont);
        draw.AddText(at, colour, icon);
        draw.AddText(at with { X = start.X + width - padding.X - caretWidth }, colour, caret);
        ImGui.PopFont();
        draw.AddText(at with { X = at.X + iconWidth + gap }, colour, text);
        return pressed;
    }

    /// <summary>
    /// "Sort by" and three "then by" levels on one row: a column dropdown and a direction arrow each. The dropdowns share the
    /// width the labels and arrows leave, so the row fits the narrowest window; a cut-off name is shown in full on hover.
    /// Applied from the next frame.
    /// </summary>
    private void DrawSortRow()
    {
        var scale = ImGuiHelpers.GlobalScale;
        var comboWidth = SortKeys.ComboWidth(ImGui.GetContentRegionAvail().X, ImGui.CalcTextSize(SearchText.SortByLabel).X,
            ImGui.CalcTextSize(SearchText.ThenByLabel).X, ImGui.GetFrameHeight(), ImGui.GetStyle().ItemSpacing.X, 140f * scale);
        var next = sortKeys;
        for (var level = 0; level < SortKeys.MaxLevels; level++)
        {
            if (level > 0) ImGui.SameLine();
            var used = level < sortKeys.Count;
            ImGui.TextUnformatted(level == 0 ? SearchText.SortByLabel : SearchText.ThenByLabel);
            ImGui.SameLine();
            // A level after the first "(none)" cannot be set yet: levels have no gaps.
            ImGui.BeginDisabled(level > sortKeys.Count);
            ImGui.SetNextItemWidth(comboWidth);
            if (ImGui.BeginCombo("##sortLevel" + level, used ? RowFormat.Header(sortKeys[level].Column) : SearchText.NoSortLevel))
            {
                if (level > 0 && ImGui.Selectable(SearchText.NoSortLevel, !used))
                    next = SortKeys.Set(sortKeys, level, null);
                foreach (var column in SortKeys.Choices(sortKeys, level))
                {
                    if (ImGui.Selectable(RowFormat.Header(column), used && sortKeys[level].Column == column))
                        next = SortKeys.Set(sortKeys, level, column);
                }
                ImGui.EndCombo();
            }
            // Read while disabled, shown after EndDisabled so the hover text is not drawn faded.
            var comboHovered = ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled);
            ImGui.EndDisabled();
            if (comboHovered)
                ImGui.SetTooltip(SearchText.SortLevelTooltip(level, used ? sortKeys[level].Column : null));
            if (used)
            {
                ImGui.SameLine();
                if (ImGui.ArrowButton("##sortDir" + level, sortKeys[level].Descending ? ImGuiDir.Down : ImGuiDir.Up))
                    next = SortKeys.ToggleDirection(sortKeys, level);
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip(SearchText.SortDirectionTooltip(sortKeys[level].Descending));
            }
        }
        SetSort(next, fromHeader: false);
    }

    private void DrawRow(BoardRow row, RefreshSnapshot snap)
    {
        var key = (row.RecipeId, row.Quality);
        ImGui.PushID(unchecked((int)(row.RecipeId * 2u + (row.Quality == Quality.Hq ? 1u : 0u))));
        ImGui.TableNextRow();
        var rightClicked = false;
        ImGui.TableNextColumn();
        rightClicked |= RightClickedCell();
        var on = ticked.Contains(key);
        if (ImGui.Checkbox("##tick", ref on))
        {
            if (on) ticked.Add(key);
            else ticked.Remove(key);
        }

        foreach (var column in Columns)
        {
            // A hidden (or scrolled-away) cell is skipped: a hover or right-click test there would answer for the cell before it.
            if (!ImGui.TableNextColumn()) continue;
            rightClicked |= RightClickedCell();
            var text = RowFormat.Cell(row, column, player);
            var sign = RowFormat.MoneySign(row, column);
            var available = ImGui.GetContentRegionAvail().X;
            if (sign != 0)
                TextIn(sign > 0 ? Palette.Gain : Palette.Loss, text);
            else
                ImGui.TextUnformatted(text);

            // Flags keeps its own hover, which already names every flag, and Item keeps its card, which holds the full name.
            var hovered = ImGui.IsItemHovered();
            if (column == BoardColumn.Flags && row.Flags != RowFlags.None && hovered)
                ImGui.SetTooltip(RowFormat.FlagTooltip(row.Flags));
            else if (column == BoardColumn.Name && hovered)
            {
                nameCut = CutNow(available);
                DrawItemTooltip(row);
            }
            else if (hovered && CutNow(available))
                ShowFullText(text);
        }

        ImGui.TableNextColumn();
        rightClicked |= RightClickedCell();
        if (on)
        {
            var quantity = QuantityOf(row);
            ImGui.SetNextItemWidth(-1f);
            if (ImGui.InputInt("##crafts", ref quantity, 1, 10))
                quantities[key] = ExportSelection.Clamp(quantity);
        }

        if (rightClicked)
            ImGui.OpenPopup(RowMenuId);
        DrawRowMenu(row, snap);
        ImGui.PopID();
    }

    /// <summary>
    /// The hover on a name: a card for the item, worded by <see cref="ItemTooltipText"/>, with the recipe notes under it.
    /// Without item details, only the notes, under the full label when the cell is cut off.
    /// </summary>
    private void DrawItemTooltip(BoardRow row)
    {
        var note = RowFormat.NameTooltip(row, player);
        if (itemDetails.Get(row.ItemId) is not { } details)
        {
            // No card to carry the full name, so a cut-off cell shows its whole label above the notes.
            if (CutOffText.Hover(RowFormat.Cell(row, BoardColumn.Name, player), nameCut, note) is { } text) ShowFullText(text);
            return;
        }

        var card = ItemTooltipText.Build(details, row.Quality);
        var scale = ImGuiHelpers.GlobalScale;
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(360f * scale);
        try
        {
            // Asked for every frame, as Dalamud wants: the texture loads in the background and is not ours to keep or dispose.
            if (card.IconId != 0 && textures.TryGetFromGameIcon(new GameIconLookup(card.IconId, card.HqIcon, false), out var icon))
            {
                ImGui.Image(icon.GetWrapOrEmpty().Handle, new Vector2(40f * scale));
                ImGui.SameLine();
            }

            ImGui.BeginGroup();
            TextIn(ItemNameColours.For(Palette, card.Color), card.Title);
            foreach (var line in card.Subtitle)
                ImGui.TextDisabled(line);
            ImGui.EndGroup();

            foreach (var section in card.Sections)
                DrawCardSection(section, 160f * scale);

            if (note is not null)
            {
                ImGui.Separator();
                TextIn(Palette.Warning, note);
            }
        }
        finally
        {
            ImGui.PopTextWrapPos();
            ImGui.EndTooltip();
        }
    }

    private static void DrawCardSection(TooltipSection section, float valueColumn)
    {
        ImGui.Separator();
        if (section.Heading.Length > 0)
            ImGui.TextDisabled(section.Heading);
        foreach (var line in section.Lines)
        {
            // Unformatted text, so a percent sign in game text is only a percent sign; it follows the wrap width.
            ImGui.TextUnformatted(line.Label);
            if (line.Value.Length > 0)
            {
                ImGui.SameLine(valueColumn);
                ImGui.TextUnformatted(line.Value);
            }
        }
    }

    private const string RowMenuId = "rowMenu";

    /// <summary>The two Luna Shopping List entries. Every decision and every call's error handling is in <see cref="LslSession"/>.</summary>
    private void DrawLslEntries(BoardRow row, RefreshSnapshot snap)
    {
        lsl.Poll(DateTimeOffset.UtcNow);
        var tooltip = LslBridge.Tooltip(lsl.Availability);
        var ready = tooltip is null;
        // Finished items: the Crafts quantity of a ticked row (1 otherwise) times the recipe yield.
        var crafts = ticked.Contains((row.RecipeId, row.Quality)) ? QuantityOf(row) : (int?)null;
        var quantity = LslBridge.GoalQuantity(crafts, snap.RecipesById.GetValueOrDefault(row.RecipeId)?.Yield ?? 1);

        if (ImGui.MenuItem(LslBridge.ExportLabel, string.Empty, false, ready))
            ShowLsl(lsl.ExportNew(row.Name, row.ItemId, quantity));
        if (tooltip is not null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(tooltip);

        if (ImGui.BeginMenu(LslBridge.AddLabel, ready))
        {
            if (lsl.Lists.Count == 0)
                ImGui.MenuItem(LslBridge.NoListsLabel, string.Empty, false, false);
            foreach (var list in lsl.Lists)
            {
                ImGui.PushID(list.Id);
                if (ImGui.MenuItem(list.Name.Length > 0 ? list.Name : list.Id))
                    ShowLsl(lsl.AddToList(list, row.Name, row.ItemId, quantity));
                ImGui.PopID();
            }
            ImGui.EndMenu();
        }
        if (tooltip is not null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(tooltip);
    }

    private void ShowLsl(LslOutcome outcome) => SetNote(outcome.Text, !outcome.Ok);

    /// <summary>The two Gil Tracker watch-list entries. Every decision and every call's error handling is in <see cref="GilSession"/>.</summary>
    private void DrawGilEntries(BoardRow row)
    {
        gil.Poll(DateTimeOffset.UtcNow);
        var tooltip = GilBridge.Tooltip(gil.Availability);
        if (ImGui.MenuItem(GilBridge.AddRowLabel, string.Empty, false, tooltip is null))
            ShowGil(gil.Add([new GilItem(row.ItemId, row.Name)]));
        if (tooltip is not null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(tooltip);

        // The same rows the Teamcraft export takes: ticked and shown.
        var picked = GilBridge.TickedItems(shown.Rows, r => ticked.Contains((r.RecipeId, r.Quality)));
        var tickedTooltip = GilBridge.TickedTooltip(gil.Availability, picked.Count);
        if (ImGui.MenuItem(GilBridge.AddTickedLabel, string.Empty, false, tickedTooltip is null))
            ShowGil(gil.Add(picked));
        if (tickedTooltip is not null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(tickedTooltip);
    }

    private void ShowGil(GilOutcome outcome) => SetNote(outcome.Text, !outcome.Ok);

    /// <summary>True when the right mouse button was released over the cell whose start is the cursor. Reads only the mouse and the cell box, so it never touches the tick or the sort.</summary>
    private static bool RightClickedCell()
    {
        var start = ImGui.GetCursorScreenPos();
        var size = new Vector2(ImGui.GetContentRegionAvail().X, ImGui.GetTextLineHeightWithSpacing());
        return ImGui.IsWindowHovered() && ImGui.IsMouseReleased(ImGuiMouseButton.Right)
            && ImGui.IsMouseHoveringRect(start, start + size);
    }

    /// <summary>The popup of one row: copy the name, open the item on Universalis, send it to Luna Shopping List or Luna Gil Tracker.</summary>
    private void DrawRowMenu(BoardRow row, RefreshSnapshot snap)
    {
        if (!ImGui.BeginPopup(RowMenuId))
            return;

        if (ImGui.MenuItem("Copy item name"))
            ImGui.SetClipboardText(RowMenu.CopyName(row));

        if (ImGui.MenuItem("Open on Universalis"))
            Util.OpenLink(RowMenu.UniversalisUrl(row.ItemId));

        ImGui.Separator();
        DrawLslEntries(row, snap);
        ImGui.Separator();
        DrawGilEntries(row);

        ImGui.EndPopup();
    }
}
