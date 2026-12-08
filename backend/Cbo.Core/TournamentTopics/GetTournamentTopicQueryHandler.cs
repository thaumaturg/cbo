using Cbo.Core.Accounts;
using Cbo.Core.Cqrs;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Core.Topics;
using Cbo.Core.Tournaments;
using Cbo.Results;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.TournamentTopics;

public sealed class GetTournamentTopicQueryHandler(
    CboDbContext dbContext,
    ITournamentAccessService tournamentAccessService,
    ICurrentUserService currentUserService) : IQueryHandler<GetTournamentTopicQuery, TopicResponse>
{
    private const string ReadForbiddenMessage = "You don't have permission to view this tournament.";
    private const string ViewTopicForbiddenMessage = "This topic can't be viewed until it's played in this tournament.";
    private const string NotFoundMessage = "Topic is not part of this tournament.";

    private readonly CboDbContext _dbContext = dbContext;
    private readonly ITournamentAccessService _tournamentAccessService = tournamentAccessService;
    private readonly ICurrentUserService _currentUserService = currentUserService;

    public async Task<Result<TopicResponse>> HandleAsync(GetTournamentTopicQuery query, CancellationToken cancellationToken)
    {
        Result<Tournament> access = await _tournamentAccessService.LoadTournamentWithAccessAsync(
            query.TournamentId, TournamentOperations.Read, ReadForbiddenMessage, cancellationToken);
        if (access.IsFailure)
            return access.Failure;

        Guid currentUserId = _currentUserService.GetRequiredCurrentUserId();
        bool canViewAllTopics = await _tournamentAccessService.HasAccessAsync(access.Value, TournamentOperations.ViewAllTopics);

        List<TournamentTopicListItemResponse> tournamentTopics = await _dbContext.TournamentTopics
            .Where(tt => tt.TournamentId == query.TournamentId && tt.TopicId == query.TopicId)
            .ToListItemsAsync(currentUserId, canViewAllTopics, cancellationToken);
        if (tournamentTopics.Count == 0)
            return Failure.NotFound(NotFoundMessage);
        if (!tournamentTopics[0].CanView)
            return Failure.Forbidden(ViewTopicForbiddenMessage);

        TopicResponse topic = await _dbContext.Topics
            .Where(t => t.Id == query.TopicId)
            .Select(TopicProjections.ToResponse(currentUserId))
            .FirstAsync(cancellationToken);

        // Its other tournaments would tell a player where it's coming up before it's played there
        topic.Tournaments = [];
        topic.LockingTournaments = [];
        return topic;
    }
}
