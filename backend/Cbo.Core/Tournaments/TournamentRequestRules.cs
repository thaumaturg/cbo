using Cbo.Core.Domain;
using FluentValidation;
using FluentValidation.Results;

namespace Cbo.Core.Tournaments;

/// <summary>
/// Rules for the fields that the create and update tournament request validators share. A setting the Creator leaves
/// out is checked with its default filled in, the way <see cref="TournamentSettings.Resolve"/> fills it in.
/// </summary>
internal static class TournamentRequestRules
{
    public static IRuleBuilderOptions<T, string> TournamentTitle<T>(this IRuleBuilder<T, string> rule) =>
        rule
            .NotEmpty().WithMessage("The title is required.")
            .Length(Limits.Tournaments.TitleLengthMin, Limits.Tournaments.TitleLengthMax)
            .WithMessage(
                $"The title must be between {Limits.Tournaments.TitleLengthMin} and {Limits.Tournaments.TitleLengthMax} characters.");

    public static IRuleBuilderOptions<T, string?> TournamentDescription<T>(this IRuleBuilder<T, string?> rule) =>
        rule
            .MaximumLength(Limits.Tournaments.DescriptionLengthMax)
            .WithMessage($"The description can be at most {Limits.Tournaments.DescriptionLengthMax} characters.");

    public static IRuleBuilderOptions<T, int?> SelectableTournamentSize<T>(this IRuleBuilder<T, int?> rule) =>
        rule
            .Must(size => IsSelectable(ResolveTournamentSize(size)))
            .WithMessage(
                "The tournament size must be one of: "
                + $"{string.Join(", ", Limits.Tournaments.SelectableTournamentSizes)}.");

    /// <summary>
    /// Checks only what keeps an oversized layout out, at the requested tournament size with the default filled in.
    /// The rest waits for Start Qualifications. A size that can't be chosen gives no match cap.
    /// </summary>
    public static IRuleBuilderOptionsConditions<T, int[][]?> QualificationLayout<T>(
        this IRuleBuilder<T, int[][]?> rule, Func<T, int?> tournamentSize) =>
        rule
            .NotNull().WithMessage("The qualification layout is required.")
            .Custom((layout, context) =>
            {
                int resolvedSize = ResolveTournamentSize(tournamentSize(context.InstanceToValidate));
                int? size = IsSelectable(resolvedSize) ? resolvedSize : null;

                foreach (string problem in QualificationLayoutProblems.OnSave(layout!, size))
                    context.AddFailure(new ValidationFailure(context.PropertyPath, problem));
            });

    /// <summary>
    /// The minimum is only a recommendation (ADR 0007), so it has no ceiling of its own. The maximum bounds it.
    /// </summary>
    public static IRuleBuilderOptions<T, int?> TopicsPerParticipantMin<T>(this IRuleBuilder<T, int?> rule) =>
        rule
            .Must(min => ResolveMin(min) >= Limits.Tournaments.TopicsPerParticipantFloor)
            .WithMessage("The minimum number of topics can't be negative.");

    public static IRuleBuilderOptions<T, int?> TopicsPerParticipantMax<T>(
        this IRuleBuilder<T, int?> rule, Func<T, int?> topicsPerParticipantMin) =>
        rule
            .Must(max => ResolveMax(max) >= Limits.Tournaments.TopicsPerParticipantFloor)
            .WithMessage("The maximum number of topics can't be negative.")
            .Must(max => ResolveMax(max) <= Limits.Tournaments.TopicsPerParticipantCeiling)
            .WithMessage(
                $"The maximum number of topics can be at most {Limits.Tournaments.TopicsPerParticipantCeiling}.")
            .Must((request, max) => ResolveMax(max) >= ResolveMin(topicsPerParticipantMin(request)))
            .WithMessage((request, _) =>
                $"The maximum number of topics can't be less than the minimum ({ResolveMin(topicsPerParticipantMin(request))}).");

    private static int ResolveTournamentSize(int? size) => size ?? TournamentDefaults.TournamentSize;

    private static bool IsSelectable(int size) => Limits.Tournaments.SelectableTournamentSizes.Contains(size);

    private static int ResolveMin(int? min) => min ?? TournamentDefaults.TopicsPerParticipantMin;

    private static int ResolveMax(int? max) => max ?? TournamentDefaults.TopicsPerParticipantMax;
}
