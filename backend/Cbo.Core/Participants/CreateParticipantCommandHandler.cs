using Cbo.Core.Cqrs;
using Cbo.Core.Data;
using Cbo.Core.Data.Configuration;
using Cbo.Core.Domain;
using Cbo.Core.Tournaments;
using Cbo.Results;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.Participants;

public sealed class CreateParticipantCommandHandler(
    CboDbContext dbContext,
    ITournamentAccessService tournamentAccessService,
    UserManager<ApplicationUser> userManager) : CommandHandler<CreateParticipantCommand, Guid>(dbContext)
{
    private const string ManageParticipantsForbiddenMessage = "You don't have permission to manage the participants of this tournament.";

    private readonly ITournamentAccessService _tournamentAccessService = tournamentAccessService;
    private readonly UserManager<ApplicationUser> _userManager = userManager;

    protected override async Task<Result<Guid>> ExecuteAsync(CreateParticipantCommand command, CancellationToken cancellationToken)
    {
        // Locked so that simultaneous adds count each other and can't overfill the tournament
        Result<Tournament> access = await _tournamentAccessService.LockTournamentWithAccessAsync(
            command.TournamentId, TournamentOperations.ManageParticipants, ManageParticipantsForbiddenMessage, cancellationToken);
        if (access.IsFailure)
            return access.Failure;

        Tournament tournament = access.Value;

        ApplicationUser? user = await _userManager.FindByNameAsync(command.Username);
        if (user is null)
            return ParticipantFailures.InvalidField("username", $"There's no account with the username '{command.Username}'.");

        if (ParticipantRules.CheckCanChange(tournament.CurrentStage, command.Role) is Failure stageFailure)
            return stageFailure;

        bool isAlreadyAParticipant = await DbContext.TournamentParticipants
            .AnyAsync(tp => tp.ApplicationUserId == user.Id && tp.TournamentId == command.TournamentId, cancellationToken);
        if (isAlreadyAParticipant)
            return ParticipantFailures.AlreadyAParticipant(command.Username);

        int participantsMax = tournament.TournamentSize * Limits.Tournaments.ParticipantsPerSizeMax;
        int participantCount = await DbContext.TournamentParticipants
            .CountAsync(tp => tp.TournamentId == command.TournamentId, cancellationToken);
        if (participantCount >= participantsMax)
            return ParticipantFailures.Full(tournament.TournamentSize, participantsMax);

        // Set here rather than by the database default, so the id is known before the save
        var participant = new TournamentParticipant
        {
            Id = Guid.CreateVersion7(),
            Role = command.Role,
            TournamentId = command.TournamentId,
            ApplicationUserId = user.Id,
        };

        if (command.Role == TournamentParticipantRole.Player)
            participant.Seed = await ParticipantRules.GetNextPlayerSeedAsync(DbContext, command.TournamentId, cancellationToken);

        DbContext.TournamentParticipants.Add(participant);

        return participant.Id;
    }

    protected override Failure? MapSaveFailure(CreateParticipantCommand command, DbUpdateException exception)
    {
        // Lost a race with a simultaneous add of the same user
        if (PostgresConstraint.IsUniqueViolation(exception, TournamentParticipantConfiguration.TournamentIdApplicationUserIdIndexName))
            return ParticipantFailures.AlreadyAParticipant(command.Username);

        return null;
    }
}
