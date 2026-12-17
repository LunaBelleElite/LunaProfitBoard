using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The hover text on the board's column headers and controls. The literals are pinned on purpose: each sentence was checked
/// against the code that computes the figure, so a change here should be a deliberate edit.
/// </summary>
public class TooltipTextTests
{
    [Theory]
    // Superseded 2026-12-07 (player unlock awareness, owner ruling N7: wording as written in the plan). Before:
    // "The item the recipe makes. [master book] means it needs a master recipe book, and [expert] means it is an expert recipe. Right-click a row for more options."
    [InlineData(BoardColumn.Name, "The item the recipe makes. [book not owned] means it needs a master recipe book this character does not have ([master book] when no character is loaded), and [expert] means it is an expert recipe. Hover the name for details. Right-click a row for more options.")]
    [InlineData(BoardColumn.Quality, "NQ or HQ. An item that can be high quality gets a second row priced from HQ sales; both rows use the same material cost.")]
    [InlineData(BoardColumn.Sell, "The price you would list at: one gil under the cheapest listing of this quality on your home world. With no listing, the home world's average sale price is used instead.")]
    [InlineData(BoardColumn.Tax, "The 5% market tax taken from the sale, rounded up to a whole gil.")]
    [InlineData(BoardColumn.Net, "What you keep from one sale: Sell minus Tax.")]
    // Superseded 2026-12-10 (stack-aware material pricing T4, owner ruling Q1 = A: price the amount one craft needs). Before:
    // "What it costs to make one. Each material is bought at its cheapest NQ or HQ listing, in your data center or wherever Buy materials from allows, plus the 5% buyer's tax, or crafted instead when that is cheaper. A recipe that makes more than one is divided by the amount it makes."
    [InlineData(BoardColumn.Cost, "What it costs to make one. Each material is priced for the amount one craft needs, starting from its cheapest NQ or HQ listing and moving up to the next ones, in your data center or wherever Buy materials from allows, plus the 5% buyer's tax, or crafted instead when that is cheaper. A recipe that makes more than one is divided by the amount it makes.")]
    [InlineData(BoardColumn.Profit, "Net minus Cost: what you earn on each one sold. Red when you would lose gil.")]
    [InlineData(BoardColumn.Margin, "Profit as a percent of Net, the gil you keep after tax. Red when you would lose gil.")]
    // Superseded 2026-12-12 (research: Universalis's sales a day counts units, not sales). Before:
    // "Profit times Home sales/day: about what this row would earn in a day if you sold as many as usually sell on your home world. Blank when either is unknown. Red when you would lose gil."
    [InlineData(BoardColumn.ProfitPerDay, "Profit times Home sales/day, which counts units: about what this row would earn in a day if you made every one of your home world's sales. Blank when either is unknown. Red when you would lose gil.")]
    [InlineData(BoardColumn.HomeSalesPerDay, "About how many of this quality sell per day on your home world.")]
    [InlineData(BoardColumn.DcSalesPerDay, "About how many of this quality sell per day across your whole data center.")]
    [InlineData(BoardColumn.HomeAverageSale, "The average price this quality has sold for on your home world.")]
    [InlineData(BoardColumn.Ingredients, "How many different items you need to buy, including for parts you craft yourself. Crystals are not counted, and neither are amounts.")]
    [InlineData(BoardColumn.Steps, "How many different recipes you craft: this one, plus each part that is crafted because that is cheaper than buying it or it cannot be bought.")]
    [InlineData(BoardColumn.Job, "The crafting job that makes this recipe.")]
    [InlineData(BoardColumn.Level, "The recipe's level.")]
    [InlineData(BoardColumn.DataAge, "How long ago this item's prices on your home world were last uploaded to Universalis, as of your last search. Old data may no longer be right.")]
    [InlineData(BoardColumn.Flags, "Warnings about this row, such as few sales, old data or a price spike. Hover a row's flags to see what each one means.")]
    public void Each_column_header_explains_its_figure(BoardColumn column, string expected)
        => Assert.Equal(expected, RowFormat.HeaderTooltip(column));

