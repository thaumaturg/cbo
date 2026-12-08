using Cbo.Core.Domain;

namespace Cbo.Core.TournamentTopics;

/// <summary>How many priority positions a participant may fill with tournament topics, which depends on their role.</summary>
public static class TopicsMax
{
    /// <summary>The tournament's maximum number of topics per participant, times the role's multiplier.</summary>
    public static int TopicsMaxFor(this Tournament tournament, TournamentParticipantRole role) =>
        Limits.Tournaments.TopicsMaxMultiplierPerRole.TryGetValue(role, out int multiplier)
            ? tournament.TopicsPerParticipantMax * multiplier
            : throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown participant role.");
}
