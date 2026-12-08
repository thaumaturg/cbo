namespace Cbo.Core.Topics;

/// <summary>A tournament that locks a topic's content: a Locked participant brings the topic to it.</summary>
public record LockingTournamentResponse
{
    public required Guid Id { get; set; }
    public required string Title { get; set; }
}
