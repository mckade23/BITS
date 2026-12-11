using System;

namespace BITS
{
    public static class ShoppingListCalculator
    {
        public static double CalculateBatchRequirement(
            double ingredientQuantity,
            double recipeVolume,
            double batchVolume)
        {
            if (recipeVolume <= 0)
                throw new ArgumentOutOfRangeException(
                    nameof(recipeVolume));

            return ingredientQuantity *
                (batchVolume / recipeVolume);
        }

        public static double CalculateOrderQuantity(
            double onHand,
            double reorderPoint,
            double scheduledRequirement)
        {
            return Math.Max(0,
                reorderPoint + scheduledRequirement - onHand);
        }
    }
}