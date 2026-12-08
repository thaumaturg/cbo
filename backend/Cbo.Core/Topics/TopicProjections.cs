using System.Linq.Expressions;
using Cbo.Core.Domain;
using Cbo.Core.Tournaments;
using Cbo.Core.TournamentTopics;

namespace Cbo.Core.Topics;

/// <inheritdoc cref="TournamentProjections"/>
public static class TopicProjections
{
    /// <summary>
    /// Questions come ordered by number. Authors come with the owner first, then by username, case-insensitively.
    /// <see cref="TopicResponse.IsAuthor"/> and <see cref="TopicResponse.IsOwner"/> are the current user's flags.
    /// Tournaments, and the tournaments that lock the content, are only those the current user takes part in, newest
    /// first. <see cref="TopicResponse.IsContentLocked"/> follows <see cref="TopicRules.FindContentLockAsync"/>.
    /// </summary>
    public static Expression<Func<Topic, TopicResponse>> ToResponse(Guid currentUserId)
    {
        Expression<Func<TopicAuthor, TopicAuthorResponse>> toAuthorResponse = TopicAuthorProjections.ToResponse();
        Expression<Func<Question, QuestionResponse>> toQuestionResponse = QuestionProjections.ToResponse();
        Expression<Func<Tournament, TournamentResponse>> toTournamentResponse = TournamentProjections.ToResponse(currentUserId);
        Expression<Func<TopicAuthor, bool>> isOwnerRow = TopicOwnership.IsOwnerRowOf(currentUserId);
        Expression<Func<TournamentParticipant, bool>> isLockedParticipant = TournamentTopicLock.IsLockedParticipant();

        return t => new TopicResponse
        {
            Id = t.Id,
            Title = t.Title,
            Description = t.Description,
            IsPlayed = t.Rounds.Any(),
            IsContentLocked = t.Rounds.Any()
                || t.TournamentTopics.AsQueryable().Select(tt => tt.TournamentParticipant!).Any(isLockedParticipant),
            IsAuthor = t.TopicAuthors
                .Where(ta => ta.ApplicationUserId == currentUserId)
                .Select(ta => ta.IsAuthor)
                .FirstOrDefault(),
            IsOwner = t.TopicAuthors.AsQueryable().Any(isOwnerRow),
            Questions = t.Questions
                .AsQueryable()
                .OrderBy(q => q.QuestionNumber)
                .Select(toQuestionResponse)
                .ToList(),
            Authors = t.TopicAuthors
                .AsQueryable()
                .OrderByDescending(ta => ta.IsOwner)
                .ThenBy(ta => ta.ApplicationUser!.NormalizedUserName)
                .Select(toAuthorResponse)
                .ToList(),
            Tournaments = t.TournamentTopics
                .AsQueryable()
                .Select(tt => tt.Tournament!)
                .Where(tr => tr.TournamentParticipants.Any(tp => tp.ApplicationUserId == currentUserId))
                .OrderByDescending(tr => tr.CreatedAt)
                .ThenBy(tr => tr.Id)
                .Select(toTournamentResponse)
                .ToList(),
            LockingTournaments = t.TournamentTopics
                .AsQueryable()
                .Select(tt => tt.TournamentParticipant!)
                .Where(isLockedParticipant)
                .Select(tp => tp.Tournament!)
                .Where(tr => tr.TournamentParticipants.Any(tp => tp.ApplicationUserId == currentUserId))
                .OrderByDescending(tr => tr.CreatedAt)
                .ThenBy(tr => tr.Id)
                .Select(tr => new LockingTournamentResponse { Id = tr.Id, Title = tr.Title })
                .ToList(),
        };
    }

    /// <summary>
    /// A topics list row. <see cref="TopicListItemResponse.AuthorCount"/> counts only the rows credited as authors.
    /// <see cref="TopicListItemResponse.IsAuthor"/> and <see cref="TopicListItemResponse.IsOwner"/> are the current
    /// user's flags.
    /// </summary>
    public static Expression<Func<Topic, TopicListItemResponse>> ToListItemResponse(Guid currentUserId)
    {
        Expression<Func<TopicAuthor, bool>> isOwnerRow = TopicOwnership.IsOwnerRowOf(currentUserId);

        return t => new TopicListItemResponse
        {
            Id = t.Id,
            Title = t.Title,
            QuestionCount = t.Questions.Count,
            AuthorCount = t.TopicAuthors.Count(ta => ta.IsAuthor),
            IsAuthor = t.TopicAuthors
                .Where(ta => ta.ApplicationUserId == currentUserId)
                .Select(ta => ta.IsAuthor)
                .FirstOrDefault(),
            IsOwner = t.TopicAuthors.AsQueryable().Any(isOwnerRow),
            OwnerUsername = t.TopicAuthors
                .Where(ta => ta.IsOwner)
                .Select(ta => ta.ApplicationUser!.UserName)
                .FirstOrDefault() ?? string.Empty,
            IsPlayed = t.Rounds.Any(),
            CreatedAt = t.CreatedAt,
        };
    }
}
