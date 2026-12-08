namespace LunaProfitBoard.Core.Models;

/// <summary>
/// Which recipes are candidates. Job keys are the craft job strings exactly as the game data adapter produces them.
/// Everything after <paramref name="SearchCategoryIds"/> is optional and defaults to "no restriction".
/// </summary>
/// <param name="MaxLevelByJob">Highest recipe level the user can craft, per job. Ignored when <paramref name="AnyJob"/> is true.</param>
/// <param name="SearchCategoryIds">Market board search categories to include. Ignored when <paramref name="AnyCategory"/> is true.</param>
/// <param name="AnyJob">True to search every crafting job at any level (and to let sub-parts be crafted by any job). The job levels are then ignored.</param>
/// <param name="AnyCategory">True to search every craftable, tradable item with a market category.</param>
/// <param name="MinRecipeLevel">Lowest root recipe level to include, or null for no lower limit.</param>
/// <param name="MaxRecipeLevel">Highest root recipe level to include, or null for no upper limit.</param>
/// <param name="HideMasterBook">Leave out root recipes that need a master book.</param>
/// <param name="HideExpert">Leave out root expert recipes.</param>
/// <param name="NameContains">Keep only root items whose name contains this text (ignoring case); null or blank for no restriction.</param>
/// <param name="Player">The character's levels, owned books and recipe list, or null when unknown. When present, sub-parts are crafted only by recipes the character can craft.</param>
/// <param name="HideBookNotOwned">Leave out root recipes needing a master book the character does not own (no effect without <paramref name="Player"/>).</param>
/// <param name="OnlyCanCraft">Keep only root recipes the character can craft now (no effect without <paramref name="Player"/>).</param>
public sealed record CandidateFilter(
    IReadOnlyDictionary<string, int> MaxLevelByJob,
    IReadOnlySet<uint> SearchCategoryIds,
    bool AnyJob = false,
    bool AnyCategory = false,
    int? MinRecipeLevel = null,
    int? MaxRecipeLevel = null,
    bool HideMasterBook = false,
    bool HideExpert = false,
    string? NameContains = null,
    PlayerCrafting? Player = null,
    bool HideBookNotOwned = false,
    bool OnlyCanCraft = false);

/// <summary>The recipes to evaluate and the items to price.</summary>
/// <param name="RootRecipes">Recipes whose products are listed on the board (only those of the items kept under the fetch cap).</param>
/// <param name="MarketItemIds">Roots and every reachable ingredient that is tradable with a search category, distinct, ascending.</param>
/// <param name="MatchingItemCount">How many distinct items matched the filter before any fetch cap.</param>
public sealed record CandidateSet(
    IReadOnlyList<GameRecipe> RootRecipes,
    IReadOnlyList<uint> MarketItemIds,
    int MatchingItemCount = 0);
