using LunaPluginsLibrary.Sync;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The library's copy in the two Shared folders is written by the sync script and never edited here. These tests prove the
/// folders are exactly the expected two, untouched, at the version this repo adopted, and that no newer library is published
/// beside this repo. Plain file reads only.
/// </summary>
public class LibraryCopyTests
{
    // Superseded 2026-12-16: was "ver-0.3.2.0" (test The_copies_are_library_ver_0_3_2_0). The copies were re-synced to library
    // ver-0.6.0.1 for its SortableTable, which now draws the board table.
    private const string AdoptedVersion = "ver-0.6.0.1";

    private static string Root()
    {
        var root = SharedCopyCheck.FindRepoRoot(AppContext.BaseDirectory);
        Assert.NotNull(root);
        return root;
    }

    private static IReadOnlyList<string> Folders() => SharedCopyCheck.SharedFolders(Root());

    [Fact]
    public void Both_library_copies_are_untouched()
    {
        var root = Root();
        var expected = new[]
        {
            Path.GetFullPath(Path.Combine(root, "src", "LunaProfitBoard.Core", "Shared")),
            Path.GetFullPath(Path.Combine(root, "src", "LunaProfitBoard", "Shared")),
        }.Order(StringComparer.Ordinal).ToList();

        var folders = Folders().Select(Path.GetFullPath).ToList();

        Assert.Equal(expected, folders);
        foreach (var folder in folders)
            Assert.True(SharedCopyCheck.Problems(folder).Count == 0, folder + ": " + string.Join("; ", SharedCopyCheck.Problems(folder)));
    }

    [Fact]
    public void The_copies_are_library_ver_0_6_0_1()
    {
        var folders = Folders();
        Assert.Equal(2, folders.Count);
        foreach (var folder in folders)
            Assert.Equal(AdoptedVersion, SharedCopyCheck.LibraryVersion(folder));
    }

    [Fact]
    public void No_newer_library_is_published_beside_this_repo()
    {
        var root = Root();
        var folders = Folders();
        Assert.Equal(2, folders.Count);
        foreach (var folder in folders)
            Assert.Null(SharedCopyCheck.NewerPublishedTag(root, folder));
    }
}
