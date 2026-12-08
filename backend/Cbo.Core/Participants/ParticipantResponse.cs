using Cbo.Core.Domain;

namespace Cbo.Core.Participants;

public record ParticipantResponse
{
    public required Guid Id { get; set; }
    public required string Username { get; set; }
    public required TournamentParticipantRole Role { get; set; }
    public int? Seed { get; set; }
    public int? ScoreSum { get; set; }
    public int? PositiveScoreSum { get; set; }
    public decimal? PointsSum { get; set; }
    public required int TopicsCount { get; set; }
    public required int PlayedTopicsCount { get; set; }
    /// <summary>Whether the participant is Locked, see the glossary. Never true outside Qualifications and Playoff.</summary>
    public required bool AreTopicsLocked { get; set; }
    public required Guid TournamentId { get; set; }
    public required Guid ApplicationUserId { get; set; }
}
