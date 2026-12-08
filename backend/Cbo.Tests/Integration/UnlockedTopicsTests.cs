using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Cbo.Core.Domain;
using Cbo.Core.Matches;
using Cbo.Core.Participants;

namespace Cbo.Tests.Integration;

public class UnlockedTopicsTests(ApiFactory api)
{
    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    [Fact]
    public async Task A_round_cant_be_created_with_an_unlocked_participants_topic()
    {
        TestTournament tournament = await InQualificationsAsync();
        MatchResponse match = (await QualificationsAsync(tournament))[0];
        ParticipantResponse creator = await CreatorAsync(tournament);
        (Guid topicId, _) = tournament.TakeUnplayedTopic();
        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync(creator.Id));

        Dictionary<string, string[]> errors = await TestTournament.FieldErrorsAsync(
            HttpStatusCode.BadRequest, await tournament.AddRoundAsync(match.Id, 1, topicId));

        Assert.Equal([UnlockedMessage(creator)], errors["topicId"]);
    }

    [Fact]
    public async Task A_round_can_be_created_with_their_topic_once_they_are_locked_again()
    {
        TestTournament tournament = await InQualificationsAsync();
        MatchResponse match = (await QualificationsAsync(tournament))[0];
        ParticipantResponse creator = await CreatorAsync(tournament);
        (Guid topicId, _) = tournament.TakeUnplayedTopic();
        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync(creator.Id));

        await TestTournament.Succeeded(await tournament.LockTopicsAsync(creator.Id));

        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1, topicId));
    }

    [Fact]
    public async Task A_round_cant_be_changed_to_an_unlocked_participants_topic()
    {
        TestTournament tournament = await InQualificationsAsync();
        MatchResponse match = (await QualificationsAsync(tournament))[0];
        ParticipantResponse creator = await CreatorAsync(tournament);
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1));
        (Guid otherTopicId, _) = tournament.TakeUnplayedTopic();
        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync(creator.Id));

        Dictionary<string, string[]> errors = await TestTournament.FieldErrorsAsync(
            HttpStatusCode.BadRequest, await tournament.ChangeRoundTopicAsync(match.Id, 1, otherTopicId));

        Assert.Equal([UnlockedMessage(creator)], errors["topicId"]);
    }

    [Fact]
    public async Task A_rounds_answers_can_still_be_changed_after_its_topics_participant_is_unlocked()
    {
        TestTournament tournament = await InQualificationsAsync();
        MatchResponse match = (await QualificationsAsync(tournament))[0];
        ParticipantResponse creator = await CreatorAsync(tournament);
        (Guid TopicId, Guid QuestionId) topic = tournament.TakeUnplayedTopic();
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1, topic.TopicId));
        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync(creator.Id));
        string scorer = TestTournament.NameOf(match.MatchParticipants[0]);

        await TestTournament.Succeeded(await tournament.ChangeRoundAsync(match.Id, 1, topic, new Dictionary<string, int> { [scorer] = 30 }));

        MatchDetailResponse changed = await tournament.MatchAsync(match.Id);
        Assert.Equal(topic.TopicId, Assert.Single(changed.Rounds).TopicId);
        Assert.Equal(30, changed.MatchParticipants.Single(p => TestTournament.NameOf(p) == scorer).ScoreSum);
    }

    [Fact]
    public async Task The_picker_marks_an_unlocked_participants_topics_unavailable_because_they_are_unlocked()
    {
        TestTournament tournament = await InQualificationsAsync();
        MatchResponse match = (await QualificationsAsync(tournament))[0];
        ParticipantResponse creator = await CreatorAsync(tournament);
        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync(creator.Id));

        List<MatchTopicResponse> topics = await tournament.MatchTopicsAsync(match.Id);

        Assert.All(topics.Where(t => t.OwnerUsername == creator.Username), t =>
        {
            Assert.False(t.IsAvailable);
            Assert.True(t.IsOwnerUnlocked);
        });
        Assert.All(topics.Where(t => t.OwnerUsername != creator.Username), t =>
        {
            Assert.True(t.IsAvailable);
            Assert.False(t.IsOwnerUnlocked);
        });
    }

    [Fact]
    public async Task The_picker_keeps_a_topic_this_matchs_round_uses_available_after_its_participant_is_unlocked()
    {
        TestTournament tournament = await InQualificationsAsync();
        MatchResponse match = (await QualificationsAsync(tournament))[0];
        ParticipantResponse creator = await CreatorAsync(tournament);
        (Guid topicId, _) = tournament.TakeUnplayedTopic();
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1, topicId));
        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync(creator.Id));

        MatchTopicResponse topic = Assert.Single(await tournament.MatchTopicsAsync(match.Id), t => t.TopicId == topicId);

        Assert.True(topic.IsAvailable);
        Assert.True(topic.IsOwnerUnlocked);
    }

    private static string UnlockedMessage(ParticipantResponse participant) =>
        $"{participant.Username}'s topics are unlocked, so they can't be played until they're locked again.";

    private static async Task<ParticipantResponse> CreatorAsync(TestTournament tournament) =>
        (await tournament.ParticipantsAsync()).Single(p => p.Role == TournamentParticipantRole.Creator);

    private static async Task<List<MatchResponse>> QualificationsAsync(TestTournament tournament) =>
        [.. (await tournament.MatchesAsync()).Where(m => m.Type == MatchType.Qualification)];

    private async Task<TestTournament> InQualificationsAsync()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        return tournament;
    }
}
