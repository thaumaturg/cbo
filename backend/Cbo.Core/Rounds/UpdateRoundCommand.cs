using Cbo.Core.Cqrs;

namespace Cbo.Core.Rounds;

/// <summary>
/// Replaces the topic, scoring mode and answers of round <paramref name="RoundNumber"/>. <paramref name="NumberInMatch"/>
/// comes from the request body and must match the round.
/// </summary>
public sealed record UpdateRoundCommand(
    Guid TournamentId,
    Guid MatchId,
    int RoundNumber,
    int NumberInMatch,
    Guid TopicId,
    bool IsOverrideMode,
    IReadOnlyList<GivenAnswer> Answers) : ICommand;
