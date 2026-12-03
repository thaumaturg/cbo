namespace Cbo.Core.Domain;

/// <summary>
/// The size a tournament is created with. Short and Long no longer name its qualification layout, which the Creator
/// gives the tournament separately.
/// </summary>
public enum TournamentFormat
{
    /// <summary>12 players.</summary>
    TwelveShort,

    /// <summary>12 players.</summary>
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
}