    [Fact]
    public void Every_column_has_its_own_non_empty_header_tooltip()
    {
        var texts = Enum.GetValues<BoardColumn>().Select(RowFormat.HeaderTooltip).ToList();

        Assert.All(texts, t => Assert.False(string.IsNullOrWhiteSpace(t)));
        Assert.Equal(texts.Count, texts.Distinct().Count());
    }

    [Fact]
    public void The_tick_and_crafts_headers_have_tooltips()
    {
        Assert.Equal("Tick a row to include it in Copy Teamcraft link or the Gil Tracker ticked add, and to set how many to craft.", RowFormat.ExportHeaderTooltip);
        Assert.Equal("How many times to craft a ticked row. Copy Teamcraft link and Luna Shopping List use this, times the amount the recipe makes.", RowFormat.CraftsHeaderTooltip);
    }

    [Theory]
    [InlineData(100, "Gets current prices from Universalis for the matching items and their materials. Up to 100 prices per search, materials included, highest recipe level first; prices fetched in the last 15 minutes are reused and do not count.")]
    [InlineData(250, "Gets current prices from Universalis for the matching items and their materials. Up to 250 prices per search, materials included, highest recipe level first; prices fetched in the last 15 minutes are reused and do not count.")]
    public void The_search_button_names_the_fetch_cap_it_was_given(int cap, string expected)
        => Assert.Equal(expected, SearchText.SearchButtonTooltip(cap));

    [Theory]
    [InlineData(OptionalFilter.LevelRange, "Only recipes whose level is between these two numbers, both included.")]
    [InlineData(OptionalFilter.NameContains, "Only items whose name contains this text. Capital letters do not matter.")]
    [InlineData(OptionalFilter.HideMasterBook, "Leaves out recipes that need a master recipe book. They are left out before choosing what to price, so the price limit is not spent on them.")]
    [InlineData(OptionalFilter.HideExpert, "Leaves out expert recipes. They are left out before choosing what to price, so the price limit is not spent on them.")]
    [InlineData(OptionalFilter.HideBookNotOwned, "Leaves out recipes that need a master recipe book this character does not have. They are left out before choosing what to price, so the price limit is not spent on them.")]
    [InlineData(OptionalFilter.OnlyCanCraft, "Only recipes this character can craft now: the job level is high enough, any master recipe book is owned, and the recipe is in the recipe list. They are left out before choosing what to price, so the price limit is not spent on them.")]
    [InlineData(OptionalFilter.MinSalesPerDay, "Only rows that sell at least this many a day on your home world, for their quality. Items below it are dropped as soon as their selling prices arrive, so their materials are never fetched. A row with no sales figure is left out.")]
    [InlineData(OptionalFilter.MinProfit, "Only rows whose Profit is at least this many gil. A row whose cost is unknown is left out. Profit is only known after the materials are priced, so this does not make the search smaller.")]
    [InlineData(OptionalFilter.MinMargin, "Only rows whose Margin % is at least this. A row whose cost is unknown is left out. Margin is only known after the materials are priced, so this does not make the search smaller.")]
    [InlineData(OptionalFilter.ForceRefresh, "Fetches every price fresh instead of reusing prices from the last 15 minutes. This can mean more requests to Universalis.")]
    public void Each_optional_filter_explains_itself(OptionalFilter kind, string expected)
        => Assert.Equal(expected, SearchText.FilterTooltip(kind));

    [Fact]
    public void Every_optional_filter_has_a_tooltip()
        => Assert.All(Enum.GetValues<OptionalFilter>(), k => Assert.False(string.IsNullOrWhiteSpace(SearchText.FilterTooltip(k))));

    private static readonly IReadOnlyList<CategoryOption> Available = [new(1, "Medicine"), new(2, "Meals")];

    [Fact]
    public void Any_category_says_it_searches_every_craftable_market_item()
        => Assert.Equal("Every craftable item that can be sold on the market board.",
            SearchText.CategoryChoiceTooltip(new CategoryChoice(SearchBuilder.AnyCategoryKey, "Any category"), Available));

    [Fact]
    public void A_preset_lists_the_market_categories_it_searches()
        => Assert.Equal("Searches these market categories: Head, Body, Hands, Legs, Feet, Necklaces, Earrings, Bracelets, Rings.",
            SearchText.CategoryChoiceTooltip(new CategoryChoice("preset:Glamour", "Glamour"), [new(3, "Head")]));

