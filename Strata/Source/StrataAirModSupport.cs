using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace Strata
{
    // Other mods on Strata's per-cell air, all found by name so none is needed:
    //   - Dubs Bad Hygiene / Dubs Central Heating: ceiling fans stir the room's
    //     air, and room air-con / heater units stir the air in front of them.
    //   - Vanilla Gravship Expanded: its oxygen pusher counts as an air source
    //     against vacuum and low pressure, like the game's own.
    //   - Combat Extended: its smoke clouds thin the air like the game's gases,
    //     and its explosions burn air like the game's.
    // Modern Notifications restyles the game's alerts, Strata's included, by
    // itself; nothing is needed there.
    internal static class StrataAirModSupport
    {
        private const float CeSmokeMaxDensity = 12800f;

        private static readonly string[] CeilingFanClasses =
        {
            "DubsBadHygiene.Building_CeilingFan",
            "DubsCentralHeating.Building_CeilingFan"
        };

        private static readonly string[] RoomUnitComps =
        {
            "DubsBadHygiene.CompRoomUnit",
            "DubsCentralHeating.CompRoomUnit",
            "DubsBadHygiene.CompRadiator",
            "DubsCentralHeating.CompRadiator"
        };

        private const string VgeOxygenPusher = "VanillaGravshipExpanded.CompResourceTrader_OxygenPusher";

        private static Type vgePusherType;
        private static readonly Dictionary<ThingDef, bool> vgePusherByDef = new Dictionary<ThingDef, bool>();

        private static ThingDef ceSmokeDef;
        private static FieldInfo ceSmokeDensity;

        internal static void Apply(Harmony harmony)
        {
            AddFans();
            vgePusherType = AccessTools.TypeByName(VgeOxygenPusher);
            BindCombatExtended(harmony);
        }

        // ---------- Dubs ----------

        private static void AddFans()
        {
            int added = 0;
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def.thingClass == null || def.HasComp(typeof(CompStrataAirMover)))
                {
                    continue;
                }
                if (Array.IndexOf(CeilingFanClasses, def.thingClass.FullName) >= 0)
                {
                    AddMover(def, 3f, 0.3f);
                    added++;
                }
                else if (HasCompNamed(def, RoomUnitComps))
                {
                    AddMover(def, 2.9f, 0.2f);
                    added++;
                }
            }
            if (added > 0)
            {
                Log.Message("[Strata] Per-cell air: " + added + " fan and room unit defs from Dubs mods stir the air.");
            }
        }

        private static bool HasCompNamed(ThingDef def, string[] names)
        {
            if (def.comps == null)
            {
                return false;
            }
            for (int i = 0; i < def.comps.Count; i++)
            {
                Type compClass = def.comps[i].compClass;
                if (compClass != null && Array.IndexOf(names, compClass.FullName) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static void AddMover(ThingDef def, float radius, float strength)
        {
            def.comps ??= new List<CompProperties>();
            CompProperties_StrataAirMover props = new CompProperties_StrataAirMover
            {
                mode = StrataAirMoverMode.Circulate,
                radius = radius,
                strength = strength
            };
            props.ResolveReferences(def);
            def.comps.Add(props);
        }

        // ---------- Vanilla Gravship Expanded ----------

        internal static bool IsVgeOxygenPusher(Building b)
        {
            if (vgePusherType == null)
            {
                return false;
            }
            if (!vgePusherByDef.TryGetValue(b.def, out bool has))
            {
                has = false;
                if (b.def.comps != null)
                {
                    for (int i = 0; i < b.def.comps.Count; i++)
                    {
                        if (b.def.comps[i].compClass != null && vgePusherType.IsAssignableFrom(b.def.comps[i].compClass))
                        {
                            has = true;
                            break;
                        }
                    }
                }
                vgePusherByDef[b.def] = has;
            }
            return has;
        }

        // ---------- Combat Extended ----------

        private static void BindCombatExtended(Harmony harmony)
        {
            Type explosionCe = AccessTools.TypeByName("CombatExtended.ExplosionCE");
            if (explosionCe == null)
            {
                return;
            }
            try
            {
                MethodInfo start = AccessTools.Method(explosionCe, "StartExplosionCE");
                if (start != null && typeof(Explosion).IsAssignableFrom(explosionCe))
                {
                    harmony.Patch(start, postfix: new HarmonyMethod(typeof(StrataAirModSupport), nameof(ExplosionCePostfix)));
                }
                Type smoke = AccessTools.TypeByName("CombatExtended.Smoke");
                ceSmokeDef = DefDatabase<ThingDef>.GetNamedSilentFail("Gas_BlackSmoke");
                ceSmokeDensity = smoke != null ? AccessTools.Field(smoke, "density") : null;
            }
            catch (Exception e)
            {
                Log.Warning("[Strata] Combat Extended air support skipped: " + e.Message);
            }
        }

        private static void ExplosionCePostfix(object __instance)
        {
            if (__instance is Explosion explosion)
            {
                Patch_Explosion_StartExplosion_Air.Postfix(explosion);
            }
        }

        // Share of a cell's air a Combat Extended smoke cloud fills, 0 when none.
        internal static float CeSmokeAt(Map map, IntVec3 cell)
        {
            if (ceSmokeDef == null || ceSmokeDensity == null)
            {
                return 0f;
            }
            List<Thing> things = map.thingGrid.ThingsListAtFast(cell);
            for (int i = 0; i < things.Count; i++)
            {
                if (things[i].def == ceSmokeDef)
                {
                    float density = Convert.ToSingle(ceSmokeDensity.GetValue(things[i]));
                    return Mathf.Clamp01(density / CeSmokeMaxDensity);
                }
            }
            return 0f;
        }
    }
}
