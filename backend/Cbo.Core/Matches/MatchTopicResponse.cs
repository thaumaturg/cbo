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
    /// False when a round of another match of the tournament uses the topic, when its owner or any of its authors
    /// plays in this match, or when the participant who brings it is unlocked and no round of this match uses it.
    /// This match's own rounds don't make it unavailable: whether they do depends on which round asks.
    /// </summary>
    public required bool IsAvailable { get; set; }

    /// <summary>
    /// Whether the Creator has let the participant who brings the topic Unlock topics, so a round can't take it up
    /// until they're locked again.
    /// </summary>
    public required bool IsOwnerUnlocked { get; set; }
}
