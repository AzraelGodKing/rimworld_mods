using System;
using System.Reflection;
using RimWorld;
using Verse;

namespace WaveSurvivalReforged
{
    /// <summary>
    /// Storyteller Chorus (aota.storyteller.chorus) runs up to two extra storytellers in slots 2
    /// and 3 next to the game's own one. Find.Storyteller is always slot 1, so this reads the other
    /// slots by reflection, without depending on that mod.
    /// </summary>
    internal static class StorytellerChorusCompat
    {
        private static readonly PropertyInfo instanceProp;
        private static readonly PropertyInfo activeSlotCountProp;
        private static readonly MethodInfo getSelectedDefMethod;
        private static readonly object[] slotArg = new object[1];

        // The last answer, kept for one tick of one game: alerts, thoughts and the HUD ask often.
        private static Game cachedGame;
        private static int cachedTick = -1;
        private static bool cachedResult;

        static StorytellerChorusCompat()
        {
            Type component = GenTypes.GetTypeInAnyAssembly("StorytellerChorus.StorytellerChorusGameComponent", "StorytellerChorus");
            if (component == null)
                return;
            instanceProp = component.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
            activeSlotCountProp = component.GetProperty("ActiveSlotCount", BindingFlags.Public | BindingFlags.Instance);
            getSelectedDefMethod = component.GetMethod("GetSelectedDef", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(int) }, null);
            if (instanceProp == null || activeSlotCountProp == null || getSelectedDefMethod == null)
            {
                Log.Warning("[WaveSurvivalReforged] Storyteller Chorus is loaded but its slots could not be read. Wave Survival only runs from slot 1.");
                instanceProp = null;
            }
        }

        /// <summary>True when Wave Survival sits in an active Chorus slot 2 or 3.</summary>
        public static bool WaveSurvivalInExtraSlot()
        {
            if (instanceProp == null)
                return false;
            Game game = Current.Game;
            int tick = Find.TickManager?.TicksGame ?? -1;
            if (game == cachedGame && tick == cachedTick)
                return cachedResult;
            cachedGame = game;
            cachedTick = tick;
            cachedResult = Read(WSR_DefOf.WSR_WaveSurvival);
            return cachedResult;
        }

        private static bool Read(StorytellerDef def)
        {
            try
            {
                object chorus = instanceProp.GetValue(null);
                if (chorus == null)
                    return false;
                int slots = (int)activeSlotCountProp.GetValue(chorus);
                for (int slot = 2; slot <= slots && slot <= 3; slot++)
                {
                    slotArg[0] = slot;
                    if (getSelectedDefMethod.Invoke(chorus, slotArg) as StorytellerDef == def)
                        return true;
                }
            }
            catch (Exception e)
            {
                Log.ErrorOnce("[WaveSurvivalReforged] Could not read Storyteller Chorus slots: " + e, 0x5753520);
            }
            return false;
        }
    }
}
