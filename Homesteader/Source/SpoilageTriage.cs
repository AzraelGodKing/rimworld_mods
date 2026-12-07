#nullable enable
using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Homesteader
{
    internal static class SpoilageTriage
    {
        internal static bool Enabled =>
            HomesteaderGameplay.Active.spoilageTriage;

        internal static void ApplyEatBias(Thing? foodSource, ref float optimality)
        {
            if (!Enabled || foodSource == null)
            {
                return;
            }

            CompRottable? rot = foodSource.TryGetComp<CompRottable>();
            if (rot == null || rot.Stage != RotStage.Fresh)
            {
                return;
            }

            optimality += rot.RotProgressPct * 32f;
        }

        // Every ingredient search asks this, so the name test runs once per recipe.
        private static readonly Dictionary<RecipeDef, bool> preserveRecipe = new Dictionary<RecipeDef, bool>();

        internal static bool IsPreserveBill(Bill? bill)
        {
            RecipeDef? recipe = bill?.recipe;
            if (recipe == null)
            {
                return false;
            }

            if (!preserveRecipe.TryGetValue(recipe, out bool preserve))
            {
                preserve = IsPreserveRecipeName(recipe.defName);
                preserveRecipe[recipe] = preserve;
            }

            return preserve;
        }

        private static bool IsPreserveRecipeName(string? n)
        {
            if (n == null || !n.StartsWith("Homesteader_", StringComparison.Ordinal))
            {
                return false;
            }

            if (n.IndexOf("RockSalt", StringComparison.Ordinal) >= 0)
            {
                return false;
            }

            return n.IndexOf("Jerky", StringComparison.Ordinal) >= 0
                || n.IndexOf("Dried", StringComparison.Ordinal) >= 0
                || n.IndexOf("FruitLeather", StringComparison.Ordinal) >= 0
                || n.IndexOf("Pemmican", StringComparison.Ordinal) >= 0
                || n.IndexOf("Cure", StringComparison.Ordinal) >= 0
                || n.IndexOf("Smoke", StringComparison.Ordinal) >= 0
                || n.IndexOf("Pickl", StringComparison.Ordinal) >= 0
                || n.IndexOf("Jam", StringComparison.Ordinal) >= 0
                || n.IndexOf("CanStew", StringComparison.Ordinal) >= 0
                || n.IndexOf("CanJam", StringComparison.Ordinal) >= 0
                || n.IndexOf("Sausage", StringComparison.Ordinal) >= 0;
        }

        internal static void SortRotFirst(List<Thing>? availableThings, IntVec3 rootCell)
        {
            if (availableThings == null || availableThings.Count < 2)
            {
                return;
            }

            // Score each stack once (a comp lookup and a distance), then sort by
            // the keys, instead of scoring both sides of every comparison.
            int n = availableThings.Count;
            if (sortKeys.Length < n)
            {
                sortKeys = new float[n * 2];
                sortItems = new Thing[n * 2];
            }

            for (int i = 0; i < n; i++)
            {
                sortItems[i] = availableThings[i];
                // Negated so ascending Array.Sort puts the most urgent first.
                sortKeys[i] = -Score(availableThings[i], rootCell);
            }

            Array.Sort(sortKeys, sortItems, 0, n);
            for (int i = 0; i < n; i++)
            {
                availableThings[i] = sortItems[i];
                sortItems[i] = null!;
            }
        }

        // Scratch for SortRotFirst. Bill searches run on the main thread only.
        private static float[] sortKeys = new float[64];
        private static Thing[] sortItems = new Thing[64];

        private static float Score(Thing? t, IntVec3 rootCell)
        {
            if (t == null)
            {
                return float.MinValue;
            }

            float dist = t.Position.DistanceTo(rootCell);
            return FreshRotProgress(t) * 100f - dist * 0.35f;
        }

        /// <summary>0 for non-rotting or already-rotten stacks; otherwise 0..1 toward spoiling.</summary>
        internal static float FreshRotProgress(Thing? t)
        {
            CompRottable? comp = t?.TryGetComp<CompRottable>();
            return comp != null && comp.Stage == RotStage.Fresh ? comp.RotProgressPct : 0f;
        }
    }

    [HarmonyPatch(typeof(WorkGiver_DoBill), "TryFindBestBillIngredientsInSet")]
    public static class Patch_DoBillIngredientsInSet
    {
        public static void Prefix(List<Thing> availableThings, Bill bill, IntVec3 rootCell, ref bool alreadySorted)
        {
            if (!SpoilageTriage.Enabled || !SpoilageTriage.IsPreserveBill(bill))
            {
                return;
            }

            SpoilageTriage.SortRotFirst(availableThings, rootCell);
            alreadySorted = true;
        }
    }

    [HarmonyPatch(typeof(WorkGiver_DoBill), "TryFindBestBillIngredientsInSet_AllowMix")]
    public static class Patch_DoBillIngredientsAllowMix
    {
        public static void Prefix(List<Thing> availableThings, Bill bill, IntVec3 rootCell)
        {
            if (!SpoilageTriage.Enabled || !SpoilageTriage.IsPreserveBill(bill))
            {
                return;
            }

            SpoilageTriage.SortRotFirst(availableThings, rootCell);
        }
    }
}
