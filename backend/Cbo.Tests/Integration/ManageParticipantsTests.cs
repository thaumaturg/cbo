using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Cbo.Core.Domain;

namespace Cbo.Tests.Integration;

public class ManageParticipantsTests(ApiFactory api)
{
    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    [Theory]
    [InlineData(TournamentParticipantRole.Organizer)]
    [InlineData(TournamentParticipantRole.Guest)]
    public async Task An_organizer_or_guest_can_be_added_once_the_tournament_has_started(TournamentParticipantRole role)
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        string username = (await TestTournament.CreateAccountsAsync(api, "late", 1)).Single();

        await TestTournament.Succeeded(await tournament.AddParticipantAsync(username, role));

        Assert.Contains(await tournament.ParticipantsAsync(), p => p.Username == username && p.Role == role);
    }

    [Fact]
    public async Task A_player_cant_be_added_once_the_tournament_has_started()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        string username = (await TestTournament.CreateAccountsAsync(api, "late", 1)).Single();

        HttpResponseMessage response = await tournament.AddParticipantAsync(username, TournamentParticipantRole.Player);

        Assert.Equal(
            "Players can only be added during the Preparations stage.",
            await TestTournament.FailedWith(HttpStatusCode.Conflict, response));
    }

    [Fact]
    public async Task A_tournament_takes_at_most_five_participants_per_player_of_its_size()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        int room = 12 * Limits.Tournaments.ParticipantsPerSizeMax - (await tournament.ParticipantsAsync()).Count;
        List<string> usernames = await TestTournament.CreateAccountsAsync(api, "guest", room + 1);

        foreach (string username in usernames.Take(room))
            await TestTournament.Succeeded(await tournament.AddParticipantAsync(username, TournamentParticipantRole.Guest));
        HttpResponseMessage response = await tournament.AddParticipantAsync(usernames[^1], TournamentParticipantRole.Organizer);

        Assert.Equal(
            "A tournament of 12 players can have at most 60 participants of all roles together, and this one is full.",
            await TestTournament.FailedWith(HttpStatusCode.Conflict, response));
        Assert.Equal(60, (await tournament.ParticipantsAsync()).Count);
    }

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
