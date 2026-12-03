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

    /// <summary>
    /// Also rejects formats that exist but can't be chosen, and unknown names, which the request reads as undefined
    /// values.
    /// </summary>
    public static IRuleBuilderOptions<T, TournamentFormat?> SelectableFormat<T>(this IRuleBuilder<T, TournamentFormat?> rule) =>
        rule
            .Must(format => Limits.Tournaments.SelectableFormats.Contains(format ?? TournamentDefaults.Format))
            .WithMessage($"The format must be one of: {string.Join(", ", Limits.Tournaments.SelectableFormats)}.");

    /// <summary>
    /// Checks only what keeps an oversized layout out, at the size of the format, with the default filled in. The
    /// rest waits for Start Qualifications.
    /// </summary>
    public static IRuleBuilderOptionsConditions<T, int[][]?> QualificationLayout<T>(
        this IRuleBuilder<T, int[][]?> rule, Func<T, TournamentFormat?> format) =>
        rule
            .NotNull().WithMessage("The qualification layout is required.")
            .Custom((layout, context) =>
            {
                TournamentFormat resolvedFormat = format(context.InstanceToValidate) ?? TournamentDefaults.Format;
                int? size = Enum.IsDefined(resolvedFormat) ? resolvedFormat.TournamentSize() : null;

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

    private static int ResolveMin(int? min) => min ?? TournamentDefaults.TopicsPerParticipantMin;

    private static int ResolveMax(int? max) => max ?? TournamentDefaults.TopicsPerParticipantMax;
}
