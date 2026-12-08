using Cbo.Core.Cqrs;
using Cbo.Core.Data;
using Cbo.Core.Data.Configuration;
using Cbo.Core.Domain;
using Cbo.Core.Matches;
using Cbo.Core.TournamentTopics;
using Cbo.Results;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.Tournaments;

/// <summary>
/// Moves a tournament from Preparations to Qualifications and generates its qualification matches.
/// </summary>
public sealed class StartQualificationsCommandHandler(
    CboDbContext dbContext,
    ITournamentAccessService tournamentAccessService,
    IMatchGenerationService matchGenerationService) : CommandHandler<StartQualificationsCommand>(dbContext)
{
    private const string StartForbiddenMessage = "You don't have permission to start the qualifications of this tournament.";
    private const string AlreadyStartedMessage = "The tournament has already started. Only a tournament in the Preparations stage can start the qualifications.";
    private const string CantStartMessage = "The qualifications can't start until every problem is fixed.";
    private const string PlayersField = "players";
    private const string QualificationLayoutField = "qualificationLayout";
    private const string TopicsField = "topics";

    private readonly ITournamentAccessService _tournamentAccessService = tournamentAccessService;
    private readonly IMatchGenerationService _matchGenerationService = matchGenerationService;

    protected override async Task<Result> ExecuteAsync(StartQualificationsCommand command, CancellationToken cancellationToken)
    {
        Result<Tournament> access = await _tournamentAccessService.LockTournamentWithAccessAsync(
            command.TournamentId, TournamentOperations.ChangeStage, StartForbiddenMessage, cancellationToken);
        if (access.IsFailure)
            return access.Failure;

        Tournament tournament = access.Value;

        if (tournament.CurrentStage != TournamentStage.Preparations)
            return Failure.Conflict(AlreadyStartedMessage);

        List<TournamentParticipant> participants = await DbContext.TournamentParticipants
            .AsNoTracking()
            .Include(tp => tp.ApplicationUser)
            .Include(tp => tp.TournamentTopics)
            .Where(tp => tp.TournamentId == command.TournamentId)
            .ToListAsync(cancellationToken);

        List<TournamentParticipant> players = participants
            .Where(p => p.Role == TournamentParticipantRole.Player)
            .OrderBy(p => p.Seed ?? int.MaxValue)
            .ThenBy(p => p.Id)
            .ToList();

        int tournamentSize = tournament.TournamentSize;

        List<FieldError> problems =
        [
            .. PlayerCountProblems(players.Count, tournamentSize),
            .. QualificationLayoutProblems.Of(tournament.QualificationLayout, tournamentSize)
                .Select(problem => new FieldError(QualificationLayoutField, problem)),
            .. TopicCountProblems(tournament, participants),
        ];
        if (problems.Count > 0)
            return Failure.Conflict(CantStartMessage, problems);

        List<Match> matches = _matchGenerationService.GenerateQualificationMatches(tournament, players);
        DbContext.Matches.AddRange(matches);

        // Everyone starts Locked. Run now, but undone with the rest if the save fails
        await DbContext.TournamentParticipants
            .Where(tp => tp.TournamentId == command.TournamentId)
            .ExecuteUpdateAsync(s => s.SetProperty(tp => tp.TopicsUnlocked, false), cancellationToken);

        tournament.CurrentStage = TournamentStage.Qualifications;
        tournament.StartedAt = DateTime.UtcNow;

        return Result.Success();
    }

    protected override Failure? MapSaveFailure(StartQualificationsCommand command, DbUpdateException exception)
    {
        // Lost a race with a simultaneous Start Qualifications of the same tournament
        if (PostgresConstraint.IsUniqueViolation(exception, MatchConfiguration.TournamentIdNumberInTournamentIndexName))
            return Failure.Conflict(AlreadyStartedMessage);

        return null;
    }

    private static IEnumerable<FieldError> PlayerCountProblems(int playerCount, int tournamentSize)
    {
        if (playerCount != tournamentSize)
        {
            yield return new FieldError(
                PlayersField,
                $"The tournament needs exactly {tournamentSize} players to start the qualifications. It has {playerCount}.");
        }
    }

    /// <summary>
    /// No participant may have more topics than their role allows, reported by username. A role change or a lower
    /// maximum in the settings can leave someone over their limit until they remove topics.
    /// The minimum is informational (ADR-0007), so a player with fewer topics doesn't block Start Qualifications.
    /// </summary>
    private static IEnumerable<FieldError> TopicCountProblems(Tournament tournament, List<TournamentParticipant> participants)
    {
        foreach (TournamentParticipant participant in participants.OrderBy(p => p.ApplicationUser?.UserName, StringComparer.Ordinal))
        {
            int topicCount = participant.TournamentTopics.Count;
            int topicsMax = tournament.TopicsMaxFor(participant.Role);

            if (topicCount > topicsMax)
            {
                string name = participant.ApplicationUser?.UserName ?? participant.Id.ToString();
                yield return new FieldError(
                    TopicsField,
                    $"Participant '{name}' has {topicCount} topics, but their role, {participant.Role}, allows at most {topicsMax}.");
            }
        }
    }
}
