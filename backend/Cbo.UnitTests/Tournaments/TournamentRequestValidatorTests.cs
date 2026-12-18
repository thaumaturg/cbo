using System;
using System.Linq;
using System.Text.Json;
using Cbo.Core.Domain;
using FluentValidation.TestHelper;

namespace Cbo.UnitTests.Tournaments;

/// <summary>
/// The rules that create and update tournament requests share. Each subclass builds its own request from a
/// <see cref="TournamentData"/>. A missing setting is checked with its default filled in.
/// </summary>
public abstract class TournamentRequestValidatorTests<TRequest>
{
    protected sealed record TournamentData(
        string Title,
        string? Description = null,
        int? TournamentSize = null,
        int? TopicsPerParticipantMax = null,
        int? TopicsPerParticipantMin = null,
        int[][]? QualificationLayout = null);

    public static TheoryData<int> SelectableTournamentSizes => new(Limits.Tournaments.SelectableTournamentSizes);

    public static TheoryData<int> TournamentSizesWithoutABracket => new(0, -12, 11, 13, int.MaxValue);

    protected static TournamentData ValidTournament => new("Spring cup", "Played every April", QualificationLayout: []);

    protected abstract string InvalidMessage { get; }

    protected abstract TestValidationResult<TRequest> Validate(TournamentData tournament);

    /// <summary>Reads the request body with the API's JSON settings, then validates it.</summary>
    protected abstract TestValidationResult<TRequest> ValidateJson(string json);

    [Fact]
    public void Invalid_message_is_about_the_tournament()
    {
        Assert.Equal("Some of the tournament data is invalid.", InvalidMessage);
    }

