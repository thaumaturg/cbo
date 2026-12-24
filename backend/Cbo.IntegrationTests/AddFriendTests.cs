using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Cbo.Core.Friends;

namespace Cbo.IntegrationTests;

public class AddFriendTests(ApiFactory api)
{
    [Fact]
    public async Task A_friend_can_be_added_by_username_in_another_case_but_only_once()
    {
        api.SkipUnlessAvailable();
        List<string> names = await TestTournament.CreateAccountsAsync(api, "friend", 2);
        HttpClient client = TestTournament.ClientFor(api, names[0]);

        await TestTournament.Succeeded(await AddFriendAsync(client, names[1].ToUpperInvariant()));
        HttpResponseMessage again = await AddFriendAsync(client, names[1]);

        await TestTournament.FailedWith(HttpStatusCode.Conflict, again);
        List<FriendResponse> friends = (await client.GetFromJsonAsync<List<FriendResponse>>(
            "/api/Friends", TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;
        Assert.Equal(names[1], Assert.Single(friends).Username);
    }

    private static Task<HttpResponseMessage> AddFriendAsync(HttpClient client, string username) =>
        client.PostAsJsonAsync(
            "/api/Friends", new AddFriendRequest { Username = username }, TestTournament.JsonOptions, TestContext.Current.CancellationToken);
}
