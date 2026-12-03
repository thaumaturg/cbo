using System;
using System.Collections.Generic;
using System.Linq;
using Cbo.Core.Domain;
using Cbo.Core.Matches;

namespace Cbo.Tests.Matches;

public class QualificationMatchGenerationTests
{
    [Fact]
    public void Matches_follow_the_stored_qualification_layout_with_seed_1_as_the_first_player()
    {
        List<TournamentParticipant> playersBySeed = [.. Enumerable.Range(1, 4).Select(Player)];
        Tournament tournament = Tournament([[3, 1], [2, 4, 1], [4, 3, 2, 1]]);

        List<Match> matches = new MatchGenerationService().GenerateQualificationMatches(tournament, playersBySeed);

        Assert.Equal(
            [[3, 1], [2, 4, 1], [4, 3, 2, 1]],
            matches.Select(match => match.MatchParticipants.Select(mp => SeedOf(mp, playersBySeed)).ToArray()));
        Assert.Equal([1, 2, 3], matches.Select(match => match.NumberInTournament));
        Assert.Equal([1, 2, 3], matches.Select(match => match.NumberInStage));
        Assert.All(matches, match =>
        {
            Assert.Equal(MatchType.Qualification, match.Type);
            Assert.Equal(TournamentStage.Qualifications, match.CreatedOnStage);
            Assert.Equal(tournament.Id, match.TournamentId);
        });
    }

    [Fact]
    public void An_empty_qualification_layout_generates_no_matches()
    {
        List<Match> matches = new MatchGenerationService().GenerateQualificationMatches(Tournament([]), [Player(1), Player(2)]);

        Assert.Empty(matches);
    }

    private static Tournament Tournament(int[][] qualificationLayout) => new()
    {
        Id = Guid.NewGuid(),
        Title = "Spring cup",
        CurrentStage = TournamentStage.Preparations,
        Format = TournamentFormat.TwelveShort,
        QualificationLayout = qualificationLayout,
        TopicsPerParticipantMax = 10,
        TopicsPerParticipantMin = 0,
    };

    private static TournamentParticipant Player(int seed) => new()
    {
        Id = Guid.NewGuid(),
        Role = TournamentParticipantRole.Player,
        Seed = seed,
        TournamentId = Guid.Empty,
        ApplicationUserId = Guid.NewGuid(),
    };

    private static int SeedOf(MatchParticipant participant, List<TournamentParticipant> playersBySeed) =>
        playersBySeed.Single(player => player.Id == participant.TournamentParticipantId).Seed!.Value;
}
