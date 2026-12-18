using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Cbo.Core.Domain;
using Cbo.Core.Tournaments;

namespace Cbo.IntegrationTests;

public class SaveQualificationLayoutTests(ApiFactory api)
{
    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    [Fact]
    public async Task A_created_tournament_keeps_its_qualification_layout_as_sent()
    {
        TestTournament existing = await TestTournament.CreateAsync(api, s_playersBySeed);
        int[][] layout = [[3, 1], [2, 4, 1]];

        HttpResponseMessage created = await existing.Creator.PostAsJsonAsync(
            "/api/Tournaments",
            new CreateTournamentRequest { Title = "Spring cup", QualificationLayout = layout },
            TestTournament.JsonOptions,
            TestContext.Current.CancellationToken);
        await TestTournament.Succeeded(created);
        TournamentResponse response = (await created.Content.ReadFromJsonAsync<TournamentResponse>(
            TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;

        Assert.Equal(layout, response.QualificationLayout);
        TournamentResponse readBack = (await existing.Creator.GetFromJsonAsync<TournamentResponse>(
            $"/api/Tournaments/{response.Id}", TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;
        Assert.Equal(layout, readBack.QualificationLayout);
    }

    [Fact]
    public async Task A_tournament_can_be_created_with_an_empty_qualification_layout()
    {
        TestTournament existing = await TestTournament.CreateAsync(api, s_playersBySeed);

        HttpResponseMessage created = await existing.Creator.PostAsJsonAsync(
            "/api/Tournaments",
            new CreateTournamentRequest { Title = "Spring cup", QualificationLayout = [] },
            TestTournament.JsonOptions,
            TestContext.Current.CancellationToken);
        await TestTournament.Succeeded(created);

        Assert.Empty((await created.Content.ReadFromJsonAsync<TournamentResponse>(
            TestTournament.JsonOptions, TestContext.Current.CancellationToken))!.QualificationLayout);
    }

    [Fact]
    public async Task A_request_without_a_qualification_layout_is_invalid_on_that_field()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);

        HttpResponseMessage response = await tournament.Creator.PutAsJsonAsync(
            $"/api/Tournaments/{tournament.Id}",
            new { title = "Spring cup" },
            TestTournament.JsonOptions,
            TestContext.Current.CancellationToken);

        Assert.Equal(
            new Dictionary<string, string[]> { ["qualificationLayout"] = ["The qualification layout is required."] },
            await TestTournament.FieldErrorsAsync(HttpStatusCode.BadRequest, response));
    }

    [Fact]
    public async Task An_updated_tournament_keeps_its_qualification_layout_as_sent()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        int[][] layout = [[12, 11, 10, 9], [1, 2]];

        HttpResponseMessage updated = await tournament.UpdateAsync(layout);
        await TestTournament.Succeeded(updated);

        Assert.Equal(layout, (await updated.Content.ReadFromJsonAsync<TournamentResponse>(
            TestTournament.JsonOptions, TestContext.Current.CancellationToken))!.QualificationLayout);
        Assert.Equal(layout, (await tournament.GetAsync()).QualificationLayout);
    }

    /// <summary>The API lists a match's players by id, not by seat.</summary>
    [Fact]
    public async Task Qualifications_follow_an_edited_preset_layout()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        int[][] layout = TestTournament.Preset("Long");
        layout[0][3] = 5;
        await TestTournament.Succeeded(await tournament.UpdateAsync(layout));

        await tournament.StartQualificationsAsync();

        List<string[]> matches = [.. (await tournament.MatchesAsync())
            .OrderBy(m => m.NumberInStage)
            .Select(m => m.MatchParticipants.Select(TestTournament.NameOf).Order(StringComparer.Ordinal).ToArray())];
        Assert.Equal(12, matches.Count);
        Assert.Equal(["S1", "S2", "S3", "S5"], matches[0]);
    }

    [Fact]
    public async Task A_qualification_layout_that_cant_be_played_is_saved_and_reported_when_qualifications_start()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await TestTournament.Succeeded(await tournament.UpdateAsync([[1, 14], [2]]));

        HttpResponseMessage response = await tournament.ChangeStageAsync(TournamentStage.Qualifications);

        Assert.Equal(
            new Dictionary<string, string[]>
            {
                ["qualificationLayout"] =
                [
                    "Match 1: seed 14 is outside 1-12.",
                    "Match 2 has 1 seed, but a match needs 2-4.",
                ],
            },
            await TestTournament.FieldErrorsAsync(HttpStatusCode.Conflict, response));
    }
}
