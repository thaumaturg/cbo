using Cbo.Core.Cqrs;

namespace Cbo.Core.TournamentTopics;

/// <summary>
/// Every participant's topics in the tournament, grouped by participant in username order and ordered by priority.
/// Participants who can't view all of the tournament's topics get some of them without title, see
/// <see cref="TournamentTopicListItemResponse"/>.
/// </summary>
public sealed record GetAllTournamentTopicsQuery(Guid TournamentId) : IQuery<List<TournamentTopicListItemResponse>>;
