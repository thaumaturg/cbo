using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Cbo.Core.Domain;
using Cbo.Core.Matches;
using Cbo.Core.Participants;
using Cbo.Core.Topics;
using Cbo.Core.TournamentTopics;

namespace Cbo.Tests.Integration;

public class BroughtTopicsTests(ApiFactory api)
{
    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    [Fact]
    public async Task A_player_sees_the_title_of_only_the_topics_played_in_the_tournament()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        MatchResponse match = (await tournament.MatchesAsync()).First(m => m.Type == MatchType.Qualification);
        (Guid playedTopicId, _) = tournament.TakeUnplayedTopic();
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1, playedTopicId));

        List<TournamentTopicListItemResponse> topics = await BroughtTopicsAsync(tournament.Player, tournament);

        Assert.Equal(2 * TestTournament.StaffTopicCount, topics.Count);
        TournamentTopicListItemResponse played = Assert.Single(topics, tt => tt.CanView);
        Assert.Equal(playedTopicId, played.TopicId);
        Assert.True(played.IsPlayedInTournament);
        Assert.NotNull(played.TopicTitle);
        Assert.Equal(1, played.AuthorCount);
        Assert.All(topics.Where(tt => tt.TopicId != playedTopicId), tt =>
        {
            Assert.False(tt.IsPlayedInTournament);
            Assert.Null(tt.TopicTitle);
            Assert.Null(tt.AuthorCount);
            Assert.NotEmpty(tt.ParticipantUsername);
        });
    }

    [Fact]
    public async Task The_creator_and_organizers_see_every_title_grouped_by_who_brought_it_in_priority_order()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        List<ParticipantResponse> participants = await tournament.ParticipantsAsync();
        string organizer = participants.Single(p => p.Role == TournamentParticipantRole.Organizer).Username;
        string creator = participants.Single(p => p.Role == TournamentParticipantRole.Creator).Username;
        string player = (await tournament.PlayersAsync())[0].Username;
        await tournament.BringNewTopicAsync(api, player, priorityIndex: 1);
        await tournament.BringNewTopicAsync(api, player, priorityIndex: 0);

        foreach (HttpClient staff in new[] { tournament.Creator, TestTournament.ClientFor(api, organizer) })
        {
            List<TournamentTopicListItemResponse> topics = await BroughtTopicsAsync(staff, tournament);

            Assert.All(topics, tt => Assert.True(tt.CanView));
            Assert.All(topics, tt => Assert.NotNull(tt.TopicTitle));
            Assert.Equal([creator, organizer, player], topics.Select(tt => tt.ParticipantUsername).Distinct());
            Assert.Equal([$"{player} topic 0", $"{player} topic 1"], topics.Where(tt => tt.ParticipantUsername == player).Select(tt => tt.TopicTitle));
            Assert.Equal(Enumerable.Range(0, TestTournament.StaffTopicCount), topics.Where(tt => tt.ParticipantUsername == creator).Select(tt => tt.PriorityIndex));
        }
    }

    [Fact]
    public async Task A_player_sees_their_own_topics_before_they_are_played()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        string player = (await tournament.PlayersAsync())[0].Username;
        Guid ownTopicId = await tournament.BringNewTopicAsync(api, player, priorityIndex: 0);

        List<TournamentTopicListItemResponse> topics = await BroughtTopicsAsync(tournament.Player, tournament);

        TournamentTopicListItemResponse own = Assert.Single(topics, tt => tt.CanView);
        Assert.Equal(ownTopicId, own.TopicId);
        Assert.Equal($"{player} topic 0", own.TopicTitle);
        Assert.False(own.IsPlayedInTournament);
    }

    [Fact]
    public async Task A_topic_played_in_a_tournament_the_player_didnt_take_part_in_stays_hidden_until_played_in_this_one()
    {
        TestTournament other = await TestTournament.CreateAsync(api, s_playersBySeed);
        await other.StartQualificationsAsync();
        MatchResponse match = (await other.MatchesAsync()).First(m => m.Type == MatchType.Qualification);
        (Guid playedTopicId, _) = other.TakeUnplayedTopic();
        await TestTournament.Succeeded(await other.AddRoundAsync(match.Id, 1, playedTopicId));
        string owner = (await other.ParticipantsAsync()).Single(p => p.Role == TournamentParticipantRole.Creator).Username;
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await TestTournament.Succeeded(await tournament.AddParticipantAsync(owner, TournamentParticipantRole.Organizer));
        await tournament.BringAsync(api, owner, playedTopicId, priorityIndex: 0);

        List<TournamentTopicListItemResponse> topics = await BroughtTopicsAsync(tournament.Player, tournament);

        TournamentTopicListItemResponse played = Assert.Single(topics, tt => tt.TopicId == playedTopicId);
        Assert.False(played.IsPlayedInTournament);
        Assert.False(played.CanView);
        Assert.Null(played.TopicTitle);
    }

    [Fact]
    public async Task A_player_who_saw_a_topic_played_in_another_tournament_sees_and_opens_it_before_it_is_played_here()
    {
        TestTournament other = await TestTournament.CreateAsync(api, s_playersBySeed);
        await other.StartQualificationsAsync();
        MatchResponse match = (await other.MatchesAsync()).First(m => m.Type == MatchType.Qualification);
        (Guid playedTopicId, _) = other.TakeUnplayedTopic();
        await TestTournament.Succeeded(await other.AddRoundAsync(match.Id, 1, playedTopicId));
        string owner = (await other.ParticipantsAsync()).Single(p => p.Role == TournamentParticipantRole.Creator).Username;
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        string player = (await tournament.PlayersAsync())[0].Username;
        await TestTournament.Succeeded(await tournament.AddParticipantAsync(owner, TournamentParticipantRole.Organizer));
        await tournament.BringAsync(api, owner, playedTopicId, priorityIndex: 0);
        await TestTournament.Succeeded(await other.AddParticipantAsync(player, TournamentParticipantRole.Guest));

        List<TournamentTopicListItemResponse> topics = await BroughtTopicsAsync(tournament.Player, tournament);

        TournamentTopicListItemResponse seen = Assert.Single(topics, tt => tt.CanView);
        Assert.Equal(playedTopicId, seen.TopicId);
        Assert.False(seen.IsPlayedInTournament);
        Assert.NotNull(seen.TopicTitle);
        await TestTournament.Succeeded(await OpenAsync(tournament.Player, tournament, playedTopicId));
    }

    [Fact]
    public async Task A_player_who_co_authored_a_topic_they_dont_own_can_see_it_before_it_is_played()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        string player = (await tournament.PlayersAsync())[0].Username;
        (Guid topicId, _) = tournament.TakeUnplayedTopic();
        await TestTournament.AddCoAuthorAsync(api, player, topicId);

        List<TournamentTopicListItemResponse> topics = await BroughtTopicsAsync(tournament.Player, tournament);

        TournamentTopicListItemResponse seen = Assert.Single(topics, tt => tt.CanView);
        Assert.Equal(topicId, seen.TopicId);
        Assert.NotNull(seen.TopicTitle);
        await TestTournament.Succeeded(await OpenAsync(tournament.Player, tournament, topicId));
    }

    [Fact]
    public async Task A_player_can_open_a_topic_once_it_is_played_in_the_tournament()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        MatchResponse match = (await tournament.MatchesAsync()).First(m => m.Type == MatchType.Qualification);
        (Guid topicId, _) = tournament.TakeUnplayedTopic();

        await TestTournament.FailedWith(HttpStatusCode.Forbidden, await OpenAsync(tournament.Player, tournament, topicId));

        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1, topicId));
        HttpResponseMessage opened = await OpenAsync(tournament.Player, tournament, topicId);
        await TestTournament.Succeeded(opened);
        TopicResponse topic = (await opened.Content.ReadFromJsonAsync<TopicResponse>(TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;
        Assert.Equal("Answer", Assert.Single(topic.Questions).Answer);
    }

    [Fact]
    public async Task A_player_can_open_their_own_topic_and_an_organizer_any_topic_before_it_is_played()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        string organizer = (await tournament.ParticipantsAsync()).Single(p => p.Role == TournamentParticipantRole.Organizer).Username;
        string player = (await tournament.PlayersAsync())[0].Username;
        Guid ownTopicId = await tournament.BringNewTopicAsync(api, player, priorityIndex: 0);

        await TestTournament.Succeeded(await OpenAsync(tournament.Player, tournament, ownTopicId));
        await TestTournament.Succeeded(await OpenAsync(TestTournament.ClientFor(api, organizer), tournament, ownTopicId));
    }

    private static Task<HttpResponseMessage> OpenAsync(HttpClient client, TestTournament tournament, Guid topicId) =>
        client.GetAsync($"/api/Tournaments/{tournament.Id}/topics/{topicId}", TestContext.Current.CancellationToken);

    private static async Task<List<TournamentTopicListItemResponse>> BroughtTopicsAsync(HttpClient client, TestTournament tournament) =>
        (await client.GetFromJsonAsync<List<TournamentTopicListItemResponse>>(
            $"/api/Tournaments/{tournament.Id}/topics/all", TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;
}
