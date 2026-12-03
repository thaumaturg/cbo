namespace Cbo.Core.Domain;

/// <summary>
/// The size a tournament is created with and the preset layout copied onto it as its qualification layout.
/// </summary>
public enum TournamentFormat
{
    /// <summary>12 players, the Short preset layout.</summary>
    TwelveShort,

    /// <summary>12 players, the Long preset layout.</summary>
    TwelveLong,
}

public static class TournamentFormatExtensions
{
    /// <summary>How many players a tournament of this format has.</summary>
    public static int TournamentSize(this TournamentFormat format) => format switch
    {
        TournamentFormat.TwelveShort or TournamentFormat.TwelveLong => 12,
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown tournament format."),
    };

    /// <summary>The preset layout a tournament of this format is given as its qualification layout.</summary>
    public static PresetLayout PresetLayout(this TournamentFormat format)
    {
        string name = format switch
        {
            TournamentFormat.TwelveShort => "Short",
            TournamentFormat.TwelveLong => "Long",
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown tournament format."),
        };

        return QualificationLayoutPresets.BySize[format.TournamentSize()].Single(preset => preset.Name == name);
    }
}
