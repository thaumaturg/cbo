namespace Cbo.Core.Domain;

/// <summary>
/// Tournament settings a new tournament gets when the Creator leaves them out.
/// </summary>
public static class TournamentDefaults
{
    /// <summary>Tournament size of a new tournament.</summary>
    public const int TournamentSize = 12;

    /// <summary>Most topics each participant brings to a new tournament.</summary>
    public const int TopicsPerParticipantMax = 10;
}
