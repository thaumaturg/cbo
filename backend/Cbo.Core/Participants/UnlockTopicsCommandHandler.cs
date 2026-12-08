using Cbo.Core.Cqrs;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Core.Tournaments;
using Cbo.Core.TournamentTopics;
using Cbo.Results;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.Participants;

/// <summary>
/// Unlocks one participant's topics, as only the Creator can. Unlocking an unlocked participant changes nothing.
/// </summary>
public sealed class UnlockTopicsCommandHandler(
    CboDbContext dbContext,
    ITournamentAccessService tournamentAccessService) : CommandHandler<UnlockTopicsCommand>(dbContext)
{
    private const string ForbiddenMessage = "Only the tournament's creator can unlock a participant's topics.";

    private readonly ITournamentAccessService _tournamentAccessService = tournamentAccessService;

    protected override async Task<Result> ExecuteAsync(UnlockTopicsCommand command, CancellationToken cancellationToken)
    {
        // Takes the tournament's row lock, as the round commands do, so no round can pick one of the participant's topics while they're unlocked
        Result<Tournament> access = await _tournamentAccessService.LockTournamentWithAccessAsync(
            command.TournamentId, TournamentOperations.ManageParticipants, ForbiddenMessage, cancellationToken);
        if (access.IsFailure)
            return access.Failure;

        TournamentParticipant? participant = await DbContext.TournamentParticipants
            .FirstOrDefaultAsync(tp => tp.Id == command.ParticipantId && tp.TournamentId == command.TournamentId, cancellationToken);
        if (participant is null)
            return ParticipantFailures.NotFound();

        if (!ParticipantTopicsLock.AppliesIn(access.Value.CurrentStage))
            return ParticipantFailures.TopicLocksOutsideStages();

        participant.TopicsUnlocked = true;

        return Result.Success();
    }
}
