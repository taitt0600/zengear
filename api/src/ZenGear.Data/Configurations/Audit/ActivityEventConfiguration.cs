using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ZenGear.Data.Entities.Audit;

namespace ZenGear.Data.Configurations.Audit;

/// <summary>
/// <c>activity_events</c> as in api/db/zengear_02_schema_phase1_store.sql (R-SEC-17, DEC-134). The table is partitioned
/// by range of <c>occurred_at</c>, which EF Core cannot express: its migration creates it with SQL.
/// </summary>
internal sealed class ActivityEventConfiguration : IEntityTypeConfiguration<ActivityEvent>
{
    public void Configure(EntityTypeBuilder<ActivityEvent> builder)
    {
        builder.ToTable("activity_events");

        builder.HasKey(e => new { e.Id, e.OccurredAt }).HasName("pk_activity_events");
        builder.Property(e => e.Id).HasDefaultValueSql("uuidv7()");
        builder.Property(e => e.OccurredAt).HasDefaultValueSql("now()");

        builder.Property(e => e.Action).HasMaxLength(64);
        builder.Property(e => e.Area).HasMaxLength(32);
        builder.Property(e => e.TargetType).HasMaxLength(32);
        builder.Property(e => e.Metadata).HasColumnType("jsonb");

        builder.HasIndex(e => new { e.ActorUserId, e.OccurredAt, e.Id })
            .IsDescending(false, true, false)
            .HasDatabaseName("ix_activity_events_actor_user_id_occurred_at");
        builder.HasIndex(e => new { e.TargetId, e.OccurredAt, e.Id })
            .IsDescending(false, true, false)
            .HasDatabaseName("ix_activity_events_target_id_occurred_at");
    }
}
