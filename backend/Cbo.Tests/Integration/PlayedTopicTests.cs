using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Core.Matches;
using Cbo.Core.Topics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Cbo.Tests.Integration;

/// <summary>
/// A played topic's content is locked, but its owner can still change its authors (ADR-0006, ADR-0017).
/// </summary>
public class PlayedTopicTests(ApiFactory api)
{
    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    private const string ContentLockedMessage = "This topic has been played in a match, so only its authors can be changed.";

    /// <summary>A change to a topic's content.</summary>
    public enum ContentChange
    {
        Title,
        Description,
        Cost,
        Text,
        Answer,
        Comment,
        AddedQuestion,
    }

    [Fact]
    public async Task The_owner_can_change_the_authors_of_a_played_topic()
    {
        (TestTournament tournament, _, TopicResponse topic) = await PlayedTopicAsync();
        List<string> coAuthors = await TestTournament.CreateAccountsAsync(api, "coauth", 1);
        string ownerName = topic.Authors.Single(a => a.IsOwner).Username;

        HttpResponseMessage updated = await TopicRequests.UpdateAsync(
            tournament.Creator, topic, TopicRequests.UpdateRequest(topic, [ownerName, coAuthors[0]]));

        await TestTournament.Succeeded(updated);
        TopicResponse saved = (await updated.Content.ReadFromJsonAsync<TopicResponse>(TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;
        Assert.Equal(new[] { ownerName, coAuthors[0] }.Order(), TopicRequests.AuthorNames(saved).Order());
    }

    [Theory]
    [InlineData(ContentChange.Title)]
    [InlineData(ContentChange.Description)]
    [InlineData(ContentChange.Cost)]
    [InlineData(ContentChange.Text)]
    [InlineData(ContentChange.Answer)]
    [InlineData(ContentChange.Comment)]
    [InlineData(ContentChange.AddedQuestion)]
    public async Task Changing_the_content_of_a_played_topic_is_a_conflict_and_changes_nothing(ContentChange change)
    {
        (TestTournament tournament, _, TopicResponse topic) = await PlayedTopicAsync();
        UpdateTopicRequest request = TopicRequests.UpdateRequest(topic, TopicRequests.AuthorNames(topic));
        UpdateQuestionRequest question = request.Questions.Single();
        switch (change)
        {
            case ContentChange.Title: request.Title = "Changed"; break;
            case ContentChange.Description: request.Description = "Changed"; break;
            case ContentChange.Cost: question.Cost += 10; break;
            case ContentChange.Text: question.Text = "Changed"; break;
            case ContentChange.Answer: question.Answer = "Changed"; break;
            case ContentChange.Comment: question.Comment = "Changed"; break;
            case ContentChange.AddedQuestion:
                request.Questions.Add(new UpdateQuestionRequest { QuestionNumber = 2, Cost = 10, Text = "New", Answer = "New" });
                break;
        }

        string detail = await TestTournament.FailedWith(HttpStatusCode.Conflict, await TopicRequests.UpdateAsync(tournament.Creator, topic, request));

        Assert.Equal(ContentLockedMessage, detail);
        TopicResponse after = await TopicRequests.GetAsync(tournament.Creator, topic.Id);
        Assert.Equal(topic.Title, after.Title);
        Assert.Equal(topic.Description, after.Description);
        Assert.Equivalent(topic.Questions, after.Questions, strict: true);
    }

    [Fact]
    public async Task Whitespace_that_the_server_trims_isnt_a_change_to_a_played_topic()
    {
        (TestTournament tournament, _, TopicResponse topic) = await PlayedTopicAsync();
        QuestionResponse question = topic.Questions.Single();
        // Anonymous, since the request types trim in their setters before the request is sent
        var request = new
        {
            Title = $"  {topic.Title} ",
            Description = " ",
            Questions = new[]
            {
                new { question.Id, question.QuestionNumber, question.Cost, Text = $"{question.Text}\n", question.Answer, Comment = "  " },
            },
            Authors = TopicRequests.AuthorNames(topic).Select(username => new { Username = username }),
        };

        await TestTournament.Succeeded(await tournament.Creator.PutAsJsonAsync(
            $"/api/Topics/{topic.Id}", request, TestTournament.JsonOptions, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_played_topic_saved_untrimmed_before_requests_were_trimmed_can_still_have_its_authors_changed()
    {
        (TestTournament tournament, _, TopicResponse topic) = await PlayedTopicAsync();
        using (IServiceScope scope = api.Services.CreateScope())
        {
            CboDbContext dbContext = scope.ServiceProvider.GetRequiredService<CboDbContext>();
            await dbContext.Topics.Where(t => t.Id == topic.Id).ExecuteUpdateAsync(
                setters => setters.SetProperty(t => t.Title, t => " " + t.Title + " ").SetProperty(t => t.Description, ""),
                TestContext.Current.CancellationToken);
            await dbContext.Questions.Where(q => q.TopicId == topic.Id).ExecuteUpdateAsync(
                setters => setters.SetProperty(q => q.Text, q => q.Text + "\n").SetProperty(q => q.Comment, " "),
                TestContext.Current.CancellationToken);
        }

        TopicResponse untrimmed = await TopicRequests.GetAsync(tournament.Creator, topic.Id);
        List<string> coAuthors = await TestTournament.CreateAccountsAsync(api, "coauth", 1);

        await TestTournament.Succeeded(await TopicRequests.UpdateAsync(
            tournament.Creator, untrimmed, TopicRequests.UpdateRequest(untrimmed, [.. TopicRequests.AuthorNames(untrimmed), coAuthors[0]])));
    }

    [Fact]
    public async Task A_player_of_the_match_that_played_the_topic_can_be_credited_as_its_author()
    {
        (TestTournament tournament, MatchResponse match, TopicResponse topic) = await PlayedTopicAsync();
        string ownerName = topic.Authors.Single(a => a.IsOwner).Username;
        string playerName = match.MatchParticipants.First().Username;

        await TestTournament.Succeeded(await TopicRequests.UpdateAsync(
            tournament.Creator, topic, TopicRequests.UpdateRequest(topic, [ownerName, playerName])));

        Assert.Contains(playerName, TopicRequests.AuthorNames(await TopicRequests.GetAsync(tournament.Creator, topic.Id)));
    }

    [Fact]
    public async Task A_played_topic_cant_be_deleted()
    {
        (TestTournament tournament, _, TopicResponse topic) = await PlayedTopicAsync();

        string detail = await TestTournament.FailedWith(HttpStatusCode.Conflict, await TopicRequests.DeleteAsync(tournament.Creator, topic.Id));

        Assert.Equal("This topic has been played in a match, so it can't be deleted.", detail);
    }

    /// <summary>
    /// A tournament in Qualifications, the first qualification match, and a topic of the Creator's that a round of
    /// that match has played, as its owner sees it.
    /// </summary>
    private async Task<(TestTournament Tournament, MatchResponse Match, TopicResponse Topic)> PlayedTopicAsync()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        MatchResponse match = (await tournament.MatchesAsync()).First(m => m.Type == MatchType.Qualification);
        (Guid topicId, _) = tournament.TakeUnplayedTopic();
        await TestTournament.Succeeded(await tournament.AddRoundAsync(match.Id, 1, topicId));

        TopicResponse topic = await TopicRequests.GetAsync(tournament.Creator, topicId);
        Assert.True(topic.IsPlayed);
        return (tournament, match, topic);
    }
}
