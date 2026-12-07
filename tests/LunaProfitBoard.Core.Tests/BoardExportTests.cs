using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Core.Tests;

/// <summary>Tests for the Teamcraft link builder. Acceptance by the real tools is not verified.</summary>
public class BoardExportTests
{
    private static GameRecipe Recipe(uint id, uint result, int yield, params (uint Item, int Amount)[] parts)
        => new(id, result, "CRP", 1, 0, 0, "", false, yield, parts.Select(p => new GameIngredient(p.Item, p.Amount)).ToList());

    [Fact]
    public void Teamcraft_row_is_item_null_and_crafts_times_yield()
    {
        var link = BoardExport.BuildTeamcraft(new[] { new ExportCraft(Recipe(10, 5, 2), 3) });

        // "5,null,6", with the base64 padding percent-encoded.
        Assert.Equal("https://ffxivteamcraft.com/import/NSxudWxsLDY%3D", link);
    }

    [Fact]
    public void Teamcraft_has_one_row_per_root_item_in_order()
    {
        var link = BoardExport.BuildTeamcraft(new[]
        {
            new ExportCraft(Recipe(10, 5, 3), 2),
            new ExportCraft(Recipe(11, 7, 1), 2),
        });

        Assert.Equal("https://ffxivteamcraft.com/import/NSxudWxsLDY7NyxudWxsLDI%3D", link);
    }

    [Fact]
    public void Teamcraft_merges_same_item_and_clamps_to_9999999()
    {
        var link = BoardExport.BuildTeamcraft(new[]
        {
            new ExportCraft(Recipe(10, 1, 1), 1),
            new ExportCraft(Recipe(11, 2, 1), 9_000_000),
            new ExportCraft(Recipe(12, 2, 1), 9_000_000),
        });

        Assert.Equal("https://ffxivteamcraft.com/import/MSxudWxsLDE7MixudWxsLDk5OTk5OTk%3D", link);
    }

    [Fact]
    public void Teamcraft_returns_null_when_nothing_is_usable()
    {
        Assert.Null(BoardExport.BuildTeamcraft(Array.Empty<ExportCraft>()));
        Assert.Null(BoardExport.BuildTeamcraft(new[] { new ExportCraft(Recipe(10, 5, 1), 0), new ExportCraft(Recipe(11, 0, 1), 1) }));
    }
}
