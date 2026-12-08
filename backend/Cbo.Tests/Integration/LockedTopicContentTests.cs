using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Cbo.Core.Domain;
using Cbo.Core.Matches;
using Cbo.Core.Participants;
using Cbo.Core.Topics;

namespace Cbo.Tests.Integration;

/// <summary>
/// A topic that a Locked participant brings to a tournament in Qualifications or Playoff has its content locked
/// everywhere, though its owner can still change its authors (ADR-0017).
/// </summary>
public class LockedTopicContentTests(ApiFactory api)
{
    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    [Fact]
    public async Task A_topic_its_locked_owner_brings_to_a_started_tournament_cant_have_its_content_changed()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        TopicResponse topic = await TopicRequests.GetAsync(tournament.Creator, tournament.TakeUnplayedTopic().TopicId);

        string detail = await TestTournament.FailedWith(HttpStatusCode.Conflict, await RetitleAsync(tournament.Creator, topic));

        Assert.Equal($"This topic's content is locked in the tournament \"{(await tournament.GetAsync()).Title}\", so only its authors can be changed.", detail);
        Assert.Equal(topic.Title, (await TopicRequests.GetAsync(tournament.Creator, topic.Id)).Title);
    }

    [Fact]
    public async Task A_locked_topic_cant_be_deleted()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        Guid topicId = tournament.TakeUnplayedTopic().TopicId;

        string detail = await TestTournament.FailedWith(HttpStatusCode.Conflict, await TopicRequests.DeleteAsync(tournament.Creator, topicId));

        Assert.Equal($"This topic's content is locked in the tournament \"{(await tournament.GetAsync()).Title}\", so it can't be deleted.", detail);
        await TopicRequests.GetAsync(tournament.Creator, topicId);
    }

    [Fact]
    public async Task The_owner_can_change_the_authors_of_a_locked_topic()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        TopicResponse topic = await TopicRequests.GetAsync(tournament.Creator, tournament.TakeUnplayedTopic().TopicId);
        string coAuthor = (await TestTournament.CreateAccountsAsync(api, "coauth", 1)).Single();

        await TestTournament.Succeeded(await TopicRequests.UpdateAsync(
            tournament.Creator, topic, TopicRequests.UpdateRequest(topic, [.. TopicRequests.AuthorNames(topic), coAuthor])));

        Assert.Contains(coAuthor, TopicRequests.AuthorNames(await TopicRequests.GetAsync(tournament.Creator, topic.Id)));
    }

    [Fact]
    public async Task Once_its_owner_is_unlocked_the_topic_can_be_changed_and_deleted()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync((await CreatorAsync(tournament)).Id));
        TopicResponse topic = await TopicRequests.GetAsync(tournament.Creator, tournament.TakeUnplayedTopic().TopicId);

        await TestTournament.Succeeded(await RetitleAsync(tournament.Creator, topic));
        await TestTournament.Succeeded(await TopicRequests.DeleteAsync(tournament.Creator, topic.Id));
    }

    [Fact]
    public async Task Being_unlocked_in_one_tournament_doesnt_help_while_another_locks_the_topic()
    {
        TestTournament first = await TestTournament.CreateAsync(api, s_playersBySeed);
        TopicResponse topic = await TopicRequests.GetAsync(first.Creator, first.TakeUnplayedTopic().TopicId);
        TestTournament second = await TestTournament.CreateAsync(api, s_playersBySeed);
        string owner = (await CreatorAsync(first)).Username;
        await TestTournament.Succeeded(await second.AddParticipantAsync(owner, TournamentParticipantRole.Organizer));
        await second.BringAsync(api, owner, topic.Id, priorityIndex: 0);
        await first.StartQualificationsAsync();
        await second.StartQualificationsAsync();
        await TestTournament.Succeeded(await first.UnlockTopicsAsync((await CreatorAsync(first)).Id));

        string detail = await TestTournament.FailedWith(HttpStatusCode.Conflict, await RetitleAsync(first.Creator, topic));

        Assert.Equal($"This topic's content is locked in the tournament \"{(await second.GetAsync()).Title}\", so only its authors can be changed.", detail);
    }

    [Fact]
    public async Task The_conflict_names_every_tournament_that_locks_the_topic_newest_first()
    {
        TestTournament older = await TestTournament.CreateAsync(api, s_playersBySeed);
        TopicResponse topic = await TopicRequests.GetAsync(older.Creator, older.TakeUnplayedTopic().TopicId);
        TestTournament newer = await TestTournament.CreateAsync(api, s_playersBySeed);
        string owner = (await CreatorAsync(older)).Username;
        await TestTournament.Succeeded(await newer.AddParticipantAsync(owner, TournamentParticipantRole.Organizer));
        await newer.BringAsync(api, owner, topic.Id, priorityIndex: 0);
        await older.StartQualificationsAsync();
        await newer.StartQualificationsAsync();

        string detail = await TestTournament.FailedWith(HttpStatusCode.Conflict, await RetitleAsync(older.Creator, topic));

        Assert.Equal(
            $"This topic's content is locked in the tournaments \"{(await newer.GetAsync()).Title}\" and \"{(await older.GetAsync()).Title}\", so only its authors can be changed.",
            detail);
    }

    [Fact]
    public async Task The_conflict_names_a_locking_tournament_the_owner_doesnt_take_part_in()
    {
        (TestTournament tournament, HttpClient owner, Guid topicId) = await LockedByCoAuthorAsync();
        TopicResponse topic = await TopicRequests.GetAsync(owner, topicId);

        string detail = await TestTournament.FailedWith(HttpStatusCode.Conflict, await RetitleAsync(owner, topic));

        Assert.Equal($"This topic's content is locked in the tournament \"{(await tournament.GetAsync()).Title}\", so only its authors can be changed.", detail);
    }

    [Fact]
    public async Task The_topic_says_its_content_is_locked_and_by_which_tournament()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        Guid topicId = tournament.TakeUnplayedTopic().TopicId;
        Assert.False((await TopicRequests.GetAsync(tournament.Creator, topicId)).IsContentLocked);
        await tournament.StartQualificationsAsync();

        TopicResponse topic = await TopicRequests.GetAsync(tournament.Creator, topicId);

        Assert.True(topic.IsContentLocked);
        LockingTournamentResponse locking = Assert.Single(topic.LockingTournaments);
        Assert.Equal(tournament.Id, locking.Id);
        Assert.Equal((await tournament.GetAsync()).Title, locking.Title);
    }

    [Fact]
    public async Task An_unlocked_topic_says_its_content_isnt_locked()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync((await CreatorAsync(tournament)).Id));

        TopicResponse topic = await TopicRequests.GetAsync(tournament.Creator, tournament.TakeUnplayedTopic().TopicId);

        Assert.False(topic.IsContentLocked);
        Assert.Empty(topic.LockingTournaments);
    }

    [Fact]
    public async Task A_played_topic_says_its_content_is_locked()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        Guid topicId = tournament.TakeUnplayedTopic().TopicId;
        MatchResponse match = (await tournament.MatchesAsync()).First(m => m.Type == MatchType.Qualification);
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1, topicId));
        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync((await CreatorAsync(tournament)).Id));

        TopicResponse topic = await TopicRequests.GetAsync(tournament.Creator, topicId);

        Assert.True(topic.IsContentLocked);
        Assert.Empty(topic.LockingTournaments);
    }

    [Fact]
    public async Task A_locking_tournament_the_user_doesnt_take_part_in_isnt_listed()
    {
        (_, HttpClient owner, Guid topicId) = await LockedByCoAuthorAsync();

        TopicResponse topic = await TopicRequests.GetAsync(owner, topicId);

        Assert.True(topic.IsContentLocked);
        Assert.Empty(topic.LockingTournaments);
    }

    [Fact]
    public async Task A_topic_opened_from_a_tournament_doesnt_list_the_tournaments_that_lock_it()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        Guid topicId = tournament.TakeUnplayedTopic().TopicId;
        await tournament.StartQualificationsAsync();

        TopicResponse topic = (await tournament.Creator.GetFromJsonAsync<TopicResponse>(
            $"/api/Tournaments/{tournament.Id}/topics/{topicId}", TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;

        Assert.Empty(topic.LockingTournaments);
    }

    [Fact]
    public async Task Once_its_only_round_is_deleted_an_unlocked_topic_can_be_changed_again()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        Guid topicId = tournament.TakeUnplayedTopic().TopicId;
        MatchResponse match = (await tournament.MatchesAsync()).First(m => m.Type == MatchType.Qualification);
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1, topicId));
        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync((await CreatorAsync(tournament)).Id));
        TopicResponse topic = await TopicRequests.GetAsync(tournament.Creator, topicId);
        await TestTournament.FailedWith(HttpStatusCode.Conflict, await RetitleAsync(tournament.Creator, topic));

        await TestTournament.Succeeded(await tournament.DeleteRoundAsync(match.Id, 1));

        await TestTournament.Succeeded(await RetitleAsync(tournament.Creator, topic));
    }

    [Fact]
    public async Task Once_the_tournament_has_ended_an_unplayed_topic_can_be_changed()
    {
        (_, HttpClient owner, TopicResponse topic) = await EndedWithUnplayedTopicAsync();

        await TestTournament.Succeeded(await RetitleAsync(owner, topic));
    }

    [Fact]
    public async Task Once_rolled_back_to_preparations_the_topic_can_be_changed()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        await tournament.RolledBackAsync(TournamentStage.Preparations);
        TopicResponse topic = await TopicRequests.GetAsync(tournament.Creator, tournament.TakeUnplayedTopic().TopicId);

        await TestTournament.Succeeded(await RetitleAsync(tournament.Creator, topic));
    }

    [Fact]
    public async Task Rolling_an_ended_tournament_back_to_the_playoff_locks_the_topic_again()
    {
        (TestTournament tournament, HttpClient owner, TopicResponse topic) = await EndedWithUnplayedTopicAsync();

        await tournament.RolledBackAsync(TournamentStage.Playoff);

        await TestTournament.FailedWith(HttpStatusCode.Conflict, await RetitleAsync(owner, topic));
    }

    /// <summary>
    /// An Ended tournament, and one of its unplayed topics with its owner's client. The Creator's topics go first in
    /// the rounds, so the topic is the Organizer's.
    /// </summary>
    private async Task<(TestTournament Tournament, HttpClient Owner, TopicResponse Topic)> EndedWithUnplayedTopicAsync()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartPlayoffWithPlacesBySeedAsync();
        await tournament.PlayOutPlayoffAsync();
        await TestTournament.Succeeded(await tournament.ChangeStageAsync(TournamentStage.Ended));

        string organizer = (await tournament.ParticipantsAsync()).Single(p => p.Role == TournamentParticipantRole.Organizer).Username;
        HttpClient owner = TestTournament.ClientFor(api, organizer);
        TopicResponse topic = await TopicRequests.GetAsync(owner, tournament.TakeUnplayedTopic().TopicId);
        Assert.True(topic.IsOwner);
        return (tournament, owner, topic);
    }

    /// <summary>
    /// A topic whose owner takes part in no tournament, brought by a co-author, as before only owners could, to a
    /// tournament in Qualifications, where the co-author is Locked. Returns the tournament, the owner's client and the
    /// topic's id.
    /// </summary>
    private async Task<(TestTournament Tournament, HttpClient Owner, Guid TopicId)> LockedByCoAuthorAsync()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        string owner = (await TestTournament.CreateAccountsAsync(api, "owner", 1)).Single();
        Guid topicId = (await TestTournament.CreateOwnedTopicsAsync(api, owner, 1)).Single();
        string player = (await tournament.PlayersAsync())[0].Username;
        await TestTournament.AddCoAuthorAsync(api, player, topicId);
        await tournament.BringAsync(api, player, topicId, priorityIndex: 0);
        await tournament.StartQualificationsAsync();
        return (tournament, TestTournament.ClientFor(api, owner), topicId);
    }

    private static async Task<ParticipantResponse> CreatorAsync(TestTournament tournament) =>
        (await tournament.ParticipantsAsync()).Single(p => p.Role == TournamentParticipantRole.Creator);

    private static Task<HttpResponseMessage> RetitleAsync(HttpClient client, TopicResponse topic) =>
        TopicRequests.UpdateAsync(client, topic, TopicRequests.RetitleRequest(topic, "Changed"));
}
