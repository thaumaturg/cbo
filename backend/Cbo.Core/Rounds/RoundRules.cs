using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Core.Matches;
using Cbo.Core.TournamentTopics;
using Cbo.Results;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.Rounds;

/// <summary>
/// Round validation and answer building shared by the round command handlers. Reads only.
/// </summary>
internal static class RoundRules
{
    /// <summary>
    /// The round number is within the rounds of the match's kind. The request validators have already checked it is
    /// at least 1. Null when it is.
    /// </summary>
    public static Failure? CheckRoundNumber(MatchType type, int numberInMatch)
    {
        int rounds = type.RoundsToPlay();
        if (numberInMatch >= 1 && numberInMatch <= rounds)
            return null;

        return RoundFailures.InvalidField("numberInMatch", $"Round number must be between 1 and {rounds} for this match.");
    }

    /// <summary>
    /// Rounds are played in order: every round before this one is played. A deleted round leaves a gap, which is the
    /// only round that can be played until it is filled. Null when they are.
    /// </summary>
    public static Failure? CheckEarlierRoundsPlayed(IEnumerable<int> playedRoundNumbers, int numberInMatch)
    {
        HashSet<int> played = playedRoundNumbers.ToHashSet();
        for (int earlier = 1; earlier < numberInMatch; earlier++)
        {
            if (!played.Contains(earlier))
                return RoundFailures.EarlierRoundNotPlayed(numberInMatch, earlier);
        }

        return null;
    }

    /// <summary>The match's rounds can still be added, changed or deleted. Null when they can.</summary>
    public static Failure? CheckNotLocked(Match match, Tournament tournament) =>
        MatchLock.ReasonFor(match.Type, match.ConfirmedAt, tournament.CurrentStage) is MatchLockReason reason
            ? RoundFailures.MatchLocked(reason)
            : null;

    /// <summary>
    /// Checks the parts of the round that need the database: the topic, which no other round of the tournament may
    /// play, whose owner and authors may not play in the match, and whose participant must be Locked when the round
    /// takes it up, and the questions and participants the answers are about. <paramref name="changedRound"/> is the
    /// round being changed, whose own topic doesn't count as played, though its match's players still can't have
    /// written it, and which keeps that topic even once its participant is unlocked; null for a new round. All of it is
    /// <see cref="FailureKind.Invalid"/>. The request validators have already checked what the body shows on its own. On success returns the round topic's questions by id, tracked, for
    /// <see cref="ToRoundAnswers"/>.
    /// </summary>
    public static async Task<Result<Dictionary<Guid, Question>>> ValidateAsync(
        CboDbContext dbContext,
        Match match,
        Guid topicId,
        IReadOnlyList<GivenAnswer> answers,
        Round? changedRound,
        CancellationToken cancellationToken)
    {
        Topic? topic = await dbContext.Topics
            .Include(t => t.Questions)
            .FirstOrDefaultAsync(t => t.Id == topicId, cancellationToken);
        if (topic is null)
            return RoundFailures.InvalidField("topicId", "Topic not found.");

        var bringer = await dbContext.TournamentTopics
            .Where(tt => tt.TournamentId == match.TournamentId && tt.TopicId == topicId)
            .Select(tt => new
            {
                tt.TournamentParticipant!.ApplicationUser!.UserName,
                tt.TournamentParticipant.TopicsUnlocked,
                tt.TournamentParticipant.Tournament!.CurrentStage,
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (bringer is null)
            return RoundFailures.InvalidField("topicId", "This topic is not part of this tournament.");

        // Not !IsLocked: this runs before the match's lock check, and an Ended tournament keeps its unlocks, so a round
        // saved there must still fail as locked rather than for an unlocked participant
        bool isNewTopic = changedRound is null || changedRound.TopicId != topicId;
        if (isNewTopic && TournamentTopicLock.IsUnlocked(bringer.CurrentStage, bringer.TopicsUnlocked))
            return RoundFailures.InvalidField("topicId", $"{bringer.UserName}'s topics are unlocked, so they can't be played until they're locked again.");

        Guid? roundId = changedRound?.Id;
        bool isPlayedElsewhere = await dbContext.Rounds
            .AnyAsync(r => r.TopicId == topicId && r.Match!.TournamentId == match.TournamentId && r.Id != roundId, cancellationToken);
        if (isPlayedElsewhere)
            return RoundFailures.InvalidField("topicId", "This topic is already played in this tournament.");

        bool isWrittenByAPlayer = await dbContext.TopicAuthors
            .AnyAsync(ta => ta.TopicId == topicId && (ta.IsOwner || ta.IsAuthor)
                && dbContext.MatchParticipants.Any(mp => mp.MatchId == match.Id && mp.TournamentParticipant!.ApplicationUserId == ta.ApplicationUserId),
                cancellationToken);
        if (isWrittenByAPlayer)
            return RoundFailures.InvalidField("topicId", "This topic's owner or one of its authors plays in this match.");

        Dictionary<Guid, Question> questionsById = topic.Questions.ToDictionary(q => q.Id);
        GivenAnswer? foreignQuestionAnswer = answers.FirstOrDefault(a => !questionsById.ContainsKey(a.QuestionId));
        if (foreignQuestionAnswer is not null)
            return RoundFailures.InvalidField("answers", $"Question {foreignQuestionAnswer.QuestionId} is not part of the round's topic.");

        HashSet<Guid> matchParticipantIds = match.MatchParticipants.Select(mp => mp.Id).ToHashSet();
        GivenAnswer? foreignParticipantAnswer = answers.FirstOrDefault(a => !matchParticipantIds.Contains(a.MatchParticipantId));
        if (foreignParticipantAnswer is not null)
            return RoundFailures.InvalidField("answers", $"Participant {foreignParticipantAnswer.MatchParticipantId} is not part of this match.");

        return questionsById;
    }

    /// <summary>
    /// Builds the round's answers. Each gets its tracked question, which the score recalculation reads.
    /// Requires every question id to be a key of <paramref name="questionsById"/>, as <see cref="ValidateAsync"/> ensures.
    /// </summary>
    public static List<RoundAnswer> ToRoundAnswers(
        IReadOnlyList<GivenAnswer> answers,
        Guid roundId,
        IReadOnlyDictionary<Guid, Question> questionsById) =>
        answers
            .Select(a => new RoundAnswer
            {
                IsAnswerAccepted = a.IsAnswerAccepted,
                OverrideCost = a.OverrideCost,
                RoundId = roundId,
                QuestionId = a.QuestionId,
                Question = questionsById[a.QuestionId],
                MatchParticipantId = a.MatchParticipantId,
            })
            .ToList();
}
