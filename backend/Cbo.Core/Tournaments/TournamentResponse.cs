using Cbo.Core.Domain;

namespace Cbo.Core.Tournaments;

public record TournamentResponse
{
    public required Guid Id { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public required string CurrentStage { get; set; }
    public required DateTime CreatedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    public required int TournamentSize { get; set; }

    /// <summary>The qualification matches, in match order, each listing the 1-based seeds that play in it.</summary>
    public required int[][] QualificationLayout { get; set; }

    public required int TopicsPerParticipantMax { get; set; }
    public required int TopicsPerParticipantMin { get; set; }
    public TournamentParticipantRole? CurrentUserRole { get; set; }
}
