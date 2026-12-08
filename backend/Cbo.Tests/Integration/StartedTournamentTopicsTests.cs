using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Cbo.Core.Domain;
using Cbo.Core.Matches;
using Cbo.Core.Participants;
using Cbo.Core.TournamentTopics;

namespace Cbo.Tests.Integration;

/// <summary>Saving a participant's tournament topics once the tournament has started: ADR-0017.</summary>
public class StartedTournamentTopicsTests(ApiFactory api)
{
    private const string LockedMessage =
        "Your topics are locked, so you can only add topics after your last one. Ask the tournament's creator to unlock them to change anything else.";

    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    [Fact]
    public async Task A_locked_participant_can_add_topics_at_the_next_positions()
    {
        Started started = await StartedWithGuestAsync(brought: 2, spare: 2);

        await TestTournament.Succeeded(await started.Tournament.SetMyTopicsAsync(started.Guest, started.Topics));

        Assert.Equal(started.Topics, await TopicIdsAsync(started));
    }

    [Fact]
    public async Task A_locked_participant_cant_reorder_their_topics()
    {
        Started started = await StartedWithGuestAsync(brought: 2, spare: 0);

        await AssertLockedAsync(started, [(1, 0), (0, 1)]);
    }

    [Fact]
    public async Task A_locked_participant_cant_remove_a_topic()
    {
        Started started = await StartedWithGuestAsync(brought: 2, spare: 0);

        await AssertLockedAsync(started, [(0, 0)]);
    }

    [Fact]
    public async Task A_locked_participant_cant_leave_a_gap_before_a_new_topic()
    {
        Started started = await StartedWithGuestAsync(brought: 2, spare: 1);

        await AssertLockedAsync(started, [(0, 0), (1, 1), (2, 3)]);
    }

    [Fact]
    public async Task A_locked_participant_cant_put_a_new_topic_ahead_of_the_ones_they_brought()
    {
        Started started = await StartedWithGuestAsync(brought: 2, spare: 1);

        await AssertLockedAsync(started, [(2, 0), (0, 1), (1, 2)]);
    }

    [Fact]
    public async Task A_locked_participant_cant_fill_an_empty_slot_left_before_the_start()
    {
        Started started = await StartedWithGuestAsync(brought: 2, spare: 1, broughtAt: [0, 2]);

        await AssertLockedAsync(started, [(0, 0), (2, 1), (1, 2)]);
    }

    [Fact]
    public async Task In_the_playoff_a_locked_participant_can_only_add_topics_and_an_unlocked_one_can_rearrange()
    {
        Started started = await StartedWithGuestAsync(brought: 2, spare: 1);
        await started.Tournament.PlayQualificationsAsync();
        await TestTournament.Succeeded(await started.Tournament.ChangeStageAsync(TournamentStage.Playoff));

        await AssertLockedAsync(started, [(1, 0), (0, 1)]);
        await TestTournament.Succeeded(await started.Tournament.SetMyTopicsAsync(started.Guest, started.Topics));

        await TestTournament.Succeeded(await started.Tournament.UnlockTopicsAsync(started.GuestId));
        await TestTournament.Succeeded(await started.Tournament.SetMyTopicsAsync(started.Guest, Request(started, [(2, 0), (0, 1)])));
        Assert.Equal([started.Topics[2], started.Topics[0]], await TopicIdsAsync(started));
    }

    [Fact]
    public async Task An_unlocked_participant_can_reorder_remove_and_add_topics_with_empty_slots()
    {
        Started started = await StartedWithGuestAsync(brought: 3, spare: 1);
        await TestTournament.Succeeded(await started.Tournament.UnlockTopicsAsync(started.GuestId));

        await TestTournament.Succeeded(await started.Tournament.SetMyTopicsAsync(started.Guest, Request(started, [(3, 0), (2, 2), (0, 3)])));

        Assert.Equal(
            [(started.Topics[3], 0), (started.Topics[2], 2), (started.Topics[0], 3)],
            Positions(await started.Tournament.MyTopicsAsync(started.Guest)));
    }

    [Fact]
    public async Task A_locked_participant_cant_move_or_remove_a_topic_played_in_this_tournament()
    {
        Started started = await StartedWithGuestAsync(brought: 2, spare: 0);
        string title = await PlayAsync(started, topic: 0);

        await AssertPlayedAsync(started, title, priorityIndex: 0, [(1, 0), (0, 1)]);
        await AssertPlayedAsync(started, title, priorityIndex: 0, [(1, 1)]);
    }

