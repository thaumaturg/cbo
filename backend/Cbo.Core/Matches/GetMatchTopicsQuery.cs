using Cbo.Core.Cqrs;

namespace Cbo.Core.Matches;

/// <summary>
/// Every tournament topic, for a round of the match to pick from, each saying whether it is available to the match.
/// Ordered by priority, then by owner.
/// </summary>
public sealed record GetMatchTopicsQuery(Guid TournamentId, Guid MatchId) : IQuery<List<MatchTopicResponse>>;
