using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StockFlow.Domain.Entities;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Infrastructure.Persistence.Configurations
{
    public sealed class StockCountLineConfiguration : IEntityTypeConfiguration<StockCountLine>
    {
        public void Configure(EntityTypeBuilder<StockCountLine> builder)
        {
            builder.ToTable("StockCountLines", table =>
            {
                table.HasCheckConstraint(
                    "CK_StockCountLines_CapturedQuantity_NonNegative",
                    "\"CapturedQuantityOnHand\" >= 0");

                table.HasCheckConstraint(
                    "CK_StockCountLines_CountedQuantity_NonNegative",
                    "\"CountedQuantity\" >= 0");
            });

            builder.HasKey(line => line.Id);

            builder.Property(line => line.Id)
                .HasField("<Id>k__BackingField")
                .UsePropertyAccessMode(PropertyAccessMode.Field)
                .ValueGeneratedNever();

            builder.Property<Guid>("StockCountId")
                .IsRequired();

            builder.HasAlternateKey(
                "StockCountId",
                nameof(StockCountLine.Id),
                nameof(StockCountLine.InventoryId));

            builder.Property(line => line.InventoryId).IsRequired();
            builder.Property(line => line.ProductId).IsRequired();
            builder.Property(line => line.ProductSku).IsRequired();
            builder.Property(line => line.ProductName).IsRequired();

            builder.Property(line => line.CapturedQuantityOnHand)
                .IsRequired();

            builder.Property(line => line.CountedQuantity)
                .IsRequired();

            builder.Property(line => line.CapturedInventoryVersion)
                .IsRequired();

            builder.Property(line => line.CountedAt)
                .IsRequired()
                .HasColumnType("timestamp with time zone");

            builder.Property(line => line.CountedByUserId)
                .IsRequired();

            builder.Property(line => line.Notes)
                .IsRequired();

            builder.Ignore(line => line.Variance);

            builder.HasIndex(new[]
                {
                    "StockCountId",
                    nameof(StockCountLine.ProductId)
                })
                .IsUnique();

            builder.HasIndex(new[]
                {
                    "StockCountId",
                    nameof(StockCountLine.InventoryId)
                })
                .IsUnique();

            builder.HasOne<Product>()
                .WithMany()
                .HasForeignKey(line => line.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne<InventoryEntity>()
                .WithMany()
                .HasForeignKey(line => line.InventoryId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
