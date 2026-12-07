using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Adapters;

/// <summary>
/// World data from IPlayerState and the World sheet. Each lookup is one row read, so it is cheap on the game thread.
/// </summary>
public sealed class DalamudWorldData : IWorldData
{
    private readonly IPlayerState player;
    private readonly ExcelSheet<World> sheet;

    public DalamudWorldData(IPlayerState player, IDataManager data)
    {
        this.player = player;
        sheet = data.GetExcelSheet<World>();
    }

    public WorldInfo? CurrentWorld => player.IsLoaded ? Lookup(player.CurrentWorld.RowId) : null;

    public WorldInfo? HomeWorld => player.IsLoaded ? Lookup(player.HomeWorld.RowId) : null;

    private WorldInfo? Lookup(uint id) => id == 0 || !sheet.TryGetRow(id, out var row) ? null : ToInfo(row);

    /// <summary>The one place deciding which World sheet field fills which WorldInfo field. Names come from game data, none are hard-coded.</summary>
    internal static WorldInfo ToInfo(World w)
        => new(w.RowId, w.Name.ToString(), w.DataCenter.ValueNullable?.Name.ToString() ?? "", w.IsPublic);
}
