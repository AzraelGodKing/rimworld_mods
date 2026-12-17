using System.Collections.Generic;
using RimWorld;
using Verse;

namespace Stormproof
{
    public class CompProperties_StormCapacitor : CompProperties
    {
        public float storedEnergyMax = 3000f;   // Wd
        public float maxDischargeWatts = 2000f;

        public CompProperties_StormCapacitor()
        {
            compClass = typeof(CompStormCapacitor);
        }
    }

    internal static class CapacitorOrder
    {
        /// <summary>Clears <paramref name="into"/> and fills it with the map's banks on <paramref name="net"/>, in registry order.</summary>
        internal static void CollectOnNet(Map map, PowerNet net, List<CompStormCapacitor> into)
        {
            into.Clear();
            List<CompStormCapacitor> all = StormproofRegistry.Capacitors.On(map);
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Net == net)
                {
                    into.Add(all[i]);
                }
            }
        }

        // Stable insertion sort (lists are a handful of banks): fullest first,
        // equal charge keeps thing-id order, so every machine drains the same bank.
        internal static void SortFullestFirst(List<CompStormCapacitor> banks) =>
            Sort(banks, c => c.StoredEnergy);

        internal static void SortMostRoomFirst(List<CompStormCapacitor> banks) =>
            Sort(banks, c => c.AmountCanAccept);

        private static void Sort(List<CompStormCapacitor> banks, System.Func<CompStormCapacitor, float> key)
        {
            for (int i = 1; i < banks.Count; i++)
            {
                CompStormCapacitor item = banks[i];
                float k = key(item);
                int j = i - 1;
                while (j >= 0 && key(banks[j]) < k)
                {
                    banks[j + 1] = banks[j];
                    j--;
                }
                banks[j + 1] = item;
            }
        }
    }

    public class CompStormCapacitor : ThingComp
    {
        private const int UpdateIntervalTicks = 30;

        private CompPowerTrader powerComp;
        private float storedEnergy;

        public CompProperties_StormCapacitor Props => (CompProperties_StormCapacitor)props;

        public PowerNet Net => powerComp?.PowerNet;

        public float StoredEnergy => storedEnergy;

        public float AmountCanAccept =>
            parent.Spawned && !parent.Destroyed
                ? Props.storedEnergyMax - storedEnergy
                : 0f;

        public void AddEnergy(float amount)
        {
            storedEnergy = System.Math.Min(storedEnergy + amount, Props.storedEnergyMax);
        }

        // Removes up to `amount` from storage and returns how much was taken.
        public float DrainEnergy(float amount)
        {
            float taken = System.Math.Min(amount, storedEnergy);
            storedEnergy -= taken;
            return taken;
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            powerComp = parent.GetComp<CompPowerTrader>();
            StormproofRegistry.Capacitors.Add(this);
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            base.PostDeSpawn(map, mode);
            StormproofRegistry.Capacitors.Remove(this, map);
        }

        public override void CompTick()
        {
            base.CompTick();
            if (!parent.IsHashIntervalTick(UpdateIntervalTicks) || powerComp == null)
            {
                return;
            }
            // Drain what we produced since the last update.
            if (powerComp.PowerOutput > 0f)
            {
                storedEnergy -= powerComp.PowerOutput * CompPower.WattsToWattDaysPerTick * UpdateIntervalTicks;
                if (storedEnergy < 0f)
                {
                    storedEnergy = 0f;
                }
            }
            PowerNet net = powerComp.PowerNet;
            if (net == null || storedEnergy <= 0f)
            {
                powerComp.PowerOutput = 0f;
                return;
            }
            // Grid gain rate excluding our own contribution: only cover the
            // deficit, never feed the grid's batteries from the capacitor.
            float gainWatts = net.CurrentEnergyGainRate() / CompPower.WattsToWattDaysPerTick - powerComp.PowerOutput;
            float wanted = gainWatts < 0f ? System.Math.Min(-gainWatts, Props.maxDischargeWatts) : 0f;
            powerComp.PowerOutput = wanted;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref storedEnergy, "stormproof_capacitorEnergy", 0f);
        }

        public override string CompInspectStringExtra()
        {
            string s = "Stormproof_StormCapacitor_Stored".Translate(
                storedEnergy.ToString("F0"), Props.storedEnergyMax.ToString("F0"));
            if (powerComp != null && powerComp.PowerOutput > 0f)
            {
                s += "\n" + "Stormproof_StormCapacitor_Discharging".Translate(powerComp.PowerOutput.ToString("F0"));
            }
            return s;
        }
    }
}
