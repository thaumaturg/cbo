using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Cbo.Core.Accounts;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Core.Matches;
using Cbo.Core.Participants;
using Cbo.Core.Rounds;
using Cbo.Core.Tournaments;
using Cbo.Core.TournamentTopics;
using Microsoft.Extensions.DependencyInjection;

namespace Cbo.IntegrationTests;

/// <summary>How a participant is credited on a topic: as its owner and an author, as its owner only, or as a co-author.</summary>
public enum TopicRole
{
    OwnerAuthor,
    NonAuthorOwner,
    CoAuthor,
}

/// <summary>
/// A tournament in its own accounts, set up in the database ready for Start Qualifications, then played through the
/// API. Its Creator and an Organizer bring enough topics for every round. Players are named by the caller and seeded
/// in the order given.
/// </summary>
internal sealed class TestTournament
{
    public const int StaffTopicCount = 50;

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly Queue<(Guid TopicId, Guid QuestionId)> _unplayedTopics;

    private TestTournament(Guid id, HttpClient creator, HttpClient player, IEnumerable<(Guid, Guid)> topics)
    {
        Id = id;
        Creator = creator;
        Player = player;
        _unplayedTopics = new Queue<(Guid, Guid)>(topics);
    }

    public Guid Id { get; }

    /// <summary>The Creator's client.</summary>
    public HttpClient Creator { get; }

    /// <summary>The first player's client.</summary>
    public HttpClient Player { get; }

    /// <summary>
    /// Sets up a tournament in Preparations with these players, seeded in this order, and the Short preset layout.
    /// Player names must be at most 10 characters, letters and digits only.
    /// </summary>
    public static async Task<TestTournament> CreateAsync(ApiFactory api, IReadOnlyList<string> playersBySeed)
    {
        api.SkipUnlessAvailable();

        string suffix = Guid.NewGuid().ToString("N")[..5];
        using IServiceScope scope = api.Services.CreateScope();
        CboDbContext dbContext = scope.ServiceProvider.GetRequiredService<CboDbContext>();
        IJwtTokenService tokens = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

        ApplicationUser creator = Account($"creator_{suffix}");
        ApplicationUser organizer = Account($"organizer_{suffix}");
        List<ApplicationUser> players = [.. playersBySeed.Select(name => Account($"{name}_{suffix}"))];
        dbContext.Users.AddRange([creator, organizer, .. players]);

        Tournament tournament = new()
        {
            Title = $"Playoff {suffix}",
            CurrentStage = TournamentStage.Preparations,
            TournamentSize = 12,
            QualificationLayout = Preset("Short"),
            TopicsPerParticipantMax = StaffTopicCount,
            TopicsPerParticipantMin = 0,
        };
        dbContext.Tournaments.Add(tournament);

        TournamentParticipant creatorParticipant = Participant(tournament, creator, TournamentParticipantRole.Creator);
        TournamentParticipant organizerParticipant = Participant(tournament, organizer, TournamentParticipantRole.Organizer);
        dbContext.TournamentParticipants.AddRange(creatorParticipant, organizerParticipant);
        dbContext.TournamentParticipants.AddRange(players.Select((player, index) =>
        {
            TournamentParticipant participant = Participant(tournament, player, TournamentParticipantRole.Player);
            participant.Seed = index + 1;
            return participant;
        }));

        List<(Guid TopicId, Guid QuestionId)> topics = [];
        foreach ((ApplicationUser staff, TournamentParticipant participant) in new[] { (creator, creatorParticipant), (organizer, organizerParticipant) })
        {
            for (int priority = 0; priority < StaffTopicCount; priority++)
            {
                Topic topic = new()
                { Id = Guid.NewGuid(), Title = $"{staff.UserName} {priority}" };
                Question question = new()
                { Id = Guid.NewGuid(), QuestionNumber = 1, Cost = 10, Text = "Question", Answer = "Answer", TopicId = topic.Id };
                topic.Questions.Add(question);
                topic.TopicAuthors.Add(new TopicAuthor { ApplicationUserId = staff.Id, TopicId = topic.Id, IsOwner = true, IsAuthor = true });
                dbContext.Topics.Add(topic);
                dbContext.TournamentTopics.Add(new TournamentTopic
                {
                    PriorityIndex = priority,
                    TournamentId = tournament.Id,
                    TopicId = topic.Id,
                    TournamentParticipant = participant,
                    TournamentParticipantId = participant.Id,
                });
                topics.Add((topic.Id, question.Id));
            }
        }

        await dbContext.SaveChangesAsync();

        return new TestTournament(
            tournament.Id, Client(api, tokens.CreateToken(creator)), Client(api, tokens.CreateToken(players[0])), topics);
    }

