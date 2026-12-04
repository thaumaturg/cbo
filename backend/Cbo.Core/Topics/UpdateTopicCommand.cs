using Cbo.Core.Cqrs;

namespace Cbo.Core.Topics;

/// <summary>
/// Replaces the topic's details, questions and authors. <paramref name="AuthorUsernames"/> are the people who wrote it;
/// the owner is credited as an author only when listed there.
/// </summary>
public sealed record UpdateTopicCommand(
    Guid TopicId,
    string Title,
    string? Description,
    IReadOnlyList<EditedQuestion> Questions,
    IReadOnlyList<string> AuthorUsernames) : ICommand;
