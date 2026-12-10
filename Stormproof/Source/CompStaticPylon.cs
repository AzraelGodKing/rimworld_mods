using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.Sound;

namespace Stormproof
{
    public class CompProperties_StaticPylon : CompProperties
    {
        public float dischargeRadius = 6.9f;
        public int dischargeIntervalTicks = 180; // every 3 seconds
        public int stunTicks = 120;              // 2 second stun
        public float energyPerShock = 50f;       // Wd drained from capacitors per pawn zapped
        public float damagePerShock = 6f;        // burn damage dealt per zap

        public CompProperties_StaticPylon()
        {
            compClass = typeof(CompStaticPylon);
        }
    }

    public class CompStaticPylon : ThingComp
    {
        // Filled and emptied inside one TryDrainCapacitors call; nothing it calls
        // comes back into a pylon.
        private static readonly List<CompStormCapacitor> banks = new List<CompStormCapacitor>();

        private CompPowerTrader powerComp;
        private CompFlickable flickComp;

        public CompProperties_StaticPylon Props => (CompProperties_StaticPylon)props;

        public bool Active =>
            parent.Spawned &&
            !parent.Destroyed &&
            (flickComp == null || flickComp.SwitchIsOn) &&
            powerComp != null &&
            powerComp.PowerOn;

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            powerComp = parent.GetComp<CompPowerTrader>();
            flickComp = parent.GetComp<CompFlickable>();
        }

        private float CapacitorCharge
        {
            get
            {
                float sum = 0f;
                List<CompStormCapacitor> banks = StormproofRegistry.Capacitors.On(parent.Map);
                for (int i = 0; i < banks.Count; i++)
                {
                    if (banks[i].Net == powerComp.PowerNet)
                    {
                        sum += banks[i].StoredEnergy;
                    }
                }
                return sum;
            }
        }

        // Drains `amount` of stored strike energy from capacitor banks on our net.
        // Returns true only if the full amount was available; otherwise drains nothing.
        private bool TryDrainCapacitors(float amount)
        {
            if (amount <= 0f)
            {
                return true;
            }

            if (CapacitorCharge < amount)
            {
                return false;
            }

            // Fullest bank first; ties keep registry (thing id) order.
            banks.Clear();
            List<CompStormCapacitor> all = StormproofRegistry.Capacitors.On(parent.Map);
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Net == powerComp.PowerNet)
                {
                    banks.Add(all[i]);
                }
            }
            CapacitorOrder.SortFullestFirst(banks);
            float remaining = amount;
            for (int i = 0; i < banks.Count && remaining > 0f; i++)
            {
                remaining -= banks[i].DrainEnergy(remaining);
            }
            banks.Clear();
            return remaining <= 0.01f;
        }

        // Ticks are single-threaded, so one scratch list serves every pylon.
        private static readonly List<Pawn> TargetScratch = new List<Pawn>();

        public override void CompTick()
        {
            base.CompTick();
            if (!parent.IsHashIntervalTick(Props.dischargeIntervalTicks) || !Active)
            {
                return;
            }
            Map map = parent.Map;
            bool discharged = false;
            // Snapshot into a reused list: dealing lethal damage can despawn a
            // pawn and mutate the spawned-pawns list mid-iteration. Distance is
            // checked first because it is far cheaper than HostileTo.
            List<Pawn> targets = TargetScratch;
            targets.Clear();
            IReadOnlyList<Pawn> spawned = map.mapPawns.AllPawnsSpawned;
            IntVec3 center = parent.Position;
            float radiusSq = Props.dischargeRadius * Props.dischargeRadius;
            for (int i = 0; i < spawned.Count; i++)
            {
                Pawn p = spawned[i];
                if ((p.Position - center).LengthHorizontalSquared <= radiusSq &&
                    !p.Dead && !p.Downed && p.HostileTo(Faction.OfPlayer))
                {
                    targets.Add(p);
                }
            }
            for (int t = 0; t < targets.Count; t++)
            {
                Pawn pawn = targets[t];
                // Out of bottled lightning: stop mid-volley.
                if (!TryDrainCapacitors(Props.energyPerShock))
                {
                    break;
                }
                pawn.stances?.stunner?.StunFor(Props.stunTicks, parent, addBattleLog: false);
                if (Props.damagePerShock > 0f)
                {
                    pawn.TakeDamage(new DamageInfo(
                        DamageDefOf.Burn, Props.damagePerShock, 0.5f, -1f, parent));
                }
                PlayStrikeEffects(pawn, map);
                MapComponent_Stormproof.For(map)?.NotePylonZap();
                discharged = true;
            }
            if (discharged)
            {
                FleckMaker.ThrowLightningGlow(parent.DrawPos, map, 1.2f);
            }
        }

        private void PlayStrikeEffects(Pawn pawn, Map map)
        {
            if (StormproofVisuals.Enabled)
            {
                StormproofVisuals.AddArc(map, parent.DrawPos, pawn.DrawPos);
            }
            else
            {
                FleckMaker.ConnectingLine(
                    parent.DrawPos, pawn.DrawPos, FleckDefOf.LineEMP, map, 1.4f);
            }
            FleckMaker.ThrowMicroSparks(pawn.DrawPos, map);
            FleckMaker.ThrowLightningGlow(pawn.DrawPos, map, 0.6f);
            Effecter effecter = EffecterDefOf.DisabledByEMP.Spawn();
            map.effecterMaintainer.AddEffecterToMaintain(effecter, pawn, Props.stunTicks);
            SoundDefOf.EnergyShield_AbsorbDamage.PlayOneShot(new TargetInfo(pawn.Position, map));
        }

        public override string CompInspectStringExtra()
        {
            if (!Active)
            {
                return "Stormproof_OfflineNeedsPower".Translate();
            }
            float charge = CapacitorCharge;
            return charge >= Props.energyPerShock
                ? "Stormproof_StaticPylon_Armed".Translate(charge.ToString("F0"), Props.energyPerShock.ToString("F0"))
                : "Stormproof_StaticPylon_Standby".Translate();
        }
    }
}
