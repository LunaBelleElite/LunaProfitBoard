using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Dalamud.Plugin.Ipc.Exceptions;
using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Adapters;

/// <summary>
/// Luna Shopping List's four IPC calls through Dalamud. Each subscriber is checked out on first use, inside the call, so a
/// mismatch at checkout is an ordinary call failure and never stops this plugin from loading. Dalamud's "nothing registered"
/// error becomes <see cref="LslUnavailableException"/>; every other error is passed on. Call from the framework or draw thread.
/// </summary>
internal sealed class DalamudLunaShoppingList(IDalamudPluginInterface pluginInterface) : ILunaShoppingList
{
    private ICallGateSubscriber<int>? apiVersion;
    private ICallGateSubscriber<string>? getCustomLists;
    private ICallGateSubscriber<string, uint, int, string>? addGoalToNewList;
    private ICallGateSubscriber<string, uint, int, string>? addGoalToList;

    public int ApiVersion() => Call(() =>
        (apiVersion ??= pluginInterface.GetIpcSubscriber<int>(LslBridge.ApiVersionName)).InvokeFunc());

    public string GetCustomLists() => Call(() =>
        (getCustomLists ??= pluginInterface.GetIpcSubscriber<string>(LslBridge.GetCustomListsName)).InvokeFunc());

    public string AddGoalToNewList(string listName, uint itemId, int quantity) => Call(() =>
        (addGoalToNewList ??= pluginInterface.GetIpcSubscriber<string, uint, int, string>(LslBridge.AddGoalToNewListName))
            .InvokeFunc(listName, itemId, quantity));

    public string AddGoalToList(string listId, uint itemId, int quantity) => Call(() =>
        (addGoalToList ??= pluginInterface.GetIpcSubscriber<string, uint, int, string>(LslBridge.AddGoalToListName))
            .InvokeFunc(listId, itemId, quantity));

    private static T Call<T>(Func<T> call)
    {
        try
        {
            return call();
        }
        catch (IpcNotReadyError ex)
        {
            throw new LslUnavailableException("Luna Shopping List is not loaded.", ex);
        }
    }
}
