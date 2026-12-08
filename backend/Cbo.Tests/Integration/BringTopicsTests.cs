using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Cbo.Core.Participants;
using Cbo.Core.TournamentTopics;

namespace Cbo.Tests.Integration;

public class BringTopicsTests(ApiFactory api)
{
    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    [Fact]
    public async Task A_co_author_cant_bring_a_topic_they_dont_own()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        List<ParticipantResponse> players = await tournament.PlayersAsync();
        Guid topicId = (await TestTournament.CreateOwnedTopicsAsync(api, players[1].Username, 1))[0];
        await TestTournament.AddCoAuthorAsync(api, players[0].Username, topicId);
        HttpClient coAuthor = TestTournament.ClientFor(api, players[0].Username);

        HttpResponseMessage response = await PutMyTopicAsync(coAuthor, tournament, topicId);

        Assert.Equal(
            new Dictionary<string, string[]> { ["[0].topicId"] = ["You can only bring topics you own."] },
            await TestTournament.FieldErrorsAsync(HttpStatusCode.BadRequest, response));
        Assert.Empty(await MyTopicsAsync(coAuthor, tournament));
    }

    [Fact]
    public async Task The_owner_can_bring_a_topic_they_have_a_co_author_on()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        List<ParticipantResponse> players = await tournament.PlayersAsync();
        Guid topicId = (await TestTournament.CreateOwnedTopicsAsync(api, players[1].Username, 1))[0];
        await TestTournament.AddCoAuthorAsync(api, players[0].Username, topicId);
        HttpClient owner = TestTournament.ClientFor(api, players[1].Username);

        await TestTournament.Succeeded(await PutMyTopicAsync(owner, tournament, topicId));

        Assert.Equal([topicId], (await MyTopicsAsync(owner, tournament)).Select(tt => tt.TopicId));
    }

    private static Task<HttpResponseMessage> PutMyTopicAsync(HttpClient client, TestTournament tournament, Guid topicId) =>
        client.PutAsJsonAsync(
            $"/api/Tournaments/{tournament.Id}/topics",
            new List<TournamentTopicRequest> { new() { TopicId = topicId, PriorityIndex = 0 } },
            TestTournament.JsonOptions,
            TestContext.Current.CancellationToken);

    private static async Task<List<TournamentTopicResponse>> MyTopicsAsync(HttpClient client, TestTournament tournament) =>
        (await client.GetFromJsonAsync<List<TournamentTopicResponse>>(
            $"/api/Tournaments/{tournament.Id}/topics", TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;
}
