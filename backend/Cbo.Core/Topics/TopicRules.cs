using System.Linq.Expressions;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Core.TournamentTopics;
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

    /// <summary>A Locked participant brings the topic to a tournament in Qualifications or Playoff.</summary>
    LockedInTournaments,
}

/// <summary>
/// Why a topic's content is locked. For <see cref="TopicLockReason.LockedInTournaments"/>,
/// <see cref="TournamentTitles"/> are all the locking tournaments, newest first. Only the owner changes or deletes a
/// topic, and only the owner brings it, so they take part in every one of them.
/// </summary>
public sealed record TopicLock(TopicLockReason Reason, IReadOnlyList<string> TournamentTitles)
{
    public static TopicLock Played { get; } = new(TopicLockReason.Played, []);
}

/// <summary>
/// Rules shared by the topic command handlers.
/// </summary>
internal static class TopicRules
{
    /// <summary>
    /// Why the topic's content is locked, or null when it can still change and the topic can be deleted. Played comes
    /// first, since it lasts.
    /// </summary>
    public static async Task<TopicLock?> FindContentLockAsync(CboDbContext dbContext, Guid topicId, CancellationToken cancellationToken)
    {
        if (await dbContext.Rounds.AnyAsync(r => r.TopicId == topicId, cancellationToken))
            return TopicLock.Played;

        Expression<Func<TournamentParticipant, bool>> isLocked = TournamentTopicLock.IsLockedParticipant();
        List<string> lockingTitles = await dbContext.TournamentTopics
            .Where(tt => tt.TopicId == topicId)
            .Select(tt => tt.TournamentParticipant!)
            .Where(isLocked)
            .Select(tp => tp.Tournament!)
            .OrderByDescending(tr => tr.CreatedAt)
            .ThenBy(tr => tr.Id)
            .Select(tr => tr.Title)
            .ToListAsync(cancellationToken);

        return lockingTitles.Count == 0 ? null : new TopicLock(TopicLockReason.LockedInTournaments, lockingTitles);
    }

    /// <summary>
    /// Counts the topics the account owns, the ones it manages rather than only authors.
    /// </summary>
    public static Task<int> CountOwnedAsync(CboDbContext dbContext, Guid userId, CancellationToken cancellationToken) =>
        dbContext.TopicAuthors.CountAsync(TopicOwnership.IsOwnerRowOf(userId), cancellationToken);
}
