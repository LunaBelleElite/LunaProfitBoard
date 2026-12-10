using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

public class BoardCalculatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Upload = Now.AddHours(-2);

    private static GameRecipe Recipe(uint id = 10, uint result = 100, string job = "CRP", int level = 50, uint book = 0, bool expert = false)
        => new(id, result, job, level, 0, book, book == 0 ? "" : "Book", expert, 1, new List<GameIngredient>());

    private static GameItem Item(uint id = 100, string name = "Widget", bool hq = false)
        => new(id, name, 1, "Cat", 1, "Ui", hq, false);

    private static RecipeCost Cost(uint recipe = 10, uint result = 100, decimal? unit = 400m, uint[]? bought = null, uint[]? crafted = null, BuyNote notes = BuyNote.None)
        => new(recipe, result, unit, new HashSet<uint>(bought ?? Array.Empty<uint>()),
            new HashSet<uint>(crafted ?? new[] { recipe }), new HashSet<uint>(), notes);

    private static CostPlan Plan(params RecipeCost[] costs)
        => new(new Dictionary<uint, PartChoice>(), costs.ToDictionary(c => c.RecipeId));

    private static QualityMarket Q(long? homeMin = null, long? dcMin = null, double? homeAvg = null, double? dcAvg = null,
        double? homeSales = null, double? dcSales = null)
        => new(new ScopedLong(homeMin, dcMin), new ScopedDouble(homeAvg, dcAvg), new ScopedDouble(homeSales, dcSales));

    private static ItemMarket Market(uint id, QualityMarket? nq = null, QualityMarket? hq = null, DateTimeOffset? upload = null)
        => new(id, nq ?? QualityMarket.Empty, hq ?? QualityMarket.Empty, upload ?? Upload);

    private static IReadOnlyList<BoardRow> Build(
        GameRecipe[] roots, CostPlan plan, ItemMarket[] markets, GameItem[] items, Func<uint, Quality, long?>? median = null)
        => BoardCalculator.Build(
            roots, plan,
            id => markets.FirstOrDefault(m => m.ItemId == id),
            id => items.FirstOrDefault(i => i.Id == id),
            median ?? ((_, _) => null),
            Now);

    private static BoardRow One(QualityMarket? nq = null, decimal? cost = 400m, ItemMarket? marketOverride = null, Func<uint, Quality, long?>? median = null, GameRecipe? recipe = null, GameItem? item = null, RecipeCost? rc = null)
    {
        var rows = Build(
            new[] { recipe ?? Recipe() },
            Plan(rc ?? Cost(unit: cost)),
            new[] { marketOverride ?? Market(100, nq ?? Q(1000, 900, 950, 940, 5.0, 8.0)) },
            new[] { item ?? Item() },
            median);
        return Assert.Single(rows);
    }

    // ---- columns ----

    [Fact]
    public void Identity_columns_come_from_recipe_and_item()
    {
        var row = One(recipe: Recipe(id: 10, result: 100, job: "ALC", level: 72, book: 5, expert: true), item: Item(100, "Elixir"));
        Assert.Equal(100u, row.ItemId);
        Assert.Equal("Elixir", row.Name);
        Assert.Equal(Quality.Nq, row.Quality);
        Assert.Equal(10u, row.RecipeId);
        Assert.Equal("ALC", row.CraftJob);
        Assert.Equal(72, row.Level);
        Assert.True(row.IsMasterBook);
        Assert.True(row.IsExpert);
    }

    [Fact]
    public void A_row_carries_the_master_book_id_and_name()
    {
        var row = One(recipe: Recipe(book: 5));
        Assert.Equal(5u, row.MasterBookId);
        Assert.Equal("Book", row.MasterBookName);
    }

    [Fact]
    public void A_row_without_a_book_has_id_zero_and_no_name()
    {
        var row = One();
        Assert.Equal(0u, row.MasterBookId);
        Assert.Equal("", row.MasterBookName);
    }

    [Fact]
    public void No_master_book_and_not_expert_by_default()
    {
        var row = One();
        Assert.False(row.IsMasterBook);
        Assert.False(row.IsExpert);
    }

    [Fact]
    public void Sell_is_one_under_the_home_listing_with_tax_net_profit_margin()
    {
        // listing 1000 -> sell 999, tax ceil(49.95)=50, net 949, cost 400, profit 549
        var row = One();
        Assert.Equal(999, row.Sell);
        Assert.Equal(50, row.Tax);
        Assert.Equal(949, row.Net);
        Assert.Equal(400m, row.Cost);
        Assert.Equal(549m, row.Profit);
        Assert.Equal(549m * 100m / 949m, row.MarginPercent);
        Assert.Equal(RowFlags.None, row.Flags);
    }

    [Fact]
    public void Margin_is_profit_over_net_not_over_cost()
    {
        var row = One(nq: Q(homeMin: 201, homeAvg: 200, homeSales: 5.0), cost: 100m);
        // sell 200, tax 10, net 190, profit 90 -> 47.368..., not 90 percent
        Assert.Equal(90m * 100m / 190m, row.MarginPercent);
    }

    [Fact]
    public void Market_columns_come_from_the_matching_quality()
    {
        var row = One(nq: Q(1000, 900, 950, 940, 5.0, 8.0));
        Assert.Equal(5.0, row.HomeSalesPerDay);
        Assert.Equal(8.0, row.DcSalesPerDay);
        Assert.Equal(950.0, row.HomeAverageSale);
    }

    [Fact]
    public void Data_age_is_now_minus_upload_time() => Assert.Equal(TimeSpan.FromHours(2), One().DataAge);

    [Fact]
    public void Ingredients_and_steps_come_from_the_recipe_cost()
    {
        var row = One(rc: Cost(bought: new uint[] { 1, 2, 3 }, crafted: new uint[] { 10, 11 }));
        Assert.Equal(3, row.Ingredients);
        Assert.Equal(2, row.Steps);
    }

    // ---- sell price arms ----

    [Fact]
    public void Sell_from_average_when_no_home_listing()
    {
        var row = One(nq: Q(homeMin: null, homeAvg: 500.9, homeSales: 5.0));
        Assert.Equal(500, row.Sell);
        Assert.Equal(25, row.Tax);
        Assert.Equal(475, row.Net);
        Assert.Equal(RowFlags.SellFromAverage, row.Flags);
    }

    [Fact]
    public void No_sell_price_when_neither_listing_nor_average()
    {
        var row = One(nq: Q(homeSales: 5.0));
        Assert.Null(row.Sell);
        Assert.Null(row.Tax);
        Assert.Null(row.Net);
        Assert.Null(row.Profit);
        Assert.Null(row.MarginPercent);
        Assert.Equal(RowFlags.NoSellPrice, row.Flags);
    }

    [Fact]
    public void Data_center_figures_are_never_the_sell_price()
    {
        var row = One(nq: Q(homeMin: null, dcMin: 700, homeAvg: null, dcAvg: 650, homeSales: 5.0));
        Assert.Null(row.Sell);
        Assert.Equal(RowFlags.NoSellPrice, row.Flags);
    }

    [Fact]
    public void Item_with_no_market_at_all_gets_no_sell_price_and_flags()
    {
        var rows = Build(new[] { Recipe() }, Plan(Cost()), Array.Empty<ItemMarket>(), new[] { Item() });
        var row = Assert.Single(rows);
        Assert.Null(row.DataAge);
        Assert.Equal(RowFlags.NoSellPrice | RowFlags.ThinSales | RowFlags.Stale, row.Flags);
    }

    // ---- cost ----

    [Fact]
    public void Unknown_cost_flags_and_leaves_profit_empty()
    {
        var row = One(rc: Cost(unit: null));
        Assert.Null(row.Cost);
        Assert.Null(row.Profit);
        Assert.Null(row.MarginPercent);
        Assert.Equal(999, row.Sell);
        Assert.Equal(RowFlags.CostUnknown, row.Flags);
    }

    [Fact]
    public void A_unit_price_fallback_note_sets_that_flag_on_both_quality_rows()
    {
        var rows = Build(new[] { Recipe() }, Plan(Cost(notes: BuyNote.UnitPriceFallback)),
            new[] { Market(100, Q(1000, 900, 950, 940, 5.0, 8.0), Q(2000, 1800, 1900, 1880, 5.0, 8.0)) }, new[] { Item(hq: true) });
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(RowFlags.UnitPriceFallback, r.Flags));
    }

    [Fact]
    public void A_short_supply_note_sets_that_flag_on_both_quality_rows()
    {
        var rows = Build(new[] { Recipe() }, Plan(Cost(notes: BuyNote.ShortSupply)),
            new[] { Market(100, Q(1000, 900, 950, 940, 5.0, 8.0), Q(2000, 1800, 1900, 1880, 5.0, 8.0)) }, new[] { Item(hq: true) });
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(RowFlags.ShortSupply, r.Flags));
    }

    [Fact]
    public void Both_notes_set_both_flags_and_no_notes_set_neither()
    {
        Assert.Equal(RowFlags.UnitPriceFallback | RowFlags.ShortSupply,
            One(rc: Cost(notes: BuyNote.UnitPriceFallback | BuyNote.ShortSupply)).Flags);
        Assert.Equal(RowFlags.None, One(rc: Cost(notes: BuyNote.None)).Flags);
    }

    [Fact]
    public void Notes_on_an_unknown_cost_set_only_cost_unknown()
    {
        var row = One(rc: Cost(unit: null, notes: BuyNote.UnitPriceFallback | BuyNote.ShortSupply));
        Assert.Equal(RowFlags.CostUnknown, row.Flags);
    }

    [Fact]
    public void Recipe_missing_from_the_plan_counts_as_unknown_cost()
    {
        var rows = Build(new[] { Recipe() }, Plan(), new[] { Market(100, Q(1000, 900, 950, 940, 5.0)) }, new[] { Item() });
        var row = Assert.Single(rows);
        Assert.Null(row.Cost);
        Assert.Null(row.Ingredients);
        Assert.Equal(0, row.Steps);
        Assert.Equal(RowFlags.CostUnknown, row.Flags);
    }

    // ---- quality rows ----

    [Fact]
    public void Hq_row_follows_nq_when_item_can_be_hq_and_uses_the_hq_market_with_the_same_cost()
    {
        var rows = Build(
            new[] { Recipe() }, Plan(Cost(unit: 400m)),
            new[] { Market(100, Q(1000, null, 950, null, 5.0), Q(2000, null, 1900, null, 1.0)) },
            new[] { Item(hq: true) });
        Assert.Equal(2, rows.Count);
        Assert.Equal(Quality.Nq, rows[0].Quality);
        Assert.Equal(Quality.Hq, rows[1].Quality);
        Assert.Equal(999, rows[0].Sell);
        Assert.Equal(1999, rows[1].Sell);
        Assert.Equal(400m, rows[1].Cost);
        Assert.Equal(1.0, rows[1].HomeSalesPerDay);
    }

    [Fact]
    public void No_hq_row_when_item_cannot_be_hq() =>
        Assert.Single(Build(new[] { Recipe() }, Plan(Cost()), new[] { Market(100, Q(1000)) }, new[] { Item(hq: false) }));

    [Fact]
    public void Two_roots_give_rows_in_root_order()
    {
        var rows = Build(
            new[] { Recipe(10, 100), Recipe(11, 101) },
            Plan(Cost(10, 100), Cost(11, 101)),
            new[] { Market(100, Q(1000, homeSales: 5.0)), Market(101, Q(2000, homeSales: 5.0)) },
            new[] { Item(100, "A"), Item(101, "B") });
        Assert.Equal(new[] { "A", "B" }, rows.Select(r => r.Name).ToArray());
    }

    [Fact]
    public void Root_with_no_game_item_is_skipped()
    {
        var rows = Build(new[] { Recipe() }, Plan(Cost()), new[] { Market(100, Q(1000)) }, Array.Empty<GameItem>());
        Assert.Empty(rows);
    }

    // ---- flags wired from the market ----

    [Fact]
    public void Thin_sales_flag_reaches_the_row() =>
        Assert.Equal(RowFlags.ThinSales, One(nq: Q(1000, 900, 950, 940, 0.4, 8.0)).Flags);

    [Fact]
    public void Stale_flag_reaches_the_row() =>
        Assert.Equal(RowFlags.Stale, One(marketOverride: Market(100, Q(1000, 900, 950, 940, 5.0), upload: Now.AddHours(-25))).Flags);

    [Fact]
    public void Product_spike_uses_home_listing_against_home_average() =>
        Assert.Equal(RowFlags.Spike, One(nq: Q(homeMin: 2000, homeAvg: 1000, homeSales: 5.0)).Flags);

    [Fact]
    public void Product_spike_against_earlier_median_uses_the_row_quality()
    {
        Func<uint, Quality, long?> median = (id, q) => id == 100 && q == Quality.Nq ? 600 : null;
        var row = One(nq: Q(homeMin: 1000, homeAvg: 990, homeSales: 5.0), median: median);
        Assert.Equal(RowFlags.Spike, row.Flags);
    }

    [Fact]
    public void Hq_row_asks_for_the_hq_median()
    {
        Func<uint, Quality, long?> median = (_, q) => q == Quality.Hq ? 100 : null;
        var rows = Build(new[] { Recipe() }, Plan(Cost()),
            new[] { Market(100, Q(1000, homeAvg: 990, homeSales: 5.0), Q(1000, homeAvg: 990, homeSales: 5.0)) },
            new[] { Item(hq: true) }, median);
        Assert.Equal(RowFlags.None, rows[0].Flags);
        Assert.Equal(RowFlags.Spike, rows[1].Flags);
    }

    [Fact]
    public void Bought_material_spike_uses_its_data_center_listing_against_data_center_average()
    {
        var rc = Cost(bought: new uint[] { 7 });
        var rows = Build(new[] { Recipe() }, Plan(rc),
            new[]
            {
                Market(100, Q(1000, 900, 950, 940, 5.0)),
                Market(7, Q(homeMin: 10, dcMin: 300, homeAvg: 10, dcAvg: 100)),
            },
            new[] { Item() });
        Assert.Equal(RowFlags.Spike, Assert.Single(rows).Flags);
    }

    [Fact]
    public void Bought_material_with_a_calm_data_center_price_is_no_spike()
    {
        var rc = Cost(bought: new uint[] { 7 });
        var rows = Build(new[] { Recipe() }, Plan(rc),
            new[]
            {
                Market(100, Q(1000, 900, 950, 940, 5.0)),
                // home figures would spike, data center ones do not
                Market(7, Q(homeMin: 900, dcMin: 190, homeAvg: 100, dcAvg: 100)),
            },
            new[] { Item() });
        Assert.Equal(RowFlags.None, Assert.Single(rows).Flags);
    }

    [Fact]
    public void Bought_material_with_no_market_is_ignored_for_spikes()
    {
        var rc = Cost(bought: new uint[] { 7 });
        var rows = Build(new[] { Recipe() }, Plan(rc),
            new[] { Market(100, Q(1000, 900, 950, 940, 5.0)) }, new[] { Item() });
        Assert.Equal(RowFlags.None, Assert.Single(rows).Flags);
    }

    [Fact]
    public void Material_spike_takes_the_cheaper_quality_listing_and_its_own_average()
    {
        // NQ min 300 (avg 100) is cheaper than HQ 400: NQ is the one compared -> spike
        var rc = Cost(bought: new uint[] { 7 });
        var rows = Build(new[] { Recipe() }, Plan(rc),
            new[]
            {
                Market(100, Q(1000, 900, 950, 940, 5.0)),
                Market(7, Q(dcMin: 300, dcAvg: 100), Q(dcMin: 400, dcAvg: 1000)),
            },
            new[] { Item() });
        Assert.Equal(RowFlags.Spike, Assert.Single(rows).Flags);
    }
}
