using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Cbo.Core.Paging;
using Cbo.Core.Topics;

namespace Cbo.Tests.Integration;

/// <summary>
/// The owner is credited as an author by listing them in the topic's authors, like anyone else.
/// </summary>
public class TopicAuthorsTests(ApiFactory api)
{
    [Fact]
    public async Task An_owner_listed_among_the_authors_is_credited_as_an_author()
    {
        (HttpClient owner, string ownerName, string otherName) = await AccountsAsync();

        TopicResponse topic = await CreateTopicAsync(owner, ownerName, otherName);

        Assert.True(topic.IsAuthor);
        Assert.Equal(
            [(ownerName, true, true), (otherName, false, true)],
            topic.Authors.Select(a => (a.Username, a.IsOwner, a.IsAuthor)));
    }

    [Fact]
    public async Task An_owner_left_out_of_the_authors_still_owns_the_topic_but_isnt_credited()
    {
        (HttpClient owner, string ownerName, string otherName) = await AccountsAsync();

        TopicResponse topic = await CreateTopicAsync(owner, otherName);

        Assert.False(topic.IsAuthor);
        Assert.True(topic.IsOwner);
        Assert.Equal(
            [(ownerName, true, false), (otherName, false, true)],
            topic.Authors.Select(a => (a.Username, a.IsOwner, a.IsAuthor)));
    }

    [Fact]
    public async Task The_owner_can_take_themselves_off_the_authors_and_back_on()
    {
        (HttpClient owner, string ownerName, string otherName) = await AccountsAsync();
        TopicResponse created = await CreateTopicAsync(owner, ownerName, otherName);

        TopicResponse withoutOwner = await UpdateAuthorsAsync(owner, created, otherName);
        Assert.False(withoutOwner.IsAuthor);
        Assert.Equal([ownerName, otherName], withoutOwner.Authors.Select(a => a.Username));

        // Listed in another case, as usernames compare like Identity compares them
        TopicResponse withOwner = await UpdateAuthorsAsync(owner, withoutOwner, ownerName.ToUpperInvariant());
        Assert.True(withOwner.IsAuthor);
        Assert.Equal([(ownerName, true, true)], withOwner.Authors.Select(a => (a.Username, a.IsOwner, a.IsAuthor)));
    }

    [Fact]
    public async Task The_topics_list_counts_only_the_authors()
    {
        (HttpClient owner, string ownerName, string otherName) = await AccountsAsync();
        TopicResponse credited = await CreateTopicAsync(owner, ownerName, otherName);
        TopicResponse uncredited = await CreateTopicAsync(owner, otherName);

        List<TopicListItemResponse> topics = (await owner.GetFromJsonAsync<PageResponse<TopicListItemResponse>>(
            "/api/Topics", TestTournament.JsonOptions, TestContext.Current.CancellationToken))!.Items;

        Assert.Equal(2, topics.Single(t => t.Id == credited.Id).AuthorCount);
        Assert.Equal(1, topics.Single(t => t.Id == uncredited.Id).AuthorCount);
    }

    private async Task<(HttpClient Owner, string OwnerName, string OtherName)> AccountsAsync()
    {
        api.SkipUnlessAvailable();
        List<string> names = await TestTournament.CreateAccountsAsync(api, "authors", 2);
        return (TestTournament.ClientFor(api, names[0]), names[0], names[1]);
    }

    private static CreateTopicRequest CreateRequest(IEnumerable<string> authors) => new()
    {
        Title = "Topic",
        Questions = [new CreateQuestionRequest { QuestionNumber = 1, Cost = 10, Text = "Question", Answer = "Answer" }],
        Authors = [.. authors.Select(username => new TopicAuthorRequest { Username = username })],
    };

    private static async Task<TopicResponse> CreateTopicAsync(HttpClient client, params string[] authors)
    {
        HttpResponseMessage created = await client.PostAsJsonAsync(
            "/api/Topics", CreateRequest(authors), TestTournament.JsonOptions, TestContext.Current.CancellationToken);
        await TestTournament.Succeeded(created);
        return (await created.Content.ReadFromJsonAsync<TopicResponse>(TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;
    }

    private static async Task<TopicResponse> UpdateAuthorsAsync(HttpClient client, TopicResponse topic, params string[] authors)
    {
        var update = new UpdateTopicRequest
        {
            Title = topic.Title,
            Questions = [.. topic.Questions.Select(q => new UpdateQuestionRequest
            {
                Id = q.Id,
                QuestionNumber = q.QuestionNumber,
                Cost = q.Cost,
                Text = q.Text,
                Answer = q.Answer,
            })],
            Authors = [.. authors.Select(username => new TopicAuthorRequest { Username = username })],
        };

        HttpResponseMessage updated = await client.PutAsJsonAsync(
            $"/api/Topics/{topic.Id}", update, TestTournament.JsonOptions, TestContext.Current.CancellationToken);
        await TestTournament.Succeeded(updated);
        return (await updated.Content.ReadFromJsonAsync<TopicResponse>(TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;
    }
}
