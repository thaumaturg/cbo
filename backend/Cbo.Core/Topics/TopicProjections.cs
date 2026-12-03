using System.Linq.Expressions;
using Cbo.Core.Domain;
using Cbo.Core.Tournaments;

namespace Cbo.Core.Topics;

/// <inheritdoc cref="TournamentProjections"/>
public static class TopicProjections
{
    /// <summary>
    /// Questions come ordered by number. Authors come with the owner first, then by username, case-insensitively.
    /// <see cref="TopicResponse.IsAuthor"/> and <see cref="TopicResponse.IsOwner"/> are the current user's flags.
    /// </summary>
    public static Expression<Func<Topic, TopicResponse>> ToResponse(Guid currentUserId)
    {
        Expression<Func<TopicAuthor, TopicAuthorResponse>> toAuthorResponse = TopicAuthorProjections.ToResponse();
        Expression<Func<Question, QuestionResponse>> toQuestionResponse = QuestionProjections.ToResponse();

        return t => new TopicResponse
        {
            Id = t.Id,
            Title = t.Title,
            Description = t.Description,
            IsPlayed = t.Rounds.Any(),
            IsAuthor = t.TopicAuthors
                .Where(ta => ta.ApplicationUserId == currentUserId)
                .Select(ta => ta.IsAuthor)
                .FirstOrDefault(),
            IsOwner = t.TopicAuthors.Any(ta => ta.ApplicationUserId == currentUserId && ta.IsOwner),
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
        };
    }

    /// <summary>
    /// A topics list row. <see cref="TopicListItemResponse.AuthorCount"/> counts every topic author row, including an owner
    /// who isn't an author. <see cref="TopicListItemResponse.IsAuthor"/> and <see cref="TopicListItemResponse.IsOwner"/>
    /// are the current user's flags.
    /// </summary>
    public static Expression<Func<Topic, TopicListItemResponse>> ToListItemResponse(Guid currentUserId) =>
        t => new TopicListItemResponse
        {
            Id = t.Id,
            Title = t.Title,
            QuestionCount = t.Questions.Count,
            AuthorCount = t.TopicAuthors.Count,
            IsAuthor = t.TopicAuthors
                .Where(ta => ta.ApplicationUserId == currentUserId)
                .Select(ta => ta.IsAuthor)
                .FirstOrDefault(),
            IsOwner = t.TopicAuthors.Any(ta => ta.ApplicationUserId == currentUserId && ta.IsOwner),
            OwnerUsername = t.TopicAuthors
                .Where(ta => ta.IsOwner)
                .Select(ta => ta.ApplicationUser!.UserName)
                .FirstOrDefault() ?? string.Empty,
            IsPlayed = t.Rounds.Any(),
            CreatedAt = t.CreatedAt,
        };
}
