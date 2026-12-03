using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Cbo.Core.Domain;
using Cbo.Core.Matches;
using Cbo.Core.Participants;

namespace Cbo.Tests.Integration;

public class PlayedTopicsCountTests(ApiFactory api)
{
    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    [Fact]
    public async Task Each_participant_counts_the_topics_they_brought_that_rounds_have_played()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        MatchResponse match = (await tournament.MatchesAsync()).First(m => m.Type == MatchType.Qualification);

        // The Creator's topics are handed out first
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1));
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 2));

        List<ParticipantResponse> participants = await tournament.ParticipantsAsync();
        ParticipantResponse creator = participants.Single(p => p.Role == TournamentParticipantRole.Creator);
        ParticipantResponse organizer = participants.Single(p => p.Role == TournamentParticipantRole.Organizer);
        Assert.Equal(TestTournament.StaffTopicCount, creator.TopicsCount);
        Assert.Equal(2, creator.PlayedTopicsCount);
        Assert.Equal(0, organizer.PlayedTopicsCount);
    }

    [Fact]
    public async Task A_deleted_round_no_longer_counts_its_topic_as_played()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        MatchResponse match = (await tournament.MatchesAsync()).First(m => m.Type == MatchType.Qualification);
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1));

        await TestTournament.Succeeded(await tournament.DeleteRoundAsync(match.Id, 1));

        List<ParticipantResponse> participants = await tournament.ParticipantsAsync();
        Assert.All(participants, p => Assert.Equal(0, p.PlayedTopicsCount));
    }
}
