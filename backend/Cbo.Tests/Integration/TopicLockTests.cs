using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Core.Participants;
using Cbo.Core.TournamentTopics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Cbo.Tests.Integration;

public class TopicLockTests(ApiFactory api)
{
    private const string OutsideStagesMessage = "Topics can only be locked or unlocked during the Qualifications or the Playoff.";

    private static readonly string[] s_playersBySeed = ["S1", "S2", "S3", "S4", "S5", "S6", "S7", "S8", "S9", "S10", "S11", "S12"];

    [Fact]
    public async Task Nobody_is_locked_in_preparations_and_everyone_is_locked_once_qualifications_start()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        Assert.All(await tournament.ParticipantsAsync(), p => Assert.False(p.AreTopicsLocked));

        await tournament.StartQualificationsAsync();

        Assert.All(await tournament.ParticipantsAsync(), p => Assert.True(p.AreTopicsLocked));
    }

    [Fact]
    public async Task The_creator_can_unlock_a_participant_and_lock_them_again()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        ParticipantResponse organizer = await OrganizerAsync(tournament);

        Assert.False((await ParticipantFrom(await tournament.UnlockTopicsAsync(organizer.Id))).AreTopicsLocked);
        Assert.False((await ParticipantAsync(tournament, organizer.Id)).AreTopicsLocked);
        Assert.All((await tournament.ParticipantsAsync()).Where(p => p.Id != organizer.Id), p => Assert.True(p.AreTopicsLocked));

        Assert.True((await ParticipantFrom(await tournament.LockTopicsAsync(organizer.Id))).AreTopicsLocked);
        Assert.True((await ParticipantAsync(tournament, organizer.Id)).AreTopicsLocked);
    }

    [Fact]
    public async Task A_participant_can_lock_their_own_topics_but_not_unlock_them()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        ParticipantResponse organizer = await OrganizerAsync(tournament);
        HttpClient organizerClient = TestTournament.ClientFor(api, organizer.Username);

        await TestTournament.FailedWith(HttpStatusCode.Forbidden, await tournament.UnlockTopicsAsync(organizer.Id, organizerClient));
        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync(organizer.Id));

        await TestTournament.Succeeded(await tournament.LockTopicsAsync(organizer.Id, organizerClient));
        Assert.True((await ParticipantAsync(tournament, organizer.Id)).AreTopicsLocked);
    }

    [Fact]
    public async Task A_participant_can_neither_lock_nor_unlock_someone_else()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        ParticipantResponse organizer = await OrganizerAsync(tournament);
        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync(organizer.Id));

        await TestTournament.FailedWith(HttpStatusCode.Forbidden, await tournament.LockTopicsAsync(organizer.Id, tournament.Player));
        await TestTournament.FailedWith(HttpStatusCode.Forbidden, await tournament.UnlockTopicsAsync(organizer.Id, tournament.Player));
        Assert.False((await ParticipantAsync(tournament, organizer.Id)).AreTopicsLocked);
    }

    [Fact]
    public async Task Topics_cant_be_locked_or_unlocked_in_preparations()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        ParticipantResponse organizer = await OrganizerAsync(tournament);

        Assert.Equal(OutsideStagesMessage, await TestTournament.FailedWith(HttpStatusCode.Conflict, await tournament.UnlockTopicsAsync(organizer.Id)));
        Assert.Equal(OutsideStagesMessage, await TestTournament.FailedWith(HttpStatusCode.Conflict, await tournament.LockTopicsAsync(organizer.Id)));
    }

    [Fact]
    public async Task Topics_cant_be_locked_or_unlocked_once_ended()
    {
        TestTournament tournament = await EndedAsync();
        ParticipantResponse organizer = await OrganizerAsync(tournament);

        Assert.Equal(OutsideStagesMessage, await TestTournament.FailedWith(HttpStatusCode.Conflict, await tournament.UnlockTopicsAsync(organizer.Id)));
        Assert.Equal(OutsideStagesMessage, await TestTournament.FailedWith(HttpStatusCode.Conflict, await tournament.LockTopicsAsync(organizer.Id)));
    }

    [Fact]
    public async Task Topics_can_be_unlocked_and_locked_in_the_playoff()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartPlayoffWithPlacesBySeedAsync();
        ParticipantResponse organizer = await OrganizerAsync(tournament);

        Assert.False((await ParticipantFrom(await tournament.UnlockTopicsAsync(organizer.Id))).AreTopicsLocked);
        Assert.True((await ParticipantFrom(await tournament.LockTopicsAsync(organizer.Id))).AreTopicsLocked);
    }

    [Fact]
    public async Task Unlocking_or_locking_twice_is_harmless()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        ParticipantResponse organizer = await OrganizerAsync(tournament);

        await TestTournament.Succeeded(await tournament.LockTopicsAsync(organizer.Id));
        Assert.True((await ParticipantAsync(tournament, organizer.Id)).AreTopicsLocked);

        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync(organizer.Id));
        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync(organizer.Id));
        Assert.False((await ParticipantAsync(tournament, organizer.Id)).AreTopicsLocked);
    }

    [Fact]
    public async Task An_unknown_participant_cant_be_unlocked_or_locked()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        Guid otherTournamentsParticipant = (await OrganizerAsync(await TestTournament.CreateAsync(api, s_playersBySeed))).Id;

        await TestTournament.FailedWith(HttpStatusCode.NotFound, await tournament.UnlockTopicsAsync(otherTournamentsParticipant));
        await TestTournament.FailedWith(HttpStatusCode.NotFound, await tournament.LockTopicsAsync(otherTournamentsParticipant));
    }

    [Fact]
    public async Task Start_qualifications_locks_everyone_whatever_was_stored_before()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        using (IServiceScope scope = api.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<CboDbContext>().TournamentParticipants
                .Where(tp => tp.TournamentId == tournament.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(tp => tp.TopicsUnlocked, true), TestContext.Current.CancellationToken);
        }

        await tournament.StartQualificationsAsync();

        Assert.All(await tournament.ParticipantsAsync(), p => Assert.True(p.AreTopicsLocked));
    }

    [Fact]
    public async Task Rolling_back_to_preparations_and_starting_again_locks_everyone()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync((await OrganizerAsync(tournament)).Id));

        await tournament.RolledBackAsync(TournamentStage.Preparations);
        await tournament.StartQualificationsAsync();

        Assert.All(await tournament.ParticipantsAsync(), p => Assert.True(p.AreTopicsLocked));
    }

    [Fact]
    public async Task An_unlock_is_kept_through_start_playoff_end_tournament_and_roll_back_to_the_playoff()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        ParticipantResponse player = (await tournament.PlayersAsync())[0];
        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync(player.Id));

        await tournament.PlayQualificationsAsync();
        await TestTournament.Succeeded(await tournament.ChangeStageAsync(TournamentStage.Playoff));
        Assert.False((await ParticipantAsync(tournament, player.Id)).AreTopicsLocked);

        await tournament.PlayOutPlayoffAsync();
        await TestTournament.Succeeded(await tournament.ChangeStageAsync(TournamentStage.Ended));
        Assert.All(await tournament.ParticipantsAsync(), p => Assert.False(p.AreTopicsLocked));

        await tournament.RolledBackAsync(TournamentStage.Playoff);
        List<ParticipantResponse> participants = await tournament.ParticipantsAsync();
        Assert.False(participants.Single(p => p.Id == player.Id).AreTopicsLocked);
        Assert.All(participants.Where(p => p.Id != player.Id), p => Assert.True(p.AreTopicsLocked));
    }

    [Fact]
    public async Task The_query_form_finds_the_same_locked_participants_and_their_topics_in_the_database()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        ParticipantResponse organizer = await OrganizerAsync(tournament);
        await TestTournament.Succeeded(await tournament.UnlockTopicsAsync(organizer.Id));
        List<ParticipantResponse> participants = await tournament.ParticipantsAsync();

        using IServiceScope scope = api.Services.CreateScope();
        CboDbContext dbContext = scope.ServiceProvider.GetRequiredService<CboDbContext>();
        Expression<Func<TournamentParticipant, bool>> isLocked = TournamentTopicLock.IsLockedParticipant();

        List<Guid> lockedIds = await dbContext.TournamentParticipants
            .Where(tp => tp.TournamentId == tournament.Id)
            .Where(isLocked)
            .Select(tp => tp.Id)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(
            participants.Where(p => p.AreTopicsLocked).Select(p => p.Id).Order(),
            lockedIds.Order());

        List<Guid> participantIdsOfLockedTopics = await dbContext.Topics
            .Where(t => t.TournamentTopics.Any(tt => tt.TournamentId == tournament.Id))
            .Where(t => t.TournamentTopics.AsQueryable().Select(tt => tt.TournamentParticipant!).Any(isLocked))
            .SelectMany(t => t.TournamentTopics.Select(tt => tt.TournamentParticipantId))
            .Distinct()
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain(organizer.Id, participantIdsOfLockedTopics);
        Assert.Contains(participants.Single(p => p.Role == TournamentParticipantRole.Creator).Id, participantIdsOfLockedTopics);
    }

    [Theory]
    [InlineData(TournamentParticipantRole.Organizer)]
    [InlineData(TournamentParticipantRole.Guest)]
    public async Task A_participant_added_after_the_start_is_locked(TournamentParticipantRole role)
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartQualificationsAsync();
        string username = (await TestTournament.CreateAccountsAsync(api, "late", 1)).Single();

        Assert.True((await ParticipantFrom(await tournament.AddParticipantAsync(username, role))).AreTopicsLocked);
    }

    private async Task<TestTournament> EndedAsync()
    {
        TestTournament tournament = await TestTournament.CreateAsync(api, s_playersBySeed);
        await tournament.StartPlayoffWithPlacesBySeedAsync();
        await tournament.PlayOutPlayoffAsync();
        await TestTournament.Succeeded(await tournament.ChangeStageAsync(TournamentStage.Ended));
        return tournament;
    }

    private static async Task<ParticipantResponse> OrganizerAsync(TestTournament tournament) =>
        (await tournament.ParticipantsAsync()).Single(p => p.Role == TournamentParticipantRole.Organizer);

    private static async Task<ParticipantResponse> ParticipantAsync(TestTournament tournament, Guid participantId) =>
        (await tournament.ParticipantsAsync()).Single(p => p.Id == participantId);

    private static async Task<ParticipantResponse> ParticipantFrom(HttpResponseMessage response)
    {
        await TestTournament.Succeeded(response);
        return (await response.Content.ReadFromJsonAsync<ParticipantResponse>(TestTournament.JsonOptions, TestContext.Current.CancellationToken))!;
    }
}
