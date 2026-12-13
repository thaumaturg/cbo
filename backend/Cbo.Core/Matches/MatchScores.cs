using System.Collections.Immutable;
using Cbo.Core.Domain;

namespace Cbo.Core.Matches;

/// <summary>A match's results for each of its participants, from the answers in its rounds.</summary>
public static class MatchScores
{
    /// <summary>The points for each place, from 1st down, by how many players are in the match.</summary>
    private static readonly ImmutableDictionary<int, ImmutableArray<decimal>> s_basePointsByMatchSize =
        new Dictionary<int, ImmutableArray<decimal>>
        {
            [2] = [4m, 2m],
            [3] = [3m, 2m, 1m],
            [4] = [3m, 2m, 1m, 0m],
        }.ToImmutableDictionary();

    /// <summary>
    /// Sets the score and positive score of the match's participants from <see cref="Match.Rounds"/>, and their points
    /// once a qualification match is finished. Other kinds of match never get points. Every answer needs its
    /// <see cref="RoundAnswer.Question"/>.
    /// </summary>
    public static void Recalculate(Match match)
    {
        ILookup<Guid, RoundAnswer> answersByParticipant = match.Rounds
            .SelectMany(r => r.RoundAnswers)
            .ToLookup(ra => ra.MatchParticipantId);

        foreach (MatchParticipant participant in match.MatchParticipants)
        {
            AnswerScores scores = AnswerScoring.Sum(answersByParticipant[participant.Id]);
            participant.ScoreSum = scores.Score;
            participant.PositiveScoreSum = scores.PositiveScore;
        }

        if (match.Type.AwardsPoints() && match.Type.IsFinished(match.Rounds.Count))
        {
            CalculatePoints(match.MatchParticipants.ToList());
        }
        else
        {
            foreach (MatchParticipant participant in match.MatchParticipants)
            {
                participant.PointsSum = null;
            }
        }
    }

    /// <summary>
    /// Gives each participant the base points of their place by score. Players with equal scores share the base points
    /// of the places they cover equally. Leaves points as they are for a match size outside the limits.
    /// </summary>
    private static void CalculatePoints(List<MatchParticipant> participants)
    {
        int count = participants.Count;
        if (count < Limits.Matches.ParticipantsMin || count > Limits.Matches.ParticipantsMax)
            return;

        ImmutableArray<decimal> basePoints = s_basePointsByMatchSize[count];
        IEnumerable<IGrouping<int, MatchParticipant>> scoreGroupsHighestFirst = participants
            .GroupBy(p => p.ScoreSum ?? 0)
            .OrderByDescending(g => g.Key);

        int place = 0;
        foreach (IGrouping<int, MatchParticipant> tied in scoreGroupsHighestFirst)
        {
            int tiedCount = tied.Count();
            decimal shared = basePoints.Skip(place).Take(tiedCount).Sum() / tiedCount;

            foreach (MatchParticipant participant in tied)
            {
                participant.PointsSum = shared;
            }

            place += tiedCount;
        }
    }
}
