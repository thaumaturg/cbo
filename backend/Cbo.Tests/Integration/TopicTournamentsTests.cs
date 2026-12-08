using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Cbo.Core.Domain;
using Cbo.Core.Topics;
using Cbo.Core.Tournaments;

namespace Cbo.Tests.Integration;

public class TopicTournamentsTests(ApiFactory api)
{
    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    [Fact]
    public async Task The_owner_sees_the_tournaments_their_topic_was_brought_to_with_their_role_in_each()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        (Guid topicId, _) = tournament.TakeUnplayedTopic();

        TopicResponse topic = await TopicAsync(tournament.Creator, topicId);

        TournamentResponse listed = Assert.Single(topic.Tournaments);
        Assert.Equal(tournament.Id, listed.Id);
        Assert.Equal(TournamentParticipantRole.Creator, listed.CurrentUserRole);
    }

    [Fact]
    public async Task Tournaments_the_user_doesnt_take_part_in_are_left_out()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        (Guid topicId, _) = tournament.TakeUnplayedTopic();
        string owner = (await tournament.ParticipantsAsync()).Single(p => p.Role == TournamentParticipantRole.Creator).Username;
        TestTournament other = await TestTournament.CreateAsync(api, s_playersBySeed);
        await TestTournament.Succeeded(await other.AddParticipantAsync(owner, TournamentParticipantRole.Organizer));
        await other.BringAsync(api, owner, topicId, priorityIndex: 0);
        string coAuthor = (await TestTournament.CreateAccountsAsync(api, "coauth", 1)).Single();
        await TestTournament.AddCoAuthorAsync(api, coAuthor, topicId);
        await TestTournament.Succeeded(await tournament.AddParticipantAsync(coAuthor, TournamentParticipantRole.Guest));

        TopicResponse topic = await TopicAsync(TestTournament.ClientFor(api, coAuthor), topicId);

        Assert.Equal([tournament.Id], topic.Tournaments.Select(t => t.Id));
    }

    [Fact]
    public async Task The_tournaments_come_newest_first()
    {
        TestTournament older = await TestTournament.CreateAsync(api, s_playersBySeed);
        (Guid topicId, _) = older.TakeUnplayedTopic();
        string owner = (await older.ParticipantsAsync()).Single(p => p.Role == TournamentParticipantRole.Creator).Username;
        TestTournament newer = await TestTournament.CreateAsync(api, s_playersBySeed);
        await TestTournament.Succeeded(await newer.AddParticipantAsync(owner, TournamentParticipantRole.Guest));
        await newer.BringAsync(api, owner, topicId, priorityIndex: 0);

        TopicResponse topic = await TopicAsync(older.Creator, topicId);

        Assert.Equal([newer.Id, older.Id], topic.Tournaments.Select(t => t.Id));
        Assert.Equal([TournamentParticipantRole.Guest, TournamentParticipantRole.Creator], topic.Tournaments.Select(t => t.CurrentUserRole));
    }

    [Fact]
    public async Task A_topic_opened_from_a_tournament_doesnt_list_its_tournaments()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        (Guid topicId, _) = tournament.TakeUnplayedTopic();

        TopicResponse topic = (await tournament.Creator.GetFromJsonAsync<TopicResponse>(
            $"/api/Tournaments/{tournament.Id}/topics/{topicId}", TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;

        Assert.Empty(topic.Tournaments);
    }

    private static async Task<TopicResponse> TopicAsync(HttpClient client, Guid topicId) =>
        (await client.GetFromJsonAsync<TopicResponse>(
            $"/api/Topics/{topicId}", TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;
}
