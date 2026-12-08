namespace Cbo.Core.TournamentTopics;

public record TournamentTopicResponse
{
    public required Guid Id { get; set; }
    public required int PriorityIndex { get; set; }
    public required Guid TournamentId { get; set; }
    public required Guid TopicId { get; set; }
    public required string TopicTitle { get; set; }
    public required Guid TournamentParticipantId { get; set; }
    public required string ParticipantUsername { get; set; }
    /// <summary>Whether a round of this tournament has played the topic, which fixes it at its priority (ADR-0017).</summary>
    public required bool IsPlayedInTournament { get; set; }
}
