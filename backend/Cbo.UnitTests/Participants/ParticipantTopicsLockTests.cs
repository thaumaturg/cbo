using System;
using Cbo.Core.Domain;
using Cbo.Core.Participants;

namespace Cbo.UnitTests.Participants;

public class ParticipantTopicsLockTests
{
    [Theory]
    [InlineData(TournamentStage.Qualifications)]
    [InlineData(TournamentStage.Playoff)]
    public void A_participant_is_locked_once_started_until_the_creator_unlocks_them(TournamentStage stage)
    {
        Assert.True(ParticipantTopicsLock.IsLocked(stage, topicsUnlocked: false));
        Assert.False(ParticipantTopicsLock.IsLocked(stage, topicsUnlocked: true));
    }

    [Theory]
    [InlineData(TournamentStage.Preparations, false)]
    [InlineData(TournamentStage.Preparations, true)]
    [InlineData(TournamentStage.Ended, false)]
    [InlineData(TournamentStage.Ended, true)]
    public void Nobody_is_locked_before_the_start_or_once_ended(TournamentStage stage, bool topicsUnlocked)
    {
        Assert.False(ParticipantTopicsLock.IsLocked(stage, topicsUnlocked));
    }

    [Theory]
    [InlineData(TournamentStage.Qualifications, true)]
    [InlineData(TournamentStage.Playoff, true)]
    [InlineData(TournamentStage.Preparations, false)]
    [InlineData(TournamentStage.Ended, false)]
    public void A_participant_is_unlocked_only_while_started_until_ended_and_only_once_the_creator_unlocks_them(
        TournamentStage stage, bool unlockedOnceTheCreatorUnlocksThem)
    {
        Assert.Equal(unlockedOnceTheCreatorUnlocksThem, ParticipantTopicsLock.IsUnlocked(stage, topicsUnlocked: true));
        Assert.False(ParticipantTopicsLock.IsUnlocked(stage, topicsUnlocked: false));
    }

    [Theory]
    [InlineData(TournamentStage.Qualifications, true)]
    [InlineData(TournamentStage.Playoff, true)]
    [InlineData(TournamentStage.Preparations, false)]
    [InlineData(TournamentStage.Ended, false)]
    public void Topics_can_be_locked_and_unlocked_only_once_started_until_ended(TournamentStage stage, bool applies)
    {
        Assert.Equal(applies, ParticipantTopicsLock.AppliesIn(stage));
    }

    [Theory]
    [InlineData(TournamentStage.Preparations, false)]
    [InlineData(TournamentStage.Preparations, true)]
    [InlineData(TournamentStage.Qualifications, false)]
    [InlineData(TournamentStage.Qualifications, true)]
    [InlineData(TournamentStage.Playoff, false)]
    [InlineData(TournamentStage.Playoff, true)]
    [InlineData(TournamentStage.Ended, false)]
    [InlineData(TournamentStage.Ended, true)]
    public void The_query_form_agrees(TournamentStage stage, bool topicsUnlocked)
    {
        Func<TournamentParticipant, bool> isLocked = ParticipantTopicsLock.IsLockedParticipant().Compile();
        var participant = new TournamentParticipant
        {
            Role = TournamentParticipantRole.Organizer,
            ApplicationUserId = Guid.NewGuid(),
            TopicsUnlocked = topicsUnlocked,
            Tournament = new Tournament
            {
                Title = "Locks",
                CurrentStage = stage,
                TournamentSize = 12,
                QualificationLayout = [],
                TopicsPerParticipantMax = 1,
                TopicsPerParticipantMin = 0,
            },
        };

        Assert.Equal(ParticipantTopicsLock.IsLocked(stage, topicsUnlocked), isLocked(participant));
    }
}
