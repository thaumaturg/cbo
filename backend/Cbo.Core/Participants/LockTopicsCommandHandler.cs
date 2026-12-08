using Cbo.Core.Accounts;
using Cbo.Core.Cqrs;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Core.Tournaments;
using Cbo.Core.TournamentTopics;
using Cbo.Results;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.Participants;

/// <summary>
/// Locks one participant's topics again, as the Creator or that participant can. Locking a Locked participant
/// changes nothing.
/// </summary>
public sealed class LockTopicsCommandHandler(
    CboDbContext dbContext,
    ITournamentAccessService tournamentAccessService,
    ICurrentUserService currentUserService) : CommandHandler<LockTopicsCommand>(dbContext)
{
    private const string ReadForbiddenMessage = "You don't have permission to view this tournament.";
    private const string ForbiddenMessage = "Only the tournament's creator or the participant themselves can lock their topics.";

    private readonly ITournamentAccessService _tournamentAccessService = tournamentAccessService;
    private readonly ICurrentUserService _currentUserService = currentUserService;

    protected override async Task<Result> ExecuteAsync(LockTopicsCommand command, CancellationToken cancellationToken)
    {
        // Takes the tournament's row lock, as the round commands and Unlock topics do, so they take turns
        Result<Tournament> access = await _tournamentAccessService.LockTournamentWithAccessAsync(
            command.TournamentId, TournamentOperations.Read, ReadForbiddenMessage, cancellationToken);
        if (access.IsFailure)
            return access.Failure;

        Tournament tournament = access.Value;

        TournamentParticipant? participant = await DbContext.TournamentParticipants
            .FirstOrDefaultAsync(tp => tp.Id == command.ParticipantId && tp.TournamentId == command.TournamentId, cancellationToken);
        if (participant is null)
            return ParticipantFailures.NotFound();

        bool isThemselves = participant.ApplicationUserId == _currentUserService.GetRequiredCurrentUserId();
        if (!isThemselves && !await _tournamentAccessService.HasAccessAsync(tournament, TournamentOperations.ManageParticipants))
            return Failure.Forbidden(ForbiddenMessage);

        if (!ParticipantTopicsLock.AppliesIn(tournament.CurrentStage))
            return ParticipantFailures.TopicLocksOutsideStages();

        participant.TopicsUnlocked = false;

        return Result.Success();
    }
}