    [Fact]
    public void A_tournament_with_every_setting_left_out_is_valid()
    {
        Validate(ValidTournament).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void A_blank_title_is_required()
    {
        Validate(ValidTournament with { Title = "   " })
            .ShouldHaveValidationErrorFor("title").WithErrorMessage("The title is required.").Only();
    }

    /// <summary>A JSON null for a required string reaches the validator as null.</summary>
    [Fact]
    public void A_null_title_is_required()
    {
        Validate(ValidTournament with { Title = null! })
            .ShouldHaveValidationErrorFor("title").WithErrorMessage("The title is required.").Only();
    }

    [Fact]
    public void The_title_can_be_as_short_as_the_minimum()
    {
        Validate(ValidTournament with { Title = new string('t', Limits.Tournaments.TitleLengthMin) })
            .ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void A_title_one_under_the_minimum_is_too_short()
    {
        Validate(ValidTournament with { Title = new string('t', Limits.Tournaments.TitleLengthMin - 1) })
            .ShouldHaveValidationErrorFor("title")
            .WithErrorMessage(TitleLengthMessage)
            .Only();
    }

    [Fact]
    public void The_title_can_be_as_long_as_the_maximum()
    {
        Validate(ValidTournament with { Title = new string('t', Limits.Tournaments.TitleLengthMax) })
            .ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void A_title_one_over_the_maximum_is_too_long()
    {
        Validate(ValidTournament with { Title = new string('t', Limits.Tournaments.TitleLengthMax + 1) })
            .ShouldHaveValidationErrorFor("title")
            .WithErrorMessage(TitleLengthMessage)
            .Only();
    }

    [Fact]
    public void The_description_is_optional()
    {
        Validate(ValidTournament with { Description = null }).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void The_description_can_be_as_long_as_the_maximum()
    {
        Validate(ValidTournament with { Description = new string('d', Limits.Tournaments.DescriptionLengthMax) })
            .ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void A_description_one_over_the_maximum_is_too_long()
    {
        Validate(ValidTournament with { Description = new string('d', Limits.Tournaments.DescriptionLengthMax + 1) })
            .ShouldHaveValidationErrorFor("description")
            .WithErrorMessage($"The description can be at most {Limits.Tournaments.DescriptionLengthMax} characters.")
            .Only();
    }

    [Theory]
    [MemberData(nameof(SelectableTournamentSizes))]
    public void A_selectable_tournament_size_is_valid(int size)
    {
        Validate(ValidTournament with { TournamentSize = size }).ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [MemberData(nameof(TournamentSizesWithoutABracket))]
    public void A_tournament_size_without_a_playoff_bracket_fails_on_the_size_and_lists_the_selectable_sizes(int size)
    {
        Validate(ValidTournament with { TournamentSize = size })
            .ShouldHaveValidationErrorFor("tournamentSize")
            .WithErrorMessage(TournamentSizeMessage)
            .Only();
    }

    [Fact]
    public void A_null_tournament_size_is_left_out()
    {
        ValidateJson("""{ "title": "Spring cup", "tournamentSize": null, "qualificationLayout": [] }""").ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void A_null_qualification_layout_is_required()
    {
        Validate(ValidTournament with { QualificationLayout = null })
            .ShouldHaveValidationErrorFor("qualificationLayout")
            .WithErrorMessage("The qualification layout is required.")
            .Only();
    }

    [Fact]
    public void A_qualification_layout_left_out_of_the_body_is_required()
    {
        ValidateJson("""{ "title": "Spring cup" }""")
            .ShouldHaveValidationErrorFor("qualificationLayout")
            .WithErrorMessage("The qualification layout is required.")
            .Only();
    }

    [Fact]
    public void A_qualification_layout_sent_as_null_is_required()
    {
        ValidateJson("""{ "title": "Spring cup", "qualificationLayout": null }""")
            .ShouldHaveValidationErrorFor("qualificationLayout")
            .WithErrorMessage("The qualification layout is required.")
            .Only();
    }

    [Theory]
    [MemberData(nameof(SelectableTournamentSizes))]
    public void A_qualification_layout_can_have_as_many_matches_as_the_tournament_size_allows(int size)
    {
        Validate(ValidTournament with { TournamentSize = size, QualificationLayout = Matches(MatchesMaxOf(size)) })
            .ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [MemberData(nameof(SelectableTournamentSizes))]
    public void A_qualification_layout_one_match_over_what_the_tournament_size_allows_has_too_many(int size)
    {
        int matchesMax = MatchesMaxOf(size);

        Validate(ValidTournament with { TournamentSize = size, QualificationLayout = Matches(matchesMax + 1) })
            .ShouldHaveValidationErrorFor("qualificationLayout")
            .WithErrorMessage(
                $"The qualification layout has {matchesMax + 1} matches, but a tournament of {size} players can have at most {matchesMax}.")
            .Only();
    }

    [Fact]
    public void A_qualification_layout_left_with_the_default_tournament_size_is_held_to_it()
    {
        int matchesMax = MatchesMaxOf(TournamentDefaults.TournamentSize);

        Validate(ValidTournament with { QualificationLayout = Matches(matchesMax + 1) })
            .ShouldHaveValidationErrorFor("qualificationLayout");
    }

    /// <summary>A size that can't be chosen gives no match cap to check, and the size is reported already.</summary>
    [Theory]
    [MemberData(nameof(TournamentSizesWithoutABracket))]
    public void A_tournament_size_without_a_playoff_bracket_leaves_the_number_of_matches_unchecked(int size)
    {
        Validate(ValidTournament with { TournamentSize = size, QualificationLayout = Matches(1000) })
            .ShouldHaveValidationErrorFor("tournamentSize")
            .Only();
    }

    [Fact]
    public void A_match_can_list_as_many_seeds_as_a_match_has_participants()
    {
        int[] seeds = [.. Enumerable.Range(1, Limits.Matches.ParticipantsMax)];

        Validate(ValidTournament with { QualificationLayout = [seeds] }).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void A_match_listing_one_seed_too_many_names_the_match()
    {
        int[] seeds = [.. Enumerable.Range(1, Limits.Matches.ParticipantsMax + 1)];

        Validate(ValidTournament with { QualificationLayout = [[1, 2], seeds] })
            .ShouldHaveValidationErrorFor("qualificationLayout")
            .WithErrorMessage(
                $"Match 2 has {Limits.Matches.ParticipantsMax + 1} seeds, but a match can have at most {Limits.Matches.ParticipantsMax}.")
            .Only();
    }

    [Fact]
    public void A_match_sent_as_null_names_the_match()
    {
        ValidateJson("""{ "title": "Spring cup", "qualificationLayout": [[1, 2], null] }""")
            .ShouldHaveValidationErrorFor("qualificationLayout")
            .WithErrorMessage("Match 2 isn't a list of seeds.")
            .Only();
    }

    [Fact]
    public void Every_qualification_layout_problem_is_reported()
    {
        int[] tooManySeeds = [.. Enumerable.Range(1, Limits.Matches.ParticipantsMax + 1)];
        int[][] layout = [tooManySeeds, .. Matches(MatchesMaxOf(TournamentDefaults.TournamentSize)), tooManySeeds];

        TestValidationResult<TRequest> result = Validate(ValidTournament with { QualificationLayout = layout });

        Assert.Equal(3, result.ShouldHaveValidationErrorFor("qualificationLayout").Count());
        Assert.Single(result.Errors, e => e.ErrorMessage.StartsWith("The qualification layout has", StringComparison.Ordinal));
        Assert.Single(result.Errors, e => e.ErrorMessage.StartsWith("Match 1 has", StringComparison.Ordinal));
        Assert.Single(result.Errors, e => e.ErrorMessage.StartsWith($"Match {layout.Length} has", StringComparison.Ordinal));
    }

    /// <summary>
    /// Layouts that Start Qualifications reports instead, so the Creator can change the size, players and layout in any
    /// order.
    /// </summary>
    public static TheoryData<int[][]> LayoutsOnlyStartQualificationsRejects => new(new int[][][] { [], [[1]], [[0, 99]], [[3, 3, 3]] });

    [Theory]
    [MemberData(nameof(LayoutsOnlyStartQualificationsRejects))]
    public void A_qualification_layout_that_cant_be_played_yet_can_be_saved(int[][] layout)
    {
        Validate(ValidTournament with { QualificationLayout = layout }).ShouldNotHaveAnyValidationErrors();
    }

    public static TheoryData<int, string> Presets => new(
        Limits.Tournaments.SelectableTournamentSizes.SelectMany(size =>
            QualificationLayoutPresets.BySize[size].Select(preset => (size, preset.Name))));

    [Theory]
    [MemberData(nameof(Presets))]
    public void A_preset_layout_can_be_saved(int size, string presetName)
    {
        int[][] layout = QualificationLayoutPresets.BySize[size]
            .Single(preset => preset.Name == presetName)
            .ToQualificationLayout();

        Validate(ValidTournament with { TournamentSize = size, QualificationLayout = layout }).ShouldNotHaveAnyValidationErrors();
    }

    /// <summary>The API reads the body with the same settings, so these fail before the validator runs.</summary>
    [Theory]
    [InlineData("[1, 2]")]
    [InlineData("[[1.5, 2]]")]
    [InlineData("[[1, null]]")]
    [InlineData("""{ "seeds": [1, 2] }""")]
    public void A_qualification_layout_that_isnt_a_list_of_lists_of_whole_numbers_fails_as_the_body_is_read(string layout)
    {
        Assert.Throws<JsonException>(() => ValidateJson($$"""{ "title": "Spring cup", "qualificationLayout": {{layout}} }"""));
    }

    [Fact]
    public void The_minimum_can_be_as_low_as_the_floor()
    {
        Validate(ValidTournament with { TopicsPerParticipantMin = Limits.Tournaments.TopicsPerParticipantFloor })
            .ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void A_minimum_one_under_the_floor_is_negative()
    {
        Validate(ValidTournament with { TopicsPerParticipantMin = Limits.Tournaments.TopicsPerParticipantFloor - 1 })
            .ShouldHaveValidationErrorFor("topicsPerParticipantMin")
            .WithErrorMessage("The minimum number of topics can't be negative.")
            .Only();
    }

    /// <summary>The minimum is only a recommendation (ADR 0007), so the maximum is its only bound from above.</summary>
    [Fact]
    public void The_minimum_can_be_as_high_as_the_ceiling_when_the_maximum_is_too()
    {
        TestValidationResult<TRequest> result = Validate(ValidTournament with
        {
            TopicsPerParticipantMin = Limits.Tournaments.TopicsPerParticipantCeiling,
            TopicsPerParticipantMax = Limits.Tournaments.TopicsPerParticipantCeiling,
        });

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void A_minimum_one_over_the_ceiling_fails_only_on_the_maximum_and_names_the_minimum()
    {
        const int Min = Limits.Tournaments.TopicsPerParticipantCeiling + 1;

        TestValidationResult<TRequest> result = Validate(ValidTournament with
        {
            TopicsPerParticipantMin = Min,
            TopicsPerParticipantMax = Limits.Tournaments.TopicsPerParticipantCeiling,
        });

        result.ShouldNotHaveValidationErrorFor("topicsPerParticipantMin");
        result.ShouldHaveValidationErrorFor("topicsPerParticipantMax")
            .WithErrorMessage($"The maximum number of topics can't be less than the minimum ({Min}).")
            .Only();
    }

    [Fact]
    public void The_maximum_can_be_as_low_as_the_floor_when_the_minimum_is_too()
    {
        TestValidationResult<TRequest> result = Validate(ValidTournament with
        {
            TopicsPerParticipantMin = Limits.Tournaments.TopicsPerParticipantFloor,
            TopicsPerParticipantMax = Limits.Tournaments.TopicsPerParticipantFloor,
        });

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void A_maximum_one_under_the_floor_is_negative()
    {
        TestValidationResult<TRequest> result = Validate(ValidTournament with
        {
            TopicsPerParticipantMin = Limits.Tournaments.TopicsPerParticipantFloor,
            TopicsPerParticipantMax = Limits.Tournaments.TopicsPerParticipantFloor - 1,
        });

        result.ShouldHaveValidationErrorFor("topicsPerParticipantMax")
            .WithErrorMessage("The maximum number of topics can't be negative.")
            .Only();
    }

    [Fact]
    public void The_maximum_can_be_as_high_as_the_ceiling()
    {
        Validate(ValidTournament with { TopicsPerParticipantMax = Limits.Tournaments.TopicsPerParticipantCeiling })
            .ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void A_maximum_one_over_the_ceiling_is_too_high()
    {
        Validate(ValidTournament with { TopicsPerParticipantMax = Limits.Tournaments.TopicsPerParticipantCeiling + 1 })
            .ShouldHaveValidationErrorFor("topicsPerParticipantMax")
            .WithErrorMessage(
                $"The maximum number of topics can be at most {Limits.Tournaments.TopicsPerParticipantCeiling}.")
            .Only();
    }

    [Fact]
    public void A_maximum_equal_to_the_minimum_is_valid()
    {
        Validate(ValidTournament with { TopicsPerParticipantMin = 7, TopicsPerParticipantMax = 7 })
            .ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void A_maximum_one_under_the_minimum_is_less_than_it_and_names_the_minimum()
    {
        Validate(ValidTournament with { TopicsPerParticipantMin = 7, TopicsPerParticipantMax = 6 })
            .ShouldHaveValidationErrorFor("topicsPerParticipantMax")
            .WithErrorMessage("The maximum number of topics can't be less than the minimum (7).")
            .Only();
    }

    [Fact]
    public void A_minimum_above_the_default_maximum_fails_on_the_maximum_when_the_maximum_is_left_out()
    {
        const int Min = TournamentDefaults.TopicsPerParticipantMax + 1;

        Validate(ValidTournament with { TopicsPerParticipantMin = Min })
            .ShouldHaveValidationErrorFor("topicsPerParticipantMax")
            .WithErrorMessage($"The maximum number of topics can't be less than the minimum ({Min}).")
            .Only();
    }

    [Fact]
    public void A_maximum_below_the_default_minimum_names_the_default_when_the_minimum_is_left_out()
    {
        Validate(ValidTournament with { TopicsPerParticipantMax = TournamentDefaults.TopicsPerParticipantMin - 1 })
            .ShouldHaveValidationErrorFor("topicsPerParticipantMax")
            .WithErrorMessage(
                $"The maximum number of topics can't be less than the minimum ({TournamentDefaults.TopicsPerParticipantMin}).")
            .Only();
    }

    [Fact]
    public void Errors_on_different_fields_are_all_reported()
    {
        TestValidationResult<TRequest> result = Validate(new TournamentData(
            Title: "",
            Description: new string('d', Limits.Tournaments.DescriptionLengthMax + 1),
            TournamentSize: 13,
            TopicsPerParticipantMax: 3,
            TopicsPerParticipantMin: -1,
            QualificationLayout: null));

        result.ShouldHaveValidationErrorFor("title");
        result.ShouldHaveValidationErrorFor("description");
        result.ShouldHaveValidationErrorFor("tournamentSize");
        result.ShouldHaveValidationErrorFor("topicsPerParticipantMin");
        result.ShouldHaveValidationErrorFor("qualificationLayout");
        Assert.Equal(5, result.Errors.Count);
    }

    private static string TournamentSizeMessage =>
        $"The tournament size must be one of: {string.Join(", ", Limits.Tournaments.SelectableTournamentSizes)}.";

    private static int MatchesMaxOf(int size) => size * Limits.Tournaments.QualificationMatchesPerSizeMax;

    /// <summary>A layout of this many matches, each between seeds 1 and 2.</summary>
    private static int[][] Matches(int count) => [.. Enumerable.Repeat<int[]>([1, 2], count)];

    private static string TitleLengthMessage =>
        $"The title must be between {Limits.Tournaments.TitleLengthMin} and {Limits.Tournaments.TitleLengthMax} characters.";
}
