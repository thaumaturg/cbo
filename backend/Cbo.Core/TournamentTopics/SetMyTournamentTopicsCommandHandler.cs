using System.Linq.Expressions;
using Cbo.Core.Accounts;
using Cbo.Core.Cqrs;
using Cbo.Core.Data;
using Cbo.Core.Data.Configuration;
using Cbo.Core.Domain;
using Cbo.Core.Participants;
using Cbo.Core.Topics;
using Cbo.Core.Tournaments;
using Cbo.Results;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.TournamentTopics;

public sealed class SetMyTournamentTopicsCommandHandler(
    CboDbContext dbContext,
    ITournamentAccessService tournamentAccessService,
    ICurrentUserService currentUserService) : CommandHandler<SetMyTournamentTopicsCommand>(dbContext)
{
    private const string BringTopicsForbiddenMessage = "You don't have permission to bring topics to this tournament.";

    private readonly ITournamentAccessService _tournamentAccessService = tournamentAccessService;
    private readonly ICurrentUserService _currentUserService = currentUserService;

    protected override async Task<Result> ExecuteAsync(SetMyTournamentTopicsCommand command, CancellationToken cancellationToken)
    {
        // Takes the tournament's row lock, as the round commands do, so a round can't pick a topic while it's being moved or removed (ADR-0012)
        Result<Tournament> access = await _tournamentAccessService.LockTournamentWithAccessAsync(
            command.TournamentId, TournamentOperations.Read, BringTopicsForbiddenMessage, cancellationToken);
        if (access.IsFailure)
            return access.Failure;

        Tournament tournament = access.Value;
        TournamentParticipant participant = await GetCurrentParticipantAsync(command.TournamentId, cancellationToken);
        int topicsMax = tournament.TopicsMaxFor(participant.Role);
        List<SavedTopic> saved = await GetSavedTopicsAsync(participant, cancellationToken);

        // A role change or a lower maximum in the settings can leave a participant over their limit. They can still
        // remove and reorder what they have, so they can work their way down, but not take any more positions.
        int positionsUsed = PositionsUsed(saved);
        int positionsAllowed = Math.Max(topicsMax, positionsUsed);

        // The count is wrong for the list as a whole, not for one item, so it has no field error
        // The minimum is informational (ADR-0007), so a shorter list is fine
        if (command.Topics.Count > positionsAllowed)
            return Failure.Invalid($"Your role, {participant.Role}, lets you bring at most {topicsMax} topics.");

        List<FieldError> fieldErrors = await ValidateTopicsAsync(
            command.Topics, participant.ApplicationUserId, positionsAllowed, cancellationToken);
        if (fieldErrors.Count > 0)
            return Failure.Invalid(TournamentTopicFailures.InvalidMessage, fieldErrors);

        if (tournament.CurrentStage == TournamentStage.Ended)
            return Failure.Conflict("Topics can't be changed once the tournament has ended.");

        HashSet<BroughtTopic> requested = [.. command.Topics];
        HashSet<Guid> requestedTopicIds = [.. command.Topics.Select(t => t.TopicId)];

        // Checked before whether the participant is Locked, as unlocking wouldn't help
        if (saved.FirstOrDefault(s => s.IsPlayedInTournament && !requestedTopicIds.Contains(s.TopicId)) is SavedTopic removed)
            return Failure.Conflict($"\"{removed.Title}\" has been played in this tournament, so it can't be removed.");

        if (ParticipantTopicsLock.IsLocked(tournament.CurrentStage, participant.TopicsUnlocked) &&
            !OnlyAddsAfterTheLastTopic(saved, requested))
        {
            return Failure.Conflict(
                "Your topics are locked, so you can only add topics after your last one. Ask the tournament's creator to unlock them to change anything else.");
        }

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
        {
            return Failure.Conflict("Your tournament topics were changed at the same time. Reload the page and try again.");
        }

        return null;
    }

    /// <summary>
    /// Every priority index must be a position below the participant's allowed positions; empty slots between topics
    /// take positions too. Every topic must exist and be one the current user owns.
    /// <see cref="TournamentTopicListValidator"/> has already ruled out negative positions and anything listed twice.
    /// </summary>
    private async Task<List<FieldError>> ValidateTopicsAsync(
        IReadOnlyList<BroughtTopic> topics, Guid currentUserId, int positionsAllowed, CancellationToken cancellationToken)
    {
        List<Guid> topicIds = topics.Select(t => t.TopicId).Distinct().ToList();
        Expression<Func<TopicAuthor, bool>> isOwnerRow = TopicOwnership.IsOwnerRowOf(currentUserId);

        // Co-authors can read a topic too, but only its owner may bring it
        Dictionary<Guid, bool> currentUserOwnsByTopicId = await DbContext.Topics
            .Where(t => topicIds.Contains(t.Id))
            .Select(t => new
            {
                t.Id,
                IsOwned = t.TopicAuthors.AsQueryable().Any(isOwnerRow),
            })
            .ToDictionaryAsync(t => t.Id, t => t.IsOwned, cancellationToken);

        List<FieldError> fieldErrors = [];

        for (int i = 0; i < topics.Count; i++)
        {
            if (topics[i].PriorityIndex >= positionsAllowed)
            {
                fieldErrors.Add(new FieldError(
                    $"[{i}].priorityIndex", $"The priority position must be between 1 and {positionsAllowed}."));
            }

            string topicField = $"[{i}].topicId";

            if (!currentUserOwnsByTopicId.TryGetValue(topics[i].TopicId, out bool isOwned))
                fieldErrors.Add(new FieldError(topicField, "This topic doesn't exist."));
            else if (!isOwned)
                fieldErrors.Add(new FieldError(topicField, "You can only bring topics you own."));
        }

        return fieldErrors;
    }

    /// <summary>
    /// While Locked, a save must keep every saved tournament topic at its priority, and may only add topics at the
    /// positions straight after the last one, with no empty slot between them.
    /// </summary>
    private static bool OnlyAddsAfterTheLastTopic(List<SavedTopic> saved, HashSet<BroughtTopic> requested)
    {
        if (!saved.All(s => requested.Contains(s.AsBrought)))
            return false;

        HashSet<Guid> savedTopicIds = [.. saved.Select(s => s.TopicId)];
        List<int> addedPriorityIndexes = [.. requested.Where(t => !savedTopicIds.Contains(t.TopicId)).Select(t => t.PriorityIndex).Order()];

        return addedPriorityIndexes.SequenceEqual(Enumerable.Range(PositionsUsed(saved), addedPriorityIndexes.Count));
    }

    /// <summary>The priority positions the saved tournament topics take, up to the last one: 0 when there are none.</summary>
    private static int PositionsUsed(List<SavedTopic> saved) =>
        saved.Count == 0 ? 0 : saved.Max(s => s.PriorityIndex) + 1;

    private Task<List<SavedTopic>> GetSavedTopicsAsync(TournamentParticipant participant, CancellationToken cancellationToken) =>
        DbContext.TournamentTopics
            .Where(tt => tt.TournamentParticipantId == participant.Id)
            .Select(tt => new SavedTopic(
                tt.TopicId,
                tt.PriorityIndex,
                tt.Topic!.Title,
                tt.Topic.Rounds.Any(r => r.Match!.TournamentId == tt.TournamentId)))
            .ToListAsync(cancellationToken);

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

    /// <summary>A tournament topic the participant brings, as saved before this request.</summary>
    private sealed record SavedTopic(Guid TopicId, int PriorityIndex, string Title, bool IsPlayedInTournament)
    {
        public BroughtTopic AsBrought => new(TopicId, PriorityIndex);
    }
}
