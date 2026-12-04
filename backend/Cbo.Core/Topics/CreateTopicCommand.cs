using Cbo.Core.Cqrs;

namespace Cbo.Core.Topics;

/// <summary>
/// Creates a topic owned by the current user. <paramref name="AuthorUsernames"/> are the people who wrote it; the
/// owner is credited as an author only when listed there.
/// </summary>
public sealed record CreateTopicCommand(
    string Title,
    string? Description,
    IReadOnlyList<NewQuestion> Questions,
    IReadOnlyList<string> AuthorUsernames) : ICommand<Guid>;
