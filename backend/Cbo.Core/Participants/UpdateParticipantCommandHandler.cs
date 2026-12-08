using Cbo.Core.Cqrs;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Core.Tournaments;
using Cbo.Results;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.Participants;

/// <summary>
/// Changes a participant's role. A new player gets the next seed; a player who leaves the role loses their seed and
/// the remaining players are renumbered. Once the tournament has started, only an Organizer or Guest can change, and
/// only to the other of the two.
/// </summary>
public sealed class UpdateParticipantCommandHandler(
    CboDbContext dbContext,
    ITournamentAccessService tournamentAccessService) : CommandHandler<UpdateParticipantCommand>(dbContext)
{
    private const string ManageParticipantsForbiddenMessage = "You don't have permission to manage the participants of this tournament.";

    private readonly ITournamentAccessService _tournamentAccessService = tournamentAccessService;

    protected override async Task<Result> ExecuteAsync(UpdateParticipantCommand command, CancellationToken cancellationToken)
    {
        // Takes the tournament's row lock, so a role change can't slip in while Start Qualifications generates the matches
        Result<Tournament> access = await _tournamentAccessService.LockTournamentWithAccessAsync(
            command.TournamentId, TournamentOperations.ManageParticipants, ManageParticipantsForbiddenMessage, cancellationToken);
        if (access.IsFailure)
            return access.Failure;

        TournamentParticipant? participant = await DbContext.TournamentParticipants
            .FirstOrDefaultAsync(tp => tp.Id == command.ParticipantId && tp.TournamentId == command.TournamentId, cancellationToken);
        if (participant is null)
            return ParticipantFailures.NotFound();

        if (participant.Role == TournamentParticipantRole.Creator)
            return Failure.Invalid("The tournament's creator can't be given another role.");

        TournamentStage stage = access.Value.CurrentStage;
        Failure? stageFailure = ParticipantRules.CheckCanChange(stage, participant.Role) ?? ParticipantRules.CheckCanChange(stage, command.Role);
        if (stageFailure is not null)
            return stageFailure;

        bool becomesPlayer = command.Role == TournamentParticipantRole.Player && participant.Role != TournamentParticipantRole.Player;
        bool leavesPlayerRole = command.Role != TournamentParticipantRole.Player && participant.Role == TournamentParticipantRole.Player;

        if (becomesPlayer)
            participant.Seed = await ParticipantRules.GetNextPlayerSeedAsync(DbContext, command.TournamentId, cancellationToken);
        else if (command.Role != TournamentParticipantRole.Player)
            participant.Seed = null;

        participant.Role = command.Role;

        if (leavesPlayerRole)
            await ParticipantRules.CompactPlayerSeedsAsync(DbContext, command.TournamentId, participant.Id, cancellationToken);

        return Result.Success();
    }
}
