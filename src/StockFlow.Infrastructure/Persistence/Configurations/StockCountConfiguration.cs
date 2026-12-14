using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Entities;

namespace StockFlow.Infrastructure.Persistence.Configurations
{
    public sealed class StockCountConfiguration
        : IEntityTypeConfiguration<StockCount>
    {
        public void Configure(EntityTypeBuilder<StockCount> builder)
        {
            builder.ToTable("StockCounts", table =>
            {
                table.HasCheckConstraint(
                    "CK_StockCounts_Status_Valid",
                    "\"Status\" IN (1, 2, 3, 4, 5)");

                table.HasCheckConstraint(
                    "CK_StockCounts_SubmissionHistory",
                    """
                    (
                        "Status" = 1
                        AND "SubmittedAt" IS NULL
                        AND "SubmittedByUserId" IS NULL
                    )
                    OR
                    (
                        "Status" IN (2, 3, 4, 5)
                        AND "SubmittedAt" IS NOT NULL
                        AND "SubmittedByUserId" IS NOT NULL
                        AND "SubmittedByUserId" <> '00000000-0000-0000-0000-000000000000'::uuid
                        AND "SubmittedAt" >= "CreatedAt"
                    )
                    """);

                table.HasCheckConstraint(
                    "CK_StockCounts_ReviewHistory",
                    """
                    (
                        "Status" IN (1, 2)
                        AND "ReviewedAt" IS NULL
                        AND "ReviewedByUserId" IS NULL
                        AND "ReviewReason" IS NULL
                    )
                    OR
                    (
                        "Status" IN (3, 4, 5)
                        AND "ReviewedAt" IS NOT NULL
                        AND "ReviewedByUserId" IS NOT NULL
                        AND "ReviewedByUserId" <> '00000000-0000-0000-0000-000000000000'::uuid
                        AND "ReviewReason" IS NOT NULL
                        AND length(btrim("ReviewReason")) > 0
                        AND "SubmittedAt" IS NOT NULL
                        AND "SubmittedByUserId" IS NOT NULL
                        AND "ReviewedAt" >= "SubmittedAt"
                        AND "ReviewedByUserId" <> "SubmittedByUserId"
                    )
                    """);

                table.HasCheckConstraint(
                    "CK_StockCounts_ApplicationHistory",
                    """
                    (
                        "Status" <> 5
                        AND "AppliedAt" IS NULL
                        AND "AppliedByUserId" IS NULL
                    )
                    OR
                    (
                        "Status" = 5
                        AND "AppliedAt" IS NOT NULL
                        AND "AppliedByUserId" IS NOT NULL
                        AND "AppliedByUserId" <> '00000000-0000-0000-0000-000000000000'::uuid
                        AND "ReviewedAt" IS NOT NULL
                        AND "AppliedAt" >= "ReviewedAt"
                    )
                    """);
            });

            builder.HasKey(count => count.Id);

            builder.Property(count => count.Id)
                .HasField("<Id>k__BackingField")
                .UsePropertyAccessMode(PropertyAccessMode.Field)
                .ValueGeneratedNever();

            builder.Property(count => count.WarehouseId).IsRequired();
            builder.Property(count => count.WarehouseCode).IsRequired();
            builder.Property(count => count.WarehouseName).IsRequired();
            builder.Property(count => count.Reference).IsRequired();
            builder.Property(count => count.CreatedByUserId).IsRequired();

            builder.Property(count => count.CreatedAt)
                .IsRequired()
                .HasColumnType("timestamp with time zone");

            builder.Property(count => count.Status)
                .HasConversion<int>()
                .IsRequired();

            builder.Property(count => count.SubmittedAt)
                .HasColumnType("timestamp with time zone")
                .IsRequired(false);

            builder.Property(count => count.SubmittedByUserId)
                .IsRequired(false);

            builder.Property(count => count.ReviewedAt)
                .HasColumnType("timestamp with time zone")
                .IsRequired(false);

            builder.Property(count => count.ReviewedByUserId)
                .IsRequired(false);

            builder.Property(count => count.ReviewReason)
                .IsRequired(false);

            builder.Property(count => count.AppliedAt)
                .HasColumnType("timestamp with time zone")
                .IsRequired(false);

            builder.Property(count => count.AppliedByUserId)
                .IsRequired(false);

            builder.Property<Guid>("Version")
                .IsRequired()
                .IsConcurrencyToken()
                .ValueGeneratedNever();

            builder.HasMany(count => count.Lines)
                .WithOne()
                .HasForeignKey("StockCountId")
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            builder.Navigation(count => count.Lines)
                .HasField("_lines")
                .UsePropertyAccessMode(PropertyAccessMode.Field);

            builder.HasOne<Warehouse>()
                .WithMany()
                .HasForeignKey(count => count.WarehouseId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasIndex(count => new
            {
                count.WarehouseId,
                count.Status
            });

            builder.HasIndex(count => new
            {
                count.CreatedAt,
                count.Id
            });
        }
    }
}