    /// <summary>The name a player was created with.</summary>
    public static string NameOf(MatchParticipantResponse participant) => participant.Username[..participant.Username.LastIndexOf('_')];

    /// <summary>
    /// Creates this many accounts that take part in no tournament and returns their usernames. The prefix must be at
    /// most 6 characters, letters and digits only.
    /// </summary>
    public static async Task<List<string>> CreateAccountsAsync(ApiFactory api, string prefix, int count)
    {
        string suffix = Guid.NewGuid().ToString("N")[..5];
        using IServiceScope scope = api.Services.CreateScope();
        CboDbContext dbContext = scope.ServiceProvider.GetRequiredService<CboDbContext>();

        List<ApplicationUser> accounts = [.. Enumerable.Range(1, count).Select(index => Account($"{prefix}{index}_{suffix}"))];
        dbContext.Users.AddRange(accounts);
        await dbContext.SaveChangesAsync();

        return [.. accounts.Select(account => account.UserName!)];
    }

    /// <summary>A client signed in as the account with this username.</summary>
    public static HttpClient ClientFor(ApiFactory api, string username)
    {
        using IServiceScope scope = api.Services.CreateScope();
        CboDbContext dbContext = scope.ServiceProvider.GetRequiredService<CboDbContext>();
        IJwtTokenService tokens = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

        return Client(api, tokens.CreateToken(dbContext.Users.Single(u => u.UserName == username)));
    }

    /// <summary>A copy of the preset layout of this name for 12 players.</summary>
    public static int[][] Preset(string name) =>
        QualificationLayoutPresets.BySize[12].Single(preset => preset.Name == name).ToQualificationLayout();

    /// <summary>Saves the settings as the Creator, with this qualification layout and enough room for the staff's topics.</summary>
    public Task<HttpResponseMessage> UpdateAsync(int[][] qualificationLayout, string title = "Edited") =>
        Creator.PutAsJsonAsync(
            $"/api/Tournaments/{Id}",
            new UpdateTournamentRequest
            {
                Title = title,
                TopicsPerParticipantMax = StaffTopicCount,
                TopicsPerParticipantMin = 0,
                QualificationLayout = qualificationLayout,
            },
            JsonOptions);

    public Task<HttpResponseMessage> ChangeStageAsync(TournamentStage stage, HttpClient? client = null) =>
        (client ?? Creator).PatchAsJsonAsync($"/api/Tournaments/{Id}", new { stage }, JsonOptions);

    public async Task StartQualificationsAsync() => await Succeeded(await ChangeStageAsync(TournamentStage.Qualifications));

    /// <summary>Rolls the tournament back to this earlier stage and returns it as the response gives it.</summary>
    public async Task<TournamentResponse> RolledBackAsync(TournamentStage stage)
    {
        HttpResponseMessage rolledBack = await ChangeStageAsync(stage);
        await Succeeded(rolledBack);
        return (await rolledBack.Content.ReadFromJsonAsync<TournamentResponse>(JsonOptions))!;
    }

    /// <summary>Plays every qualification match. Each player scores the same in every match: 0 unless given.</summary>
    public async Task PlayQualificationsAsync(IReadOnlyDictionary<string, int>? scoreOf = null)
    {
        foreach (MatchResponse match in (await MatchesAsync()).Where(m => m.Type == MatchType.Qualification))
        {
            await PlayAsync(match, match.MatchParticipants.ToDictionary(NameOf, p => scoreOf?.GetValueOrDefault(NameOf(p)) ?? 0));
        }
    }

    /// <summary>Starts Qualifications, plays them with no scores, so qualification places follow the seeds, and starts the Playoff.</summary>
    public async Task StartPlayoffWithPlacesBySeedAsync()
    {
        await StartQualificationsAsync();
        await PlayQualificationsAsync();
        await Succeeded(await ChangeStageAsync(TournamentStage.Playoff));
    }

