using Cbo.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cbo.Core.Data.Configuration;

public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    // Index names set by ASP.NET Core Identity
    public const string UserNameIndexName = "UserNameIndex";
    public const string EmailIndexName = "EmailIndex";

    public void Configure(EntityTypeBuilder<ApplicationUser> entity)
    {
        entity.Property(au => au.FullName)
            .HasMaxLength(Limits.Accounts.FullNameLengthMax);

        entity.Property(au => au.Email)
            .HasMaxLength(Limits.Accounts.EmailLengthMax);

        entity.Property(au => au.NormalizedEmail)
            .HasMaxLength(Limits.Accounts.EmailLengthMax);

        // Identity makes only the user name unique. Logging in looks a user up by email, so an email belongs to one account
        // also stops two simultaneous registrations with the same email (OptionalEmailValidator checks it up front).
        // Accounts without an email don't clash: PostgreSQL treats NULLs as distinct
        entity.HasIndex(au => au.NormalizedEmail)
            .IsUnique()
            .HasDatabaseName(EmailIndexName);

        // One-to-many: ApplicationUser -> TournamentParticipants
        entity.HasMany(au => au.TournamentParticipants)
            .WithOne(tp => tp.ApplicationUser)
            .HasForeignKey(tp => tp.ApplicationUserId)
            .OnDelete(DeleteBehavior.Cascade);

        // One-to-many: ApplicationUser -> TopicAuthors
        entity.HasMany(au => au.TopicAuthors)
            .WithOne(ta => ta.ApplicationUser)
            .HasForeignKey(ta => ta.ApplicationUserId)
            .OnDelete(DeleteBehavior.Cascade);

        // One-to-many: ApplicationUser -> Friendships (the account's own friend list)
        entity.HasMany(au => au.Friendships)
            .WithOne(f => f.ApplicationUser)
            .HasForeignKey(f => f.ApplicationUserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
