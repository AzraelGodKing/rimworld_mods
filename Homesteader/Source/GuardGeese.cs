#nullable enable
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace Homesteader
{
    /// <summary>
    /// Guard geese (HS-A05, AZR-736). Tame geese, and goose nests while the colony keeps
    /// a goose, honk when hostiles come near: one message per raid. Runs from the map
    /// tick only and uses no randomness, so Multiplayer clients agree on every alert.
    /// </summary>
    public class MapComponent_GooseAlarm : MapComponent
    {
        private const float AlarmRadius = 18f;

        /// <summary>A lord-less hostile (a lone manhunter) can raise a new alarm after this long.</summary>
        private const int LoneAlarmCooldownTicks = GenDate.TicksPerDay;

        private List<int> alertedLords = new List<int>();
        private int lastLoneAlarmTick = -LoneAlarmCooldownTicks;

        private static ThingDef? gooseDef;
        private static ThingDef? nestDef;
        private static bool defsBound;

        private readonly List<IntVec3> sources = new List<IntVec3>();

        public MapComponent_GooseAlarm(Map map) : base(map)
        {
        }

        public override void MapComponentTick()
        {
            // Every 250 ticks, offset by map id so several maps don't scan on the same tick.
            if ((Find.TickManager.TicksGame + map.uniqueID) % GenTicks.TickRareInterval != 0)
            {
                return;
            }

            if (!HomesteaderGameplay.Active.guardGeese || !map.IsPlayerHome)
            {
                return;
            }

            BindDefs();
            if (gooseDef == null || !CollectSources())
            {
                return;
            }

            Pawn? intruder = FirstNewIntruder(out Lord? lord);
            if (intruder == null)
            {
                return;
            }

            if (lord != null)
            {
                PruneLords();
                alertedLords.Add(lord.loadID);
            }
            else
            {
                lastLoneAlarmTick = Find.TickManager.TicksGame;
            }

            Messages.Message(
                "Homesteader_GooseAlarm".Translate(intruder.LabelShort),
                new LookTargets(intruder),
                MessageTypeDefOf.ThreatSmall);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            if (Scribe.mode == LoadSaveMode.Saving)
            {
                PruneLords();
            }

            Scribe_Collections.Look(ref alertedLords, "hsGooseAlertedLords", LookMode.Value);
            Scribe_Values.Look(ref lastLoneAlarmTick, "hsGooseLoneAlarmTick", -LoneAlarmCooldownTicks);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && alertedLords == null)
            {
                alertedLords = new List<int>();
            }
        }

        private static void BindDefs()
        {
            if (defsBound)
            {
                return;
            }

            gooseDef = DefDatabase<ThingDef>.GetNamedSilentFail("Goose");
            nestDef = DefDatabase<ThingDef>.GetNamedSilentFail("Homesteader_GooseNest");
            defsBound = true;
        }

        /// <summary>Tame geese that are up and about, then player nests if at least one goose is kept.</summary>
        private bool CollectSources()
        {
            sources.Clear();
            List<Pawn> animals = map.mapPawns.SpawnedColonyAnimals;
            for (int i = 0; i < animals.Count; i++)
            {
                Pawn a = animals[i];
                if (a.def == gooseDef && !a.Downed && !a.Dead)
                {
                    sources.Add(a.Position);
                }
            }

            if (sources.Count == 0)
            {
                return false;
            }

            if (nestDef != null)
            {
                List<Thing> nests = map.listerThings.ThingsOfDef(nestDef);
                for (int i = 0; i < nests.Count; i++)
                {
                    if (nests[i].Faction == Faction.OfPlayer)
                    {
                        sources.Add(nests[i].Position);
                    }
                }
            }

            return true;
        }

        /// <summary>The first hostile in range whose raid has not been announced yet.</summary>
        private Pawn? FirstNewIntruder(out Lord? lord)
        {
            lord = null;
            int now = Find.TickManager.TicksGame;
            float r2 = AlarmRadius * AlarmRadius;
            IReadOnlyList<Pawn> pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p.Downed || p.IsPrisoner || !p.HostileTo(Faction.OfPlayer) || p.Position.Fogged(map))
                {
                    continue;
                }

                Lord? pawnLord = p.GetLord();
                if (pawnLord != null ? alertedLords.Contains(pawnLord.loadID) : now - lastLoneAlarmTick < LoneAlarmCooldownTicks)
                {
                    continue;
                }

                if (NearSource(p.Position, r2))
                {
                    lord = pawnLord;
                    return p;
                }
            }

            return null;
        }

        private bool NearSource(IntVec3 cell, float r2)
        {
            for (int i = 0; i < sources.Count; i++)
            {
                if ((sources[i] - cell).LengthHorizontalSquared <= r2)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Finished raids drop out of the list.</summary>
        private void PruneLords()
        {
            if (alertedLords.Count == 0)
            {
                return;
            }

            List<Lord> live = map.lordManager.lords;
            alertedLords.RemoveAll(id =>
            {
                for (int i = 0; i < live.Count; i++)
                {
                    if (live[i].loadID == id)
                    {
                        return false;
                    }
                }

                return true;
            });
        }
    }
}
