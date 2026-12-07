using System.Threading;
using Dalamud.Plugin.Services;
using Lumina.Excel;
using Lumina.Excel.Sheets;
using LunaProfitBoard.Core.Contracts;
using LunaProfitBoard.Core.Models;
using LunaProfitBoard.Core.Services;

namespace LunaProfitBoard.Adapters;

/// <summary>
/// Reads recipes and items from the game's data sheets, in the client's language. Make one per run: it caches
/// what it reads, is not thread safe, and keeps only copies, never a sheet row or string view.
/// </summary>
public sealed class LuminaGameData : IGameData
{
    private readonly ExcelSheet<Recipe> recipes;
    private readonly ExcelSheet<Item> items;
    private readonly CancellationToken cancel;
    private readonly ItemCache cache;
    private NameIndex? names;

    public LuminaGameData(IDataManager data, CancellationToken cancel)
    {
        recipes = data.GetExcelSheet<Recipe>();
        items = data.GetExcelSheet<Item>();
        this.cancel = cancel;
        cache = new ItemCache(ReadItem);
    }

    /// <summary>One pass over the whole Recipe sheet on every call.</summary>
    public IReadOnlyList<GameRecipe> GetRecipes()
    {
        var list = new List<GameRecipe>();
        foreach (var row in recipes)
        {
            cancel.ThrowIfCancellationRequested();
            if (row.ItemResult.RowId == 0)
                continue;

            var ingredients = new List<GameIngredient>();
            for (var i = 0; i < row.Ingredient.Count && i < row.AmountIngredient.Count; i++)
            {
                var itemId = row.Ingredient[i].RowId;
                int amount = row.AmountIngredient[i];
                if (itemId != 0 && amount > 0)
                    ingredients.Add(new GameIngredient(itemId, amount));
            }

            var level = row.RecipeLevelTable.ValueNullable;
            var bookId = row.SecretRecipeBook.RowId;
            list.Add(new GameRecipe(
                row.RowId,
                row.ItemResult.RowId,
                row.CraftType.ValueNullable?.Name.ToString() ?? $"craft type {row.CraftType.RowId}",
                level?.ClassJobLevel ?? 0,
                level?.Stars ?? 0,
                bookId,
                bookId == 0 ? "" : row.SecretRecipeBook.ValueNullable?.Name.ToString() ?? "",
                row.IsExpert,
                row.AmountResult,
                ingredients));
        }

        return list;
    }

    public GameItem? GetItem(uint itemId) => cache.Get(itemId);

    /// <summary>The first call makes one pass over the Item sheet.</summary>
    public uint? FindItemId(string name)
    {
        names ??= new NameIndex(items.Select(row => (row.RowId, row.Name.ToString())), cancel);
        return names.Find(name);
    }

    private GameItem? ReadItem(uint itemId)
    {
        if (!items.TryGetRow(itemId, out var row))
            return null;
        var name = row.Name.ToString();
        if (string.IsNullOrEmpty(name))
            return null;
        return new GameItem(
            row.RowId,
            name,
            row.ItemSearchCategory.RowId,
            row.ItemSearchCategory.ValueNullable?.Name.ToString() ?? "",
            row.ItemUICategory.RowId,
            row.ItemUICategory.ValueNullable?.Name.ToString() ?? "",
            row.CanBeHq,
            row.IsUntradable);
    }
}
