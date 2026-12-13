using System.Text.RegularExpressions;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The window cannot run under test, so this is a text guard on the wiring of the minimum filters and the Profit/day column: the
/// menu names, the filter rows, the saved settings, the recount key, the colour, the result line and the progress total. Lines that
/// are only a comment are removed, so a commented-out line does not count.
/// </summary>
public class MinimumFilterWiringTests
{
    private static string Read(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !(dir.GetFiles("*.sln").Length > 0 && Directory.Exists(Path.Combine(dir.FullName, "src"))))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return Regex.Replace(File.ReadAllText(Path.Combine([dir.FullName, .. parts])), @"^\s*//[^\r\n]*", "", RegexOptions.Multiline);
    }

    private static string Window() => Read("src", "LunaProfitBoard", "Windows", "BoardWindow.cs");

    [Fact]
    public void The_filter_menu_names_each_minimum()
    {
        var text = Window();
        Assert.Contains("OptionalFilter.MinSalesPerDay => \"Minimum sales/day\"", text);
        Assert.Contains("OptionalFilter.MinProfit => \"Minimum profit\"", text);
        Assert.Contains("OptionalFilter.MinMargin => \"Minimum margin %\"", text);
    }

    [Theory]
    [InlineData("MinSalesPerDay", "At least", "ImGui.InputDouble(\"##minSales\"", "sales a day", "MinSalesPerDay = ")]
    [InlineData("MinProfit", "Profit at least", "ImGui.InputInt(\"##minProfit\"", "gil", "MinProfit = ")]
    [InlineData("MinMargin", "Margin at least", "ImGui.InputDouble(\"##minMargin\"", "%", "MinMarginPercent = ")]
    public void Each_minimum_has_a_row_with_its_input_and_a_tooltip(string filter, string label, string input, string unit, string stored)
    {
        var row = Regex.Match(Window(), @"case OptionalFilter\." + filter + @":[\s\S]*?break;").Value;

        Assert.Contains($"ImGui.TextUnformatted(\"{label}\");", row);
        Assert.Contains("FilterRowTooltip(kind);", row);
        Assert.Contains(input, row);
        Assert.Contains($"ImGui.TextUnformatted(\"{unit}\");", row);
        Assert.Contains("next = next with { " + stored, row);
    }

    [Fact]
    public void The_added_filter_rows_store_only_repaired_values()
        => Assert.Contains("Apply(SearchBuilder.Normalize(next));", Window());

    [Theory]
    [InlineData("bool", "MinSalesOn", "MinSalesOn", "false")]
    [InlineData("double", "MinSalesPerDay", "MinSalesPerDay", "1.0")]
    [InlineData("bool", "MinProfitOn", "MinProfitOn", "false")]
    [InlineData("int", "MinProfit", "MinProfit", "1000")]
    [InlineData("bool", "MinMarginOn", "MinMarginOn", "false")]
    [InlineData("double", "MinMarginPercent", "MinMarginPercent", "10.0")]
    public void Each_minimum_setting_is_saved_and_loaded(string type, string saved, string control, string initial)
    {
        var property = $"public {type} {saved} {{ get; set; }}" + (initial == "false" ? "" : $" = {initial};");
        Assert.Contains(property, Read("src", "LunaProfitBoard", "Configuration.cs"));

        var window = Window();
        var loaded = Regex.Match(window, @"controls = SearchBuilder\.Normalize\(new SearchControls\([\s\S]*?\)\);").Value;
        Assert.Matches($@"\bconfig\.{saved}\b", loaded);
        Assert.Contains($"config.{saved} = next.{control};", window);
    }

    [Fact]
    public void The_profit_and_margin_minimums_are_left_out_of_the_recount_key_and_the_sales_one_is_not()
    {
        var key = Regex.Match(Window(), @"new SummaryKey\([\s\S]*?;\r?\n").Value;

        Assert.Contains("MinProfitOn = false", key);
        Assert.Contains("MinProfit = SearchBuilder.DefaultMinProfit", key);
        Assert.Contains("MinMarginOn = false", key);
        Assert.Contains("MinMarginPercent = SearchBuilder.DefaultMinMarginPercent", key);
        Assert.DoesNotContain("MinSales", key);
    }

    [Fact]
    public void The_cell_colour_comes_from_the_Core_money_rule()
    {
        var text = Window();
        Assert.Contains("var sign = RowFormat.MoneySign(row, column);", text);
        Assert.Contains("TextIn(sign > 0 ? Palette.Gain : Palette.Loss, text);", text);
    }

    [Fact]
    public void The_result_line_comes_from_Core()
    {
        var text = Window();
        Assert.Contains("ImGui.TextDisabled(SearchText.ResultLine(result));", text);
        Assert.DoesNotContain("Last search:", text);
    }

    [Fact]
    public void The_progress_total_follows_the_search_only_when_a_sales_minimum_is_set()
        => Assert.Contains("RequestCount = request.MinSalesPerDay is not null ? p.RequestsTotal : state.RequestCount",
            Read("src", "LunaProfitBoard", "Windows", "RefreshController.cs"));
}
