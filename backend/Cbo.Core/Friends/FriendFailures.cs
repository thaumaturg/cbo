using Cbo.Results;

namespace Cbo.Core.Friends;

/// <summary>
/// Failures shared by the friend command and query handlers.
/// </summary>
internal static class FriendFailures
{
    public const string NotAddedMessage = "The friend couldn't be added.";

    private const string UsernameField = "username";

    public static Failure InvalidUsername(string message) =>
        Failure.Invalid(NotAddedMessage, new FieldError(UsernameField, message));

    /// <summary>A conflict that is also a field error, so the form shows it under the username box.</summary>
    public static Failure AlreadyAFriend(string username) =>
        Failure.Conflict(NotAddedMessage, new FieldError(UsernameField, $"'{username}' is already on your friend list."));

    public static Failure NotFound() =>
        Failure.NotFound("This account isn't on your friend list.");
}
