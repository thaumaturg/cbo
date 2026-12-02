using Cbo.Core.Domain;

namespace Cbo.Core.Matches;

/// <summary>What sets the kinds of match apart, besides how many rounds they play (see <see cref="MatchRounds"/>).</summary>
public static class MatchKinds
{
    /// <summary>Whether a finished match of this kind gives its players Points: only a qualification match does.</summary>
    public static bool AwardsPoints(this MatchType type) => type == MatchType.Qualification;

    /// <summary>
    /// Whether the Creator confirms a match of this kind, which locks it and goes on from its result: a playoff match,
    /// shootout or Final. A qualification match locks when the Playoff starts instead.
    /// See docs/adr/0012-playoff-results-are-confirmed-and-corrected-by-reopening.md.
    /// </summary>
    public static bool UsesConfirm(this MatchType type) => type != MatchType.Qualification;
}
