namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The window cannot run under test, so this is a text guard on the multi-column sort wiring: the header arrow is set from the
/// sort levels through ImGui's table call, a header click goes through the Core rule, the sort row's texts and width come from
/// Core, and ImGui's own multi-sort is not used.
/// </summary>
public class SortWiringTests
{
    private static string Read(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !(dir.GetFiles("*.sln").Length > 0 && Directory.Exists(Path.Combine(dir.FullName, "src"))))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return File.ReadAllText(Path.Combine([dir.FullName, .. parts]));
    }

    [Fact]
    public void The_board_window_keeps_the_header_arrow_and_the_sort_row_in_step()
    {
        var text = Read("src", "LunaProfitBoard", "Windows", "BoardWindow.cs");
        Assert.Contains("ImGuiP.TableSetColumnSortDirection(", text);
        Assert.Contains("SortKeys.FromHeader(", text);
        Assert.Contains("SortKeys.Set(", text);
        Assert.Contains("SortKeys.ToggleDirection(", text);
        Assert.Contains("SortKeys.Choices(", text);
        Assert.Contains("SortKeys.ComboWidth(", text);
        // A first header click starts in the same direction as a dropdown pick (owner ruling, OI-14).
        Assert.Contains("isMain ? sortKeys[0].Descending : SortKeys.DefaultDescending(column)", text);
        // ReadSort returns early unless ImGui marks the sort changed; the bare word would also match the reset line.
        Assert.Contains("!specs.SpecsDirty", text);
        Assert.Contains("SearchText.SortLevelTooltip(", text);
        Assert.Contains("SearchText.SortDirectionTooltip(", text);
        Assert.DoesNotContain("SortMulti", text);
    }

    // QA, 2026-12-08: each of these was removed or reverted in turn and all 721 tests stayed green. Rows built with the old
    // one-column View would drop every then-by level; without the SortOrder write the levels are lost on restart; without the
    // mirrors an older build reads a stale sort; with the sync flag starting false the header arrow keeps ImGui's own saved sort
    // on first open; a cache that compares less than the whole list would not re-sort when only a then-by level changes.
    [Fact]
    public void The_board_window_sorts_by_every_level_saves_them_and_syncs_the_arrow_on_the_first_frame()
    {
        var text = Read("src", "LunaProfitBoard", "Windows", "BoardWindow.cs");
        Assert.Contains("SearchBuilder.View(snap.Result?.Rows ?? [], controls, sortKeys, player)", text);
        Assert.Contains("!cacheSortKeys.SequenceEqual(sortKeys)", text);
        Assert.Contains("config.SortOrder = SortKeys.Format(next);", text);
        Assert.Contains("config.SortColumn = next[0].Column.ToString();", text);
        Assert.Contains("config.SortDescending = next[0].Descending;", text);
        Assert.Contains("private bool syncHeaderSort = true;", text);
    }

    [Fact]
    public void The_saved_sort_is_a_list_of_texts_read_through_core()
    {
        Assert.Contains("public List<string> SortOrder", Read("src", "LunaProfitBoard", "Configuration.cs"));
        Assert.Contains("SortKeys.Parse(config.SortOrder, config.SortColumn, config.SortDescending)", Read("src", "LunaProfitBoard", "Windows", "BoardWindow.cs"));
    }
}