    public async Task<TournamentResponse> GetAsync() =>
        (await Creator.GetFromJsonAsync<TournamentResponse>($"/api/Tournaments/{Id}", JsonOptions))!;

    public async Task<List<MatchResponse>> MatchesAsync() =>
        (await Creator.GetFromJsonAsync<List<MatchResponse>>($"/api/Tournaments/{Id}/matches", JsonOptions))!;

    public async Task<MatchDetailResponse> MatchAsync(Guid matchId) =>
        (await Creator.GetFromJsonAsync<MatchDetailResponse>($"/api/Tournaments/{Id}/matches/{matchId}", JsonOptions))!;

    public async Task<MatchResponse> MatchAsync(BracketPosition position) =>
        (await MatchesAsync()).Single(m => m.BracketPosition == position);

    /// <summary>Every topic of the tournament as the match's rounds are offered them.</summary>
    public async Task<List<MatchTopicResponse>> MatchTopicsAsync(Guid matchId) =>
        (await Creator.GetFromJsonAsync<List<MatchTopicResponse>>($"/api/Tournaments/{Id}/matches/{matchId}/topics", JsonOptions))!;

    /// <summary>Plays every round of the match: each player scores their score in the first round and nothing after.</summary>
    public async Task PlayAsync(MatchResponse match, IReadOnlyDictionary<string, int> scores)
    {
        for (int round = 1; round <= match.Type.RoundsToPlay(); round++)
        {
            (Guid topicId, Guid questionId) = _unplayedTopics.Dequeue();
            CreateRoundRequest request = new()
            {
                NumberInMatch = round,
                TopicId = topicId,
                IsOverrideMode = round == 1,
                Answers = round == 1
                    ? [.. match.MatchParticipants.Select(p => new CreateRoundAnswerRequest
                    {
                        QuestionId = questionId,
                        MatchParticipantId = p.Id,
                        OverrideCost = scores[NameOf(p)],
                    })]
                    : [],
            };

            await Succeeded(await Creator.PostAsJsonAsync($"/api/Tournaments/{Id}/matches/{match.Id}/rounds", request, JsonOptions));
        }
    }

    /// <summary>Changes the scores of a played match's first round, which <see cref="PlayAsync"/> scores in.</summary>
    public async Task<HttpResponseMessage> RescoreAsync(Guid matchId, IReadOnlyDictionary<string, int> scores)
    {
        MatchDetailResponse match = await MatchAsync(matchId);
        RoundResponse round = match.Rounds.Single(r => r.NumberInMatch == 1);
        UpdateRoundRequest request = new()
        {
            NumberInMatch = 1,
            TopicId = round.TopicId,
            IsOverrideMode = true,
            Answers = [.. match.MatchParticipants.Select(p => new UpdateRoundAnswerRequest
            {
                QuestionId = round.Questions[0].Id,
                MatchParticipantId = p.Id,
                OverrideCost = scores.GetValueOrDefault(NameOf(p)),
            })],
        };

        return await Creator.PutAsJsonAsync($"/api/Tournaments/{Id}/matches/{matchId}/rounds/1", request, JsonOptions);
    }

    /// <summary>Adds a round with an unplayed topic and no answers.</summary>
    public Task<HttpResponseMessage> AddRoundAsync(Guid matchId, int numberInMatch) =>
        AddRoundAsync(matchId, numberInMatch, TakeUnplayedTopic().TopicId);

    /// <summary>Adds a round with this topic and no answers.</summary>
    public Task<HttpResponseMessage> AddRoundAsync(Guid matchId, int numberInMatch, Guid topicId)
    {
        CreateRoundRequest request = new()
        { NumberInMatch = numberInMatch, TopicId = topicId, IsOverrideMode = false, Answers = [] };
        return Creator.PostAsJsonAsync($"/api/Tournaments/{Id}/matches/{matchId}/rounds", request, JsonOptions);
    }

    /// <summary>
    /// Changes the round to this topic in override mode: each player scores their score on its first question.
    /// </summary>
    public async Task<HttpResponseMessage> ChangeRoundAsync(
        Guid matchId, int roundNumber, (Guid TopicId, Guid QuestionId) topic, IReadOnlyDictionary<string, int> scores)
    {
        MatchDetailResponse match = await MatchAsync(matchId);
        UpdateRoundRequest request = new()
        {
            NumberInMatch = roundNumber,
            TopicId = topic.TopicId,
            IsOverrideMode = true,
            Answers = [.. match.MatchParticipants.Select(p => new UpdateRoundAnswerRequest
            {
                QuestionId = topic.QuestionId,
                MatchParticipantId = p.Id,
                OverrideCost = scores.GetValueOrDefault(NameOf(p)),
            })],
        };

        return await Creator.PutAsJsonAsync($"/api/Tournaments/{Id}/matches/{matchId}/rounds/{roundNumber}", request, JsonOptions);
    }

