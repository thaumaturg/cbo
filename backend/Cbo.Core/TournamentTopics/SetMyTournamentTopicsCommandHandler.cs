using System.Security.Claims;
using Cbo.Core.Accounts;
using Cbo.Core.Cqrs;
using Cbo.Core.Data;
using Cbo.Core.Data.Configuration;
using Cbo.Core.Domain;
using Cbo.Core.Topics;
using Cbo.Core.Tournaments;
using Cbo.Results;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.TournamentTopics;

public sealed class SetMyTournamentTopicsCommandHandler(
    CboDbContext dbContext,
    ITournamentAccessService tournamentAccessService,
    ICurrentUserService currentUserService,
    IAuthorizationService authorizationService) : CommandHandler<SetMyTournamentTopicsCommand>(dbContext)
{
    private const string BringTopicsForbiddenMessage = "You don't have permission to bring topics to this tournament.";

    private readonly ITournamentAccessService _tournamentAccessService = tournamentAccessService;
    private readonly ICurrentUserService _currentUserService = currentUserService;
    private readonly IAuthorizationService _authorizationService = authorizationService;

    protected override async Task<Result> ExecuteAsync(SetMyTournamentTopicsCommand command, CancellationToken cancellationToken)
    {
        Result<Tournament> access = await _tournamentAccessService.LoadTournamentWithAccessAsync(
            command.TournamentId, TournamentOperations.Read, BringTopicsForbiddenMessage, cancellationToken);
        if (access.IsFailure)
            return access.Failure;

        Tournament tournament = access.Value;
        TournamentParticipant participant = await GetCurrentParticipantAsync(command.TournamentId, cancellationToken);
        int topicsMax = tournament.TopicsMaxFor(participant.Role);

        // A role change or a lower maximum in the settings can leave a participant over their limit. They can still
        // remove and reorder what they have, so they can work their way down, but not take any more positions.
        int positionsAllowed = Math.Max(topicsMax, await GetPositionsUsedAsync(participant, cancellationToken));

        // The count is wrong for the list as a whole, not for one item, so it has no field error
        // The minimum is informational (ADR-0007), so a shorter list is fine
        if (command.Topics.Count > positionsAllowed)
            return Failure.Invalid($"Your role, {participant.Role}, lets you bring at most {topicsMax} topics.");

        List<FieldError> fieldErrors = await ValidateTopicsAsync(command.Topics, positionsAllowed, cancellationToken);
        if (fieldErrors.Count > 0)
            return Failure.Invalid(TournamentTopicFailures.InvalidMessage, fieldErrors);

        if (tournament.CurrentStage != TournamentStage.Preparations)
            return Failure.Conflict("Topics can only be changed during the Preparations stage.");

        await DbContext.TournamentTopics
            .Where(tt => tt.TournamentId == command.TournamentId && tt.TournamentParticipantId == participant.Id)
            .ExecuteDeleteAsync(cancellationToken);

        DbContext.TournamentTopics.AddRange(command.Topics.Select(topic => new TournamentTopic
        {
            PriorityIndex = topic.PriorityIndex,
            TournamentId = command.TournamentId,
            TopicId = topic.TopicId,
            TournamentParticipantId = participant.Id,
        }));

        return Result.Success();
    }

    protected override Failure? MapSaveFailure(SetMyTournamentTopicsCommand command, DbUpdateException exception)
    {
        // Lost a race with a simultaneous save of the same participant's tournament topics
        if (PostgresConstraint.IsUniqueViolation(exception, TournamentTopicConfiguration.TournamentParticipantIdPriorityIndexIndexName) ||
            PostgresConstraint.IsUniqueViolation(exception, TournamentTopicConfiguration.TournamentIdTopicIdIndexName))
            return Failure.Conflict("Your tournament topics were changed at the same time. Reload the page and try again.");

        return null;
    }

    /// <summary>
    /// Every priority index must be a position below the participant's allowed positions; empty slots between topics
    /// take positions too. Every topic must exist and be one the current user owns.
    /// <see cref="TournamentTopicListValidator"/> has already ruled out negative positions and anything listed twice.
    /// </summary>
    private async Task<List<FieldError>> ValidateTopicsAsync(
        IReadOnlyList<BroughtTopic> topics, int positionsAllowed, CancellationToken cancellationToken)
    {
        List<Guid> topicIds = topics.Select(t => t.TopicId).Distinct().ToList();
        Dictionary<Guid, Topic> topicsById = await DbContext.Topics
            .AsNoTracking()
            .Where(t => topicIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, cancellationToken);

        List<FieldError> fieldErrors = [];
        ClaimsPrincipal user = _currentUserService.GetRequiredCurrentUser();

        for (int i = 0; i < topics.Count; i++)
        {
            if (topics[i].PriorityIndex >= positionsAllowed)
            {
                fieldErrors.Add(new FieldError(
                    $"[{i}].priorityIndex", $"The priority position must be between 1 and {positionsAllowed}."));
            }

            string topicField = $"[{i}].topicId";

            if (!topicsById.TryGetValue(topics[i].TopicId, out Topic? topic))
            {
                fieldErrors.Add(new FieldError(topicField, "This topic doesn't exist."));
                continue;
            }

            AuthorizationResult authResult = await _authorizationService.AuthorizeAsync(user, topic, TopicOperations.Read);
            if (!authResult.Succeeded)
                fieldErrors.Add(new FieldError(topicField, "You can only bring topics you own."));
        }

        return fieldErrors;
    }

    /// <summary>
    /// The priority positions the participant's saved tournament topics take, up to the last one: 0 when they bring none.
    /// </summary>
    private async Task<int> GetPositionsUsedAsync(TournamentParticipant participant, CancellationToken cancellationToken)
    {
        int? lastPriorityIndex = await DbContext.TournamentTopics
            .Where(tt => tt.TournamentParticipantId == participant.Id)
            .MaxAsync(tt => (int?)tt.PriorityIndex, cancellationToken);

        return lastPriorityIndex + 1 ?? 0;
    }

    /// <summary>
    /// Every user who passed a tournament permission check is a participant of it, so a missing participant is a bug.
    /// </summary>
    private async Task<TournamentParticipant> GetCurrentParticipantAsync(Guid tournamentId, CancellationToken cancellationToken)
    {
        Guid currentUserId = _currentUserService.GetRequiredCurrentUserId();

        return await DbContext.TournamentParticipants
            .AsNoTracking()
            .FirstOrDefaultAsync(tp => tp.ApplicationUserId == currentUserId && tp.TournamentId == tournamentId, cancellationToken)
            ?? throw new InvalidOperationException($"User {currentUserId} passed a permission check on tournament {tournamentId} but isn't a participant of it.");
    }
}
