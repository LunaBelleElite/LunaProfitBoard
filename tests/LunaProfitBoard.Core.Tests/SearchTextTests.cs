using System.Globalization;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>The wording around a search: world line, summary line, fetch-all button, progress and the shown-rows line.</summary>
public class SearchTextTests
{
    private static SearchSummary S(int matching, int priced, int toFetch, int requests, int reused, int toFetchAll = 0, int requestsAll = 0, int reusedAll = 0)
        => new(matching, priced, toFetch, requests, reused, toFetchAll, requestsAll, reusedAll);

    [Fact]
    public void The_world_line_names_the_home_world_or_says_to_log_in()
    {
        Assert.Equal("World: Midgardsormr", SearchText.WorldLine(new WorldInfo(77, "Midgardsormr", "Aether", true)));
        Assert.Equal("World: not detected, log in to a character", SearchText.WorldLine(null));
    }

    [Fact]
    public void A_capped_summary_names_the_top_count_the_ids_the_requests_and_the_reuse()
    {
        var text = SearchText.SummaryLine(S(412, 52, 100, 1, 18, 900, 9));

        Assert.Equal("Will price the top 52 of 412 matching items (100 ids, 1 request). 18 items reused from the last 15 minutes.", text);
    }

    [Fact]
    public void An_uncapped_summary_says_all_and_leaves_out_the_reuse_sentence_when_nothing_was_reused()
    {
        var text = SearchText.SummaryLine(S(40, 40, 120, 2, 0));

        Assert.Equal("Will price all 40 matching items (120 ids, 2 requests).", text);
    }

    [Fact]
    public void One_item_reused_and_one_matching_item_use_the_singular()
    {
        var text = SearchText.SummaryLine(S(1, 1, 3, 1, 1));

        Assert.Equal("Will price the 1 matching item (3 ids, 1 request). 1 item reused from the last 15 minutes.", text);
    }

    [Fact]
    public void When_everything_is_reused_the_summary_says_nothing_new_is_fetched()
    {
        var text = SearchText.SummaryLine(S(10, 10, 0, 0, 25));

        Assert.Equal("Will price all 10 matching items (nothing new to fetch). 25 items reused from the last 15 minutes.", text);
    }

    [Fact]
    public void Nothing_matching_gives_the_widen_message_whatever_the_other_figures_say()
    {
        var text = SearchText.SummaryLine(S(0, 0, 0, 0, 0));

        Assert.Equal("Nothing matches these filters. Try widening them.", text);
        Assert.Equal(SearchText.NothingMatches, text);
        Assert.Equal("Counting...", SearchText.Counting);
    }

    [Fact]
    public void Big_numbers_get_thousands_separators()
    {
        var text = SearchText.SummaryLine(S(12345, 100, 100, 1, 0));

        Assert.Contains("12,345", text);
    }

    [Fact]
    public void The_fetch_all_button_names_the_match_count_and_the_request_count()
    {
        Assert.Equal("Fetch all 412 (5 requests)...", SearchText.FetchAllLabel(S(412, 52, 100, 1, 0, 450, 5)));
        Assert.Equal("Fetch all 101 (2 requests)...", SearchText.FetchAllLabel(S(101, 50, 100, 1, 0, 150, 2)));
        Assert.Equal("Fetch all 3 (1 request)...", SearchText.FetchAllLabel(S(3, 2, 10, 1, 0, 15, 1)));
    }

    [Fact]
    public void The_fetch_all_confirmation_states_the_request_count_and_the_world_limit_of_the_ids()
    {
        var text = SearchText.FetchAllConfirm(S(412, 52, 100, 1, 0, 450, 5));

        Assert.Contains("412", text);
        Assert.Contains("5 requests", text);
        Assert.Contains("450 ids", text);
    }

