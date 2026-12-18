using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Cbo.Core.Domain;
using Cbo.Core.Matches;
using Cbo.Core.Rounds;

namespace Cbo.IntegrationTests;

public class ChangeRoundTests(ApiFactory api)
{
    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    private const string TopicPlayedMessage = "This topic is already played in this tournament.";
    private const string TopicWrittenByAPlayerMessage = "This topic's owner or one of its authors plays in this match.";

    [Fact]
    public async Task A_played_round_gets_a_new_topic_and_scoring_mode_and_the_scores_follow_its_new_answers()
    {
        TestTournament tournament = await InQualificationsAsync();
        MatchResponse match = await FirstQualificationAsync(tournament);
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1));
        (Guid TopicId, Guid QuestionId) newTopic = tournament.TakeUnplayedTopic();
        Dictionary<string, int> scores = match.MatchParticipants.ToDictionary(TestTournament.NameOf, _ => 20);

        await TestTournament.Succeeded(await tournament.ChangeRoundAsync(match.Id, 1, newTopic, scores));

        MatchDetailResponse changed = await tournament.MatchAsync(match.Id);
        RoundResponse round = Assert.Single(changed.Rounds);
        Assert.Equal(newTopic.TopicId, round.TopicId);
        Assert.True(round.IsOverrideMode);
        Assert.All(changed.MatchParticipants, p => Assert.Equal(20, p.ScoreSum));
    }

    [Fact]
    public async Task A_round_saved_again_with_its_own_topic_isnt_counted_as_playing_it_twice()
    {
        TestTournament tournament = await InQualificationsAsync();
        MatchResponse match = await FirstQualificationAsync(tournament);
        (Guid TopicId, Guid QuestionId) topic = tournament.TakeUnplayedTopic();
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1, topic.TopicId));

        await TestTournament.Succeeded(await tournament.ChangeRoundAsync(match.Id, 1, topic, new Dictionary<string, int>()));
    }

    [Fact]
    public async Task A_topic_played_in_another_round_of_the_tournament_cant_be_given_to_a_round()
    {
        TestTournament tournament = await InQualificationsAsync();
        List<MatchResponse> qualifications = [.. (await tournament.MatchesAsync()).Where(m => m.Type == MatchType.Qualification)];
        (Guid TopicId, Guid QuestionId) played = tournament.TakeUnplayedTopic();
        await TestTournament.Succeeded(await tournament.AddRoundAsync(qualifications[0].Id, 1, played.TopicId));
        await TestTournament.Succeeded(await tournament.AddRoundAsync(qualifications[1].Id, 1));

        HttpResponseMessage added = await tournament.AddRoundAsync(qualifications[1].Id, 2, played.TopicId);
        HttpResponseMessage changed = await tournament.ChangeRoundAsync(qualifications[1].Id, 1, played, new Dictionary<string, int>());

        foreach (HttpResponseMessage response in new[] { added, changed })
        {
            await TestTournament.FailedWith(HttpStatusCode.BadRequest, response);
            Assert.Contains(TopicPlayedMessage, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }
    }

    [Theory]
    [InlineData(TopicRole.OwnerAuthor)]
    [InlineData(TopicRole.NonAuthorOwner)]
    [InlineData(TopicRole.CoAuthor)]
    public async Task A_topic_whose_owner_or_an_author_plays_in_the_match_cant_be_given_to_its_round(TopicRole role)
    {
        TestTournament tournament = await InQualificationsAsync();
        MatchResponse match = await FirstQualificationAsync(tournament);
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1));
        Guid topicId = await tournament.TopicHeldByAsync(api, match.MatchParticipants[0].Username, role);

        HttpResponseMessage added = await tournament.AddRoundAsync(match.Id, 2, topicId);
        HttpResponseMessage changed = await tournament.ChangeRoundTopicAsync(match.Id, 1, topicId);

        foreach (HttpResponseMessage response in new[] { added, changed })
        {
            Assert.Equal(
                new Dictionary<string, string[]> { ["topicId"] = [TopicWrittenByAPlayerMessage] },
                await TestTournament.FieldErrorsAsync(HttpStatusCode.BadRequest, response));
        }
    }

    [Fact]
    public async Task A_round_cant_be_saved_again_with_its_topic_once_a_player_of_the_match_co_authors_it()
    {
        TestTournament tournament = await InQualificationsAsync();
        MatchResponse match = await FirstQualificationAsync(tournament);
        (Guid topicId, _) = tournament.TakeUnplayedTopic();
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1, topicId));
        await TestTournament.AddCoAuthorAsync(api, match.MatchParticipants[0].Username, topicId);

        HttpResponseMessage changed = await tournament.ChangeRoundTopicAsync(match.Id, 1, topicId);

        Assert.Equal(
            new Dictionary<string, string[]> { ["topicId"] = [TopicWrittenByAPlayerMessage] },
            await TestTournament.FieldErrorsAsync(HttpStatusCode.BadRequest, changed));
    }

    private static async Task<MatchResponse> FirstQualificationAsync(TestTournament tournament) =>
        (await tournament.MatchesAsync()).First(m => m.Type == MatchType.Qualification);

    private async Task<TestTournament> InQualificationsAsync()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        return tournament;
    }
}
