using System;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.Sound;

namespace Strata
{
    // VQE vault ramps don't override OnEntered and never set vanilla's
    // exit/entrance fields, so the base OnEntered can throw on them after the
    // pawn has already crossed. That error ends the EnterPortal job early and
    // drops the pawn's queued jobs. Swallow only that case, play the sound the
    // base method meant to play, then run the arrival hooks that Strata's own
    // stairs run, so a relayed pawn carries on with its errand.
    [HarmonyPatch(typeof(MapPortal), nameof(MapPortal.OnEntered))]
    public static class Patch_VqeVaultEntryArrival
    {
        public static Exception Finalizer(MapPortal __instance, Pawn pawn, Exception __exception)
        {
            return VqeVaultArrival.Finish(__instance, pawn, __exception, __instance?.exit == null);
        }
    }

    [HarmonyPatch(typeof(PocketMapExit), nameof(PocketMapExit.OnEntered))]
    public static class Patch_VqeVaultExitArrival
    {
        public static Exception Finalizer(PocketMapExit __instance, Pawn pawn, Exception __exception)
        {
            return VqeVaultArrival.Finish(__instance, pawn, __exception, __instance?.entrance == null);
        }
    }

    internal static class VqeVaultArrival
    {
        internal static Exception Finish(MapPortal portal, Pawn pawn, Exception exception, bool vanillaLinkMissing)
        {
            if (!VqeVaultLinks.IsVaultPortal(portal))
            {
                return exception;
            }
            if (exception != null)
            {
                if (!(exception is NullReferenceException) || !vanillaLinkMissing)
                {
                    return exception;
                }
                PlayTraverseSound(portal);
            }
            if (pawn != null && pawn.Spawned && VqeVaultLinks.CountsAsLevel(portal))
            {
                StrataPortalUtility.TransferHaulDesignation(portal, pawn);
                StrataPortalUtility.NotifyHaulArrival(pawn);
                DraftedPortalPathing.NotifyPortalArrival(pawn);
                PortalRelayChain.NotifyPortalArrival(pawn);
                MapComponent_RaidPursuit.NotifyPortalArrival(pawn, pawn.MapHeld);
            }
            return null;
        }

        private static void PlayTraverseSound(MapPortal portal)
        {
            SoundDef sound = portal.def.portal?.traverseSound;
            if (sound == null || Find.CurrentMap == null)
            {
                return;
            }
            if (Find.CurrentMap == portal.Map)
            {
                sound.PlayOneShot(portal);
                return;
            }
            MapPortal partner = VqeVaultLinks.Partner(portal);
            if (partner != null && Find.CurrentMap == partner.Map)
            {
                sound.PlayOneShot(partner);
            }
        }
    }
}
