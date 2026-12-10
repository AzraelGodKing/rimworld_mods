using AzraelCommon;

namespace WaveSurvivalReforged
{
    // Read by the Azrael hub through the series-wide <Namespace>.<Namespace>BuildInfo.BuildStamp convention.
    public static class WaveSurvivalReforgedBuildInfo
    {
        public const string BuildStamp = "wsr2-cleanup";

        internal static void LogLoaded()
        {
            ModVersionLog.Write("[WaveSurvivalReforged]", extra: BuildStamp);
        }
    }
}
