using Cbo.Core.Data;
using Cbo.Core.Domain;
using Cbo.Results;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.Participants;

/// <summary>
/// Rules shared by the participant command handlers. Reads and stages only.
/// </summary>
internal static class ParticipantRules
{
    /// <summary>
    /// A participant of this role can be added or removed, or given this role or another one, at this stage: anyone
    /// during Preparations, then only Organizers and Guests until the tournament has Ended. Players are fixed once
    /// the matches exist. Null when they can.
    /// </summary>
    public static Failure? CheckCanChange(TournamentStage stage, TournamentParticipantRole role) =>
        stage switch
        {
            TournamentStage.Preparations => null,
            TournamentStage.Ended => ParticipantFailures.Ended(),
            _ when role == TournamentParticipantRole.Player => ParticipantFailures.PlayersLocked(),
            _ => null,
        };

    /// <summary>
    /// Returns the seed for a newly added player: one past the highest seed currently taken.
    /// </summary>
    public static async Task<int> GetNextPlayerSeedAsync(CboDbContext dbContext, Guid tournamentId, CancellationToken cancellationToken)
    {
        int? highestSeed = await dbContext.TournamentParticipants
            .Where(tp => tp.TournamentId == tournamentId && tp.Role == TournamentParticipantRole.Player)
            .MaxAsync(tp => (int?)(tp.Seed ?? 0), cancellationToken);

        return (highestSeed ?? 0) + 1;
    }

    /// <summary>
    /// Renumbers the seeds of the players who stay to a contiguous 1..N sequence, preserving their order.
    /// The leaving player is excluded explicitly: their removal or demotion is only staged, so the database still lists them.
    /// </summary>
    public static async Task CompactPlayerSeedsAsync(
        CboDbContext dbContext,
        Guid tournamentId,
        Guid leavingParticipantId,
        CancellationToken cancellationToken)
    {
        List<TournamentParticipant> remainingPlayers = await dbContext.TournamentParticipants
            .Where(tp => tp.TournamentId == tournamentId
                && tp.Role == TournamentParticipantRole.Player
                && tp.Id != leavingParticipantId)
            .ToListAsync(cancellationToken);

        List<TournamentParticipant> orderedPlayers = remainingPlayers
            .OrderBy(p => p.Seed ?? int.MaxValue)
            .ThenBy(p => p.Id)
            .ToList();

        for (int position = 0; position < orderedPlayers.Count; position++)
            orderedPlayers[position].Seed = position + 1;
    }
}
