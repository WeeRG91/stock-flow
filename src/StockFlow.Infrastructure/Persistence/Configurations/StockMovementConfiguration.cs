using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Entities;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Infrastructure.Persistence.Configurations
{
    public sealed class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
    {
        public void Configure(EntityTypeBuilder<StockMovement> builder)
        {
            builder.ToTable("StockMovements", table =>
            {
                table.HasCheckConstraint(
                    "CK_StockMovements_QuantityChange_NonZero",
                    "\"QuantityChange\" <> 0");

                table.HasCheckConstraint(
                    "CK_StockMovements_TypeAndSign",
                    """
                    ("Type" = 1 AND "QuantityChange" > 0)
                    OR ("Type" = 2 AND "QuantityChange" < 0)
                    OR ("Type" = 3)
                    """);

                table.HasCheckConstraint(
                    "CK_StockMovements_ActorUserId_NotEmpty",
                    """
                    "ActorUserId" IS NULL
                    OR "ActorUserId" <> '00000000-0000-0000-0000-000000000000'::uuid
                    """);

                table.HasCheckConstraint(
                    "CK_StockMovements_StockCountAttribution",
                    """
                    (
                        "StockCountId" IS NULL
                        AND "StockCountLineId" IS NULL
                    )
                    OR
                    (
                        "StockCountId" IS NOT NULL
                        AND "StockCountLineId" IS NOT NULL
                        AND "StockCountId" <> '00000000-0000-0000-0000-000000000000'::uuid
                        AND "StockCountLineId" <> '00000000-0000-0000-0000-000000000000'::uuid
                        AND "Type" = 3
                    )
                    """);

                table.HasCheckConstraint(
                    "CK_StockMovements_SourceIds_NotEmpty",
                    """
                    ("GoodsReceiptId" IS NULL
                        OR "GoodsReceiptId" <> '00000000-0000-0000-0000-000000000000'::uuid)
                    AND
                    ("TransferId" IS NULL
                        OR "TransferId" <> '00000000-0000-0000-0000-000000000000'::uuid)
                    AND
                    ("TransferReceiptId" IS NULL
                        OR "TransferReceiptId" <> '00000000-0000-0000-0000-000000000000'::uuid)
                    AND
                    ("StockReservationId" IS NULL
                        OR "StockReservationId" <> '00000000-0000-0000-0000-000000000000'::uuid)
                    """);

                table.HasCheckConstraint(
                    "CK_StockMovements_SourceTypes",
                    """
                    ("GoodsReceiptId" IS NULL OR "Type" = 1)
                    AND
                    ("TransferId" IS NULL OR "Type" = 2)
                    AND
                    ("TransferReceiptId" IS NULL OR "Type" = 1)
                    AND
                    ("StockReservationId" IS NULL OR "Type" = 2)
                    """);

                table.HasCheckConstraint(
                    "CK_StockMovements_SingleSource",
                    """
                    (
                        CASE WHEN "StockCountId" IS NOT NULL THEN 1 ELSE 0 END
                        +
                        CASE WHEN "GoodsReceiptId" IS NOT NULL THEN 1 ELSE 0 END
                        +
                        CASE WHEN "TransferId" IS NOT NULL THEN 1 ELSE 0 END
                        +
                        CASE WHEN "TransferReceiptId" IS NOT NULL THEN 1 ELSE 0 END
                        +
                        CASE WHEN "StockReservationId" IS NOT NULL THEN 1 ELSE 0 END
                    ) <= 1
                    """);
            });

            builder.HasKey(movement => movement.Id);

            builder.Property(movement => movement.Id)
                .HasField("<Id>k__BackingField")
                .UsePropertyAccessMode(PropertyAccessMode.Field)
                .ValueGeneratedNever();

            builder.Property(movement => movement.InventoryId)
                .IsRequired();

            builder.Property(movement => movement.QuantityChange)
                .IsRequired();

            builder.Property(movement => movement.Type)
                .HasConversion<int>()
                .IsRequired();

            builder.Property(movement => movement.Reason)
                .IsRequired()
                .HasMaxLength(500);

            builder.Property(movement => movement.OccurredAt)
                .IsRequired()
                .HasColumnType("timestamp with time zone");

            builder.Property(movement => movement.StockCountId)
                .IsRequired(false);

            builder.Property(movement => movement.StockCountLineId)
                .IsRequired(false);

            builder.HasIndex(movement => movement.StockCountLineId)
                .IsUnique()
                .HasFilter("\"StockCountLineId\" IS NOT NULL")
                .HasDatabaseName("IX_StockMovements_StockCountLineId");

            builder.Property(movement => movement.ActorUserId)
                .IsRequired(false);

            builder.Property(movement => movement.GoodsReceiptId)
                .IsRequired(false);

            builder.Property(movement => movement.TransferId)
                .IsRequired(false);

            builder.Property(movement => movement.TransferReceiptId)
                .IsRequired(false);

            builder.Property(movement => movement.StockReservationId)
                .IsRequired(false);

            builder.HasOne<GoodsReceipt>()
                .WithMany()
                .HasForeignKey(movement => movement.GoodsReceiptId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<Transfer>()
                .WithMany()
                .HasForeignKey(movement => movement.TransferId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<TransferReceipt>()
                .WithMany()
                .HasForeignKey(movement => movement.TransferReceiptId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<StockReservation>()
                .WithMany()
                .HasForeignKey(movement => movement.StockReservationId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<StockCountLine>()
                .WithMany()
                .HasForeignKey(movement => new
                {
                    movement.StockCountId,
                    movement.StockCountLineId,
                    movement.InventoryId
                })
                .HasPrincipalKey(
                    "StockCountId",
                    nameof(StockCountLine.Id),
                    nameof(StockCountLine.InventoryId))
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<InventoryEntity>()
                .WithMany()
                .HasForeignKey(movement => movement.InventoryId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
