using RimWorld;
using Verse;

namespace DeepColony
{
    /// <summary>Shared mood-memory helper for the family utilities.</summary>
    internal static class FamilyThoughts
    {
        internal static void Gain(Pawn pawn, ThoughtDef def, Pawn other)
        {
            if (pawn?.needs?.mood?.thoughts == null || def == null) return;
            var thought = (Thought_Memory)ThoughtMaker.MakeThought(def);
            pawn.needs.mood.thoughts.memories.TryGainMemory(thought, other);
        }
    }
}
