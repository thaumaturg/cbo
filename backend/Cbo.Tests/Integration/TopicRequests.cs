using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Cbo.Core.Topics;

namespace Cbo.Tests.Integration;

/// <summary>Reads, updates and deletes topics through the API.</summary>
internal static class TopicRequests
{
    public static async Task<TopicResponse> GetAsync(HttpClient client, Guid topicId) =>
        (await client.GetFromJsonAsync<TopicResponse>(
            $"/api/Topics/{topicId}", TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;

    /// <summary>The usernames credited as the topic's authors.</summary>
    public static IEnumerable<string> AuthorNames(TopicResponse topic) =>
        topic.Authors.Where(a => a.IsAuthor).Select(a => a.Username);

    /// <summary>The topic's content as it is, with these authors.</summary>
    public static UpdateTopicRequest UpdateRequest(TopicResponse topic, IEnumerable<string> authors) => new()
    {
        Title = topic.Title,
        Description = topic.Description,
        Questions = [.. topic.Questions.Select(q => new UpdateQuestionRequest
        {
            Id = q.Id,
            QuestionNumber = q.QuestionNumber,
            Cost = q.Cost,
            Text = q.Text,
            Answer = q.Answer,
            Comment = q.Comment,
        })],
        Authors = [.. authors.Select(username => new TopicAuthorRequest { Username = username })],
    };

    /// <summary>The topic's content as it is with this title, and its authors as they are.</summary>
    public static UpdateTopicRequest RetitleRequest(TopicResponse topic, string title)
    {
        UpdateTopicRequest request = UpdateRequest(topic, AuthorNames(topic));
        request.Title = title;
        return request;
    }

    public static Task<HttpResponseMessage> UpdateAsync(HttpClient client, TopicResponse topic, UpdateTopicRequest request) =>
        client.PutAsJsonAsync($"/api/Topics/{topic.Id}", request, TestTournament.JsonOptions, TestContext.Current.CancellationToken);

    public static Task<HttpResponseMessage> DeleteAsync(HttpClient client, Guid topicId) =>
        client.DeleteAsync($"/api/Topics/{topicId}", TestContext.Current.CancellationToken);
}
