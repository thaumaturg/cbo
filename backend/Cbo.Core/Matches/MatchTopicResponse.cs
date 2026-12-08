namespace Cbo.Core.Matches;

/// <summary>A tournament topic as a round's topic picker lists it.</summary>
public record MatchTopicResponse
{
    public required int PriorityIndex { get; set; }
    public required Guid TopicId { get; set; }
    public required string TopicTitle { get; set; }
    public required string OwnerUsername { get; set; }

    /// <summary>The topic's authors other than its owner, A–Z.</summary>
    public required List<string> CoAuthorUsernames { get; set; }

    /// <summary>
    /// False when a round of another match of the tournament uses the topic, or when its owner or any of its authors
    /// plays in this match. This match's own rounds don't count: whether they make it unavailable depends on which
    /// round asks.
    /// </summary>
    public required bool IsAvailable { get; set; }
}