    // Today's confirmation in full: the sales minimum must not change it when it is off.
    [Fact]
    public void Without_a_sales_minimum_the_fetch_all_confirmation_is_unchanged()
        => Assert.Equal("Fetch all 412 matching items? This asks Universalis for 450 ids in 5 requests, and takes longer the more there are.",
            SearchText.FetchAllConfirm(S(412, 52, 100, 1, 0, 450, 5)));

    // ---- with a sales minimum (selling prices first) ----

    // ItemsToFetch and RequestCount include the selling prices; the materials are what is left over.
    private static SearchSummary SalesFirst(int matching, int priced, int toFetch, int requests, int sell, int sellRequests,
        double min = 2.0, int reused = 0, int toFetchAll = 0, int requestsAll = 0, int sellAll = 0, int sellRequestsAll = 0)
        => new(matching, priced, toFetch, requests, reused, toFetchAll, requestsAll, 0,
            SalesFirst: true, MinSalesPerDay: min, SellItemsToFetch: sell, SellRequestCount: sellRequests,
            SellItemsToFetchAll: sellAll, SellRequestCountAll: sellRequestsAll);

    [Fact]
    public void A_sales_first_summary_gives_the_selling_prices_exactly_and_the_materials_as_at_most()
        => Assert.Equal("Will price the top 52 of 412 matching items: selling prices first (52 ids, 1 request), then materials only for items selling at least 2.0 a day (at most 1,150 more ids, 12 requests).",
            SearchText.SummaryLine(SalesFirst(412, 52, 1202, 13, 52, 1)));

    [Fact]
    public void A_sales_first_summary_says_when_no_selling_price_is_new_and_counts_the_reuse_as_up_to()
    {
        Assert.Equal("Will price all 40 matching items: selling prices first (nothing new to fetch), then materials only for items selling at least 0.5 a day (at most 30 more ids, 1 request). Up to 41 items reused from the last 15 minutes.",
            SearchText.SummaryLine(SalesFirst(40, 40, 30, 1, 0, 0, min: 0.5, reused: 41)));
        Assert.EndsWith(" Up to 1 item reused from the last 15 minutes.", SearchText.SummaryLine(SalesFirst(40, 40, 30, 1, 0, 0, reused: 1)));
    }

    [Fact]
    public void A_sales_first_summary_says_when_no_material_is_new()
        => Assert.Equal("Will price the 1 matching item: selling prices first (1 ids, 1 request), then materials only for items selling at least 1,000.0 a day (nothing new to fetch).",
            SearchText.SummaryLine(SalesFirst(1, 1, 1, 1, 1, 1, min: 1000)));

    [Fact]
    public void Nothing_matching_wins_over_a_sales_first_summary()
        => Assert.Equal(SearchText.NothingMatches, SearchText.SummaryLine(SalesFirst(0, 0, 0, 0, 0, 0)));

    [Fact]
    public void The_sales_first_fetch_all_button_says_at_most()
    {
        Assert.Equal("Fetch all 412 (at most 12 requests)...", SearchText.FetchAllLabel(SalesFirst(412, 52, 100, 2, 52, 1, requestsAll: 12)));
        Assert.Equal("Fetch all 3 (at most 1 request)...", SearchText.FetchAllLabel(SalesFirst(3, 2, 10, 1, 2, 1, requestsAll: 1)));
    }

    [Fact]
    public void The_sales_first_fetch_all_confirmation_splits_selling_prices_from_materials()
    {
        Assert.Equal("Fetch all 1,200 matching items? This asks Universalis for 1,100 selling prices in 11 requests, then for the materials of items selling at least 2.5 a day: at most 2,300 more ids in 23 requests. It takes longer the more there are.",
            SearchText.FetchAllConfirm(SalesFirst(1200, 52, 100, 2, 52, 1, min: 2.5, toFetchAll: 3400, requestsAll: 34, sellAll: 1100, sellRequestsAll: 11)));
        Assert.Equal("Fetch all 90 matching items? This asks Universalis for 90 selling prices in 1 request, then for the materials of items selling at least 2.0 a day: at most 80 more ids in 1 request. It takes longer the more there are.",
            SearchText.FetchAllConfirm(SalesFirst(90, 52, 100, 2, 52, 1, toFetchAll: 170, requestsAll: 2, sellAll: 90, sellRequestsAll: 1)));
    }

