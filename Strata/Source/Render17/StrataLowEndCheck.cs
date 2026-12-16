#if RIMWORLD_1_7
using UnityEngine;
using Verse;

namespace Strata
{
    // AZR-470: the depth effects start off on low-end hardware. Runs once,
    // the first time an underground effect could draw (the graphics device
    // is up by then), and is remembered in the settings file, so turning an
    // effect back on in Mod options sticks.
    internal static class StrataLowEndCheck
    {
        private const int MinGraphicsMemoryMb = 2048;
        private const int MinSystemMemoryMb = 8192;
        private const int MinProcessors = 4;

        internal static void ApplyOnce(StrataSettings settings)
        {
            if (settings == null || settings.depthEffectsHardwareChecked)
            {
                return;
            }
            settings.depthEffectsHardwareChecked = true;
            string reason = LowEndReason(SystemInfo.graphicsMemorySize, SystemInfo.systemMemorySize, SystemInfo.processorCount);
            if (reason != null)
            {
                settings.depthVignette = false;
                settings.waterCaustics = false;
                settings.heatShimmer = false;
                Log.Message("[Strata] Depth effects (vignette, caustics, heat shimmer) start off on this PC: " + reason
                    + ". Turn them on in Mod options > Strata > Visuals.");
            }
            try
            {
                LoadedModManager.GetMod<StrataMod>()?.WriteSettings();
            }
            catch (System.Exception ex)
            {
                Log.Warning("[Strata] Could not save the depth effects hardware check: " + ex.Message);
            }
        }

        // Null when the hardware is fine. A value of 0 or less means the
        // engine couldn't tell, which never counts as low-end.
        internal static string LowEndReason(int graphicsMemoryMb, int systemMemoryMb, int processors)
        {
            if (graphicsMemoryMb > 0 && graphicsMemoryMb < MinGraphicsMemoryMb)
            {
                return graphicsMemoryMb + " MB video memory";
            }
            if (systemMemoryMb > 0 && systemMemoryMb < MinSystemMemoryMb)
            {
                return systemMemoryMb + " MB RAM";
            }
            if (processors > 0 && processors < MinProcessors)
            {
                return processors + " CPU threads";
            }
            return null;
        }
    }
}
#endif
