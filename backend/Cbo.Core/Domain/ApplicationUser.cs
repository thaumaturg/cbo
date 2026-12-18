using Microsoft.AspNetCore.Identity;

namespace Cbo.Core.Domain;

public class ApplicationUser : IdentityUser<Guid>, IAuditable
{
    public string? FullName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public ICollection<TournamentParticipant> TournamentParticipants { get; set; } = [];
    public ICollection<TopicAuthor> TopicAuthors { get; set; } = [];
    public ICollection<Friendship> Friendships { get; set; } = [];
}
