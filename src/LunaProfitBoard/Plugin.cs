using System.IO;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using LunaPluginsLibrary.Theme;
using LunaPluginsLibrary.Ui;
using LunaProfitBoard.Adapters;
using LunaProfitBoard.Core.Services;
using LunaProfitBoard.Core.Theme;
using LunaProfitBoard.Windows;

namespace LunaProfitBoard;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static IUnlockState UnlockState { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;

    private const string CommandName = "/lpb";
    private const int ProbeExamplesPerCase = 2;
    private static readonly string[] ProbeItemNames = ["Fire Shard", "Bronze Ingot", "Iron Ingot", "Maple Lumber", "Boiled Egg"];
    private static readonly TimeSpan DisposeWait = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan LslCheckEvery = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan GilCheckEvery = TimeSpan.FromSeconds(5);

    private readonly SingleRun probe = new(
        line => Log.Information("[probe] {Line}", line),
        ex => Log.Error(ex, "The probe failed"),
        DisposeWait);

    private readonly WindowSystem windowSystem = new("LunaProfitBoard");
    private readonly Configuration configuration;
    private readonly HttpClientGetter httpGetter;
    private readonly RefreshController refresh;
    private readonly BoardWindow boardWindow;
    private readonly LunaSettingsWindow settingsWindow;
    private readonly DalamudPlayerCrafting playerCrafting;

    public Plugin()
    {
        configuration = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

        httpGetter = new HttpClientGetter();
        var worldData = new DalamudWorldData(PlayerState, DataManager);
        refresh = new RefreshController(
            cancel => new LuminaGameData(DataManager, cancel),
            new AggregatedClient(httpGetter),
            new ListingsClient(httpGetter, () => DateTimeOffset.UtcNow),
            new HistoryFileStore(PluginInterface.GetPluginConfigDirectory()),
            (ex, what) => Log.Error(ex, what),
            DisposeWait);
        Action<string, Exception?> warn = (what, ex) =>
        {
            if (ex is null) Log.Warning("{What}", what);
            else Log.Warning(ex, "{What}", what);
        };
        var lsl = new LslSession(new DalamudLunaShoppingList(PluginInterface), LslCheckEvery, warn);
        var gil = new GilSession(new DalamudGilTracker(PluginInterface), GilCheckEvery, warn);
        playerCrafting = new DalamudPlayerCrafting(Framework, PlayerState, UnlockState, ClientState, DataManager, (ex, what) => Log.Error(ex, what));
        var themesFolder = ThemeLibrary.SharedFolder(PluginInterface.GetPluginConfigDirectory());
        ImportOldThemes(themesFolder);
        settingsWindow = new LunaSettingsWindow(SettingsLook.Build(configuration, themesFolder), Log);
        var itemDetails = new ItemDetailsCache(new LuminaItemDetails(DataManager, (ex, what) => Log.Error(ex, what)).Get);
        boardWindow = new BoardWindow(configuration, refresh, worldData, lsl, gil, playerCrafting, itemDetails, TextureProvider, OpenSettings);
        windowSystem.AddWindow(boardWindow);
        windowSystem.AddWindow(settingsWindow);

        CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
        {
            HelpMessage = "Opens or closes the Luna Profit Board."
        });

        PluginInterface.UiBuilder.Draw += DrawUi;
        PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;
        PluginInterface.UiBuilder.OpenConfigUi += OpenSettings;
    }

    public void Dispose()
    {
        // Each step is independent: one that throws must not skip the ones after it (above all the final save).
        Step("remove UI callbacks", () =>
        {
            PluginInterface.UiBuilder.Draw -= DrawUi;
            PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi;
            PluginInterface.UiBuilder.OpenConfigUi -= OpenSettings;
        });
        Step("remove command", () => CommandManager.RemoveHandler(CommandName));
        Step("dispose player crafting", playerCrafting.Dispose);
        // Cancels a refresh or option scan and waits briefly, so none is still using the HTTP client or game data.
        Step("dispose refresh", refresh.Dispose);
        Step("dispose probe", probe.Dispose);
        Step("save settings", boardWindow.FlushUnsaved);
        Step("save theme", settingsWindow.Dispose);
        Step("remove windows", windowSystem.RemoveAllWindows);
        Step("dispose HTTP getter", httpGetter.Dispose);
    }

    // Copies the themes saved before the shared folder existed into it. The library remembers what it copied, so a later start
    // finds nothing to do (AlreadyDone) and a theme deleted from the shared folder stays deleted. The old folder is not changed.
    // Only the step and the kind of error are logged: an exception's message can hold a path with the player's user name.
    private static void ImportOldThemes(string themesFolder)
    {
        try
        {
            var library = new ThemeLibrary(themesFolder, (step, ex) =>
                Log.Warning("Themes: the {Step} step failed ({Kind})", step, ex.GetType().Name));
            var result = library.ImportFrom(Path.Combine(PluginInterface.GetPluginConfigDirectory(), BoardLook.OldThemesFolderName), BoardLook.ImportLabel);
            if (!result.AlreadyDone)
                Log.Information("Themes: imported {Copied} (renamed {Renamed}, same {Same}, skipped {Skipped})", result.Copied, result.Renamed, result.Same, result.Skipped);
        }
        catch (Exception ex)
        {
            Log.Warning("Themes: the import step failed ({Kind})", ex.GetType().Name);
        }
    }

    private static void Step(string what, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Unloading failed at step: {Step}", what);
        }
    }

    private void OnCommand(string command, string args)
    {
        var word = args.Trim();
        if (word.Length == 0)
        {
            boardWindow.Toggle();
            return;
        }
        if (!word.Equals("probe", StringComparison.OrdinalIgnoreCase))
        {
            Log.Information("Usage: /lpb");
            return;
        }

        // The sheet scans are far too slow for the game thread, which runs this handler.
        probe.TryStart((log, cancel) =>
        {
            var data = new LuminaGameData(DataManager, cancel);
            foreach (var line in ProbeReport.Build(data, ProbeItemNames, ProbeExamplesPerCase, cancel))
                log(line);
        });
    }

    private void DrawUi() => windowSystem.Draw();

    private void ToggleMainUi() => boardWindow.Toggle();

    private void OpenSettings() => settingsWindow.IsOpen = true;
}
