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
        TestTournament other = await TestTournament.CreateAsync(api, s_playersBySeed);
        string otherOrganizer = (await other.ParticipantsAsync()).Single(p => p.Role == TournamentParticipantRole.Organizer).Username;
        await other.BringAsync(api, otherOrganizer, topicId, priorityIndex: TestTournament.StaffTopicCount);

        TopicResponse topic = await TopicAsync(tournament.Creator, topicId);

        Assert.Equal([tournament.Id], topic.Tournaments.Select(t => t.Id));
    }

    private static async Task<TopicResponse> TopicAsync(HttpClient client, Guid topicId) =>
        (await client.GetFromJsonAsync<TopicResponse>(
            $"/api/Topics/{topicId}", TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;
}
