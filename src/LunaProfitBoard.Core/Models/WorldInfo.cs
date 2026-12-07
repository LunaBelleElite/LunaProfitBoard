namespace LunaProfitBoard.Core.Models;

/// <summary>A game world and the data-center group it belongs to.</summary>
/// <param name="Id">World row id.</param>
/// <param name="Name">World name, as used by Universalis.</param>
/// <param name="DataCenter">Physical data-center group name taken from the game data (for example the group shown in the travel UI).</param>
/// <param name="IsPublic">True if players can normally be on this world.</param>
public sealed record WorldInfo(uint Id, string Name, string DataCenter, bool IsPublic);
