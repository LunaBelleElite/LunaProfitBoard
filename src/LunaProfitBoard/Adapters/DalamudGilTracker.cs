using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Ipc.Exceptions;
using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Adapters;

/// <summary>
/// Luna Gil Tracker's IPC calls through Dalamud. Each subscriber is checked out on first use, inside the call, so a mismatch at
/// checkout is an ordinary call failure and never stops this plugin from loading. Dalamud's "nothing registered" error becomes
/// <see cref="GilUnavailableException"/>; every other error is passed on. Call from the framework or draw thread.
/// </summary>
internal sealed class DalamudGilTracker(IDalamudPluginInterface pluginInterface) : IGilTracker
{
    private ICallGateSubscriber<int>? apiVersion;
    private ICallGateSubscriber<uint, string, string>? addToWatchList;

    public int ApiVersion() => Call(() =>
        (apiVersion ??= pluginInterface.GetIpcSubscriber<int>(GilBridge.ApiVersionName)).InvokeFunc());

    public bool HasAddToWatchList() => Add().HasFunction;

    public string AddToWatchList(uint itemId, string quality) => Call(() => Add().InvokeFunc(itemId, quality));

    private ICallGateSubscriber<uint, string, string> Add()
        => addToWatchList ??= pluginInterface.GetIpcSubscriber<uint, string, string>(GilBridge.AddToWatchListName);

    private static T Call<T>(Func<T> call)
    {
        try
        {
            return call();
        }
        catch (IpcNotReadyError ex)
        {
            throw new GilUnavailableException("Luna Gil Tracker did not answer.", ex);
        }
    }
}