    [Fact]
    public void A_preset_that_matches_nothing_says_it_finds_nothing()
        => Assert.Equal("Searches these market categories: Head, Body, Hands, Legs, Feet, Necklaces, Earrings, Bracelets, Rings. None of them were found in the game data, so this finds nothing.",
            SearchText.CategoryChoiceTooltip(new CategoryChoice("preset:Glamour", "Glamour (no matching categories)"), Available));

    [Fact]
    public void Every_preset_entry_of_the_dropdown_gets_its_own_tooltip()
    {
        var presets = SearchBuilder.CategoryChoices(Available).Where(c => c.Key.StartsWith("preset:", StringComparison.Ordinal)).ToList();

        Assert.Equal(4, presets.Count);
        Assert.Equal("Searches these market categories: Medicine.", SearchText.CategoryChoiceTooltip(presets.Single(c => c.Key == "preset:Potions"), Available));
        Assert.Equal("Searches these market categories: Meals.", SearchText.CategoryChoiceTooltip(presets.Single(c => c.Key == "preset:Food"), Available));
        Assert.Equal(4, presets.Select(c => SearchText.CategoryChoiceTooltip(c, Available)).Distinct().Count());
    }

    [Fact]
    public void A_single_category_names_itself()
        => Assert.Equal("Only items in the Medicine market category.",
            SearchText.CategoryChoiceTooltip(new CategoryChoice("cat:1", "Medicine"), Available));

    [Fact]
    public void The_fixed_control_tooltips_say_what_each_control_does()
    {
        Assert.Equal("Which market board category to search. Any category searches every craftable item that can be sold on the market board.", SearchText.CategoryTooltip);
        Assert.Equal("Only recipes for this job, at every level. Parts are crafted only with recipes your character can craft now (any job); the rest are bought. Any job allows every job, which can make the search much bigger.", SearchText.JobTooltip);
        Assert.Equal("Recipes for every crafting job. Parts are crafted only with recipes your character can craft now. This can make the search much bigger.", SearchText.AnyJobTooltip);
        Assert.Equal("How many rows the table shows, from the top of the current sort. It does not change what is searched.", SearchText.ShowTopTooltip);
        // Superseded 2026-12-12 (minimum filters). Before:
        // "Add another filter: a recipe level range, part of the item name, hiding master-book or expert recipes, hiding books you do not own, only what you can craft now, or ignoring recent prices."
        Assert.Equal("Add another filter: a recipe level range, part of the item name, a minimum for sales a day, profit or margin, hiding master-book or expert recipes, hiding books you do not own, only what you can craft now, or ignoring recent prices.", SearchText.AddFilterTooltip);
        Assert.Equal("Remove this filter and clear what you typed.", SearchText.RemoveFilterTooltip);
        Assert.Equal("Price every matching item, not just the top ones. You are asked to confirm first, since it can take many requests.", SearchText.FetchAllTooltip);
        Assert.Equal("Copies a Teamcraft list link with the ticked items, using each row's Crafts amount. Only the ticked items go in, not their materials.", SearchText.CopyTeamcraftTooltip);
        Assert.Equal("Clears every tick.", SearchText.UntickAllTooltip);
    }

    [Fact]
    public void Sort_row_texts_are_pinned()
    {
        Assert.Equal("Sort by", SearchText.SortByLabel);
        Assert.Equal("then by", SearchText.ThenByLabel);
        Assert.Equal("(none)", SearchText.NoSortLevel);
        Assert.Equal("The column the table is sorted by first. Clicking another column's header sets this and clears the then-by columns; clicking this column's header flips its direction.", SearchText.SortByTooltip);
        Assert.Equal("Orders rows that are equal in every column before this one. (none) adds no more sorting. Rows with no value in this column go last.", SearchText.ThenByTooltip);
        Assert.Equal("Highest first, or Z to A for names. Click for lowest first.", SearchText.SortDirectionTooltip(true));
        Assert.Equal("Lowest first, or A to Z for names. Click for highest first.", SearchText.SortDirectionTooltip(false));
    }

