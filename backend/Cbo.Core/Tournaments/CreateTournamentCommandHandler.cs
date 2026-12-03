using Cbo.Core.Accounts;
using Cbo.Core.Cqrs;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Results;

namespace Cbo.Core.Tournaments;

public sealed class CreateTournamentCommandHandler(
    CboDbContext dbContext,
    ICurrentUserService currentUserService) : CommandHandler<CreateTournamentCommand, Guid>(dbContext)
{
    private readonly ICurrentUserService _currentUserService = currentUserService;

    protected override Task<Result<Guid>> ExecuteAsync(CreateTournamentCommand command, CancellationToken cancellationToken) =>
        Task.FromResult(CreateTournament(command));

    private Result<Guid> CreateTournament(CreateTournamentCommand command)
    {
        TournamentSettings settings = TournamentSettings.Resolve(
            command.Format,
            command.TopicsPerParticipantMax,
            command.TopicsPerParticipantMin);

        Guid creatorId = _currentUserService.GetRequiredCurrentUserId();

        // Set here rather than by the database default, so the id is known before the save
        var tournament = new Tournament
        {
            Id = Guid.CreateVersion7(),
            Title = command.Title,
            Description = command.Description,
            CurrentStage = TournamentStage.Preparations,
            Format = settings.Format,
            QualificationLayout = settings.Format.PresetLayout().ToQualificationLayout(),
            TopicsPerParticipantMax = settings.TopicsPerParticipantMax,
            TopicsPerParticipantMin = settings.TopicsPerParticipantMin,
        };

        tournament.TournamentParticipants.Add(new TournamentParticipant
        {
            Role = TournamentParticipantRole.Creator,
            PointsSum = null,
            ApplicationUserId = creatorId,
        });

        DbContext.Tournaments.Add(tournament);

        return tournament.Id;
    }
}
