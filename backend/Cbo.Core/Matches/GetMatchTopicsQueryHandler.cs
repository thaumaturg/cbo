using Cbo.Core.Cqrs;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Core.Participants;
using Cbo.Core.Tournaments;
using Cbo.Results;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.Matches;

public sealed class GetMatchTopicsQueryHandler(
    CboDbContext dbContext,
    ITournamentAccessService tournamentAccessService) : IQueryHandler<GetMatchTopicsQuery, List<MatchTopicResponse>>
{
    private const string ViewAllTopicsForbiddenMessage = "You don't have permission to view all topics of this tournament.";

    private readonly CboDbContext _dbContext = dbContext;
    private readonly ITournamentAccessService _tournamentAccessService = tournamentAccessService;

    public async Task<Result<List<MatchTopicResponse>>> HandleAsync(GetMatchTopicsQuery query, CancellationToken cancellationToken)
    {
        Result<Tournament> access = await _tournamentAccessService.LoadTournamentWithAccessAsync(
            query.TournamentId, TournamentOperations.ViewAllTopics, ViewAllTopicsForbiddenMessage, cancellationToken);
        if (access.IsFailure)
            return access.Failure;

        bool matchExists = await _dbContext.Matches
            .AnyAsync(m => m.Id == query.MatchId && m.TournamentId == query.TournamentId, cancellationToken);
        if (!matchExists)
            return MatchFailures.MatchNotFound();

        IQueryable<Guid> matchPlayerUserIds = _dbContext.MatchParticipants
            .Where(mp => mp.MatchId == query.MatchId)
            .Select(mp => mp.TournamentParticipant!.ApplicationUserId);

        // As RoundRules, with ParticipantTopicsLock.IsUnlocked and the stage already loaded
        bool locksApply = ParticipantTopicsLock.AppliesIn(access.Value.CurrentStage);

        return await _dbContext.TournamentTopics
            .Where(tt => tt.TournamentId == query.TournamentId)
            .OrderBy(tt => tt.PriorityIndex)
            .ThenBy(tt => tt.TournamentParticipant!.ApplicationUser!.UserName)
            .Select(tt => new MatchTopicResponse
            {
                PriorityIndex = tt.PriorityIndex,
                TopicId = tt.TopicId,
                TopicTitle = tt.Topic!.Title,
                OwnerUsername = tt.TournamentParticipant!.ApplicationUser!.UserName ?? string.Empty,
                CoAuthorUsernames = tt.Topic.TopicAuthors
                    .Where(ta => !ta.IsOwner)
                    .Select(ta => ta.ApplicationUser!.UserName ?? string.Empty)
                    .OrderBy(username => username)
                    .ToList(),
                IsAvailable =
                    !_dbContext.Rounds.Any(r =>
                        r.TopicId == tt.TopicId && r.Match!.TournamentId == query.TournamentId && r.MatchId != query.MatchId)
                    && !tt.Topic.TopicAuthors.Any(ta => (ta.IsOwner || ta.IsAuthor) && matchPlayerUserIds.Contains(ta.ApplicationUserId))
                    && (!(locksApply && tt.TournamentParticipant!.TopicsUnlocked)
                        || _dbContext.Rounds.Any(r => r.TopicId == tt.TopicId && r.MatchId == query.MatchId)),
                IsPlayedInTournament = tt.Topic.Rounds.Any(r => r.Match!.TournamentId == query.TournamentId),
                IsOwnerUnlocked = locksApply && tt.TournamentParticipant!.TopicsUnlocked,
            })
            .ToListAsync(cancellationToken);
    }
}
