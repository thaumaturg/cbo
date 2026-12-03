using Cbo.Core.Cqrs;
using Cbo.Core.Paging;

namespace Cbo.Core.Topics;

/// <summary>
/// One page of the topics the current user owns or co-authors.
/// A null <paramref name="Search"/>, <paramref name="Played"/>, <paramref name="IsAuthor"/> or <paramref name="IsOwner"/>
/// means no filter.
/// </summary>
public sealed record GetTopicsQuery(
    int Page,
    int PageSize,
    string? Sort,
    string? Search,
    bool? Played,
    bool? IsAuthor,
    bool? IsOwner) : IQuery<PageResponse<TopicListItemResponse>>;
