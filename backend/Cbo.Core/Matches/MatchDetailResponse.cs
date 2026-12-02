using Cbo.Core.Domain;
using Cbo.Core.Rounds;

namespace Cbo.Core.Matches;

public record MatchDetailResponse
{
    public required Guid Id { get; set; }
    public required int NumberInTournament { get; set; }
    public required int NumberInStage { get; set; }
    public required TournamentStage CreatedOnStage { get; set; }
    public required MatchType Type { get; set; }
    public required Guid TournamentId { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public required bool IsLocked { get; set; }

    /// <summary>
    /// Whether the match can be confirmed once it is finished: a playoff match, shootout or Final in the Playoff stage
    /// that isn't confirmed yet. Only the Creator can confirm it.
    /// </summary>
    public required bool CanConfirm { get; set; }

    /// <summary>Whether the match can be reopened: it is confirmed and the tournament is in the Playoff stage. Only the Creator can reopen it.</summary>
    public required bool CanReopen { get; set; }

    /// <summary>Where a playoff match or the Final sits in the bracket. Null for other kinds of match.</summary>
    public BracketPosition? BracketPosition { get; set; }

    /// <summary>The playoff match or Final a shootout settles. Null for other kinds of match.</summary>
    public Guid? SettledMatchId { get; set; }

    /// <summary>A shootout's sequence number among the shootouts of the match it settles, from 1. Null for other kinds of match.</summary>
    public int? ShootoutNumber { get; set; }

    public required List<MatchParticipantResponse> MatchParticipants { get; set; }
    public required List<RoundResponse> Rounds { get; set; }
}
