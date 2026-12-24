using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Cbo.Core.Domain;
using Cbo.Core.Matches;
using Cbo.Core.Participants;
using Cbo.Core.TournamentTopics;

namespace Cbo.IntegrationTests;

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
            "Players can only be added or removed, and roles can only change to or from Player, during the Preparations stage.",
            await TestTournament.FailedWith(HttpStatusCode.Conflict, response));
    }

    [Fact]
    public async Task A_participant_can_be_added_by_username_in_another_case_but_only_once()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        string username = (await TestTournament.CreateAccountsAsync(api, "guest", 1)).Single();

        await TestTournament.Succeeded(await tournament.AddParticipantAsync(username.ToUpperInvariant(), TournamentParticipantRole.Guest));
        HttpResponseMessage again = await tournament.AddParticipantAsync(username, TournamentParticipantRole.Guest);

        await TestTournament.FailedWith(HttpStatusCode.Conflict, again);
        Assert.Single(await tournament.ParticipantsAsync(), p => p.Username == username);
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
    public async Task An_organizer_none_of_whose_topics_were_played_can_be_removed_with_their_topics_once_the_tournament_has_started()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        ParticipantResponse organizer = (await tournament.ParticipantsAsync()).Single(p => p.Role == TournamentParticipantRole.Organizer);

        await TestTournament.Succeeded(await tournament.RemoveParticipantAsync(organizer.Id));

        Assert.DoesNotContain(await tournament.ParticipantsAsync(), p => p.Id == organizer.Id);
        Assert.DoesNotContain(await AllTopicsAsync(tournament), tt => tt.TournamentParticipantId == organizer.Id);
    }

    [Fact]
    public async Task An_organizer_whose_topic_a_round_has_played_cant_be_removed()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        ParticipantResponse organizer = (await tournament.ParticipantsAsync()).Single(p => p.Role == TournamentParticipantRole.Organizer);
        TournamentTopicListItemResponse organizerTopic = (await AllTopicsAsync(tournament)).First(tt => tt.TournamentParticipantId == organizer.Id);
        MatchResponse match = (await tournament.MatchesAsync()).First(m => m.Type == MatchType.Qualification);
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1, organizerTopic.TopicId));

        HttpResponseMessage response = await tournament.RemoveParticipantAsync(organizer.Id);

        Assert.Equal(
            $"'{organizer.Username}' can't be removed, because a round has played one of their topics.",
            await TestTournament.FailedWith(HttpStatusCode.Conflict, response));
    }

    [Fact]
    public async Task A_player_cant_be_removed_once_the_tournament_has_started()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        ParticipantResponse player = (await tournament.PlayersAsync())[0];

        HttpResponseMessage response = await tournament.RemoveParticipantAsync(player.Id);

        Assert.Equal(
            "Players can only be added or removed, and roles can only change to or from Player, during the Preparations stage.",
            await TestTournament.FailedWith(HttpStatusCode.Conflict, response));
    }

    [Fact]
    public async Task An_organizer_and_a_guest_can_swap_roles_once_the_tournament_has_started()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        string username = (await TestTournament.CreateAccountsAsync(api, "guest", 1)).Single();
        await TestTournament.Succeeded(await tournament.AddParticipantAsync(username, TournamentParticipantRole.Guest));
        await tournament.StartQualificationsAsync();
        List<ParticipantResponse> participants = await tournament.ParticipantsAsync();
        ParticipantResponse organizer = participants.Single(p => p.Role == TournamentParticipantRole.Organizer);
        ParticipantResponse guest = participants.Single(p => p.Username == username);

        await TestTournament.Succeeded(await tournament.ChangeRoleAsync(organizer.Id, TournamentParticipantRole.Guest));
        await TestTournament.Succeeded(await tournament.ChangeRoleAsync(guest.Id, TournamentParticipantRole.Organizer));

        participants = await tournament.ParticipantsAsync();
        Assert.Equal(TournamentParticipantRole.Guest, participants.Single(p => p.Id == organizer.Id).Role);
        Assert.Equal(TournamentParticipantRole.Organizer, participants.Single(p => p.Id == guest.Id).Role);
    }

    [Fact]
    public async Task Nobody_can_become_a_player_once_the_tournament_has_started()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        ParticipantResponse organizer = (await tournament.ParticipantsAsync()).Single(p => p.Role == TournamentParticipantRole.Organizer);

        HttpResponseMessage response = await tournament.ChangeRoleAsync(organizer.Id, TournamentParticipantRole.Player);

        Assert.Equal(
            "Players can only be added or removed, and roles can only change to or from Player, during the Preparations stage.",
            await TestTournament.FailedWith(HttpStatusCode.Conflict, response));
    }

    [Fact]
    public async Task A_player_cant_change_role_once_the_tournament_has_started()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        ParticipantResponse player = (await tournament.PlayersAsync())[0];

        HttpResponseMessage response = await tournament.ChangeRoleAsync(player.Id, TournamentParticipantRole.Guest);

        Assert.Equal(
            "Players can only be added or removed, and roles can only change to or from Player, during the Preparations stage.",
            await TestTournament.FailedWith(HttpStatusCode.Conflict, response));
    }

    [Fact]
    public async Task A_guest_can_view_the_tournament_and_who_brought_its_topics_but_not_their_titles()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        string username = (await TestTournament.CreateAccountsAsync(api, "guest", 1)).Single();
        await TestTournament.Succeeded(await tournament.AddParticipantAsync(username, TournamentParticipantRole.Guest));
        HttpClient guest = TestTournament.ClientFor(api, username);

        await TestTournament.Succeeded(await guest.GetAsync($"/api/Tournaments/{tournament.Id}", TestContext.Current.CancellationToken));
        List<TournamentTopicListItemResponse> topics = (await guest.GetFromJsonAsync<List<TournamentTopicListItemResponse>>(
            $"/api/Tournaments/{tournament.Id}/topics/all", TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;
        Assert.Equal(2 * TestTournament.StaffTopicCount, topics.Count);
        Assert.All(topics, tt => Assert.Null(tt.TopicTitle));
    }

    private static async Task<List<TournamentTopicListItemResponse>> AllTopicsAsync(TestTournament tournament) =>
        (await tournament.Creator.GetFromJsonAsync<List<TournamentTopicListItemResponse>>(
            $"/api/Tournaments/{tournament.Id}/topics/all", TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;
}
