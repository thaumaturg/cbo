using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Core.Participants;
using Cbo.Core.TournamentTopics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Cbo.Tests.Integration;

public class TopicsMaxTests(ApiFactory api)
{
    private const int TopicsPerParticipantMax = 2;

    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    public static TheoryData<TournamentParticipantRole, int> TopicsMaxByRole => new()
    {
        { TournamentParticipantRole.Player, TopicsPerParticipantMax },
        { TournamentParticipantRole.Guest, TopicsPerParticipantMax },
        { TournamentParticipantRole.Organizer, 2 * TopicsPerParticipantMax },
        { TournamentParticipantRole.Creator, 3 * TopicsPerParticipantMax },
    };

    [Theory]
    [MemberData(nameof(TopicsMaxByRole))]
    public async Task A_participant_can_bring_as_many_topics_as_their_role_allows(TournamentParticipantRole role, int topicsMax)
    {
        (TestTournament tournament, HttpClient client, string username) = await TournamentWithParticipantAsync(role);
        List<Guid> topicIds = await TestTournament.CreateOwnedTopicsAsync(api, username, topicsMax);

        await TestTournament.Succeeded(await BringAsync(client, tournament, topicIds));
    }

    [Theory]
    [MemberData(nameof(TopicsMaxByRole))]
    public async Task A_participant_cant_bring_more_topics_than_their_role_allows(TournamentParticipantRole role, int topicsMax)
    {
        (TestTournament tournament, HttpClient client, string username) = await TournamentWithParticipantAsync(role);
        List<Guid> topicIds = await TestTournament.CreateOwnedTopicsAsync(api, username, topicsMax + 1);

        HttpResponseMessage response = await BringAsync(client, tournament, topicIds);

        Assert.Equal(
            $"Your role, {role}, lets you bring at most {topicsMax} topics.",
            await TestTournament.FailedWith(HttpStatusCode.BadRequest, response));
    }

    [Theory]
    [MemberData(nameof(TopicsMaxByRole))]
    public async Task A_participant_cant_bring_a_topic_past_the_last_priority_their_role_allows(TournamentParticipantRole role, int topicsMax)
    {
        (TestTournament tournament, HttpClient client, string username) = await TournamentWithParticipantAsync(role);
        Guid topicId = (await TestTournament.CreateOwnedTopicsAsync(api, username, 1))[0];

        await TestTournament.Succeeded(await BringAsync(client, tournament, [new TournamentTopicRequest { TopicId = topicId, PriorityIndex = topicsMax - 1 }]));
        HttpResponseMessage response = await BringAsync(client, tournament, [new TournamentTopicRequest { TopicId = topicId, PriorityIndex = topicsMax }]);

        Assert.Equal(
            new Dictionary<string, string[]> { ["[0].priorityIndex"] = [$"The priority position must be between 1 and {topicsMax}."] },
            await TestTournament.FieldErrorsAsync(HttpStatusCode.BadRequest, response));
    }

    [Fact]
    public async Task A_participant_over_their_limit_can_remove_topics_but_not_take_back_a_freed_position()
    {
        (TestTournament tournament, HttpClient organizer, _) = await TournamentWithParticipantAsync(TournamentParticipantRole.Organizer, keepStaffTopics: true);
        List<TournamentTopicRequest> brought = [.. (await MyTopicsAsync(organizer, tournament))
            .OrderBy(tt => tt.PriorityIndex)
            .Select(tt => new TournamentTopicRequest { TopicId = tt.TopicId, PriorityIndex = tt.PriorityIndex })];
        Assert.Equal(TestTournament.StaffTopicCount, brought.Count);

        await TestTournament.Succeeded(await BringAsync(organizer, tournament, brought[..^1]));
        HttpResponseMessage response = await BringAsync(organizer, tournament, brought);

        Assert.Equal(
            $"Your role, Organizer, lets you bring at most {2 * TopicsPerParticipantMax} topics.",
            await TestTournament.FailedWith(HttpStatusCode.BadRequest, response));
        Assert.Equal(TestTournament.StaffTopicCount - 1, (await MyTopicsAsync(organizer, tournament)).Count);
    }

    /// <summary>
    /// A tournament whose maximum number of topics per participant is <see cref="TopicsPerParticipantMax"/>, with a
    /// participant of this role, signed in, and their username. The participant brings no topics, unless they are the
    /// Creator or the Organizer and <paramref name="keepStaffTopics"/> is set, when they keep
    /// <see cref="TestTournament.StaffTopicCount"/>.
    /// </summary>
    private async Task<(TestTournament Tournament, HttpClient Client, string Username)> TournamentWithParticipantAsync(
        TournamentParticipantRole role, bool keepStaffTopics = false)
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await SetTopicsPerParticipantMaxAsync(tournament);

        string username;
        if (role == TournamentParticipantRole.Guest)
        {
            username = (await TestTournament.CreateAccountsAsync(api, "guest", 1))[0];
            await TestTournament.Succeeded(await tournament.AddParticipantAsync(username, role));
        }
        else
        {
            List<ParticipantResponse> participants = await tournament.ParticipantsAsync();
            username = participants.First(p => p.Role == role).Username;
        }

        HttpClient client = TestTournament.ClientFor(api, username);
        if (!keepStaffTopics)
            await TestTournament.Succeeded(await BringAsync(client, tournament, new List<TournamentTopicRequest>()));

        return (tournament, client, username);
    }

    private async Task SetTopicsPerParticipantMaxAsync(TestTournament tournament)
    {
        using IServiceScope scope = api.Services.CreateScope();
        CboDbContext dbContext = scope.ServiceProvider.GetRequiredService<CboDbContext>();
        (await dbContext.Tournaments.SingleAsync(t => t.Id == tournament.Id)).TopicsPerParticipantMax = TopicsPerParticipantMax;
        await dbContext.SaveChangesAsync();
    }

    private static async Task<List<TournamentTopicResponse>> MyTopicsAsync(HttpClient client, TestTournament tournament) =>
        (await client.GetFromJsonAsync<List<TournamentTopicResponse>>(
            $"/api/Tournaments/{tournament.Id}/topics", TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;

    private static Task<HttpResponseMessage> BringAsync(HttpClient client, TestTournament tournament, List<Guid> topicIds) =>
        BringAsync(client, tournament, [.. topicIds.Select((topicId, index) => new TournamentTopicRequest { TopicId = topicId, PriorityIndex = index })]);

    private static Task<HttpResponseMessage> BringAsync(HttpClient client, TestTournament tournament, List<TournamentTopicRequest> topics) =>
        client.PutAsJsonAsync($"/api/Tournaments/{tournament.Id}/topics", topics, TestTournament.JsonOptions, TestContext.Current.CancellationToken);
}