    /// <summary>Changes the round to this topic with no answers.</summary>
    public Task<HttpResponseMessage> ChangeRoundTopicAsync(Guid matchId, int roundNumber, Guid topicId)
    {
        UpdateRoundRequest request = new()
        { NumberInMatch = roundNumber, TopicId = topicId, IsOverrideMode = false, Answers = [] };
        return Creator.PutAsJsonAsync($"/api/Tournaments/{Id}/matches/{matchId}/rounds/{roundNumber}", request, JsonOptions);
    }

    /// <summary>A topic of the tournament that no round has been given yet, with its only question.</summary>
    public (Guid TopicId, Guid QuestionId) TakeUnplayedTopic() => _unplayedTopics.Dequeue();

    /// <summary>
    /// Has the participant with this username bring a new topic of their own with one question, at this priority, set
    /// up in the database. Unless <paramref name="ownerIsAuthor"/> is false, they are its author too. Returns the
    /// topic's id.
    /// </summary>
    public async Task<Guid> BringNewTopicAsync(ApiFactory api, string username, int priorityIndex, bool ownerIsAuthor = true)
    {
        using IServiceScope scope = api.Services.CreateScope();
        CboDbContext dbContext = scope.ServiceProvider.GetRequiredService<CboDbContext>();
        ApplicationUser owner = dbContext.Users.Single(u => u.UserName == username);

        Topic topic = new()
        { Id = Guid.NewGuid(), Title = $"{username} topic {priorityIndex}" };
        topic.Questions.Add(new Question { Id = Guid.NewGuid(), QuestionNumber = 1, Cost = 10, Text = "Question", Answer = "Answer", TopicId = topic.Id });
        topic.TopicAuthors.Add(new TopicAuthor { ApplicationUserId = owner.Id, TopicId = topic.Id, IsOwner = true, IsAuthor = ownerIsAuthor });
        dbContext.Topics.Add(topic);
        await dbContext.SaveChangesAsync();

        await BringAsync(api, username, topic.Id, priorityIndex);
        return topic.Id;
    }

    /// <summary>
    /// Creates this many topics owned and written by the account with this username, each with one question, set up
    /// in the database without bringing them. Returns their ids.
    /// </summary>
    public static async Task<List<Guid>> CreateOwnedTopicsAsync(ApiFactory api, string username, int count)
    {
        using IServiceScope scope = api.Services.CreateScope();
        CboDbContext dbContext = scope.ServiceProvider.GetRequiredService<CboDbContext>();
        ApplicationUser owner = dbContext.Users.Single(u => u.UserName == username);

        List<Topic> topics = [.. Enumerable.Range(0, count).Select(index =>
        {
            Topic topic = new() { Id = Guid.NewGuid(), Title = $"{username} own {index}" };
            topic.Questions.Add(new Question { Id = Guid.NewGuid(), QuestionNumber = 1, Cost = 10, Text = "Question", Answer = "Answer", TopicId = topic.Id });
            topic.TopicAuthors.Add(new TopicAuthor { ApplicationUserId = owner.Id, TopicId = topic.Id, IsOwner = true, IsAuthor = true });
            return topic;
        })];
        dbContext.Topics.AddRange(topics);
        await dbContext.SaveChangesAsync();

        return [.. topics.Select(topic => topic.Id)];
    }

    /// <summary>Makes the account with this username a co-author of the topic, set up in the database.</summary>
    public static async Task AddCoAuthorAsync(ApiFactory api, string username, Guid topicId)
    {
        using IServiceScope scope = api.Services.CreateScope();
        CboDbContext dbContext = scope.ServiceProvider.GetRequiredService<CboDbContext>();
        ApplicationUser coAuthor = dbContext.Users.Single(u => u.UserName == username);

        dbContext.TopicAuthors.Add(new TopicAuthor { ApplicationUserId = coAuthor.Id, TopicId = topicId, IsOwner = false, IsAuthor = true });
        await dbContext.SaveChangesAsync();
    }

