using Cbo.Core.Tournaments;

namespace Cbo.Core.Topics;

public record TopicResponse
{
    public required Guid Id { get; set; }
    public required string Title { get; set; }
    public string? Description { get; set; }
    public required bool IsPlayed { get; set; }

    /// <summary>
    /// Whether the title, description and questions can't change and the topic can't be deleted: it's played, or a
    /// tournament locks it, including tournaments the current user doesn't take part in (ADR-0017).
    /// </summary>
    public required bool IsContentLocked { get; set; }

    public bool IsAuthor { get; set; }
    public bool IsOwner { get; set; }
    public ICollection<QuestionResponse> Questions { get; set; } = [];
    public ICollection<TopicAuthorResponse> Authors { get; set; } = [];

    /// <summary>The tournaments the topic was brought to that the current user takes part in, newest first.</summary>
    public ICollection<TournamentResponse> Tournaments { get; set; } = [];

    /// <summary>The tournaments that lock the topic's content that the current user takes part in, newest first.</summary>
    public ICollection<LockingTournamentResponse> LockingTournaments { get; set; } = [];
}
