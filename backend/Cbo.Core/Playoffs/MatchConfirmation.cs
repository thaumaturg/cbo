using Cbo.Core.Domain;
using Cbo.Core.Matches;
using Cbo.Results;

namespace Cbo.Core.Playoffs;

/// <summary>
/// Whether Confirm and Reopen apply to a match in its current state, whoever asks. Shared by their handlers and the
/// match responses, so the client shows them exactly when the server allows them.
/// See docs/adr/0012-playoff-results-are-confirmed-and-corrected-by-reopening.md.
/// </summary>
internal static class MatchConfirmation
{
    /// <summary>Why the match can't be confirmed, whether finished or not, or null when it can.</summary>
    public static Failure? CheckConfirm(TournamentStage stage, MatchType type, DateTime? confirmedAt)
    {
        if (stage != TournamentStage.Playoff)
            return PlayoffFailures.NotInPlayoff("confirmed");

        if (!type.UsesConfirm())
            return PlayoffFailures.QualificationMatch("confirmed");

        if (confirmedAt is not null)
            return Failure.Conflict("This match is already confirmed.");

        return null;
    }

    /// <summary>Why the match can't be reopened, or null when it can.</summary>
    public static Failure? CheckReopen(TournamentStage stage, MatchType type, DateTime? confirmedAt)
    {
        if (stage != TournamentStage.Playoff)
            return PlayoffFailures.NotInPlayoff("reopened");

        if (!type.UsesConfirm())
            return PlayoffFailures.QualificationMatch("reopened");

        if (confirmedAt is null)
            return Failure.Conflict("Only a confirmed match can be reopened.");

        return null;
    }

    /// <summary>Whether the match can be confirmed once it is finished, see <see cref="CheckConfirm"/>.</summary>
    public static bool CanConfirm(TournamentStage stage, MatchType type, DateTime? confirmedAt) =>
        CheckConfirm(stage, type, confirmedAt) is null;

    /// <summary>Whether the match can be reopened, see <see cref="CheckReopen"/>.</summary>
    public static bool CanReopen(TournamentStage stage, MatchType type, DateTime? confirmedAt) =>
        CheckReopen(stage, type, confirmedAt) is null;
}
