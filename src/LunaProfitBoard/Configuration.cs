using System.Runtime.Serialization;
using Dalamud.Configuration;

namespace LunaProfitBoard;

/// <summary>Saved settings. Holds no game types, so every member is plain data. A file missing a member loads that member's default.</summary>
[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    // The window rebuilt in plan task 17 no longer reads the job levels, category ids and preset switches below; they stay so an older
    // saved file still loads. Its choices live in the "Search controls" block further down.
    /// <summary>Old setting, no longer used by the window. Highest recipe level per crafting job.</summary>
    public Dictionary<string, int> MaxLevelByJob { get; set; } = new();

    /// <summary>Old setting, no longer used by the window. Selected market board search category ids.</summary>
    public HashSet<uint> SelectedCategoryIds { get; set; } = new();

    /// <summary>Old setting, no longer used by the window. Preset toggles.</summary>
    public bool PresetGlamour { get; set; }
    public bool PresetPotions { get; set; }
    public bool PresetFood { get; set; }
    public bool PresetHousing { get; set; }

    /// <summary>The "Hide master-book recipes" filter has been added. Default: false (shown with a marker).</summary>
    public bool HideMasterBook { get; set; }

    /// <summary>The "Hide expert recipes" filter has been added. Default: false (shown with a marker).</summary>
    public bool HideExpert { get; set; }

    /// <summary>The "Hide recipes whose book I don't own" filter has been added. Default: false.</summary>
    public bool HideBookNotOwned { get; set; }

    /// <summary>The "Only what I can craft now" filter has been added. Default: false.</summary>
    public bool OnlyCanCraft { get; set; }

    /// <summary>The most matching items one search prices; the highest recipe levels are kept. Default 100 (one request). Use int.MaxValue for no cap.</summary>
    public int FetchCap { get; set; } = LunaProfitBoard.Core.Models.RefreshRequest.DefaultFetchCap;

    /// <summary>The main sort column's name, kept equal to the first entry of <see cref="SortOrder"/> so an older build still reads a sensible sort. Read only when <see cref="SortOrder"/> has nothing usable (an older file).</summary>
    public string SortColumn { get; set; } = "Profit";

    /// <summary>The main sort's direction, kept equal to the first entry of <see cref="SortOrder"/>. Default: true, best first.</summary>
    public bool SortDescending { get; set; } = true;

    /// <summary>The sort levels, "Sort by" first, at most four, each "&lt;column name&gt; desc" or "&lt;column name&gt; asc". Empty in an older file, which then loads one level from SortColumn and SortDescending. Kept empty by default so a loader that adds to an existing list cannot double it.</summary>
    public List<string> SortOrder { get; set; } = new();

    /// <summary>The board columns hidden from the table, by BoardColumn name ("Name" is Item). Empty shows every column; an older file lacks it and shows every column. Kept empty by default so a loader that adds to an existing list cannot double it.</summary>
    public List<string> HiddenColumns { get; set; } = new();

    // Search controls (plan task 17). An older file lacks these and loads the defaults, which search every category and job.

    /// <summary>The category dropdown: "any", "preset:Glamour" and so on, or "cat:123". Default: any.</summary>
    public string CategoryKey { get; set; } = "any";

    /// <summary>The job dropdown: a job name as the game data adapter writes it, or empty for any job.</summary>
    public string JobName { get; set; } = "";

    /// <summary>How many of the best rows to show: 10, 30, 50 or 100. Default 30.</summary>
    public int ShowTop { get; set; } = 30;

    /// <summary>The recipe level range filter has been added.</summary>
    public bool LevelRangeOn { get; set; }

    /// <summary>Lowest recipe level of the level range filter.</summary>
    public int MinLevel { get; set; } = 1;

    /// <summary>Highest recipe level of the level range filter.</summary>
    public int MaxLevel { get; set; } = 100;

    /// <summary>The item name filter has been added.</summary>
    public bool NameFilterOn { get; set; }

    /// <summary>The text an item name must contain, when the name filter has been added.</summary>
    public string NameContains { get; set; } = "";

    /// <summary>The ignore-recent-prices option has been added.</summary>
    public bool ForceRefresh { get; set; }

    /// <summary>Where materials may be bought: My region (default, the player's own data center) or All data centers. An older file lacks it and loads My region.</summary>
    public LunaProfitBoard.Core.Models.MaterialScope MaterialScope { get; set; } = LunaProfitBoard.Core.Models.MaterialScope.MyRegion;

    /// <summary>The minimum sales a day filter has been added. An older file lacks it and loads false.</summary>
    public bool MinSalesOn { get; set; }

    /// <summary>The fewest home world sales a day, when that filter has been added. An older file lacks it and loads 1.0.</summary>
    public double MinSalesPerDay { get; set; } = 1.0;

    /// <summary>The minimum profit filter has been added. An older file lacks it and loads false.</summary>
    public bool MinProfitOn { get; set; }

    /// <summary>The lowest profit in gil, when that filter has been added. An older file lacks it and loads 1000.</summary>
    public int MinProfit { get; set; } = 1000;

    /// <summary>The minimum margin filter has been added. An older file lacks it and loads false.</summary>
    public bool MinMarginOn { get; set; }

    /// <summary>The lowest margin in percent, when that filter has been added. An older file lacks it and loads 10.0.</summary>
    public double MinMarginPercent { get; set; } = 10.0;

    /// <summary>The look: a preset and any colours changed by hand. An older file lacks it and loads the default preset.</summary>
    public LunaProfitBoard.Core.Theme.ThemeSettings Theme { get; set; } = new();

    // A hand-edited or older file can load a null collection.
    [OnDeserialized]
    internal void OnDeserialized(StreamingContext context)
    {
        MaxLevelByJob ??= new();
        SelectedCategoryIds ??= new();
        SortColumn ??= "Profit";
        SortOrder ??= new();
        HiddenColumns ??= new();
        CategoryKey ??= "any";
        JobName ??= "";
        NameContains ??= "";
        Theme = LunaProfitBoard.Core.Theme.ThemeResolver.Repair(Theme, out _);
    }

    public void Save() => Plugin.PluginInterface.SavePluginConfig(this);
}
