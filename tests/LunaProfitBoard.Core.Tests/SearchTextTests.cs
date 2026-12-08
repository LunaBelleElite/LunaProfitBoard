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
