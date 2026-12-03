using System.Collections.Immutable;

namespace Cbo.Core.Domain;

/// <summary>A ready-made qualification layout for one tournament size: matches of 1-based seeds, in seat order.</summary>
public sealed record PresetLayout(string Name, ImmutableArray<ImmutableArray<int>> Matches)
{
    /// <summary>A copy of the matches, for a tournament to store as its own qualification layout.</summary>
    public int[][] ToQualificationLayout() => [.. Matches.Select(match => match.ToArray())];
}

/// <summary>
/// The preset layouts of each tournament size. A tournament stores its own copy of a preset, so changing a preset
/// never touches existing tournaments.
/// </summary>
public static class QualificationLayoutPresets
{
    public static readonly ImmutableSortedDictionary<int, ImmutableArray<PresetLayout>> BySize =
        ImmutableSortedDictionary.CreateRange(
        [
            KeyValuePair.Create<int, ImmutableArray<PresetLayout>>(12,
            [
                new PresetLayout("Short",
                [
                    [6, 11, 3, 12],
                    [7, 10, 2, 9],
                    [1, 5, 8, 4],
                    [6, 2, 10, 12],
                    [7, 3, 11, 5],
                    [1, 4, 9, 8],
                    [6, 5, 4, 2],
                    [1, 3, 12, 10],
                    [7, 8, 11, 9],
                ]),
                new PresetLayout("Long",
                [
                    [1, 2, 3, 4],
                    [5, 6, 7, 8],
                    [1, 9, 10, 11],
                    [2, 3, 5, 12],
                    [4, 6, 7, 9],
                    [1, 8, 10, 12],
                    [2, 5, 9, 11],
                    [3, 4, 6, 10],
                    [1, 7, 11, 12],
                    [4, 5, 8, 9],
                    [2, 6, 10, 12],
                    [3, 7, 8, 11],
                ]),
            ]),
        ]);
}