    [Fact]
    public async Task An_unlocked_participant_cant_move_or_remove_a_topic_played_in_this_tournament()
    {
        Started started = await StartedWithGuestAsync(brought: 3, spare: 0);
        string title = await PlayAsync(started, topic: 1);
        await TestTournament.Succeeded(await started.Tournament.UnlockTopicsAsync(started.GuestId));

        await AssertPlayedAsync(started, title, priorityIndex: 1, [(1, 0), (0, 1), (2, 2)]);
        await AssertPlayedAsync(started, title, priorityIndex: 1, [(0, 0), (2, 2)]);
        await AssertPlayedAsync(started, title, priorityIndex: 1, [(1, 0), (2, 1)]);
    }

    [Fact]
    public async Task An_unlocked_participant_can_rearrange_around_a_topic_played_in_this_tournament()
    {
        Started started = await StartedWithGuestAsync(brought: 3, spare: 0);
        await PlayAsync(started, topic: 1);
        await TestTournament.Succeeded(await started.Tournament.UnlockTopicsAsync(started.GuestId));

        await TestTournament.Succeeded(await started.Tournament.SetMyTopicsAsync(started.Guest, Request(started, [(2, 0), (1, 1)])));

        Assert.Equal(
            [(started.Topics[2], 0), (started.Topics[1], 1)],
            Positions(await started.Tournament.MyTopicsAsync(started.Guest)));
    }

    [Fact]
    public async Task An_unlocked_participant_can_move_a_topic_played_only_in_another_tournament()
    {
        Started started = await StartedWithGuestAsync(brought: 2, spare: 0);
        await PlayInAnotherTournamentAsync(started.GuestUsername, started.Topics[0]);
        await TestTournament.Succeeded(await started.Tournament.UnlockTopicsAsync(started.GuestId));

        await TestTournament.Succeeded(await started.Tournament.SetMyTopicsAsync(started.Guest, Request(started, [(1, 0), (0, 1)])));

        Assert.Equal([started.Topics[1], started.Topics[0]], await TopicIdsAsync(started));
    }

    [Fact]
    public async Task My_topics_show_which_are_played_in_this_tournament()
    {
        Started started = await StartedWithGuestAsync(brought: 3, spare: 0);
        await PlayAsync(started, topic: 1);
        await PlayInAnotherTournamentAsync(started.GuestUsername, started.Topics[2]);

        Assert.Equal(
            [false, true, false],
            (await started.Tournament.MyTopicsAsync(started.Guest)).OrderBy(tt => tt.PriorityIndex).Select(tt => tt.IsPlayedInTournament));
    }

    [Fact]
    public async Task Topics_cant_be_changed_once_the_tournament_has_ended()
    {
        Started started = await StartedWithGuestAsync(brought: 1, spare: 1);
        await started.Tournament.PlayQualificationsAsync();
        await TestTournament.Succeeded(await started.Tournament.ChangeStageAsync(TournamentStage.Playoff));
        await started.Tournament.PlayOutPlayoffAsync();
        await TestTournament.Succeeded(await started.Tournament.ChangeStageAsync(TournamentStage.Ended));

        HttpResponseMessage response = await started.Tournament.SetMyTopicsAsync(started.Guest, started.Topics);

        Assert.Equal("Topics can't be changed once the tournament has ended.", await TestTournament.FailedWith(HttpStatusCode.Conflict, response));
        Assert.Equal([started.Topics[0]], await TopicIdsAsync(started));
    }

    [Fact]
    public async Task A_participant_at_their_maximum_cant_add_topics_after_the_start()
    {
        Started started = await StartedWithGuestAsync(brought: TestTournament.StaffTopicCount, spare: 1);

        HttpResponseMessage response = await started.Tournament.SetMyTopicsAsync(started.Guest, started.Topics);

        Assert.Equal(
            $"Your role, Guest, lets you bring at most {TestTournament.StaffTopicCount} topics.",
            await TestTournament.FailedWith(HttpStatusCode.BadRequest, response));
    }

    /// <summary>Asserts the save is rejected because it moves or removes a played topic, and leaves the Guest's topics as they were.</summary>
    private static async Task AssertPlayedAsync(Started started, string title, int priorityIndex, (int Topic, int PriorityIndex)[] request)
    {
        List<TournamentTopicResponse> before = await started.Tournament.MyTopicsAsync(started.Guest);

        HttpResponseMessage response = await started.Tournament.SetMyTopicsAsync(started.Guest, Request(started, request));

        Assert.Equal(
            $"\"{title}\" has been played in this tournament, so it has to stay at priority position {priorityIndex + 1}.",
            await TestTournament.FailedWith(HttpStatusCode.Conflict, response));
        Assert.Equal(Positions(before), Positions(await started.Tournament.MyTopicsAsync(started.Guest)));
    }

