using Cbo.Core.Domain;
using Cbo.Core.Matches;
using Cbo.Core.Rounds;
using Cbo.Results;

namespace Cbo.UnitTests.Rounds;

public class RoundRulesTests
{
    [Theory]
    [InlineData(MatchType.Qualification)]
    [InlineData(MatchType.Playoff)]
    [InlineData(MatchType.Shootout)]
    [InlineData(MatchType.Final)]
    public void Every_round_up_to_the_last_of_the_match_kind_can_be_played(MatchType type)
    {
        Assert.Null(RoundRules.CheckRoundNumber(type, 1));
        Assert.Null(RoundRules.CheckRoundNumber(type, type.RoundsToPlay()));
    }

    [Theory]
    [InlineData(MatchType.Qualification)]
    [InlineData(MatchType.Playoff)]
    [InlineData(MatchType.Shootout)]
    [InlineData(MatchType.Final)]
    public void A_round_after_the_last_of_the_match_kind_is_out_of_range(MatchType type)
    {
        int rounds = type.RoundsToPlay();

        Failure? failure = RoundRules.CheckRoundNumber(type, rounds + 1);

        Assert.NotNull(failure);
        Assert.Equal(FailureKind.Invalid, failure.Kind);
        FieldError error = Assert.Single(failure.FieldErrors);
        Assert.Equal("numberInMatch", error.Field);
        Assert.Equal($"Round number must be between 1 and {rounds} for this match.", error.Message);
    }

    [Theory]
    [InlineData(new int[0], 1)]
    [InlineData(new[] { 1, 2 }, 3)]
    [InlineData(new[] { 1, 3, 4 }, 2)]
    public void A_round_whose_earlier_rounds_are_all_played_can_be_played(int[] played, int numberInMatch)
    {
        Assert.Null(RoundRules.CheckEarlierRoundsPlayed(played, numberInMatch));
    }

    [Theory]
    [InlineData(new int[0], 2, 1)]
    [InlineData(new[] { 1 }, 3, 2)]
    [InlineData(new[] { 1, 3 }, 4, 2)]
    public void A_round_cant_be_played_before_an_earlier_one(int[] played, int numberInMatch, int firstUnplayed)
    {
        Failure? failure = RoundRules.CheckEarlierRoundsPlayed(played, numberInMatch);

        Assert.NotNull(failure);
        Assert.Equal(FailureKind.Conflict, failure.Kind);
        Assert.Equal($"Round {numberInMatch} can't be played before round {firstUnplayed}. Rounds are played in order.", failure.Message);
    }
}
