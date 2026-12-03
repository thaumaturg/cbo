using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Core.Matches;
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
            await ProblemsAsync(response));
        Assert.Equal(nameof(TournamentStage.Preparations), (await tournament.GetAsync()).CurrentStage);
        Assert.Empty(await tournament.MatchesAsync());
    }

    [Fact]
    public async Task Every_participant_with_too_many_topics_is_reported()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await ChangeInDatabaseAsync(tournament, t => t.TopicsPerParticipantMax = 10);
        List<string> staff = await StaffUsernamesAsync(tournament);

        HttpResponseMessage response = await tournament.ChangeStageAsync(TournamentStage.Qualifications);

        Assert.Equal(
            new Dictionary<string, string[]>
            {
                ["topics"] = [.. staff.Select(name => $"Participant '{name}' has 50 topics, but the maximum is 10.")],
            },
            await ProblemsAsync(response));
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

        Assert.Equal(new Dictionary<string, string[]> { ["qualificationLayout"] = [problem] }, await ProblemsAsync(response));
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
        List<string> staff = await StaffUsernamesAsync(tournament);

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
                ["topics"] = [.. staff.Select(name => $"Participant '{name}' has 50 topics, but the maximum is 10.")],
            },
            await ProblemsAsync(response));
        Assert.Equal(nameof(TournamentStage.Preparations), (await tournament.GetAsync()).CurrentStage);
    }

    /// <summary>Asserts the request failed with a Conflict and returns its problems by field.</summary>
    private static async Task<Dictionary<string, string[]>> ProblemsAsync(HttpResponseMessage response)
    {
        await TestTournament.FailedWith(HttpStatusCode.Conflict, response);
        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return problem.RootElement.TryGetProperty("errors", out JsonElement errors)
            ? errors.Deserialize<Dictionary<string, string[]>>()!
            : [];
    }

    /// <summary>The Creator's and the Organizer's usernames, in the order their problems are reported.</summary>
    private static async Task<List<string>> StaffUsernamesAsync(TestTournament tournament) =>
        [.. (await tournament.ParticipantsAsync())
            .Where(p => p.Role != TournamentParticipantRole.Player)
            .Select(p => p.Username)
            .Order(StringComparer.Ordinal)];

    private async Task ChangeInDatabaseAsync(TestTournament tournament, Action<Tournament> change)
    {
        using IServiceScope scope = api.Services.CreateScope();
        CboDbContext dbContext = scope.ServiceProvider.GetRequiredService<CboDbContext>();
        change(await dbContext.Tournaments.SingleAsync(t => t.Id == tournament.Id));
        await dbContext.SaveChangesAsync();
    }
}
