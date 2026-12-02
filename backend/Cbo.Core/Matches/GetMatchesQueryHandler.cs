using System.Linq.Expressions;
using Cbo.Core.Cqrs;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Core.Playoffs;
using Cbo.Core.Tournaments;
using Cbo.Results;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.Matches;

public sealed class GetMatchesQueryHandler(
    CboDbContext dbContext,
    ITournamentAccessService tournamentAccessService) : IQueryHandler<GetMatchesQuery, List<MatchResponse>>
{
    private const string ReadForbiddenMessage = "You don't have permission to view this tournament.";

    private readonly CboDbContext _dbContext = dbContext;
    private readonly ITournamentAccessService _tournamentAccessService = tournamentAccessService;

    public async Task<Result<List<MatchResponse>>> HandleAsync(GetMatchesQuery query, CancellationToken cancellationToken)
    {
        Result<Tournament> access = await _tournamentAccessService.LoadTournamentWithAccessAsync(
            query.TournamentId, TournamentOperations.Read, ReadForbiddenMessage, cancellationToken);
        if (access.IsFailure)
            return access.Failure;

        TournamentStage stage = access.Value.CurrentStage;

        Expression<Func<MatchParticipant, MatchParticipantResponse>> toParticipantResponse = MatchParticipantProjections.ToResponse();

        List<MatchResponse> matches = await _dbContext.Matches
            .Where(m => m.TournamentId == query.TournamentId)
            .OrderBy(m => m.NumberInTournament)
            .Select(m => new MatchResponse
            {
                Id = m.Id,
                NumberInTournament = m.NumberInTournament,
                NumberInStage = m.NumberInStage,
                CreatedOnStage = m.CreatedOnStage,
                Type = m.Type,
                TournamentId = m.TournamentId,
                ConfirmedAt = m.ConfirmedAt,
                IsLocked = MatchLock.IsLocked(m.Type, m.ConfirmedAt, stage),
                CanConfirm = MatchConfirmation.CanConfirm(stage, m.Type, m.ConfirmedAt),
                CanReopen = MatchConfirmation.CanReopen(stage, m.Type, m.ConfirmedAt),
                BracketPosition = m.BracketPosition,
                SettledMatchId = m.SettledMatchId,
                ShootoutNumber = m.ShootoutNumber,
                MatchParticipants = m.MatchParticipants
                    .AsQueryable()
                    .OrderBy(mp => mp.Id)
                    .Select(toParticipantResponse)
                    .ToList(),
                RoundsCount = m.Rounds.Count,
            })
            .ToListAsync(cancellationToken);

        PlayoffSeating seating = await PlayoffSeating.LoadAsync(_dbContext, access.Value, cancellationToken);
        foreach (MatchResponse match in matches)
            seating.Describe(match.Id, match.SettledMatchId, match.MatchParticipants);

        return matches;
    }
}