    // The combos are narrow enough to fit the smallest window, so a long column name can be cut off; the hover text names it in full.
    [Fact]
    public void A_sort_level_hover_names_the_full_column_then_says_what_the_level_does()
    {
        Assert.Equal("Home average sale\n" + SearchText.SortByTooltip, SearchText.SortLevelTooltip(0, BoardColumn.HomeAverageSale));
        Assert.Equal("Item\n" + SearchText.ThenByTooltip, SearchText.SortLevelTooltip(1, BoardColumn.Name));
        Assert.Equal(SearchText.ThenByTooltip, SearchText.SortLevelTooltip(3, null));
    }

    // The window cannot run under test, so this is a text guard. Renamed and superseded 2026-12-16, was
    // The_board_window_draws_its_own_header_row_with_tooltips, which pinned the window's hand-drawn header row
    // ("TableNextRow(ImGuiTableRowFlags.Headers", "ImGui.TableHeader(") and its three Core tooltip calls. The board table moved
    // to the library's SortableTable, which draws the header row cell by cell with each column's tooltip; the columns and their
    // Core tooltips are BoardTable.Columns() (BoardTableTests.Every_header_has_its_Core_tooltip).
    [Fact]
    public void The_board_window_header_row_comes_from_the_library_table_with_Core_tooltips()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !(dir.GetFiles("*.sln").Length > 0 && Directory.Exists(Path.Combine(dir.FullName, "src"))))
            dir = dir.Parent;
        Assert.NotNull(dir);
        var text = File.ReadAllText(Path.Combine(dir.FullName, "src", "LunaProfitBoard", "Windows", "BoardWindow.cs"));

        Assert.DoesNotContain("TableHeadersRow()", text);
        Assert.Contains("new SortableTable<BoardRow>(BoardTable.Id, BoardTable.Columns()", text);
        var columns = BoardTable.Columns();
        Assert.Equal(RowFormat.ExportHeaderTooltip, columns[0].Tooltip);
        Assert.Equal(RowFormat.HeaderTooltip(BoardColumn.Profit), columns[BoardTable.IndexOf(BoardColumn.Profit)].Tooltip);
        Assert.Equal(RowFormat.CraftsHeaderTooltip, columns[^1].Tooltip);
    }

    // Same limit as above: hovering a name cannot run under test, so this guards what the window asks for when it does.
    [Fact]
    public void The_name_hover_draws_the_item_card_and_keeps_the_recipe_notes()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !(dir.GetFiles("*.sln").Length > 0 && Directory.Exists(Path.Combine(dir.FullName, "src"))))
            dir = dir.Parent;
        Assert.NotNull(dir);
        var text = File.ReadAllText(Path.Combine(dir.FullName, "src", "LunaProfitBoard", "Windows", "BoardWindow.cs"));

        Assert.Contains("DrawItemTooltip(row);", text);
        Assert.Contains("RowFormat.NameTooltip(", text);
        Assert.Contains("ItemTooltipText.Build(", text);
        Assert.Contains("ItemNameColours.For(", text);
        Assert.Contains("GetFromGameIcon(", text);
        Assert.Contains("GetWrapOrEmpty()", text);
        Assert.Contains("PushTextWrapPos(360f", text);
        Assert.Contains("ImGui.BeginTooltip()", text);
        Assert.Contains("ImGui.EndTooltip()", text);
    }

    // Same limit. The card is built for the row's own quality, the title is drawn in its rarity colour and the notes are drawn
    // under it; a line that is only a comment does not count.
    [Fact]
    public void The_item_card_follows_the_rows_quality_and_rarity_and_draws_the_notes()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !(dir.GetFiles("*.sln").Length > 0 && Directory.Exists(Path.Combine(dir.FullName, "src"))))
            dir = dir.Parent;
        Assert.NotNull(dir);
        var text = System.Text.RegularExpressions.Regex.Replace(
            File.ReadAllText(Path.Combine(dir.FullName, "src", "LunaProfitBoard", "Windows", "BoardWindow.cs")),
            @"^\s*//[^\r\n]*", "", System.Text.RegularExpressions.RegexOptions.Multiline);

        Assert.Contains("ItemTooltipText.Build(details, row.Quality)", text);
        Assert.Contains("TextIn(ItemNameColours.For(Palette, card.Color), card.Title);", text);
        Assert.Contains("TextIn(Palette.Warning, note);", text);
    }
}
