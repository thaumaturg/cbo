using System.Text.Json;
using Cbo.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cbo.Core.Data.Configuration;

public class TournamentConfiguration : IEntityTypeConfiguration<Tournament>
{
    public void Configure(EntityTypeBuilder<Tournament> entity)
    {
        entity.HasKey(e => e.Id);

        entity.Property(e => e.Title)
            .IsRequired()
            .HasMaxLength(Limits.Tournaments.TitleLengthMax);

        entity.Property(e => e.Description)
            .HasMaxLength(Limits.Tournaments.DescriptionLengthMax);

        entity.Property(e => e.CurrentStage)
            .IsRequired()
            .HasConversion<string>()
            .HasDefaultValue(TournamentStage.Preparations);

        entity.Property(e => e.Format)
            .IsRequired()
            .HasConversion<string>();

        entity.Property(e => e.QualificationLayout)
            .IsRequired()
            .HasColumnType("jsonb")
            .HasConversion(
                layout => JsonSerializer.Serialize(layout, (JsonSerializerOptions?)null),
                json => JsonSerializer.Deserialize<int[][]>(json, (JsonSerializerOptions?)null)!,
                new ValueComparer<int[][]>(
                    (left, right) => left!.Length == right!.Length
                        && left.Zip(right, (leftMatch, rightMatch) => leftMatch.SequenceEqual(rightMatch)).All(equal => equal),
                    layout => layout.Aggregate(
                        0, (hash, match) => HashCode.Combine(hash, match.Aggregate(0, (matchHash, seed) => HashCode.Combine(matchHash, seed)))),
                    layout => layout.Select(match => match.ToArray()).ToArray()));

        entity.Property(e => e.TopicsPerParticipantMax)
            .IsRequired();

        entity.Property(e => e.TopicsPerParticipantMin)
            .IsRequired();

        // One-to-many: Tournament -> TournamentParticipants
        entity.HasMany(t => t.TournamentParticipants)
            .WithOne(tp => tp.Tournament)
            .HasForeignKey(tp => tp.TournamentId)
            .OnDelete(DeleteBehavior.Cascade);

        // One-to-many: Tournament -> TournamentTopics
        entity.HasMany(t => t.TournamentTopics)
            .WithOne(tt => tt.Tournament)
            .HasForeignKey(tt => tt.TournamentId)
            .OnDelete(DeleteBehavior.Cascade);

        // One-to-many: Tournament -> Matches
        entity.HasMany(t => t.Matches)
            .WithOne(m => m.Tournament)
            .HasForeignKey(m => m.TournamentId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
