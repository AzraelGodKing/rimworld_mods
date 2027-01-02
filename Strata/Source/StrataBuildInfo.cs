using AzraelCommon;

namespace Strata
{
    // Visible in Player.log so we can confirm which assembly RimWorld loaded.
    public static class StrataBuildInfo
    {
        public const string BuildStamp = "grand-stairs-v1";

        public static void LogStartup()
        {
            ModVersionLog.Write("[Strata]", extra: BuildStamp);
            StrataLog.Verbose("[Strata] Off-thread work: atmosphere="
                + (StrataMod.Settings?.OffThreadAtmosphereActive != false)
                + " workRelayBoard=" + (StrataMod.Settings?.OffThreadWorkRelayActive == true)
                + " (A1 buoyancy, A2 density, A3 overlay; rock plans use Parallel, cavern plans run inline;"
                + " work board packs grow cells on main, aggregates on worker).");
        }
    }
}
