using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Infrastructure;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.Infrastructure.Tests;

public sealed class StockMovementSourceModelTests
{
    [Theory]
    [InlineData(nameof(StockMovement.GoodsReceiptId))]
    [InlineData(nameof(StockMovement.TransferId))]
    [InlineData(nameof(StockMovement.TransferReceiptId))]
    [InlineData(nameof(StockMovement.StockReservationId))]
    public void Model_SourceIdentifierConstraintAllowsNullAndRejectsEmptyUuid(string name)
    {
        using var context = CreateContext();
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(StockMovement))!;
        var constraint = Assert.Single(entity.GetCheckConstraints(),
            item => item.Name == "CK_StockMovements_SourceIds_NotEmpty");

        Assert.Contains($"\"{name}\" IS NULL", constraint.Sql);
        Assert.Contains($"\"{name}\" <> '00000000-0000-0000-0000-000000000000'::uuid", constraint.Sql);
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Matches(constraint.Sql, @"\bAND\b").Count);
    }

    [Theory]
    [InlineData(nameof(StockMovement.GoodsReceiptId), 1)]
    [InlineData(nameof(StockMovement.TransferId), 2)]
    [InlineData(nameof(StockMovement.TransferReceiptId), 1)]
    [InlineData(nameof(StockMovement.StockReservationId), 2)]
    public void Model_SourceTypeConstraintRequiresCorrectTypeWhenSourceExists(string name, int type)
    {
        using var context = CreateContext();
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(StockMovement))!;
        var constraint = Assert.Single(entity.GetCheckConstraints(),
            item => item.Name == "CK_StockMovements_SourceTypes");

        Assert.Contains($"(\"{name}\" IS NULL OR \"Type\" = {type})", constraint.Sql);
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Matches(constraint.Sql, @"\bAND\b").Count);
    }

    [Fact]
    public void Model_SourceExclusivityCountsFiveOperationsAndDoesNotCountObservationTwice()
    {
        using var context = CreateContext();
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(StockMovement))!;
        var constraint = Assert.Single(entity.GetCheckConstraints(),
            item => item.Name == "CK_StockMovements_SingleSource");

        foreach (var name in new[]
        {
            nameof(StockMovement.StockCountId), nameof(StockMovement.GoodsReceiptId),
            nameof(StockMovement.TransferId), nameof(StockMovement.TransferReceiptId),
            nameof(StockMovement.StockReservationId)
        })
            Assert.Contains($"CASE WHEN \"{name}\" IS NOT NULL THEN 1 ELSE 0 END", constraint.Sql);
        Assert.Equal(5, System.Text.RegularExpressions.Regex.Matches(constraint.Sql, @"\bCASE\b").Count);
        Assert.DoesNotContain("StockCountLineId", constraint.Sql);
        Assert.EndsWith("<= 1", constraint.Sql.Trim());
    }

    [Fact]
    public void SchemaScript_ContainsSourceConstraintsAndRestrictiveForeignKeys()
    {
        using var context = CreateContext();
        var script = context.Database.GenerateCreateScript();

        foreach (var name in new[]
        {
            "CK_StockMovements_SourceIds_NotEmpty", "CK_StockMovements_SourceTypes",
            "CK_StockMovements_SingleSource", "CK_StockMovements_ActorUserId_NotEmpty",
            "CK_StockMovements_StockCountAttribution", "CK_StockMovements_TypeAndSign"
        })
            Assert.Contains($"CONSTRAINT \"{name}\" CHECK", script);
        foreach (var (column, table) in new[]
        {
            ("GoodsReceiptId", "GoodsReceipts"), ("TransferId", "Transfers"),
            ("TransferReceiptId", "TransferReceipts"), ("StockReservationId", "StockReservations")
        })
            Assert.Contains($"FOREIGN KEY (\"{column}\") REFERENCES \"{table}\" (\"Id\") ON DELETE RESTRICT", script);
        // SQL generation only: no schema creation or database constraint execution.
    }

    [Theory]
    [InlineData(nameof(StockMovement.GoodsReceiptId))]
    [InlineData(nameof(StockMovement.TransferId))]
    [InlineData(nameof(StockMovement.TransferReceiptId))]
    [InlineData(nameof(StockMovement.StockReservationId))]
    public void Model_MapsGetOnlySourceAsNullableUuid(string name)
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(StockMovement))!;
        var property = entity.FindProperty(name);

        Assert.NotNull(property);
        Assert.True(property.IsNullable);
        Assert.Equal(typeof(Guid?), property.ClrType);
        Assert.Equal("uuid", property.GetColumnType());
        Assert.False(property.IsShadowProperty());
        Assert.Equal(ValueGenerated.Never, property.ValueGenerated);
        Assert.Null(property.PropertyInfo!.SetMethod);
    }

    [Theory]
    [InlineData(nameof(StockMovement.GoodsReceiptId), typeof(GoodsReceipt))]
    [InlineData(nameof(StockMovement.TransferId), typeof(Transfer))]
    [InlineData(nameof(StockMovement.TransferReceiptId), typeof(TransferReceipt))]
    [InlineData(nameof(StockMovement.StockReservationId), typeof(StockReservation))]
    public void Model_UsesOptionalRestrictiveManyToOneForeignKeyAndIndex(string name, Type principal)
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(StockMovement))!;
        var foreignKey = Assert.Single(entity.GetForeignKeys(),
            item => item.Properties.Count == 1 && item.Properties[0].Name == name);

        Assert.Equal(principal, foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal("Id", Assert.Single(foreignKey.PrincipalKey.Properties).Name);
        Assert.Equal(DeleteBehavior.Restrict, foreignKey.DeleteBehavior);
        Assert.False(foreignKey.IsRequired);
        Assert.False(foreignKey.IsUnique);
        Assert.Null(foreignKey.DependentToPrincipal);
        Assert.Null(foreignKey.PrincipalToDependent);
        Assert.Contains(entity.GetIndexes(), index => index.Properties.Count == 1 && index.Properties[0].Name == name);
    }

    [Theory]
    [InlineData(nameof(StockMovement.GoodsReceiptId))]
    [InlineData(nameof(StockMovement.TransferId))]
    [InlineData(nameof(StockMovement.TransferReceiptId))]
    [InlineData(nameof(StockMovement.StockReservationId))]
    public void Model_BindsEachSourceConstructorParameter(string name)
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(StockMovement))!;
        Assert.NotNull(entity.ConstructorBinding);
        Assert.Contains(entity.ConstructorBinding.ParameterBindings,
            binding => binding.ConsumedProperties.Any(property => property.Name == name));
    }

    [Theory]
    [InlineData(nameof(StockMovement.GoodsReceiptId))]
    [InlineData(nameof(StockMovement.TransferId))]
    [InlineData(nameof(StockMovement.TransferReceiptId))]
    [InlineData(nameof(StockMovement.StockReservationId))]
    public void Tracking_ReadsSourceIdentifierFromImmutableMovement(string name)
    {
        using var context = CreateContext();
        var sourceId = Guid.NewGuid();
        var removal = name is nameof(StockMovement.TransferId) or nameof(StockMovement.StockReservationId);
        var movement = new StockMovement(Guid.NewGuid(), removal ? -2 : 2,
            removal ? StockMovementType.Removal : StockMovementType.Receipt, "Source operation",
            new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero),
            actorUserId: Guid.NewGuid(),
            goodsReceiptId: name == nameof(StockMovement.GoodsReceiptId) ? sourceId : null,
            transferId: name == nameof(StockMovement.TransferId) ? sourceId : null,
            transferReceiptId: name == nameof(StockMovement.TransferReceiptId) ? sourceId : null,
            stockReservationId: name == nameof(StockMovement.StockReservationId) ? sourceId : null);
        var entry = context.Entry(movement);
        entry.State = EntityState.Added;

        Assert.Equal(sourceId, entry.Property(name).CurrentValue);
        Assert.Equal(EntityState.Added, entry.State);
    }

    [Fact]
    public void Tracking_HistoricalMovementKeepsAllNewSourcesNull()
    {
        using var context = CreateContext();
        var movement = new StockMovement(Guid.NewGuid(), 2, StockMovementType.Receipt, "Historical receipt",
            new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero));
        var entry = context.Entry(movement);
        entry.State = EntityState.Unchanged;

        foreach (var name in new[]
        {
            nameof(StockMovement.GoodsReceiptId), nameof(StockMovement.TransferId),
            nameof(StockMovement.TransferReceiptId), nameof(StockMovement.StockReservationId)
        })
            Assert.Null(entry.Property(name).CurrentValue);
    }

    private static StockFlowDbContext CreateContext() => new(
        new DbContextOptionsBuilder<StockFlowDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_movement_source_model_test").Options);
}
