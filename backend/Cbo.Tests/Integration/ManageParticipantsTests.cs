using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Cbo.Core.Domain;

namespace Cbo.Tests.Integration;

public class ManageParticipantsTests(ApiFactory api)
{
    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    [Fact]
    public async Task A_guest_can_view_the_tournament_but_not_all_of_its_topics()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        string username = (await TestTournament.CreateAccountsAsync(api, "guest", 1)).Single();
        await TestTournament.Succeeded(await tournament.AddParticipantAsync(username, TournamentParticipantRole.Guest));
        HttpClient guest = TestTournament.ClientFor(api, username);

        await TestTournament.Succeeded(await guest.GetAsync($"/api/Tournaments/{tournament.Id}", TestContext.Current.CancellationToken));
        await TestTournament.FailedWith(
            HttpStatusCode.Forbidden,
            await guest.GetAsync($"/api/Tournaments/{tournament.Id}/topics/all", TestContext.Current.CancellationToken));
    }
}
