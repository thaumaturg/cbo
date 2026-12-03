using Cbo.Core.Accounts;
using Cbo.Core.Cqrs;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Core.Tournaments;
using Cbo.Results;

namespace Cbo.Core.TournamentTopics;

public sealed class GetAllTournamentTopicsQueryHandler(
    CboDbContext dbContext,
    ITournamentAccessService tournamentAccessService,
    ICurrentUserService currentUserService) : IQueryHandler<GetAllTournamentTopicsQuery, List<TournamentTopicListItemResponse>>
{
    private const string ReadForbiddenMessage = "You don't have permission to view this tournament.";

    private readonly CboDbContext _dbContext = dbContext;
    private readonly ITournamentAccessService _tournamentAccessService = tournamentAccessService;
    private readonly ICurrentUserService _currentUserService = currentUserService;

    public async Task<Result<List<TournamentTopicListItemResponse>>> HandleAsync(GetAllTournamentTopicsQuery query, CancellationToken cancellationToken)
    {
        Result<Tournament> access = await _tournamentAccessService.LoadTournamentWithAccessAsync(
            query.TournamentId, TournamentOperations.Read, ReadForbiddenMessage, cancellationToken);
        if (access.IsFailure)
            return access.Failure;

        bool canViewAllTopics = await _tournamentAccessService.HasAccessAsync(access.Value, TournamentOperations.ViewAllTopics);

        return await _dbContext.TournamentTopics
            .Where(tt => tt.TournamentId == query.TournamentId)
            .OrderBy(tt => tt.TournamentParticipant!.ApplicationUser!.NormalizedUserName)
            .ThenBy(tt => tt.PriorityIndex)
            .ToListItemsAsync(_currentUserService.GetRequiredCurrentUserId(), canViewAllTopics, cancellationToken);
    }
}
