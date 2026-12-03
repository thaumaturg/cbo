using Cbo.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.TournamentTopics;

internal static class TournamentTopicListItems
{
    /// <summary>
    /// Lists the tournament topics in the order given. The current user can view a topic if they can view all of the
    /// tournament's topics, if a round of this tournament has played it, if a round has played it in any tournament
    /// they take part in, or if they own it. Otherwise its title and author count are left out. Its topic id stays, so
    /// a topic seen played in another tournament can be recognised.
    /// </summary>
    public static async Task<List<TournamentTopicListItemResponse>> ToListItemsAsync(
        this IQueryable<TournamentTopic> tournamentTopics,
        Guid currentUserId,
        bool canViewAllTopics,
        CancellationToken cancellationToken)
    {
        var rows = await tournamentTopics
            .Select(tt => new
            {
                tt.Id,
                tt.PriorityIndex,
                tt.TopicId,
                tt.TournamentParticipantId,
                ParticipantUsername = tt.TournamentParticipant!.ApplicationUser!.UserName ?? string.Empty,
                IsPlayedInTournament = tt.Topic!.Rounds.Any(r => r.Match!.TournamentId == tt.TournamentId),
                IsSeenPlayed = tt.Topic.Rounds.Any(r => r.Match!.Tournament!.TournamentParticipants.Any(tp => tp.ApplicationUserId == currentUserId)),
                IsOwner = tt.Topic.TopicAuthors.Any(ta => ta.ApplicationUserId == currentUserId && ta.IsOwner),
                tt.Topic.Title,
                AuthorCount = tt.Topic.TopicAuthors.Count,
            })
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row =>
        {
            bool canView = canViewAllTopics || row.IsPlayedInTournament || row.IsSeenPlayed || row.IsOwner;
            return new TournamentTopicListItemResponse
            {
                Id = row.Id,
                PriorityIndex = row.PriorityIndex,
                TopicId = row.TopicId,
                TournamentParticipantId = row.TournamentParticipantId,
                ParticipantUsername = row.ParticipantUsername,
                IsPlayedInTournament = row.IsPlayedInTournament,
                CanView = canView,
                TopicTitle = canView ? row.Title : null,
                AuthorCount = canView ? row.AuthorCount : null,
            };
        })];
    }
}
