using Cbo.Results;

namespace Cbo.Core.Participants;

/// <summary>
/// Failures shared by the participant command handlers.
/// </summary>
internal static class ParticipantFailures
{
    public const string InvalidMessage = "Some of the participant data is invalid.";
    public const string InvalidSeedingMessage = "Some of the seeding data is invalid.";
    public const string SeedingListsEachPlayerOnceMessage = "The seeding must list each player of the tournament exactly once.";

    public static Failure InvalidField(string field, string message) =>
        Failure.Invalid(InvalidMessage, new FieldError(field, message));

    public static Failure SeedingDoesNotListEachPlayerOnce() =>
        Failure.Invalid(InvalidSeedingMessage, new FieldError("orderedParticipantIds", SeedingListsEachPlayerOnceMessage));

    public static Failure NotFound() =>
        Failure.NotFound("Participant not found in this tournament.");

    public static Failure PlayersLocked() =>
        Failure.Conflict("Players can only be added or removed, and roles can only change to or from Player, during the Preparations stage.");

    public static Failure Ended() =>
        Failure.Conflict("Participants can't be changed once the tournament has ended.");

    public static Failure Full(int tournamentSize, int participantsMax) =>
        Failure.Conflict(
            $"A tournament of {tournamentSize} players can have at most {participantsMax} participants of all roles together, and this one is full.");

    public static Failure TopicPlayed(string username) =>
        Failure.Conflict($"'{username}' can't be removed, because a round has played one of their topics.");

    public static Failure AlreadyAParticipant(string username) =>
        Failure.Conflict($"'{username}' is already a participant in this tournament.");

    public static Failure TopicLocksOutsideStages() =>
        Failure.Conflict("Topics can only be locked or unlocked during the Qualifications or the Playoff.");
}
