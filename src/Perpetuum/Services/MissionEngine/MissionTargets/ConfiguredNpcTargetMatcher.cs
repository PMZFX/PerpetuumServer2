namespace Perpetuum.Services.MissionEngine.MissionTargets
{
    /// <summary>
    /// Matches persistent world NPCs configured as mission targets. A configured presence is a
    /// stronger, reusable allowlist than a single definition: content may deliberately place
    /// several visually distinct target definitions in one bounded training or encounter area.
    /// </summary>
    public static class ConfiguredNpcTargetMatcher
    {
        public static bool IsMatch(
            bool hasDefinition,
            int targetDefinition,
            bool hasPresence,
            int targetPresenceId,
            int npcDefinition,
            int npcPresenceId,
            bool positionMatches)
        {
            if (!positionMatches)
                return false;

            if (hasPresence)
                return targetPresenceId == npcPresenceId;

            return hasDefinition && targetDefinition == npcDefinition;
        }
    }
}
