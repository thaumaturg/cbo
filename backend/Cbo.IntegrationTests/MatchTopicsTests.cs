using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Cbo.Core.Domain;
using Cbo.Core.Matches;
using Cbo.Core.Participants;

namespace Cbo.IntegrationTests;

public class MatchTopicsTests(ApiFactory api)
{
    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    [Fact]
    public async Task Every_tournament_topic_is_listed_by_priority_then_owner_and_one_played_in_another_match_is_unavailable()
    {
        TestTournament tournament = await InQualificationsAsync();
        List<MatchResponse> qualifications = await QualificationsAsync(tournament);
        (Guid playedTopicId, _) = tournament.TakeUnplayedTopic();
        await TestTournament.Succeeded(await tournament.AddRoundAsync(qualifications[0].Id, 1, playedTopicId));
        List<ParticipantResponse> participants = await tournament.ParticipantsAsync();
        string creator = participants.Single(p => p.Role == TournamentParticipantRole.Creator).Username;
        string organizer = participants.Single(p => p.Role == TournamentParticipantRole.Organizer).Username;

        List<MatchTopicResponse> topics = await tournament.MatchTopicsAsync(qualifications[1].Id);

        Assert.Equal(
            Enumerable.Range(0, TestTournament.StaffTopicCount).SelectMany(priority => new[] { (priority, creator), (priority, organizer) }),
            topics.Select(t => (t.PriorityIndex, t.OwnerUsername)));
        Assert.False(Assert.Single(topics, t => t.TopicId == playedTopicId).IsAvailable);
        Assert.All(topics.Where(t => t.TopicId != playedTopicId), t => Assert.True(t.IsAvailable));
    }

    [Fact]
    public async Task A_topic_used_only_by_this_matchs_own_rounds_stays_available()
    {
        TestTournament tournament = await InQualificationsAsync();
        MatchResponse match = (await QualificationsAsync(tournament))[0];
        (Guid topicId, _) = tournament.TakeUnplayedTopic();
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1, topicId));

        List<MatchTopicResponse> topics = await tournament.MatchTopicsAsync(match.Id);

        Assert.True(Assert.Single(topics, t => t.TopicId == topicId).IsAvailable);
    }

    [Fact]
    public async Task A_topic_is_played_in_the_tournament_once_a_round_of_this_or_another_match_uses_it()
    {
        TestTournament tournament = await InQualificationsAsync();
        List<MatchResponse> qualifications = await QualificationsAsync(tournament);
        (Guid playedHereId, _) = tournament.TakeUnplayedTopic();
        (Guid playedElsewhereId, _) = tournament.TakeUnplayedTopic();
        await TestTournament.Succeeded(await tournament.AddRoundAsync(qualifications[0].Id, 1, playedHereId));
        await TestTournament.Succeeded(await tournament.AddRoundAsync(qualifications[1].Id, 1, playedElsewhereId));

        List<MatchTopicResponse> topics = await tournament.MatchTopicsAsync(qualifications[0].Id);

        Assert.True(Assert.Single(topics, t => t.TopicId == playedHereId).IsPlayedInTournament);
        Assert.True(Assert.Single(topics, t => t.TopicId == playedElsewhereId).IsPlayedInTournament);
        Assert.All(
            topics.Where(t => t.TopicId != playedHereId && t.TopicId != playedElsewhereId),
            t => Assert.False(t.IsPlayedInTournament));
    }

    [Theory]
    [InlineData(TopicRole.OwnerAuthor)]
    [InlineData(TopicRole.NonAuthorOwner)]
    [InlineData(TopicRole.CoAuthor)]
    public async Task A_topic_is_unavailable_to_a_match_its_owner_or_an_author_plays_in_but_not_to_other_matches(TopicRole role)
    {
        TestTournament tournament = await InQualificationsAsync();
        List<MatchResponse> qualifications = await QualificationsAsync(tournament);
        string player = qualifications[0].MatchParticipants[0].Username;
        MatchResponse otherMatch = qualifications.First(m => m.MatchParticipants.All(p => p.Username != player));
        Guid topicId = await tournament.TopicHeldByAsync(api, player, role);

        MatchTopicResponse inPlayersMatch = Assert.Single(await tournament.MatchTopicsAsync(qualifications[0].Id), t => t.TopicId == topicId);
        MatchTopicResponse inOtherMatch = Assert.Single(await tournament.MatchTopicsAsync(otherMatch.Id), t => t.TopicId == topicId);

        Assert.False(inPlayersMatch.IsAvailable);
        Assert.True(inOtherMatch.IsAvailable);
    }

    [Fact]
    public async Task A_topics_co_authors_are_listed_a_to_z_without_its_owner()
    {
        TestTournament tournament = await InQualificationsAsync();
        MatchResponse match = (await QualificationsAsync(tournament))[0];
        (Guid topicId, _) = tournament.TakeUnplayedTopic();
        List<string> coAuthors = await TestTournament.CreateAccountsAsync(api, "coauth", 2);
        await TestTournament.AddCoAuthorAsync(api, coAuthors[1], topicId);
        await TestTournament.AddCoAuthorAsync(api, coAuthors[0], topicId);

        List<MatchTopicResponse> topics = await tournament.MatchTopicsAsync(match.Id);

        Assert.Equal(coAuthors, Assert.Single(topics, t => t.TopicId == topicId).CoAuthorUsernames);
        Assert.All(topics.Where(t => t.TopicId != topicId), t => Assert.Empty(t.CoAuthorUsernames));
    }

    private static async Task<List<MatchResponse>> QualificationsAsync(TestTournament tournament) =>
        [.. (await tournament.MatchesAsync()).Where(m => m.Type == MatchType.Qualification)];

    private async Task<TestTournament> InQualificationsAsync()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        return tournament;
    }
}
