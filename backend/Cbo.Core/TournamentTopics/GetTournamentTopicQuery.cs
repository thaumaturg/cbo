using Cbo.Core.Cqrs;
using Cbo.Core.Topics;

namespace Cbo.Core.TournamentTopics;

/// <summary>
/// A topic with its questions, if some participant brings it to the tournament and the current user can view it, see
/// <see cref="TournamentTopicListItemResponse.CanView"/>.
/// </summary>
public sealed record GetTournamentTopicQuery(Guid TournamentId, Guid TopicId) : IQuery<TopicResponse>;
