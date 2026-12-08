using Cbo.Core.Cqrs;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Core.Tournaments;
using Cbo.Results;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.Participants;

/// <summary>
/// Removes a participant, with the topics they brought. If they were a player, the remaining players are renumbered.
/// Once the tournament has started, only an Organizer or Guest none of whose topics a round has played can be removed.
/// </summary>
public sealed class DeleteParticipantCommandHandler(
    CboDbContext dbContext,
    ITournamentAccessService tournamentAccessService) : CommandHandler<DeleteParticipantCommand>(dbContext)
{
    private const string ManageParticipantsForbiddenMessage = "You don't have permission to manage the participants of this tournament.";

    private readonly ITournamentAccessService _tournamentAccessService = tournamentAccessService;

    protected override async Task<Result> ExecuteAsync(DeleteParticipantCommand command, CancellationToken cancellationToken)
    {
        // Takes the tournament's row lock, as the round commands do, so no round can play one of the participant's topics while they are removed
        Result<Tournament> access = await _tournamentAccessService.LockTournamentWithAccessAsync(
            command.TournamentId, TournamentOperations.ManageParticipants, ManageParticipantsForbiddenMessage, cancellationToken);
        if (access.IsFailure)
            return access.Failure;

        TournamentParticipant? participant = await DbContext.TournamentParticipants
            .Include(tp => tp.ApplicationUser)
            .FirstOrDefaultAsync(tp => tp.Id == command.ParticipantId && tp.TournamentId == command.TournamentId, cancellationToken);
        if (participant is null)
            return ParticipantFailures.NotFound();

        if (participant.Role == TournamentParticipantRole.Creator)
            return Failure.Invalid("The tournament's creator can't be removed.");

        if (ParticipantRules.CheckCanChange(access.Value.CurrentStage, participant.Role) is Failure stageFailure)
            return stageFailure;

        bool hasPlayedTopic = await DbContext.TournamentTopics
            .Where(tt => tt.TournamentParticipantId == participant.Id)
            .AnyAsync(tt => DbContext.Rounds.Any(r => r.TopicId == tt.TopicId && r.Match!.TournamentId == command.TournamentId), cancellationToken);
        if (hasPlayedTopic)
            return ParticipantFailures.TopicPlayed(participant.ApplicationUser?.UserName ?? participant.Id.ToString());

        DbContext.TournamentParticipants.Remove(participant);

        if (participant.Role == TournamentParticipantRole.Player)
            await ParticipantRules.CompactPlayerSeedsAsync(DbContext, command.TournamentId, participant.Id, cancellationToken);

        return Result.Success();
    }

    protected override Failure? MapSaveFailure(DeleteParticipantCommand command, DbUpdateException exception)
    {
        // The participant's match history still references them (the tournament started meanwhile)
        if (PostgresConstraint.IsForeignKeyViolation(exception))
            return Failure.Conflict("This participant has already played in a match, so they can't be removed.");

        return null;
    }
}
