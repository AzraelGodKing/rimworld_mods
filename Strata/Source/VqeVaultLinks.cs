using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Strata
{
    // Soft-compat for Vanilla Quests Expanded - Ancients vault ramps. The
    // surface ramp (CustomPortalEntry) keeps its vault in private fields
    // instead of vanilla's pocketMap/exit, so the level graph reads them here.
    //
    // Never call GetOtherMap() on a VQE entry: it generates a 150x150 vault
    // when none exists yet and destroys the vault when its exit is missing.
    //
    // Only vaults under a player home (the Sealed Vault start, or a site the
    // player settled) count as levels. Quest-site vaults stay single maps, like
    // other quest maps. Nothing is saved: links are read from the ramps.
    [StaticConstructorOnStartup]
    public static class VqeVaultLinks
    {
        private const string PackageId = "vanillaquestsexpanded.ancients";

        private static readonly Type entryType;
        private static readonly Type exitType;
        private static readonly FieldInfo destinationMapField;
        private static readonly FieldInfo destinationExitField;
        private static readonly FieldInfo portalEntryField;

        public static bool Loaded { get; }

        static VqeVaultLinks()
        {
            if (!ModsConfig.IsActive(PackageId))
            {
                return;
            }
            entryType = AccessTools.TypeByName("VanillaQuestsExpandedAncients.CustomPortalEntry");
            exitType = AccessTools.TypeByName("VanillaQuestsExpandedAncients.CustomPortalExit");
            destinationMapField = entryType == null ? null : AccessTools.Field(entryType, "destinationMap");
            destinationExitField = entryType == null ? null : AccessTools.Field(entryType, "destinationExit");
            portalEntryField = exitType == null ? null : AccessTools.Field(exitType, "portalEntry");
            Loaded = destinationMapField != null && destinationExitField != null && portalEntryField != null;
            if (!Loaded)
            {
                Log.Warning("[Strata] Vanilla Quests Expanded - Ancients is loaded but its vault ramps changed; vaults will not link as levels.");
            }
        }

        public static bool Active =>
            Loaded && StrataMod.Settings != null && StrataMod.Settings.vqeVaultLevelsEnabled;

        public static bool IsVaultPortal(MapPortal portal)
        {
            if (!Loaded || portal == null)
            {
                return false;
            }
            Type type = portal.GetType();
            return entryType.IsAssignableFrom(type) || exitType.IsAssignableFrom(type);
        }

        // True when the level graph should treat this ramp as a level link.
        public static bool CountsAsLevel(MapPortal portal)
        {
            if (!Active || !IsVaultPortal(portal))
            {
                return false;
            }
            MapPortal entry = EntryOf(portal);
            return entry != null && entry.Spawned && entry.Map != null && entry.Map.IsPlayerHome;
        }

        // The map across the ramp, or null while the vault is unopened or gone.
        public static Map OtherMap(MapPortal portal)
        {
            if (!IsVaultPortal(portal) || !portal.Spawned)
            {
                return null;
            }
            if (exitType.IsAssignableFrom(portal.GetType()))
            {
                MapPortal entry = EntryOf(portal);
                return entry != null && entry.Spawned && ExitOf(entry) == portal
                    && Find.Maps.Contains(entry.Map) ? entry.Map : null;
            }
            Map vault = destinationMapField.GetValue(portal) as Map;
            MapPortal exit = ExitOf(portal);
            return vault != null && exit != null && exit.Spawned && exit.Map == vault
                && Find.Maps.Contains(vault) ? vault : null;
        }

        // The ramp on the other side, linked both ways, or null.
        public static MapPortal Partner(MapPortal portal)
        {
            if (OtherMap(portal) == null)
            {
                return null;
            }
            return exitType.IsAssignableFrom(portal.GetType()) ? EntryOf(portal) : ExitOf(portal);
        }

        private static MapPortal EntryOf(MapPortal portal)
        {
            if (entryType.IsAssignableFrom(portal.GetType()))
            {
                return portal;
            }
            return portalEntryField.GetValue(portal) as MapPortal;
        }

        private static MapPortal ExitOf(MapPortal entry)
        {
            return destinationExitField.GetValue(entry) as MapPortal;
        }

        // Power tie through the ramp, driven from the vault side every tick
        // like Strata's own landings. Both ramps get CompPowerShaft and
        // CompVqeVaultPowerTie from Patches/VQEAncients_Vaults.xml. An end with
        // no live tie (setting off, vault gone) drops back to base load so it
        // never keeps feeding its grid from the last transfer.
        public static void MaintainPowerTie(MapPortal ramp)
        {
            CompPowerShaft self = ramp.GetComp<CompPowerShaft>();
            if (self == null)
            {
                return;
            }
            MapPortal partner = CountsAsLevel(ramp) ? Partner(ramp) : null;
            CompPowerShaft other = partner?.GetComp<CompPowerShaft>();
            if (other == null)
            {
                self.HoldIdle();
                return;
            }
            if (exitType.IsAssignableFrom(ramp.GetType()))
            {
                other.DriveTie(self);
            }
        }
    }

    // Ticks a vault ramp's power tie. Added by the XML patch.
    public class CompProperties_VqeVaultPowerTie : CompProperties
    {
        public CompProperties_VqeVaultPowerTie()
        {
            compClass = typeof(CompVqeVaultPowerTie);
        }
    }

    public class CompVqeVaultPowerTie : ThingComp
    {
        public override void CompTick()
        {
            if (!(parent is MapPortal ramp) || !ramp.Spawned)
            {
                return;
            }
            if (StrataFaultGuard.IsTripped(StrataFaultGuard.System.PowerShafts))
            {
                ramp.GetComp<CompPowerShaft>()?.HoldIdle();
                return;
            }
            try
            {
                VqeVaultLinks.MaintainPowerTie(ramp);
            }
            catch (Exception e)
            {
                StrataFaultGuard.Report(StrataFaultGuard.System.PowerShafts, "driving a VQE vault ramp power tie", e);
            }
        }
    }
}
