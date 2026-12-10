using HarmonyLib;
using RimWorld;
using Verse;

namespace Strata
{
    // Vanilla checks each map alone, so solar on the surface tied by a power
    // shaft to batteries on B1 still shows "Need batteries".
    [HarmonyPatch(typeof(Alert_NeedBatteries), "NeedBatteries")]
    public static class Patch_Alert_NeedBatteries
    {
        public static void Postfix(Map map, ref bool __result)
        {
            if (!__result || map?.powerNetManager == null || !LevelGraph.AnyLinkFrom(map))
            {
                return;
            }
            var nets = map.powerNetManager.AllNetsListForReading;
            for (int i = 0; i < nets.Count; i++)
            {
                var comps = nets[i].powerComps;
                for (int j = 0; j < comps.Count; j++)
                {
                    if (comps[j] is CompPowerShaft shaft
                        && shaft.FindPartner()?.PowerNet?.batteryComps.Count > 0)
                    {
                        __result = false;
                        return;
                    }
                }
            }
        }
    }
}
