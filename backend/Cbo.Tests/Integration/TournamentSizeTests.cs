using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Cbo.Core.Domain;
using Cbo.Core.Tournaments;

namespace Cbo.Tests.Integration;

public class TournamentSizeTests(ApiFactory api)
{
    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    [Fact]
    public async Task A_tournament_created_without_a_size_has_the_default_size()
    {
        TestTournament existing = await TestTournament.CreateAsync(api, s_playersBySeed);

        HttpResponseMessage response = await existing.Creator.PostAsJsonAsync(
            "/api/Tournaments",
            new CreateTournamentRequest { Title = "Spring cup", QualificationLayout = [] },
            TestTournament.JsonOptions,
            TestContext.Current.CancellationToken);
        await TestTournament.Succeeded(response);
        TournamentResponse created = (await response.Content.ReadFromJsonAsync<TournamentResponse>(
            TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;

        TournamentResponse readBack = (await existing.Creator.GetFromJsonAsync<TournamentResponse>(
            $"/api/Tournaments/{created.Id}", TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;
        Assert.Equal(TournamentDefaults.TournamentSize, readBack.TournamentSize);
    }

    [Fact]
    public async Task A_size_without_a_playoff_bracket_is_invalid_on_that_field()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);

        HttpResponseMessage response = await tournament.Creator.PutAsJsonAsync(
            $"/api/Tournaments/{tournament.Id}",
            new UpdateTournamentRequest { Title = "Spring cup", TournamentSize = 13, QualificationLayout = [] },
            TestTournament.JsonOptions,
            TestContext.Current.CancellationToken);

        Assert.Equal(
            new Dictionary<string, string[]> { ["tournamentSize"] = ["The tournament size must be one of: 12."] },
            await TestTournament.FieldErrorsAsync(HttpStatusCode.BadRequest, response));
    }
}
