using Cbo.Core.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cbo.Core.Data.Configuration;

public class RoundAnswerConfiguration : IEntityTypeConfiguration<RoundAnswer>
{
    public const string RoundIdQuestionIdMatchParticipantIdIndexName = "ix_round_answers_round_id_question_id_match_participant_id";

    public void Configure(EntityTypeBuilder<RoundAnswer> entity)
    {
        entity.HasKey(ra => ra.Id);

        entity.Property(ra => ra.RoundId)
            .IsRequired();

        entity.Property(ra => ra.QuestionId)
            .IsRequired();

        entity.Property(ra => ra.MatchParticipantId)
            .IsRequired();

        // A participant answers each question of a round at most once; also stops two simultaneous updates of the same round
        entity.HasIndex(ra => new { ra.RoundId, ra.QuestionId, ra.MatchParticipantId })
            .IsUnique()
            .HasDatabaseName(RoundIdQuestionIdMatchParticipantIdIndexName);

        entity.HasOne(ra => ra.Round)
            .WithMany(r => r.RoundAnswers)
            .HasForeignKey(ra => ra.RoundId)
            .OnDelete(DeleteBehavior.Cascade);

        // Restrict: deleting a question must not cascade-delete given answers (played match data)
        entity.HasOne(ra => ra.Question)
            .WithMany(q => q.RoundAnswers)
            .HasForeignKey(ra => ra.QuestionId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict: given answers (played match data) must not silently cascade away
        entity.HasOne(ra => ra.MatchParticipant)
            .WithMany(mp => mp.RoundAnswers)
            .HasForeignKey(ra => ra.MatchParticipantId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
