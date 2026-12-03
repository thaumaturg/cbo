using Cbo.Core.Domain;

namespace Cbo.Core.Matches;

public interface IMatchGenerationService
{
    /// <summary>
    /// Creates a qualification match for each match of the tournament's qualification layout, numbered in layout
    /// order. Seed <c>s</c> of the layout is <c>playersBySeed[s - 1]</c>.
    /// </summary>
    List<Match> GenerateQualificationMatches(Tournament tournament, List<TournamentParticipant> playersBySeed);
}

public class MatchGenerationService : IMatchGenerationService
{
    public List<Match> GenerateQualificationMatches(Tournament tournament, List<TournamentParticipant> playersBySeed)
    {
        var matches = new List<Match>();

        for (int matchIndex = 0; matchIndex < tournament.QualificationLayout.Length; matchIndex++)
        {
            int matchNumber = matchIndex + 1;

            var match = new Match
            {
                NumberInTournament = matchNumber,
                NumberInStage = matchNumber,
                CreatedOnStage = TournamentStage.Qualifications,
                Type = MatchType.Qualification,
                TournamentId = tournament.Id
            };

            foreach (int seed in tournament.QualificationLayout[matchIndex])
            {
                TournamentParticipant player = playersBySeed[seed - 1];

                var matchParticipant = new MatchParticipant
                {
                    TournamentParticipantId = player.Id,
                    MatchId = Guid.Empty
                };

                match.MatchParticipants.Add(matchParticipant);
            }

            matches.Add(match);
        }

        return matches;
    }
}
