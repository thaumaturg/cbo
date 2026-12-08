using System.Linq.Expressions;
using Cbo.Core.Domain;

namespace Cbo.Core.Topics;

/// <summary>Whether an account is a topic's Owner, see the glossary, in a form that translates to SQL.</summary>
public static class TopicOwnership
{
    /// <summary>
    /// Matches the author row that makes this account the topic's owner. Inside another expression, keep it in a
    /// local and apply it with <c>t.TopicAuthors.AsQueryable().Any(...)</c>.
    /// </summary>
    public static Expression<Func<TopicAuthor, bool>> IsOwnerRowOf(Guid userId) =>
        ta => ta.ApplicationUserId == userId && ta.IsOwner;
}
