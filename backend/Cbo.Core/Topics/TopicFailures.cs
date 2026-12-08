using Cbo.Core.Domain;
using Cbo.Results;

namespace Cbo.Core.Topics;

/// <summary>
/// Failures and messages shared by the topic command handlers and request validators.
/// </summary>
internal static class TopicFailures
{
    public const string InvalidMessage = "Some of the topic data is invalid.";

    public const string InvalidImportMessage = "Some of the topics are invalid.";

    public static Failure Invalid(IEnumerable<FieldError> fieldErrors) =>
        Failure.Invalid(InvalidMessage, fieldErrors);

    public static Failure OwnedTopicsCapReached(int total) =>
        Failure.Conflict(
            $"You can own at most {Limits.Topics.OwnedMax} topics, and this would bring you to {total}.");

    public static Failure ContentLocked(TopicLock topicLock) =>
        Failure.Conflict($"{Why(topicLock)}, so only its authors can be changed.");

    public static Failure CannotBeDeleted(TopicLock topicLock) =>
        Failure.Conflict($"{Why(topicLock)}, so it can't be deleted.");

    private static string Why(TopicLock topicLock) => topicLock.Reason switch
    {
        TopicLockReason.Played => "This topic has been played in a match",
        TopicLockReason.LockedInTournaments => topicLock.TournamentTitles switch
        {
            [string title] => $"This topic's content is locked in the tournament {Quoted(title)}",
            IReadOnlyList<string> titles =>
                $"This topic's content is locked in the tournaments {string.Join(", ", titles.SkipLast(1).Select(Quoted))} and {Quoted(titles[^1])}",
        },
        _ => throw new ArgumentOutOfRangeException(nameof(topicLock), topicLock.Reason, "Unknown topic lock reason."),
    };

    private static string Quoted(string title) => $"\"{title}\"";
}
