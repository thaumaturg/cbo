using System.Linq.Expressions;
using Cbo.Core.Domain;

namespace Cbo.Core.Participants;

/// <summary>
/// Whether a tournament participant is Locked, see the glossary: the tournament is in Qualifications or Playoff, and
/// the Creator hasn't let them Unlock topics. See docs/adr/0017-tournament-topics-lock-at-start-and-unlock-per-participant.md.
/// </summary>
public static class ParticipantTopicsLock
{
    /// <summary>Whether participants can be Locked at this stage, and so whether Lock topics and Unlock topics apply.</summary>
    public static bool AppliesIn(TournamentStage stage) =>
        stage is TournamentStage.Qualifications or TournamentStage.Playoff;

    public static bool IsLocked(TournamentStage stage, bool topicsUnlocked) =>
        AppliesIn(stage) && !topicsUnlocked;

    /// <summary>
    /// Whether the Creator has let the participant Unlock topics at a stage where that applies. Not the opposite of
    /// <see cref="IsLocked"/>: before the start and once ended, a participant is neither, though an Ended tournament
    /// keeps its unlocks for a Roll back to Playoff.
    /// </summary>
    public static bool IsUnlocked(TournamentStage stage, bool topicsUnlocked) =>
        AppliesIn(stage) && topicsUnlocked;

    /// <summary>
    /// <see cref="IsLocked"/> in a form that translates to SQL, reading the stage from the participant's tournament.
    /// Inside another expression, keep it in a local and apply it to a query of participants, such as
    /// <c>tt.Topic.TournamentTopics.AsQueryable().Select(x => x.TournamentParticipant!).Any(...)</c>.
    /// </summary>
    /// <remarks>
    /// Repeats <see cref="AppliesIn"/> because EF can't translate a call to it. <c>The_query_form_agrees</c> keeps the
    /// two in step.
    /// </remarks>
    public static Expression<Func<TournamentParticipant, bool>> IsLockedParticipant() =>
        tp => (tp.Tournament!.CurrentStage == TournamentStage.Qualifications || tp.Tournament.CurrentStage == TournamentStage.Playoff)
            && !tp.TopicsUnlocked;
}
