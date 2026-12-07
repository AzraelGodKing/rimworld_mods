using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace LivingWorld
{
    // Tiles player caravans actually walked. That trail is "the road" —
    // letters, way-camps, and later hazards hang off it. Not a painted
    // world-path overlay.
    public class GameComponent_LivingWorldRoad : GameComponent
    {
        private List<int> roadTiles = new List<int>();
        private bool stretchLetterSent;
        // New road tiles ever walked. roadTiles is capped at 80, so its count stops
        // growing and cannot pace the way-camps (every 4th new tile) once full.
        private int tilesWalked = -1;
        private int lastHazardTick = -999999;

        public GameComponent_LivingWorldRoad(Game game)
        {
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref roadTiles, "lwRoadTiles", LookMode.Value);
            Scribe_Values.Look(ref stretchLetterSent, "lwRoadLetterSent", false);
            Scribe_Values.Look(ref lastHazardTick, "lwRoadHazardTick", -999999);
            Scribe_Values.Look(ref tilesWalked, "lwRoadTilesWalked", -1);
            roadTiles ??= new List<int>();
            if (tilesWalked < 0)
            {
                // Saves from before 1.0.1: the trail so far is the best count there is.
                tilesWalked = roadTiles.Count;
            }
        }

        public override void GameComponentTick()
        {
            // Offset half an hour so the road check never shares the world pulse tick.
            if ((Find.TickManager.TicksGame + 1250) % 2500 != 0)
            {
                return;
            }
            // Master switch: no trail, way-camps, letter or road-worn hediff while off.
            LivingWorldSettings settings = LivingWorldMod.Settings;
            if (settings == null || !settings.enabled)
            {
                return;
            }
            List<Caravan> caravans = Find.WorldObjects.Caravans;
            HediffDef veteran = LivingWorldDefOf.LW_Hediff_RoadVeteran;
            for (int i = 0; i < caravans.Count; i++)
            {
                Caravan c = caravans[i];
                if (c == null || !c.IsPlayerControlled)
                {
                    continue;
                }
                int tile = c.Tile;
                if (!roadTiles.Contains(tile))
                {
                    roadTiles.Add(tile);
                    tilesWalked = System.Math.Max(tilesWalked, 0) + 1;
                    while (roadTiles.Count > 80)
                    {
                        roadTiles.RemoveAt(0);
                    }
                    if (tilesWalked % 4 == 0)
                    {
                        LivingWorldWayCamps.TryFoundOn(c.Tile);
                    }
                    if (!stretchLetterSent && roadTiles.Count >= 8)
                    {
                        stretchLetterSent = true;
                        Find.LetterStack.ReceiveLetter(
                            "LivingWorld_LetterLabel_RoadStretch".Translate(),
                            "LivingWorld_LetterText_RoadStretch".Translate(roadTiles.Count),
                            LetterDefOf.NeutralEvent);
                    }
                }
                if (roadTiles.Count >= 8)
                {
                    TryMarkVeterans(c, veteran);
                }
                LivingWorldRoadHazards.TryOn(c, this);
            }
        }

        public bool TryConsumeHazardCooldown(int minTicks)
        {
            int now = Find.TickManager.TicksGame;
            if (now - lastHazardTick < minTicks)
            {
                return false;
            }
            lastHazardTick = now;
            return true;
        }

        private static void TryMarkVeterans(Caravan caravan, HediffDef veteran)
        {
            List<Pawn> pawns = caravan.PawnsListForReading;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn?.health?.hediffSet == null || !pawn.IsColonist)
                {
                    continue;
                }
                if (pawn.health.hediffSet.GetFirstHediffOfDef(veteran) != null)
                {
                    continue;
                }
                if (!Rand.Chance(0.04f))
                {
                    continue;
                }
                pawn.health.AddHediff(veteran);
                Messages.Message("LivingWorld_RoadVeteran".Translate(pawn.LabelShortCap),
                    pawn, MessageTypeDefOf.PositiveEvent);
            }
        }

        public IReadOnlyList<int> Tiles => roadTiles;
    }
}
