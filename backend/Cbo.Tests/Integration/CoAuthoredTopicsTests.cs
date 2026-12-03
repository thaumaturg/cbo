using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Cbo.Core.Paging;
using Cbo.Core.Topics;

namespace Cbo.Tests.Integration;

public class CoAuthoredTopicsTests(ApiFactory api)
{
    [Fact]
    public async Task The_topics_list_has_the_topics_a_user_owns_and_those_they_co_author()
    {
        (HttpClient owner, string ownerName, HttpClient coAuthor, string coAuthorName) = await AccountsAsync();
        Guid sharedId = await CreateTopicAsync(owner, "Shared", coAuthorName);
        Guid ownId = await CreateTopicAsync(coAuthor, "Own");

        List<TopicListItemResponse> topics = await TopicsAsync(coAuthor);

        Assert.Equal(new[] { ownId, sharedId }.Order(), topics.Select(t => t.Id).Order());
        TopicListItemResponse shared = topics.Single(t => t.Id == sharedId);
        Assert.False(shared.IsOwner);
        Assert.True(shared.IsAuthor);
        Assert.Equal(ownerName, shared.OwnerUsername);
        TopicListItemResponse own = topics.Single(t => t.Id == ownId);
        Assert.True(own.IsOwner);
        Assert.Equal(coAuthorName, own.OwnerUsername);
    }

    [Fact]
    public async Task The_is_owner_filter_splits_owned_topics_from_co_authored_ones()
    {
        (HttpClient owner, _, HttpClient coAuthor, string coAuthorName) = await AccountsAsync();
        Guid sharedId = await CreateTopicAsync(owner, "Shared", coAuthorName);
        Guid ownId = await CreateTopicAsync(coAuthor, "Own");

        Assert.Equal([ownId], (await TopicsAsync(coAuthor, "?isOwner=true")).Select(t => t.Id));
        Assert.Equal([sharedId], (await TopicsAsync(coAuthor, "?isOwner=false")).Select(t => t.Id));
    }

    [Fact]
    public async Task A_co_author_can_view_the_topic_but_not_change_or_delete_it()
    {
        (HttpClient owner, _, HttpClient coAuthor, string coAuthorName) = await AccountsAsync();
        Guid topicId = await CreateTopicAsync(owner, "Shared", coAuthorName);

        HttpResponseMessage viewed = await coAuthor.GetAsync($"/api/Topics/{topicId}", TestContext.Current.CancellationToken);
        await TestTournament.Succeeded(viewed);
        TopicResponse topic = (await viewed.Content.ReadFromJsonAsync<TopicResponse>(TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;
        Assert.False(topic.IsOwner);
        Assert.True(topic.IsAuthor);

        var update = new UpdateTopicRequest
        {
            Title = "Changed",
            IsAuthor = true,
            Questions = [.. topic.Questions.Select(q => new UpdateQuestionRequest
            {
                Id = q.Id,
                QuestionNumber = q.QuestionNumber,
                Cost = q.Cost,
                Text = q.Text,
                Answer = q.Answer,
            })],
            Authors = [],
        };
        await TestTournament.FailedWith(
            HttpStatusCode.Forbidden,
            await coAuthor.PutAsJsonAsync($"/api/Topics/{topicId}", update, TestTournament.JsonOptions, TestContext.Current.CancellationToken));
        await TestTournament.FailedWith(
            HttpStatusCode.Forbidden,
            await coAuthor.DeleteAsync($"/api/Topics/{topicId}", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Someone_who_is_neither_owner_nor_co_author_cant_view_the_topic()
    {
        (HttpClient owner, _, HttpClient other, _) = await AccountsAsync();
        Guid topicId = await CreateTopicAsync(owner, "Private");

        await TestTournament.FailedWith(
            HttpStatusCode.Forbidden,
            await other.GetAsync($"/api/Topics/{topicId}", TestContext.Current.CancellationToken));
        Assert.Empty(await TopicsAsync(other));
    }

    private async Task<(HttpClient Owner, string OwnerName, HttpClient Other, string OtherName)> AccountsAsync()
    {
        api.SkipUnlessAvailable();
        List<string> names = await TestTournament.CreateAccountsAsync(api, "coauth", 2);
        return (TestTournament.ClientFor(api, names[0]), names[0], TestTournament.ClientFor(api, names[1]), names[1]);
    }

    private static async Task<Guid> CreateTopicAsync(HttpClient client, string title, params string[] coAuthors)
    {
        var request = new CreateTopicRequest
        {
            Title = title,
            IsAuthor = true,
            Questions = [new CreateQuestionRequest { QuestionNumber = 1, Cost = 10, Text = "Question", Answer = "Answer" }],
            Authors = [.. coAuthors.Select(username => new TopicAuthorRequest { Username = username })],
        };

        HttpResponseMessage created = await client.PostAsJsonAsync("/api/Topics", request, TestTournament.JsonOptions, TestContext.Current.CancellationToken);
        await TestTournament.Succeeded(created);
        return (await created.Content.ReadFromJsonAsync<TopicResponse>(TestTournament.JsonOptions, TestContext.Current.CancellationToken))!.Id;
    }

    private static async Task<List<TopicListItemResponse>> TopicsAsync(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<PageResponse<TopicListItemResponse>>(
            $"/api/Topics{query}", TestTournament.JsonOptions, TestContext.Current.CancellationToken))!.Items;
}
