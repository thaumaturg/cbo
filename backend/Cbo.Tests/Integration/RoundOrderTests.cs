using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Cbo.Core.Domain;
using Cbo.Core.Matches;

namespace Cbo.Tests.Integration;

public class RoundOrderTests(ApiFactory api)
{
    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    [Fact]
    public async Task A_round_cant_be_played_before_the_earlier_rounds()
    {
        TestTournament tournament = await InQualificationsAsync();
        MatchResponse match = (await tournament.MatchesAsync()).First(m => m.Type == MatchType.Qualification);

        string reason = await TestTournament.FailedWith(HttpStatusCode.Conflict, await tournament.AddRoundAsync(match.Id, 2));

        Assert.Equal("Round 2 can't be played before round 1. Rounds are played in order.", reason);
        Assert.Empty((await tournament.MatchAsync(match.Id)).Rounds);
    }

    [Fact]
    public async Task A_deleted_round_leaves_a_gap_that_is_played_again_before_any_later_round()
    {
        TestTournament tournament = await InQualificationsAsync();
        MatchResponse match = (await tournament.MatchesAsync()).First(m => m.Type == MatchType.Qualification);
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1));
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 2));
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 3));

        await TestTournament.Succeeded(await tournament.DeleteRoundAsync(match.Id, 2));

        string reason = await TestTournament.FailedWith(HttpStatusCode.Conflict, await tournament.AddRoundAsync(match.Id, 4));
        Assert.Equal("Round 4 can't be played before round 2. Rounds are played in order.", reason);

        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 2));
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 4));
        Assert.Equal([1, 2, 3, 4], (await tournament.MatchAsync(match.Id)).Rounds.Select(r => r.NumberInMatch));
    }

    private async Task<TestTournament> InQualificationsAsync()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        return tournament;
    }
}
