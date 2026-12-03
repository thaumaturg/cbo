using Cbo.Core.Domain;

namespace Cbo.Core.Tournaments;

/// <summary>
/// What is wrong with a qualification layout, when it is saved and when Qualifications start. Matches are numbered
/// from 1.
/// </summary>
internal static class QualificationLayoutProblems
{
    /// <summary>What stops a tournament of this size from playing the layout when Qualifications start.</summary>
    public static IEnumerable<string> Of(int[][] layout, int tournamentSize)
    {
        if (layout.Length == 0)
            yield return "The qualification layout has no matches.";

        if (layout.Length > MatchesMax(tournamentSize))
            yield return TooManyMatches(layout.Length, tournamentSize);

        for (int index = 0; index < layout.Length; index++)
        {
            int matchNumber = index + 1;
            int[] seeds = layout[index];

            if (seeds.Length is < Limits.Matches.ParticipantsMin or > Limits.Matches.ParticipantsMax)
            {
                string seedCount = seeds.Length == 1 ? "1 seed" : $"{seeds.Length} seeds";
                yield return
                    $"Match {matchNumber} has {seedCount}, but a match needs {Limits.Matches.ParticipantsMin}–{Limits.Matches.ParticipantsMax}.";
            }

            foreach (IGrouping<int, int> seed in seeds.GroupBy(seed => seed))
            {
                if (seed.Key < 1 || seed.Key > tournamentSize)
                    yield return $"Match {matchNumber}: seed {seed.Key} is outside 1–{tournamentSize}.";

                int appearances = seed.Count();
                if (appearances > 1)
                {
                    string times = appearances == 2 ? "twice" : $"{appearances} times";
                    yield return $"Match {matchNumber}: seed {seed.Key} appears {times}.";
                }
            }
        }
    }

    /// <summary>
    /// What saving a layout rejects: a match that isn't a list, and a layout too big to store. Whether it fits the
    /// size and players waits for <see cref="Of"/>, so the Creator can change them in any order. Without a known size
    /// the number of matches goes unchecked.
    /// </summary>
    public static IEnumerable<string> OnSave(int[]?[] layout, int? tournamentSize)
    {
        if (tournamentSize is int size && layout.Length > MatchesMax(size))
            yield return TooManyMatches(layout.Length, size);

        for (int index = 0; index < layout.Length; index++)
        {
            int matchNumber = index + 1;
            int[]? seeds = layout[index];

            // JSON reads a null match without complaint, unlike a null seed
            if (seeds is null)
                yield return $"Match {matchNumber} isn't a list of seeds.";
            else if (seeds.Length > Limits.Matches.ParticipantsMax)
                yield return $"Match {matchNumber} has {seeds.Length} seeds, but a match can have at most {Limits.Matches.ParticipantsMax}.";
        }
    }

    private static int MatchesMax(int tournamentSize) =>
        tournamentSize * Limits.Tournaments.QualificationMatchesPerSizeMax;

    private static string TooManyMatches(int matchCount, int tournamentSize) =>
        $"The qualification layout has {matchCount} matches, but a tournament of {tournamentSize} players can have at most {MatchesMax(tournamentSize)}.";
}
