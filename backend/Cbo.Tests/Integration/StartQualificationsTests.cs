using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Core.Matches;
using Cbo.Core.Participants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Cbo.Tests.Integration;

public class StartQualificationsTests(ApiFactory api)
{
    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    [Fact]
    public async Task Too_few_players_is_the_only_problem_reported()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed[..11]);

        HttpResponseMessage response = await tournament.ChangeStageAsync(TournamentStage.Qualifications);

        Assert.Equal(
            new Dictionary<string, string[]>
            {
                ["players"] = ["The tournament needs exactly 12 players to start the qualifications. It has 11."],
            },
            await TestTournament.FieldErrorsAsync(HttpStatusCode.Conflict, response));
        Assert.Equal(nameof(TournamentStage.Preparations), (await tournament.GetAsync()).CurrentStage);
        Assert.Empty(await tournament.MatchesAsync());
    }

    [Fact]
    public async Task Every_participant_with_more_topics_than_their_role_allows_is_reported()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await ChangeInDatabaseAsync(tournament, t => t.TopicsPerParticipantMax = 10);

        HttpResponseMessage response = await tournament.ChangeStageAsync(TournamentStage.Qualifications);

        Assert.Equal(
            new Dictionary<string, string[]> { ["topics"] = await StaffTopicProblemsAsync(tournament, creatorMax: 30, organizerMax: 20) },
            await TestTournament.FieldErrorsAsync(HttpStatusCode.Conflict, response));
    }

    [Fact]
    public async Task The_creator_and_an_organizer_can_start_with_more_topics_than_a_player_may_bring()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await ChangeInDatabaseAsync(tournament, t => t.TopicsPerParticipantMax = 25);

        await tournament.StartQualificationsAsync();

        Assert.Equal(nameof(TournamentStage.Qualifications), (await tournament.GetAsync()).CurrentStage);
    }

    [Fact]
    public async Task An_organizer_made_a_guest_keeps_their_topics_but_is_reported_when_over_a_guests_limit()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await ChangeInDatabaseAsync(tournament, t => t.TopicsPerParticipantMax = 25);
        ParticipantResponse organizer = (await tournament.ParticipantsAsync()).Single(p => p.Role == TournamentParticipantRole.Organizer);

        await TestTournament.Succeeded(await tournament.ChangeRoleAsync(organizer.Id, TournamentParticipantRole.Guest));
        HttpResponseMessage response = await tournament.ChangeStageAsync(TournamentStage.Qualifications);

        Assert.Equal(
            new Dictionary<string, string[]>
            {
                ["topics"] = [$"Participant '{organizer.Username}' has 50 topics, but their role, Guest, allows at most 25."],
            },
            await TestTournament.FieldErrorsAsync(HttpStatusCode.Conflict, response));
    }

    // The API lists a match's players by id, not by seat
    [Fact]
    public async Task The_qualification_matches_follow_the_stored_qualification_layout()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await ChangeInDatabaseAsync(tournament, t => t.QualificationLayout = [[12, 1, 5], [3, 2]]);

        await tournament.StartQualificationsAsync();

        Assert.Equal(
            [["S1", "S12", "S5"], ["S2", "S3"]],
            (await tournament.MatchesAsync()).Select(m => m.MatchParticipants.Select(TestTournament.NameOf).Order(StringComparer.Ordinal).ToArray()));
    }

    public static TheoryData<int[][], string> LayoutProblems => new()
    {
        { [], "The qualification layout has no matches." },
        {
            [.. Enumerable.Repeat(new[] { 1, 2 }, 25)],
            "The qualification layout has 25 matches, but a tournament of 12 players can have at most 24."
        },
        { [[1, 2], [3]], "Match 2 has 1 seed, but a match needs 2–4." },
        { [[1, 2, 3, 4, 5], [6, 7]], "Match 1 has 5 seeds, but a match needs 2–4." },
        { [[1, 2], [3, 4], [5, 14]], "Match 3: seed 14 is outside 1–12." },
        { [[0, 1]], "Match 1: seed 0 is outside 1–12." },
        { [[1, 2], [3, 4], [5, 6], [7, 8], [4, 9, 4]], "Match 5: seed 4 appears twice." },
        { [[2, 2, 2]], "Match 1: seed 2 appears 3 times." },
    };

    [Theory]
    [MemberData(nameof(LayoutProblems))]
    public async Task A_qualification_layout_problem_is_the_only_problem_reported(int[][] layout, string problem)
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await ChangeInDatabaseAsync(tournament, t => t.QualificationLayout = layout);

        HttpResponseMessage response = await tournament.ChangeStageAsync(TournamentStage.Qualifications);

        Assert.Equal(new Dictionary<string, string[]> { ["qualificationLayout"] = [problem] }, await TestTournament.FieldErrorsAsync(HttpStatusCode.Conflict, response));
    }

    [Fact]
    public async Task Every_problem_is_reported_at_once()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed[..11]);
        await ChangeInDatabaseAsync(tournament, t =>
        {
            t.QualificationLayout = [[1, 2, 3], [13], [5, 5, 0]];
            t.TopicsPerParticipantMax = 10;
        });
        string[] topicProblems = await StaffTopicProblemsAsync(tournament, creatorMax: 30, organizerMax: 20);

        HttpResponseMessage response = await tournament.ChangeStageAsync(TournamentStage.Qualifications);

        Assert.Equal(
            new Dictionary<string, string[]>
            {
                ["players"] = ["The tournament needs exactly 12 players to start the qualifications. It has 11."],
                ["qualificationLayout"] =
                [
                    "Match 2 has 1 seed, but a match needs 2–4.",
                    "Match 2: seed 13 is outside 1–12.",
                    "Match 3: seed 5 appears twice.",
                    "Match 3: seed 0 is outside 1–12.",
                ],
                ["topics"] = topicProblems,
            },
            await TestTournament.FieldErrorsAsync(HttpStatusCode.Conflict, response));
        Assert.Equal(nameof(TournamentStage.Preparations), (await tournament.GetAsync()).CurrentStage);
    }

    /// <summary>
    /// The problems of the Creator and the Organizer, who each bring <see cref="TestTournament.StaffTopicCount"/> topics,
    /// in the order they are reported: by username.
    /// </summary>
    private static async Task<string[]> StaffTopicProblemsAsync(TestTournament tournament, int creatorMax, int organizerMax) =>
        [.. (await tournament.ParticipantsAsync())
            .Where(p => p.Role != TournamentParticipantRole.Player)
            .OrderBy(p => p.Username, StringComparer.Ordinal)
            .Select(p => $"Participant '{p.Username}' has {TestTournament.StaffTopicCount} topics, but their role, {p.Role}, " +
                $"allows at most {(p.Role == TournamentParticipantRole.Creator ? creatorMax : organizerMax)}.")];

    private async Task ChangeInDatabaseAsync(TestTournament tournament, Action<Tournament> change)
    {
        using IServiceScope scope = api.Services.CreateScope();
        CboDbContext dbContext = scope.ServiceProvider.GetRequiredService<CboDbContext>();
        change(await dbContext.Tournaments.SingleAsync(t => t.Id == tournament.Id));
        await dbContext.SaveChangesAsync();
    }
}
