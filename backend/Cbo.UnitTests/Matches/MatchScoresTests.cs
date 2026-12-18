using System;
using System.Linq;
using Cbo.Core.Domain;
using Cbo.Core.Matches;

namespace Cbo.UnitTests.Matches;

public class MatchScoresTests
{
    /// <summary>A match in which, every round, Alice answers a 30 correctly and Bob gets a 10 wrong.</summary>
    private static Match Played(MatchType type, int rounds)
    {
        Match match = new()
        {
            Id = Guid.NewGuid(),
            NumberInTournament = 1,
            NumberInStage = 1,
            CreatedOnStage = TournamentStage.Qualifications,
            Type = type,
            TournamentId = Guid.NewGuid(),
        };
        MatchParticipant alice = Participant(match);
        MatchParticipant bob = Participant(match);
        match.MatchParticipants = [alice, bob];

        for (int number = 1; number <= rounds; number++)
        {
            Round round = new()
            { Id = Guid.NewGuid(), NumberInMatch = number, TopicId = Guid.NewGuid(), MatchId = match.Id };
            round.RoundAnswers = [Answer(round, alice, cost: 30, accepted: true), Answer(round, bob, cost: 10, accepted: false)];
            match.Rounds.Add(round);
        }

        return match;
    }

    private static MatchParticipant Participant(Match match) => new()
    {
        Id = Guid.NewGuid(),
        TournamentParticipantId = Guid.NewGuid(),
        MatchId = match.Id,
    };

    private static RoundAnswer Answer(Round round, MatchParticipant participant, int cost, bool accepted) => new()
    {
        RoundId = round.Id,
        QuestionId = Guid.NewGuid(),
        MatchParticipantId = participant.Id,
        IsAnswerAccepted = accepted,
        Question = new Question { QuestionNumber = 1, Cost = cost, Text = "Q", Answer = "A", TopicId = round.TopicId },
    };

    private static (MatchParticipant Alice, MatchParticipant Bob) Players(Match match) =>
        (match.MatchParticipants.First(), match.MatchParticipants.Last());

    private static void AssertScores(MatchParticipant participant, int score, int positiveScore, decimal? points)
    {
        Assert.Equal(score, participant.ScoreSum);
        Assert.Equal(positiveScore, participant.PositiveScoreSum);
        Assert.Equal(points, participant.PointsSum);
    }

    [Fact]
    public void A_finished_qualification_match_gets_scores_and_points()
    {
        int rounds = MatchType.Qualification.RoundsToPlay();
        Match match = Played(MatchType.Qualification, rounds);

        MatchScores.Recalculate(match);

        (MatchParticipant alice, MatchParticipant bob) = Players(match);
        AssertScores(alice, 30 * rounds, 30 * rounds, 4m);
        AssertScores(bob, -10 * rounds, 0, 2m);
    }

    [Fact]
    public void An_unfinished_qualification_match_gets_scores_but_no_points()
    {
        int playedRounds = MatchType.Qualification.RoundsToPlay() - 1;
        Match match = Played(MatchType.Qualification, playedRounds);
        foreach (MatchParticipant participant in match.MatchParticipants)
            participant.PointsSum = 3m;

        MatchScores.Recalculate(match);

        (MatchParticipant alice, MatchParticipant bob) = Players(match);
        AssertScores(alice, 30 * playedRounds, 30 * playedRounds, null);
        AssertScores(bob, -10 * playedRounds, 0, null);
    }

    /// <summary>A finished qualification match in which each participant, in order, ends on the given score.</summary>
    private static Match FinishedQualificationWithScores(int[] scores)
    {
        Match match = Played(MatchType.Qualification, MatchType.Qualification.RoundsToPlay());
        match.MatchParticipants = scores.Select(_ => Participant(match)).ToList();

        Round first = match.Rounds.First();
        first.RoundAnswers = match.MatchParticipants
            .Zip(scores, (participant, score) => new RoundAnswer
            {
                RoundId = first.Id,
                QuestionId = Guid.NewGuid(),
                MatchParticipantId = participant.Id,
                OverrideCost = score,
            })
            .ToList();
        foreach (Round round in match.Rounds.Skip(1))
            round.RoundAnswers = [];

        return match;
    }

    public static TheoryData<int[], decimal[]> PointsByScores => new()
    {
        // 2 players
        { [30, 10], [4m, 2m] },
        { [20, 20], [3m, 3m] },
        // 3 players
        { [30, 20, 10], [3m, 2m, 1m] },
        { [20, 20, 10], [2.5m, 2.5m, 1m] },
        { [30, 10, 10], [3m, 1.5m, 1.5m] },
        { [10, 10, 10], [2m, 2m, 2m] },
        // 4 players
        { [30, 20, 10, 0], [3m, 2m, 1m, 0m] },
        { [20, 20, 10, -10], [2.5m, 2.5m, 1m, 0m] },
        { [30, 10, 10, 0], [3m, 1.5m, 1.5m, 0m] },
        { [30, 10, -10, -10], [3m, 2m, 0.5m, 0.5m] },
        { [20, 20, 0, 0], [2.5m, 2.5m, 0.5m, 0.5m] },
        { [10, 10, 10, 0], [2m, 2m, 2m, 0m] },
        { [30, -10, -10, -10], [3m, 1m, 1m, 1m] },
        { [0, 0, 0, 0], [1.5m, 1.5m, 1.5m, 1.5m] },
        // Participants not in score order
        { [10, 30], [2m, 4m] },
        { [10, 30, 10], [1.5m, 3m, 1.5m] },
        { [10, 30, -10, 20], [1m, 3m, 0m, 2m] },
        { [10, 40, 40, 10], [0.5m, 2.5m, 2.5m, 0.5m] },
        { [-10, 20, 20, 20], [0m, 2m, 2m, 2m] },
    };

    [Theory]
    [MemberData(nameof(PointsByScores))]
    public void A_finished_qualification_match_gives_points_by_place_with_tied_players_sharing_their_places(
        int[] scores, decimal[] expectedPoints)
    {
        Match match = FinishedQualificationWithScores(scores);

        MatchScores.Recalculate(match);

        Assert.Equal(scores.Select(s => (int?)s), match.MatchParticipants.Select(p => p.ScoreSum));
        Assert.Equal(expectedPoints.Select(p => (decimal?)p), match.MatchParticipants.Select(p => p.PointsSum));
    }

    [Theory]
    [InlineData(MatchType.Playoff)]
    [InlineData(MatchType.Shootout)]
    [InlineData(MatchType.Final)]
    public void A_finished_playoff_match_shootout_or_final_gets_scores_but_never_points(MatchType type)
    {
        int rounds = type.RoundsToPlay();
        Match match = Played(type, rounds);
        foreach (MatchParticipant participant in match.MatchParticipants)
            participant.PointsSum = 3m;

        MatchScores.Recalculate(match);

        (MatchParticipant alice, MatchParticipant bob) = Players(match);
        AssertScores(alice, 30 * rounds, 30 * rounds, null);
        AssertScores(bob, -10 * rounds, 0, null);
    }
}
