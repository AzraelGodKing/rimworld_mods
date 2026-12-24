using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace DeepColony
{
    /// <summary>
    /// Fail-open Living World consumer. No project reference — reflection only.
    /// Maps visible war news onto existing faction drift buffers.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class LivingWorldSoftCompat
    {
        private static FieldInfo kindField;
        private static FieldInfo seenField;
        private static FieldInfo factionAIdField;
        private static FieldInfo factionBIdField;

        static LivingWorldSoftCompat()
        {
            try
            {
                TryRegister();
            }
            catch (Exception e)
            {
                Log.Warning("[DeepColony] Living World soft-compat failed to register: " + e.Message);
            }
        }

        private static void TryRegister()
        {
            Type api = AccessTools.TypeByName("LivingWorld.LivingWorldCompatApi");
            if (api == null)
            {
                return;
            }

            MethodInfo register = AccessTools.DeclaredMethod(api, "Register");
            if (register == null)
            {
                return;
            }

            ParameterInfo[] pars = register.GetParameters();
            if (pars.Length != 1)
            {
                return;
            }

            Type handlerType = pars[0].ParameterType;
            ParameterInfo[] invokePars = handlerType.GetMethod("Invoke")?.GetParameters();
            Type worldEventType = invokePars != null && invokePars.Length == 1 ? invokePars[0].ParameterType : null;
            if (worldEventType == null)
            {
                return;
            }

            kindField = AccessTools.Field(worldEventType, "kind");
            seenField = AccessTools.Field(worldEventType, "seenByPlayer");
            factionAIdField = AccessTools.Field(worldEventType, "factionAId");
            factionBIdField = AccessTools.Field(worldEventType, "factionBId");
            if (kindField == null || seenField == null)
            {
                return;
            }

            MethodInfo onEvent = AccessTools.Method(typeof(LivingWorldSoftCompat), nameof(OnLivingWorldEvent));
            Delegate handler = Delegate.CreateDelegate(handlerType, onEvent);
            register.Invoke(null, new object[] { handler });
            Log.Message("[DeepColony] Registered Living World goodwill consumer (fail-open).");
        }

        // Must match LivingWorldCompatApi.Register(WorldEventHandler).
        private static void OnLivingWorldEvent(object ev)
        {
            try
            {
                HandleEvent(ev);
            }
            catch (Exception e)
            {
                Log.WarningOnce("[DeepColony] Living World event ignored (fail-open): " + e.Message, 0x5DC0DE03);
            }
        }

        private static void HandleEvent(object ev)
        {
            if (ev == null || !(seenField.GetValue(ev) is bool seen) || !seen)
            {
                return;
            }

            object kindObj = kindField.GetValue(ev);
            string kind = kindObj?.ToString() ?? string.Empty;
            if (kind != "DecisiveVictory" && kind != "Betrayal" && kind != "RefugeeFlight")
            {
                return;
            }

            int aId = ReadInt(factionAIdField, ev);
            int bId = ReadInt(factionBIdField, ev);
            Faction a = FactionEnvoyUtility.FindFaction(aId);
            Faction b = FactionEnvoyUtility.FindFaction(bId);

            if (kind == "DecisiveVictory")
            {
                ApplySharedEnemyBoost(winner: a, loser: b);
                ApplyAllySympathy(loser: b, magnitude: 1.5f, reason: FactionRepReason.LwVictory);
                return;
            }

            if (kind == "Betrayal")
            {
                if (IsFriendly(b))
                {
                    GameComp_DeepColony.Instance?.AddFactionDrift(a, -1.5f, FactionRepReason.LwBetrayal);
                    GameComp_DeepColony.Instance?.AddFactionDrift(b, 1f, FactionRepReason.LwBetrayal);
                }
                return;
            }

            if (kind == "RefugeeFlight")
            {
                ApplyAllySympathy(loser: a, magnitude: 1f, reason: FactionRepReason.LwRefugee);
            }
        }

        private static int ReadInt(FieldInfo field, object ev)
        {
            return field?.GetValue(ev) is int value ? value : -1;
        }

        private static void ApplySharedEnemyBoost(Faction winner, Faction loser)
        {
            if (winner == null || loser == null)
            {
                return;
            }
            if (loser.HostileTo(Faction.OfPlayer) && !winner.HostileTo(Faction.OfPlayer))
            {
                GameComp_DeepColony.Instance?.AddFactionDrift(winner, 1.25f, FactionRepReason.LwVictory);
            }
            else if (loser.HostileTo(Faction.OfPlayer))
            {
                GameComp_DeepColony.Instance?.AddFactionDrift(winner, 0.75f, FactionRepReason.LwVictory);
            }
        }

        private static void ApplyAllySympathy(Faction loser, float magnitude, FactionRepReason reason)
        {
            if (loser == null || loser.IsPlayer)
            {
                return;
            }
            if (IsFriendly(loser))
            {
                GameComp_DeepColony.Instance?.AddFactionDrift(loser, magnitude, reason);
            }
        }

        private static bool IsFriendly(Faction faction)
        {
            if (faction == null || faction.IsPlayer || faction.defeated)
            {
                return false;
            }
            return faction.PlayerRelationKind == FactionRelationKind.Ally
                || faction.GoodwillWith(Faction.OfPlayer) >= 50;
        }
    }
}
