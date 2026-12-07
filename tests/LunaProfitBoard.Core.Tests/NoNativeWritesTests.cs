using System.Text.RegularExpressions;

namespace LunaProfitBoard.Core.Tests;

/// <summary>
/// The plugin only reads game data through Dalamud services: no unsafe code, no FFXIVClientStructs, no
/// signatures or hooks, no native writes. Ported from Luna Wondrous Tails and widened to all of src.
/// This is a text guard (comments count too); it cannot see a write spelled some other way, so it backs
/// review, not replaces it.
/// </summary>
public class NoNativeWritesTests
{
    private static readonly string[] Forbidden =
    [
        // unsafe code
        @"\bunsafe\b",
        "AllowUnsafeBlocks",
        @"\bstackalloc\b",
        // client structs
        "FFXIVClientStructs",
        // signatures and hooks
        "Signature",
        "SigScanner",
        "ScanText",
        "GameInterop",
        @"\bHook<",
        "HookFrom",
        // native calls and memory writes
        "DllImport",
        "LibraryImport",
        @"Marshal\.",
        "SafeMemory",
        @"MemoryHelper\.Write",
        "WriteProcessMemory",
        // native UI writes
        "CreateAtk",
        "ExpandNodeListSize",
        "UpdateDrawNodeList",
        "->",
        @"\.Destroy\(",
        @"SetText\(",
        "ToggleVisibility",
        "SetPositionFloat",
        "ResizeNodeForCurrentText",
        "GetUISpace",
        "IMemorySpace",
    ];

    [Fact]
    public void Source_contains_no_native_access_tokens()
    {
        var files = SourceFiles();
        Assert.NotEmpty(files);

        var hits = new List<string>();
        foreach (var file in files)
        {
            // A lambda arrow is "=>", so "->" only appears as pointer access (or in a comment or string).
            var text = File.ReadAllText(file);
            if (Path.GetExtension(file) != ".cs")
                text = Regex.Replace(text, "<!--.*?-->", "", RegexOptions.Singleline);
            foreach (var token in Forbidden)
            {
                if (Regex.IsMatch(text, token))
                    hits.Add($"{Path.GetRelativePath(RepoRoot(), file)} matches '{token}'");
            }
        }

        Assert.True(hits.Count == 0, "Native-access tokens found:" + Environment.NewLine + string.Join(Environment.NewLine, hits));
    }

    [Fact]
    public void Scan_covers_the_real_source_tree()
    {
        var names = SourceFiles().Select(Path.GetFileName).ToList();

        Assert.Contains("Plugin.cs", names);
        Assert.Contains("LuminaGameData.cs", names);
        Assert.Contains("ProbeReport.cs", names);
        Assert.Contains("LunaProfitBoard.csproj", names);
    }

    private static List<string> SourceFiles()
    {
        var root = Path.Combine(RepoRoot(), "src");
        var sep = Path.DirectorySeparatorChar;
        return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(f => Path.GetExtension(f) is ".cs" or ".csproj" or ".props" or ".targets")
            .Where(f => !f.Contains($"{sep}bin{sep}") && !f.Contains($"{sep}obj{sep}"))
            .ToList();
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (dir.GetFiles("*.sln").Length > 0 && Directory.Exists(Path.Combine(dir.FullName, "src")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root (folder with a .sln and src/) not found above " + AppContext.BaseDirectory);
    }
}
