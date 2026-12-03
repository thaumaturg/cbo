namespace Cbo.Core.TournamentTopics;

/// <summary>
/// A row of the tournament's brought topics. When <see cref="CanView"/> is false, the current user may only see who
/// brought the topic, which topic it is, at what priority, and whether it's played in this tournament, so its title
/// and author count are null.
/// </summary>
public record TournamentTopicListItemResponse
{
    public required Guid Id { get; set; }
    public required int PriorityIndex { get; set; }
    public required Guid TopicId { get; set; }
    public required Guid TournamentParticipantId { get; set; }
    public required string ParticipantUsername { get; set; }
    public required bool IsPlayedInTournament { get; set; }
    public required bool CanView { get; set; }
    public string? TopicTitle { get; set; }
    public int? AuthorCount { get; set; }
}
