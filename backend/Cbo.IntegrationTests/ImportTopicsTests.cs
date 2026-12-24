using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Cbo.Core.Paging;
using Cbo.Core.Topics;

namespace Cbo.IntegrationTests;

public class ImportTopicsTests(ApiFactory api)
{
    [Fact]
    public async Task The_newest_import_comes_first_and_each_import_keeps_its_order()
    {
        string username = (await TestTournament.CreateAccountsAsync(api, "import", 1)).Single();
        HttpClient client = TestTournament.ClientFor(api, username);
        List<string> older = [.. Enumerable.Range(1, 20).Select(n => $"Older {n}")];
        List<string> newer = [.. Enumerable.Range(1, 20).Select(n => $"Newer {n}")];

        await ImportAsync(client, older);
        await ImportAsync(client, newer);

        PageResponse<TopicListItemResponse> page = (await client.GetFromJsonAsync<PageResponse<TopicListItemResponse>>(
            "/api/Topics?pageSize=100&isOwner=true", TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;
        Assert.Equal([.. newer, .. older], page.Items.Select(t => t.Title));
    }

    private static async Task ImportAsync(HttpClient client, IEnumerable<string> titles)
    {
        ImportTopicsRequest request = new()
        {
            IsAuthor = true,
            Topics = [.. titles.Select(title => new ImportTopicRequest
            {
                Title = title,
                Questions = [new CreateQuestionRequest { QuestionNumber = 1, Cost = 10, Text = "Question", Answer = "Answer" }],
            })],
        };

        await TestTournament.Succeeded(await client.PostAsJsonAsync(
            "/api/Topics/import", request, TestTournament.JsonOptions, TestContext.Current.CancellationToken));
    }
}
