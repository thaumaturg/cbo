namespace Cbo.Core.Domain;

public class Tournament : IAuditable
{
    public Guid Id { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public required TournamentStage CurrentStage { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public required TournamentFormat Format { get; set; }

    /// <summary>
    /// The qualification matches, in match order. Each lists the 1-based seeds that play in it, in seat order.
    /// </summary>
    public required int[][] QualificationLayout { get; set; }

    public required int TopicsPerParticipantMax { get; set; }
    public required int TopicsPerParticipantMin { get; set; }

    // Navigation properties
    public ICollection<TournamentParticipant> TournamentParticipants { get; set; } = [];
    public ICollection<TournamentTopic> TournamentTopics { get; set; } = [];
    public ICollection<Match> Matches { get; set; } = [];
}