    /// <summary>A tournament topic that no round has been given yet, on which the participant with this username has this role.</summary>
    public async Task<Guid> TopicHeldByAsync(ApiFactory api, string username, TopicRole role)
    {
        if (role != TopicRole.CoAuthor)
            return await BringNewTopicAsync(api, username, priorityIndex: 0, ownerIsAuthor: role == TopicRole.OwnerAuthor);

        (Guid topicId, _) = TakeUnplayedTopic();
        await AddCoAuthorAsync(api, username, topicId);
        return topicId;
    }

    /// <summary>
    /// Has the participant with this username bring this existing topic, which they own, at this priority, set up in
    /// the database.
    /// </summary>
    public async Task BringAsync(ApiFactory api, string username, Guid topicId, int priorityIndex)
    {
        using IServiceScope scope = api.Services.CreateScope();
        CboDbContext dbContext = scope.ServiceProvider.GetRequiredService<CboDbContext>();
        TournamentParticipant participant = dbContext.TournamentParticipants
            .Single(tp => tp.TournamentId == Id && tp.ApplicationUser!.UserName == username);

        dbContext.TournamentTopics.Add(new TournamentTopic
        {
            PriorityIndex = priorityIndex,
            TournamentId = Id,
            TopicId = topicId,
            TournamentParticipantId = participant.Id,
        });
        await dbContext.SaveChangesAsync();
    }

