using BITS.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BITSWebAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ShoppingListController : ControllerBase
    {
        private readonly BitsContext _context;

        public ShoppingListController(BitsContext context)
        {
            _context = context;
        }

        // GET: api/ShoppingList/LowInventory
        [HttpGet("LowInventory")]
        public async Task<IActionResult> GetLowInventory()
        {
            var ingredients = await _context.Ingredients
                .Where(i => i.OnHandQuantity < i.ReorderPoint)
                .Select(i => new
                {
                    i.IngredientId,
                    i.Name,
                    i.OnHandQuantity,
                    i.ReorderPoint,
                    QuantityToOrder = i.ReorderPoint - i.OnHandQuantity,
                    i.UnitCost
                })
                .ToListAsync();

            return Ok(ingredients);
        }

        // GET: api/ShoppingList/ScheduledRequirements
        [HttpGet("ScheduledRequirements")]
        public async Task<IActionResult> GetScheduledRequirements()
        {
            var requirements = await _context.Batches
                .Where(b => b.ScheduledStartDate != null
                    && b.StartDate == null
                    && b.FinishDate == null
                    && b.Recipe.Volume > 0)
                .SelectMany(b => b.Recipe.RecipeIngredients
                    .Select(ri => new
                    {
                        ri.IngredientId,
                        ri.Ingredient.Name,
                        QuantityRequired = ri.Quantity *
                            (b.Volume / b.Recipe.Volume)
                    }))
                .GroupBy(i => new
                {
                    i.IngredientId,
                    i.Name
                })
                .Select(g => new
                {
                    g.Key.IngredientId,
                    g.Key.Name,
                    QuantityRequired = g.Sum(i => i.QuantityRequired)
                })
                .ToListAsync();

            return Ok(requirements);
        }

        // GET: api/ShoppingList/PurchaseHistory/479
        [HttpGet("PurchaseHistory/{ingredientId:int}")]
        public async Task<IActionResult> GetPurchaseHistory(
            int ingredientId)
        {
            var purchase = await _context.IngredientInventoryAdditions
                .Where(p => p.IngredientId == ingredientId
                    && p.TransactionDate != null)
                .OrderByDescending(p => p.TransactionDate)
                .ThenByDescending(p => p.IngredientInventoryAdditionId)
                .Select(p => new
                {
                    p.IngredientId,
                    IngredientName = p.Ingredient.Name,
                    p.SupplierId,
                    SupplierName = p.Supplier.Name,
                    p.Quantity,
                    p.UnitCost,
                    PurchaseDate = p.TransactionDate
                })
                .FirstOrDefaultAsync();

            if (purchase == null)
            {
                return NotFound(new
                {
                    Message = "No purchase history found.",
                    IngredientId = ingredientId
                });
            }

            return Ok(purchase);
        }

        // GET: api/ShoppingList/Complete
        [HttpGet("Complete")]
        public async Task<IActionResult> GetCompleteShoppingList()
        {
            var ingredients = await _context.Ingredients
                .AsNoTracking()
                .ToListAsync();

            var requirements = await _context.Batches
                .Where(b => b.ScheduledStartDate != null
                    && b.StartDate == null
                    && b.FinishDate == null
                    && b.Recipe.Volume > 0)
                .SelectMany(b => b.Recipe.RecipeIngredients
                    .Select(ri => new
                    {
                        ri.IngredientId,
                        QuantityRequired = ri.Quantity *
                            (b.Volume / b.Recipe.Volume)
                    }))
                .GroupBy(r => r.IngredientId)
                .Select(g => new
                {
                    IngredientId = g.Key,
                    QuantityRequired = g.Sum(r => r.QuantityRequired)
                })
                .ToDictionaryAsync(
                    r => r.IngredientId,
                    r => r.QuantityRequired);

            var purchases = await _context.IngredientInventoryAdditions
                .Where(p => p.TransactionDate != null)
                .OrderByDescending(p => p.TransactionDate)
                .ThenByDescending(p => p.IngredientInventoryAdditionId)
                .Select(p => new
                {
                    p.IngredientId,
                    p.SupplierId,
                    SupplierName = p.Supplier.Name,
                    p.UnitCost,
                    PurchaseDate = p.TransactionDate
                })
                .ToListAsync();

            var latestPurchases = purchases
                .GroupBy(p => p.IngredientId)
                .ToDictionary(g => g.Key, g => g.First());

            var shoppingList = ingredients
                .Select(i =>
                {
                    double quantityRequired =
                        requirements.TryGetValue(
                            i.IngredientId, out var required)
                        ? required : 0;

                    double quantityToOrder = Math.Max(
                        0,
                        i.ReorderPoint + quantityRequired
                        - i.OnHandQuantity);

                    latestPurchases.TryGetValue(
                        i.IngredientId, out var purchase);

                    return new
                    {
                        i.IngredientId,
                        IngredientName = i.Name,
                        i.OnHandQuantity,
                        i.ReorderPoint,
                        QuantityRequired = quantityRequired,
                        QuantityToOrder = quantityToOrder,
                        SupplierId = purchase?.SupplierId,
                        SupplierName = purchase?.SupplierName,
                        PreviousUnitCost = purchase?.UnitCost,
                        CurrentUnitCost = i.UnitCost,
                        LastPurchaseDate = purchase?.PurchaseDate
                    };
                })
                .Where(i => i.QuantityToOrder > 0)
                .OrderBy(i => i.IngredientName)
                .ToList();

            return Ok(shoppingList);
        }
    }
}