using Cbo.Core.Domain;
using Cbo.Core.Participants;
using Cbo.Results;

namespace Cbo.UnitTests.Participants;

public class ParticipantRulesTests
{
    [Theory]
    [InlineData(TournamentParticipantRole.Player)]
    [InlineData(TournamentParticipantRole.Organizer)]
    [InlineData(TournamentParticipantRole.Guest)]
    public void Anyone_can_be_changed_during_preparations(TournamentParticipantRole role)
    {
        Assert.Null(ParticipantRules.CheckCanChange(TournamentStage.Preparations, role));
    }

    [Theory]
    [InlineData(TournamentStage.Qualifications, TournamentParticipantRole.Organizer)]
    [InlineData(TournamentStage.Qualifications, TournamentParticipantRole.Guest)]
    [InlineData(TournamentStage.Playoff, TournamentParticipantRole.Organizer)]
    [InlineData(TournamentStage.Playoff, TournamentParticipantRole.Guest)]
    public void Organizers_and_guests_can_be_changed_once_started_until_ended(
        TournamentStage stage, TournamentParticipantRole role)
    {
        Assert.Null(ParticipantRules.CheckCanChange(stage, role));
    }

    [Theory]
    [InlineData(TournamentStage.Qualifications)]
    [InlineData(TournamentStage.Playoff)]
    public void Players_cant_be_changed_once_started(TournamentStage stage)
    {
        Failure? failure = ParticipantRules.CheckCanChange(stage, TournamentParticipantRole.Player);

        Assert.Equal(FailureKind.Conflict, failure?.Kind);
        Assert.Equal("Players can only be added or removed, and roles can only change to or from Player, during the Preparations stage.", failure?.Message);
    }

    [Theory]
    [InlineData(TournamentParticipantRole.Player)]
    [InlineData(TournamentParticipantRole.Organizer)]
    [InlineData(TournamentParticipantRole.Guest)]
    public void Nobody_can_be_changed_once_ended(TournamentParticipantRole role)
    {
        Failure? failure = ParticipantRules.CheckCanChange(TournamentStage.Ended, role);

        Assert.Equal(FailureKind.Conflict, failure?.Kind);
        Assert.Equal("Participants can't be changed once the tournament has ended.", failure?.Message);
    }
}