    /// <summary>Plays one of the Guest's topics in the first qualification match, and returns its title.</summary>
    private static async Task<string> PlayAsync(Started started, int topic)
    {
        MatchResponse match = (await started.Tournament.MatchesAsync()).First(m => m.Type == MatchType.Qualification);
        await TestTournament.Succeeded(await started.Tournament.AddRoundAsync(match.Id, match.RoundsCount + 1, started.Topics[topic]));

        return (await started.Tournament.MyTopicsAsync(started.Guest)).Single(tt => tt.TopicId == started.Topics[topic]).TopicTitle;
    }

    /// <summary>
    /// Adds the account with this username as a Guest of a new tournament, where they bring this topic, and plays it
    /// there in the first qualification match.
    /// </summary>
    private async Task PlayInAnotherTournamentAsync(string username, Guid topicId)
    {
        TestTournament other = await TestTournament.CreateAsync(api, s_playersBySeed);
        await TestTournament.Succeeded(await other.AddParticipantAsync(username, TournamentParticipantRole.Guest));
        await TestTournament.Succeeded(await other.SetMyTopicsAsync(TestTournament.ClientFor(api, username), [topicId]));
        await other.StartQualificationsAsync();

        MatchResponse match = (await other.MatchesAsync()).First(m => m.Type == MatchType.Qualification);
        await TestTournament.Succeeded(await other.AddRoundAsync(match.Id, 1, topicId));
    }

    /// <summary>Asserts the save is rejected because the Guest is locked, and leaves their topics as they were.</summary>
    private static async Task AssertLockedAsync(Started started, (int Topic, int PriorityIndex)[] request)
    {
        List<TournamentTopicResponse> before = await started.Tournament.MyTopicsAsync(started.Guest);

        HttpResponseMessage response = await started.Tournament.SetMyTopicsAsync(started.Guest, Request(started, request));

        Assert.Equal(LockedMessage, await TestTournament.FailedWith(HttpStatusCode.Conflict, response));
        Assert.Equal(Positions(before), Positions(await started.Tournament.MyTopicsAsync(started.Guest)));
    }

    /// <summary>A save of the Guest's topics, each given by its index in <see cref="Started.Topics"/>.</summary>
    private static IEnumerable<TournamentTopicRequest> Request(Started started, (int Topic, int PriorityIndex)[] request) =>
        request.Select(r => new TournamentTopicRequest { TopicId = started.Topics[r.Topic], PriorityIndex = r.PriorityIndex });

    private static List<(Guid TopicId, int PriorityIndex)> Positions(List<TournamentTopicResponse> topics) =>
        [.. topics.OrderBy(tt => tt.PriorityIndex).Select(tt => (tt.TopicId, tt.PriorityIndex))];

    private static async Task<List<Guid>> TopicIdsAsync(Started started) =>
        [.. (await started.Tournament.MyTopicsAsync(started.Guest)).OrderBy(tt => tt.PriorityIndex).Select(tt => tt.TopicId)];

    /// <summary>
    /// A tournament in Qualifications with a Guest, who plays in no match. The Guest owns
    /// <paramref name="brought"/> + <paramref name="spare"/> topics and brought the first <paramref name="brought"/>
    /// of them before the start, in order, at the positions given or at the first ones.
    /// </summary>
    private async Task<Started> StartedWithGuestAsync(int brought, int spare, int[]? broughtAt = null)
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        string username = (await TestTournament.CreateAccountsAsync(api, "guest", 1)).Single();
        await TestTournament.Succeeded(await tournament.AddParticipantAsync(username, TournamentParticipantRole.Guest));
        HttpClient guest = TestTournament.ClientFor(api, username);
        List<Guid> topics = await TestTournament.CreateOwnedTopicsAsync(api, username, brought + spare);
        await TestTournament.Succeeded(await tournament.SetMyTopicsAsync(guest, topics[..brought].Select((topicId, index) =>
            new TournamentTopicRequest { TopicId = topicId, PriorityIndex = broughtAt?[index] ?? index })));

        await tournament.StartQualificationsAsync();

        ParticipantResponse participant = (await tournament.ParticipantsAsync()).Single(p => p.Username == username);
        return new Started(tournament, guest, participant.Id, username, topics);
    }

    /// <summary>A started tournament, its Guest, and every topic the Guest owns, the ones they brought first.</summary>
    private sealed record Started(TestTournament Tournament, HttpClient Guest, Guid GuestId, string GuestUsername, List<Guid> Topics);
}