    /// <summary>The tournament topics the client's participant brings, in priority order, as the API gives them.</summary>
    public async Task<List<TournamentTopicResponse>> MyTopicsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<List<TournamentTopicResponse>>($"/api/Tournaments/{Id}/topics", JsonOptions))!;

    /// <summary>Saves the client's participant's tournament topics through the API, these topics at these positions.</summary>
    public Task<HttpResponseMessage> SetMyTopicsAsync(HttpClient client, IEnumerable<TournamentTopicRequest> topics) =>
        client.PutAsJsonAsync($"/api/Tournaments/{Id}/topics", topics.ToList(), JsonOptions);

    /// <summary>Saves the client's participant's tournament topics through the API, these topics in this order with no gaps.</summary>
    public Task<HttpResponseMessage> SetMyTopicsAsync(HttpClient client, IEnumerable<Guid> topicIds) =>
        SetMyTopicsAsync(client, topicIds.Select((topicId, index) => new TournamentTopicRequest { TopicId = topicId, PriorityIndex = index }));

    public Task<HttpResponseMessage> DeleteRoundAsync(Guid matchId, int roundNumber) =>
        Creator.DeleteAsync($"/api/Tournaments/{Id}/matches/{matchId}/rounds/{roundNumber}");

    public async Task<List<ParticipantResponse>> PlayersAsync() =>
        (await Creator.GetFromJsonAsync<List<ParticipantResponse>>($"/api/Tournaments/{Id}/participants?role=Player", JsonOptions))!;

    public async Task<List<ParticipantResponse>> ParticipantsAsync() =>
        (await Creator.GetFromJsonAsync<List<ParticipantResponse>>($"/api/Tournaments/{Id}/participants", JsonOptions))!;

    public Task<HttpResponseMessage> AddParticipantAsync(string username, TournamentParticipantRole role) =>
        Creator.PostAsJsonAsync($"/api/Tournaments/{Id}/participants", new CreateParticipantRequest { Username = username, Role = role }, JsonOptions);

    public Task<HttpResponseMessage> RemoveParticipantAsync(Guid participantId) =>
        Creator.DeleteAsync($"/api/Tournaments/{Id}/participants/{participantId}");

    public Task<HttpResponseMessage> ChangeRoleAsync(Guid participantId, TournamentParticipantRole role) =>
        Creator.PutAsJsonAsync($"/api/Tournaments/{Id}/participants/{participantId}", new UpdateParticipantRequest { Role = role }, JsonOptions);

    /// <summary>Unlocks the participant's topics, as the Creator unless another client is given.</summary>
    public Task<HttpResponseMessage> UnlockTopicsAsync(Guid participantId, HttpClient? client = null) =>
        (client ?? Creator).PostAsync($"/api/Tournaments/{Id}/participants/{participantId}/unlock-topics", content: null);

    /// <summary>Locks the participant's topics, as the Creator unless another client is given.</summary>
    public Task<HttpResponseMessage> LockTopicsAsync(Guid participantId, HttpClient? client = null) =>
        (client ?? Creator).PostAsync($"/api/Tournaments/{Id}/participants/{participantId}/lock-topics", content: null);

    public Task<HttpResponseMessage> ConfirmAsync(Guid matchId, HttpClient? client = null) =>
        (client ?? Creator).PostAsync($"/api/Tournaments/{Id}/matches/{matchId}/confirm", content: null);

    /// <summary>Plays the existing match at this bracket position with these scores and confirms it.</summary>
    public async Task<MatchDetailResponse> PlayAndConfirmAsync(BracketPosition position, IReadOnlyDictionary<string, int> scores) =>
        await PlayAndConfirmAsync(await MatchAsync(position), scores);

    public async Task<MatchDetailResponse> PlayAndConfirmAsync(MatchResponse match, IReadOnlyDictionary<string, int> scores)
    {
        await PlayAsync(match, scores);
        HttpResponseMessage confirmed = await ConfirmAsync(match.Id);
        await Succeeded(confirmed);
        return (await confirmed.Content.ReadFromJsonAsync<MatchDetailResponse>(JsonOptions))!;
    }

    public Task<HttpResponseMessage> ReopenAsync(Guid matchId, HttpClient? client = null) =>
        (client ?? Creator).PostAsync($"/api/Tournaments/{Id}/matches/{matchId}/reopen", content: null);

    /// <summary>Reopens the match and returns it as the response gives it.</summary>
    public async Task<MatchDetailResponse> ReopenedAsync(Guid matchId)
    {
        HttpResponseMessage reopened = await ReopenAsync(matchId);
        await Succeeded(reopened);
        return (await reopened.Content.ReadFromJsonAsync<MatchDetailResponse>(JsonOptions))!;
    }

    /// <summary>
    /// Plays and confirms every playoff match and the Final as they are created, each with no ties, until the Final
    /// is decided.
    /// </summary>
    public async Task PlayOutPlayoffAsync()
    {
        int[] untied = [40, 30, 20, 10];
        while ((await MatchesAsync()).FirstOrDefault(m => m.BracketPosition is not null && m.ConfirmedAt is null) is MatchResponse match)
            await PlayAndConfirmAsync(match, match.MatchParticipants.Select((p, seat) => (Name: NameOf(p), Score: untied[seat])).ToDictionary());
    }

    /// <summary>Fails with the response body unless the request succeeded.</summary>
    public static async Task Succeeded(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
            Assert.Fail($"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri} gave {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }

    /// <summary>Asserts the request failed with this status, and returns the problem's detail.</summary>
    public static async Task<string> FailedWith(HttpStatusCode status, HttpResponseMessage response)
    {
        string body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"Expected {(int)status}, got {(int)response.StatusCode}: {body}");
        return JsonDocument.Parse(body).RootElement.TryGetProperty("detail", out JsonElement detail) ? detail.GetString() ?? string.Empty : string.Empty;
    }

    /// <summary>Asserts the request failed with this status, and returns the problem's errors by field.</summary>
    public static async Task<Dictionary<string, string[]>> FieldErrorsAsync(HttpStatusCode status, HttpResponseMessage response)
    {
        await FailedWith(status, response);
        using JsonDocument problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return problem.RootElement.TryGetProperty("errors", out JsonElement errors)
            ? errors.Deserialize<Dictionary<string, string[]>>()!
            : [];
    }

    private static ApplicationUser Account(string userName) => new()
    {
        Id = Guid.NewGuid(),
        UserName = userName,
        NormalizedUserName = userName.ToUpperInvariant(),
        Email = $"{userName}@example.com",
        NormalizedEmail = $"{userName}@example.com".ToUpperInvariant(),
        SecurityStamp = Guid.NewGuid().ToString(),
    };

    private static TournamentParticipant Participant(Tournament tournament, ApplicationUser user, TournamentParticipantRole role) => new()
    {
        Id = Guid.NewGuid(),
        Role = role,
        TournamentId = tournament.Id,
        Tournament = tournament,
        ApplicationUserId = user.Id,
    };

    private static HttpClient Client(ApiFactory api, string token)
    {
        HttpClient client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
