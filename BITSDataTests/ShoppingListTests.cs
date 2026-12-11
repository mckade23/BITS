using System;
using System.Linq;
using BITS;
using BITS.Models;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;

namespace BITSDataTests
{
    [TestFixture]
    public class ShoppingListTests
    {
        private BitsContext CreateContext()
        {
            string connectionString =
                ConfigDB.GetMySqlConnectionString();

            var options = new DbContextOptionsBuilder<BitsContext>()
                .UseMySql(connectionString,
                    ServerVersion.AutoDetect(connectionString))
                .Options;

            return new BitsContext(options);
        }

        [Test]
        public void DatabaseConnection_CanRetrieveIngredients()
        {
            using var context = CreateContext();

            Assert.That(context.Database.CanConnect(), Is.True);

            int ingredientCount = context.Ingredients.Count();

            TestContext.WriteLine(
                $"Total ingredients: {ingredientCount}");

            Assert.That(ingredientCount, Is.GreaterThan(0));
        }

        [Test]
        public void ShoppingList_IdentifiesLowInventory()
        {
            using var context = CreateContext();

            var ingredients = context.Ingredients
                .AsNoTracking()
                .ToList();

            var lowInventory = context.Ingredients
                .Where(i => i.OnHandQuantity < i.ReorderPoint)
                .AsNoTracking()
                .ToList();

            var expectedIds = ingredients
                .Where(i => i.ReorderPoint - i.OnHandQuantity > 0)
                .Select(i => i.IngredientId)
                .ToList();

            Assert.That(ingredients.Count, Is.GreaterThan(0));

            Assert.That(
                lowInventory.Select(i => i.IngredientId),
                Is.EquivalentTo(expectedIds));

            TestContext.WriteLine(
                $"Low inventory ingredients: {lowInventory.Count}");

            foreach (var ingredient in lowInventory)
            {
                double quantityNeeded =
                    ingredient.ReorderPoint -
                    ingredient.OnHandQuantity;

                Assert.That(quantityNeeded, Is.GreaterThan(0));

                TestContext.WriteLine(
                    $"{ingredient.Name} | " +
                    $"On Hand: {ingredient.OnHandQuantity} | " +
                    $"Reorder Point: {ingredient.ReorderPoint} | " +
                    $"Needed: {quantityNeeded}");
            }
        }
        [Test]
        public void ShoppingList_CalculatesScheduledBatchRequirements()
        {
            var recipe = new Recipe
            {
                Volume = 10
            };

            var recipeIngredient = new RecipeIngredient
            {
                Quantity = 5
            };

            var batch = new Batch
            {
                Volume = 20,
                ScheduledStartDate = DateTime.Today.AddDays(1)
            };

            var ingredient = new Ingredient
            {
                OnHandQuantity = 8,
                ReorderPoint = 5
            };

            double required =
                ShoppingListCalculator.CalculateBatchRequirement(
                    recipeIngredient.Quantity,
                    recipe.Volume,
                    batch.Volume);

            double orderQuantity =
                ShoppingListCalculator.CalculateOrderQuantity(
                    ingredient.OnHandQuantity,
                    ingredient.ReorderPoint,
                    required);

            Assert.That(required, Is.EqualTo(10).Within(0.001));

            Assert.That(orderQuantity, Is.EqualTo(7).Within(0.001));

            TestContext.WriteLine($"Batch requirement: {required}");
            TestContext.WriteLine($"Quantity to order: {orderQuantity}");
        }
        [Test]
        public void ShoppingList_RetrievesLatestSupplierAndCost()
        {
            using var context = CreateContext();

            var purchases = context.IngredientInventoryAdditions
                .Include(p => p.Supplier)
                .Include(p => p.Ingredient)
                .Where(p => p.TransactionDate.HasValue)
                .AsNoTracking()
                .ToList();

            Assert.That(purchases.Count, Is.GreaterThan(0));

            var latestPurchases = purchases
                .GroupBy(p => p.IngredientId)
                .Select(g => g
                    .OrderByDescending(p => p.TransactionDate)
                    .ThenByDescending(p =>
                        p.IngredientInventoryAdditionId)
                    .First())
                .ToList();

            foreach (var purchase in latestPurchases)
            {
                Assert.That(purchase.Supplier, Is.Not.Null);

                Assert.That(purchase.Supplier.Name,
                    Is.Not.Null.And.Not.Empty);

                Assert.That(purchase.UnitCost,
                    Is.GreaterThanOrEqualTo(0));

                var latestDate = purchases
                    .Where(p => p.IngredientId ==
                        purchase.IngredientId)
                    .Max(p => p.TransactionDate);

                Assert.That(purchase.TransactionDate,
                    Is.EqualTo(latestDate));

                TestContext.WriteLine(
                    $"Ingredient: {purchase.Ingredient.Name} | " +
                    $"Supplier: {purchase.Supplier.Name} | " +
                    $"Unit Cost: {purchase.UnitCost:C} | " +
                    $"Purchase Date: {purchase.TransactionDate:d}");
            }

            Assert.That(latestPurchases.Count,
                Is.EqualTo(purchases
                    .Select(p => p.IngredientId)
                    .Distinct()
                    .Count()));
        }
    }
}