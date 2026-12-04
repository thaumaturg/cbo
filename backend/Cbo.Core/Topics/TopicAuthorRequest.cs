using Cbo.Core.Validation;

namespace Cbo.Core.Topics;

/// <summary>An author in a create or update topic request. The owner is one of them when they wrote the topic.</summary>
public record TopicAuthorRequest
{
    public required string Username { get; set => field = RequestText.Trim(value); }
}
