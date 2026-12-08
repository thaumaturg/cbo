using Cbo.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.Topics;

/// <summary>
/// Why a topic's content (its title, description and questions) can't change and it can't be deleted. Its owner can
/// still change its authors (ADR-0017).
/// </summary>
public enum TopicLockReason
{
    /// <summary>A round uses the topic, in any tournament.</summary>
    Played,
}

/// <summary>
/// Rules shared by the topic command handlers.
/// </summary>
internal static class TopicRules
{
    /// <summary>
    /// Why the topic's content is locked, or null when it can still change and the topic can be deleted.
    /// </summary>
    public static async Task<TopicLockReason?> LockReasonAsync(
        CboDbContext dbContext, Guid topicId, CancellationToken cancellationToken)
    {
        if (await dbContext.Rounds.AnyAsync(r => r.TopicId == topicId, cancellationToken))
            return TopicLockReason.Played;

        return null;
    }

    /// <summary>
    /// Counts the topics the account owns, the ones it manages rather than only authors.
    /// </summary>
    public static Task<int> CountOwnedAsync(CboDbContext dbContext, Guid userId, CancellationToken cancellationToken) =>
        dbContext.TopicAuthors.CountAsync(TopicOwnership.IsOwnerRowOf(userId), cancellationToken);
}
