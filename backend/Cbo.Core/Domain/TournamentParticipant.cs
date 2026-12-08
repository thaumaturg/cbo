namespace Cbo.Core.Domain;

public class TournamentParticipant : IAuditable
{
    public Guid Id { get; set; }
    public required TournamentParticipantRole Role { get; set; }
    public int? Seed { get; set; }
    public int? ScoreSum { get; set; }
    public int? PositiveScoreSum { get; set; }
    public decimal? PointsSum { get; set; }

    /// <summary>A player's Qualification place, fixed when the Playoff starts. Null before then.</summary>
    public int? QualificationPlace { get; set; }

    /// <summary>Whether the Creator has let the participant change their tournament topics, see Unlock topics in the glossary.</summary>
    public bool TopicsUnlocked { get; set; }

    public Guid TournamentId { get; set; }
    public required Guid ApplicationUserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // Navigation properties
    public Tournament? Tournament { get; set; }
    public ApplicationUser? ApplicationUser { get; set; }
    public ICollection<MatchParticipant> MatchParticipants { get; set; } = [];
    public ICollection<TournamentTopic> TournamentTopics { get; set; } = [];
}
