using LunaPluginsLibrary.Theme;
using LunaProfitBoard.Core.Theme;

namespace LunaProfitBoard.Core.Tests.Theme;

/// <summary>The board's theme takes the library's resolved colours slot for slot.</summary>
public class BoardThemeFromTests
{
    [Fact]
    public void Every_slot_keeps_its_own_colour()
    {
        // A different colour in every slot, so a dropped or swapped slot shows.
        var colours = new ThemeColours(ThemeSlots.All.ToDictionary(s => s, s => 0xFF000000u | (uint)(0x010203 * ((int)s + 1))));

        var theme = BoardTheme.From(colours);

        Assert.Equal(18, ThemeSlots.All.Count);
        foreach (var slot in ThemeSlots.All)
        {
            Assert.True(colours[slot] == theme[slot], $"{slot}: expected {colours[slot]:x8}, got {theme[slot]:x8}");
        }
    }
}
