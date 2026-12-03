using Cbo.Core.Domain;

namespace Cbo.Core.Tournaments;

/// <summary>
/// What stops a tournament of a given size from playing its qualification layout. Matches are numbered from 1.
/// </summary>
internal static class QualificationLayoutProblems
{
    public static IEnumerable<string> Of(int[][] layout, int tournamentSize)
    {
        if (layout.Length == 0)
            yield return "The qualification layout has no matches.";

        int matchesMax = tournamentSize * Limits.Tournaments.QualificationMatchesPerSizeMax;
        if (layout.Length > matchesMax)
        {
            yield return
                $"The qualification layout has {layout.Length} matches, but a tournament of {tournamentSize} players can have at most {matchesMax}.";
        }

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
}
