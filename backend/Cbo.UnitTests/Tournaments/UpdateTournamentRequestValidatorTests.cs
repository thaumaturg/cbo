using Cbo.Core.Tournaments;
using Cbo.UnitTests.Validation;
using FluentValidation.TestHelper;

namespace Cbo.UnitTests.Tournaments;

public class UpdateTournamentRequestValidatorTests : TournamentRequestValidatorTests<UpdateTournamentRequest>
{
    private readonly UpdateTournamentRequestValidator _validator = new();

    protected override string InvalidMessage => _validator.InvalidMessage;

    protected override TestValidationResult<UpdateTournamentRequest> Validate(TournamentData tournament) =>
        _validator.TestValidate(new UpdateTournamentRequest
        {
            Title = tournament.Title,
            Description = tournament.Description,
            TournamentSize = tournament.TournamentSize,
            TopicsPerParticipantMax = tournament.TopicsPerParticipantMax,
            TopicsPerParticipantMin = tournament.TopicsPerParticipantMin,
            QualificationLayout = tournament.QualificationLayout,
        });

    protected override TestValidationResult<UpdateTournamentRequest> ValidateJson(string json) =>
        _validator.TestValidate(ApiJson.Read<UpdateTournamentRequest>(json));
}
