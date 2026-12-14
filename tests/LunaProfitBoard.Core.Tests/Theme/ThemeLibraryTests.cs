// Ported from Luna Gil Tracker (same author, AGPL-3.0).
using LunaProfitBoard.Core.Theme;

namespace LunaProfitBoard.Core.Tests.Theme;

public sealed class ThemeLibraryTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "lpb-themes-" + Guid.NewGuid().ToString("N"));
    private readonly ThemeLibrary _library;

    public ThemeLibraryTests() => _library = new ThemeLibrary(Path.Combine(_root, "themes"));

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    private static ThemeSettings Burgundy() => new()
    {
        PresetId = "burgundy-leather",
        Overrides = new Dictionary<string, uint> { ["Rule"] = 0xFF123456u },
    };

    [Fact]
    public void ASavedTheme_IsListed_AndLoadsBackAsItWas()
    {
        Assert.Empty(_library.Names());

        Assert.True(_library.Save("  My leather  ", Burgundy()));

        Assert.Equal(new[] { "My leather" }, _library.Names());
        Assert.True(_library.TryLoad("My leather", out var loaded));
        Assert.Equal("burgundy-leather", loaded.PresetId);
        Assert.Equal(0xFF123456u, loaded.Overrides["Rule"]);
    }

    [Fact]
    public void TheFile_IsTheSameTextAsCopyThemeAsText()
    {
        Assert.True(_library.Save("shared", Burgundy()));

        Assert.Equal(ThemeText.Serialize(Burgundy()), File.ReadAllText(Path.Combine(_library.Folder, "shared.txt")));
    }

    [Fact]
    public void SavingTheSameName_Replaces_AndLeavesNoPartFile()
    {
        Assert.True(_library.Save("a", Burgundy()));
        Assert.True(_library.Save("a", new ThemeSettings { PresetId = "ink-blue" }));

        Assert.True(_library.TryLoad("a", out var loaded));
        Assert.Equal("ink-blue", loaded.PresetId);
        Assert.Single(Directory.GetFiles(_library.Folder));
    }

    [Fact]
    public void Delete_RemovesOnlyThatTheme()
    {
        _library.Save("b", Burgundy());
        _library.Save("A", Burgundy());

        Assert.True(_library.Delete("b"));

        Assert.False(_library.Delete("b"));
        Assert.Equal(new[] { "A" }, _library.Names());
    }

    [Fact]
    public void AFileThatIsNotATheme_DoesNotLoad()
    {
        Directory.CreateDirectory(_library.Folder);
        File.WriteAllText(Path.Combine(_library.Folder, "notes.txt"), "hello");
        File.WriteAllText(Path.Combine(_library.Folder, "huge.txt"), new string('x', 70_000));

        Assert.False(_library.TryLoad("notes", out _));
        Assert.False(_library.TryLoad("huge", out _));
        Assert.False(_library.TryLoad("missing", out _));
    }

    // Blank lines are skipped by the parser, so both files hold the same good theme and only their size differs.
    [Fact]
    public void AThemeFileOverTheSizeCap_DoesNotLoad()
    {
        Directory.CreateDirectory(_library.Folder);
        var theme = ThemeText.Serialize(Burgundy());
        File.WriteAllText(Path.Combine(_library.Folder, "atCap.txt"), theme.PadRight(64 * 1024, '\n'));
        File.WriteAllText(Path.Combine(_library.Folder, "overCap.txt"), theme.PadRight((64 * 1024) + 1, '\n'));

        Assert.True(_library.TryLoad("atCap", out _));
        Assert.False(_library.TryLoad("overCap", out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("..")]
    [InlineData("../outside")]
    [InlineData("a\\b")]
    [InlineData("what?")]
    [InlineData("ends.")]
    [InlineData("two##hashes")]
    [InlineData("con")]
    [InlineData("LPT1.old")]
    [InlineData("tab\there")]
    [InlineData("a name that is far too long to be kept as a file")]
    public void ARefusedName_WritesNothing(string? typed)
    {
        Assert.False(ThemeLibrary.TryCleanName(typed, out _));
        Assert.False(_library.Save(typed, Burgundy()));
        Assert.False(Directory.Exists(_root));
    }
}
