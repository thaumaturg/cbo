using Cbo.Core.Domain;
using Cbo.Core.Paging;
using Microsoft.EntityFrameworkCore;

namespace Cbo.Core.Tournaments;

/// <summary>The filters and sort keys of the tournaments list (ADR-0008). Every filter must translate to SQL.</summary>
public static class TournamentListFilter
{
    public const string DefaultSort = "-createdAt";

    /// <summary>
    /// The sort parameter's description in the OpenAPI document. Keep the keys in step with <see cref="SortKeys"/>.
    /// </summary>
    public const string SortDescription =
        "One sort key, with an optional leading - for descending. Allowed: title, stage, createdAt.";

    public static readonly SortKeys<Tournament> SortKeys = new SortKeys<Tournament>(DefaultSort, t => t.Id)
        .Add("title", t => t.Title)
        // current_stage is stored as a string, so sort by each stage's position instead of alphabetically
        .Add("stage", t => t.CurrentStage == TournamentStage.Preparations ? 0
            : t.CurrentStage == TournamentStage.Qualifications ? 1
            : t.CurrentStage == TournamentStage.Playoff ? 2
            : t.CurrentStage == TournamentStage.Ended ? 3
            : 4)
        .Add("createdAt", t => t.CreatedAt);

    /// <summary>Limits the tournaments to those the current user takes part in, then applies the query's filters.</summary>
    public static IQueryable<Tournament> Apply(IQueryable<Tournament> tournaments, GetTournamentsQuery query, Guid currentUserId)
    {
        ArgumentNullException.ThrowIfNull(tournaments);
        ArgumentNullException.ThrowIfNull(query);

        IQueryable<Tournament> filtered;
        if (query.Roles.Count == 0)
        {
            filtered = tournaments.Where(t => t.TournamentParticipants.Any(tp => tp.ApplicationUserId == currentUserId));
        }
        else
        {
            TournamentParticipantRole[] roles = [.. query.Roles];
            filtered = tournaments.Where(t => t.TournamentParticipants
                .Any(tp => tp.ApplicationUserId == currentUserId && roles.Contains(tp.Role)));
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            string pattern = LikePattern.Contains(query.Search);
            filtered = filtered.Where(t => EF.Functions.ILike(t.Title, pattern, LikePattern.EscapeCharacter));
        }

        if (query.Stage is TournamentStage stage)
        {
            filtered = filtered.Where(t => t.CurrentStage == stage);
        }

        return filtered;
    }
}