    // ---- the result line ----

    private static RefreshResult Result(int dropped = 0, double? min = null)
        => new(Enumerable.Repeat(TestRows.Full(), 1500).ToList(), [1u, 2u], 2500, 26, null, 1200, dropped, min);

    // The result line formats with the machine's culture, as the window's own line did, so the tests choose one.
    private static string In(CultureInfo culture, Func<string> text)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = culture;
        try { return text(); }
        finally { CultureInfo.CurrentCulture = before; }
    }

    [Fact]
    public void Without_a_sales_minimum_the_result_line_is_the_old_window_line()
        => Assert.Equal("Last search: 1,500 priced rows from 2,500 fetched items in 26 requests; 1,200 items reused; 2 items came back without data.",
            In(CultureInfo.InvariantCulture, () => SearchText.ResultLine(Result())));

    [Fact]
    public void The_result_line_groups_numbers_the_way_the_machine_does()
    {
        var dots = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        dots.NumberFormat.NumberGroupSeparator = ".";

        Assert.StartsWith("Last search: 1.500 priced rows from 2.500 fetched items", In(dots, () => SearchText.ResultLine(Result())));
    }

    [Theory]
    [InlineData(1234, 2.0, " 1,234 items sold under 2.0 a day, so their materials were not fetched.")]
    [InlineData(1, 0.5, " 1 item sold under 0.5 a day, so its materials were not fetched.")]
    [InlineData(0, 2.0, " 0 items sold under 2.0 a day, so their materials were not fetched.")]
    public void With_a_sales_minimum_the_result_line_counts_the_dropped_items(int dropped, double min, string added)
        => Assert.Equal("Last search: 1,500 priced rows from 2,500 fetched items in 26 requests; 1,200 items reused; 2 items came back without data." + added,
            In(CultureInfo.InvariantCulture, () => SearchText.ResultLine(Result(dropped, min))));

    [Theory]
    [InlineData(0, 5, "Fetching prices... request 1 of 5")]
    [InlineData(1, 5, "Fetching prices... request 2 of 5")]
    [InlineData(4, 5, "Fetching prices... request 5 of 5")]
    [InlineData(5, 5, "Fetching prices... request 5 of 5")]
    [InlineData(0, 0, "Fetching prices...")]
    public void Progress_names_the_request_in_flight(int done, int total, string expected)
    {
        Assert.Equal(expected, SearchText.ProgressText(done, total));
    }

    [Theory]
    [InlineData(30, 118, "Showing top 30 of 118 priced items")]
    [InlineData(5, 5, "Showing all 5 priced items")]
    [InlineData(1, 1, "Showing 1 priced item")]
    [InlineData(0, 0, "No priced items to show.")]
    [InlineData(100, 1234, "Showing top 100 of 1,234 priced items")]
    public void The_shown_line_says_how_many_of_how_many(int shown, int total, string expected)
    {
        Assert.Equal(expected, SearchText.ShownLine(shown, total));
    }

    [Fact]
    public void A_job_entry_shows_the_players_level_when_known()
    {
        var player = new PlayerCrafting(new Dictionary<string, int> { ["Alchemy"] = 92 }, new HashSet<uint>(), null, 1);
        Assert.Equal("Alchemy (Lv 92)", SearchText.JobChoiceLabel("Alchemy", player));
        Assert.Equal("Smithing", SearchText.JobChoiceLabel("Smithing", player));
        Assert.Equal("Alchemy", SearchText.JobChoiceLabel("Alchemy", null));
    }
}
