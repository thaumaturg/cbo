using System.Linq.Expressions;
using Cbo.Core.Domain;
using Cbo.Core.Tournaments;
using Cbo.Core.TournamentTopics;

namespace Cbo.Core.Participants;

/// <inheritdoc cref="TournamentProjections"/>
public static class ParticipantProjections
{
    public static Expression<Func<TournamentParticipant, ParticipantResponse>> ToResponse() =>
        tp => new ParticipantResponse
        {
            Id = tp.Id,
            Username = tp.ApplicationUser!.UserName ?? string.Empty,
            Role = tp.Role,
            Seed = tp.Seed,
            ScoreSum = tp.ScoreSum,
            PositiveScoreSum = tp.PositiveScoreSum,
            PointsSum = tp.PointsSum,
            TopicsCount = tp.TournamentTopics.Count,
            PlayedTopicsCount = tp.TournamentTopics.Count(tt => tt.Topic!.Rounds.Any(r => r.Match!.TournamentId == tp.TournamentId)),
            AreTopicsLocked = ParticipantTopicsLock.IsLocked(tp.Tournament!.CurrentStage, tp.TopicsUnlocked),
            TournamentId = tp.TournamentId,
            ApplicationUserId = tp.ApplicationUserId,
        };
}
