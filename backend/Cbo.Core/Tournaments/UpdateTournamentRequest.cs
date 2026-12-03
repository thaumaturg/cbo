using System.Text.Json.Serialization;
using Cbo.Core.Domain;
using Cbo.Core.Validation;

namespace Cbo.Core.Tournaments;

public record UpdateTournamentRequest
{
    public required string Title { get; set => field = RequestText.Trim(value); }
    public string? Description { get; set => field = RequestText.TrimToNull(value); }

    [JsonConverter(typeof(UnknownEnumNameConverter<TournamentFormat>))]
    public TournamentFormat? Format { get; set; }

    public int? TopicsPerParticipantMax { get; set; }
    public int? TopicsPerParticipantMin { get; set; }

    /// <summary>
    /// The qualification matches, in match order, each listing 1-based seeds in seat order. Required: the validator
    /// reports a missing or null layout, which the request reads as null.
    /// </summary>
    public int[][]? QualificationLayout { get; set; }
}
