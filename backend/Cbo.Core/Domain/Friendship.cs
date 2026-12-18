namespace Cbo.Core.Domain;

/// <summary>
/// One entry on an account's friend list. One-sided: <see cref="FriendId"/> isn't asked or told.
/// </summary>
public class Friendship : IAuditable
{
    public Guid Id { get; set; }
    /// <summary>The account whose friend list this is.</summary>
    public required Guid ApplicationUserId { get; set; }

    /// <summary>The account on the list.</summary>
    public required Guid FriendId { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public ApplicationUser? ApplicationUser { get; set; }
    public ApplicationUser? Friend { get; set; }
}
