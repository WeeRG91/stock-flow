using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using StockFlow.Infrastructure.Persistence;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Infrastructure.Tests;

public sealed class StockCountModelTests
{
    [Fact]
    public void Model_MapsCountIdentitySnapshotsAndStatus()
    {
        using var context = CreateContext();
        var count = context.Model.FindEntityType(typeof(StockCount))!;
        Assert.Equal("StockCounts", count.GetTableName());
        Assert.Equal(new[] { nameof(StockCount.Id) }, count.FindPrimaryKey()!.Properties.Select(item => item.Name).ToArray());
        var id = count.FindProperty(nameof(StockCount.Id))!;
        Assert.Equal(ValueGenerated.Never, id.ValueGenerated);
        Assert.Equal("<Id>k__BackingField", id.FieldInfo?.Name);
        Assert.Equal(PropertyAccessMode.Field, id.GetPropertyAccessMode());
        foreach (var name in new[]
        {
            nameof(StockCount.WarehouseId), nameof(StockCount.WarehouseCode), nameof(StockCount.WarehouseName),
            nameof(StockCount.Reference), nameof(StockCount.CreatedAt), nameof(StockCount.CreatedByUserId),
            nameof(StockCount.Status)
        })
        {
            var property = count.FindProperty(name);
            Assert.NotNull(property);
            Assert.False(property.IsNullable);
        }
        var converter = count.FindProperty(nameof(StockCount.Status))!.GetTypeMapping().Converter;
        Assert.NotNull(converter);
        Assert.Equal(typeof(int), converter.ProviderClrType);
        foreach (var status in Enum.GetValues<StockCountStatus>())
            Assert.Equal((int)status, converter.ConvertToProvider(status));
    }

    [Fact]
    public void Model_MapsNullableLifecycleHistoryAndTimestampTypes()
    {
        using var context = CreateContext();
        var count = context.Model.FindEntityType(typeof(StockCount))!;
        foreach (var name in new[]
        {
            nameof(StockCount.SubmittedAt), nameof(StockCount.SubmittedByUserId),
            nameof(StockCount.ReviewedAt), nameof(StockCount.ReviewedByUserId), nameof(StockCount.ReviewReason),
            nameof(StockCount.AppliedAt), nameof(StockCount.AppliedByUserId)
        })
        {
            var property = count.FindProperty(name);
            Assert.NotNull(property);
            Assert.True(property.IsNullable);
        }
        foreach (var name in new[]
        {
            nameof(StockCount.CreatedAt), nameof(StockCount.SubmittedAt),
            nameof(StockCount.ReviewedAt), nameof(StockCount.AppliedAt)
        })
            Assert.Equal("timestamp with time zone", count.FindProperty(name)!.GetColumnType());
    }

    [Fact]
    public void Model_UsesAnApplicationManagedShadowVersionForTheCount()
    {
        using var context = CreateContext();
        var version = context.Model.FindEntityType(typeof(StockCount))!.FindProperty("Version")!;
        Assert.True(version.IsShadowProperty());
        Assert.True(version.IsConcurrencyToken);
        Assert.False(version.IsNullable);
        Assert.Equal(typeof(Guid), version.ClrType);
        Assert.Equal(ValueGenerated.Never, version.ValueGenerated);
    }

    [Fact]
    public void Model_MapsImmutableObservationPropertiesAndIgnoresCalculatedVariance()
    {
        using var context = CreateContext();
        var line = context.Model.FindEntityType(typeof(StockCountLine))!;
        Assert.Equal("StockCountLines", line.GetTableName());
        Assert.Equal(new[] { nameof(StockCountLine.Id) }, line.FindPrimaryKey()!.Properties.Select(item => item.Name).ToArray());
        Assert.Equal(ValueGenerated.Never, line.FindProperty(nameof(StockCountLine.Id))!.ValueGenerated);
        Assert.Equal("<Id>k__BackingField", line.FindProperty(nameof(StockCountLine.Id))!.FieldInfo?.Name);
        foreach (var name in new[]
        {
            "StockCountId", nameof(StockCountLine.InventoryId), nameof(StockCountLine.ProductId),
            nameof(StockCountLine.ProductSku), nameof(StockCountLine.ProductName),
            nameof(StockCountLine.CapturedQuantityOnHand), nameof(StockCountLine.CountedQuantity),
            nameof(StockCountLine.CapturedInventoryVersion), nameof(StockCountLine.CountedAt),
            nameof(StockCountLine.CountedByUserId), nameof(StockCountLine.Notes)
        })
        {
            var property = line.FindProperty(name);
            Assert.NotNull(property);
            Assert.False(property.IsNullable);
        }
        Assert.True(line.FindProperty("StockCountId")!.IsShadowProperty());
        Assert.False(line.FindProperty(nameof(StockCountLine.CapturedInventoryVersion))!.IsConcurrencyToken);
        Assert.Null(line.FindProperty(nameof(StockCountLine.Variance)));
        Assert.Equal("timestamp with time zone", line.FindProperty(nameof(StockCountLine.CountedAt))!.GetColumnType());
    }

    [Fact]
    public void Model_UsesProtectedCollectionAndRestrictsHistoricalRelationships()
    {
        using var context = CreateContext();
        var count = context.Model.FindEntityType(typeof(StockCount))!;
        var line = context.Model.FindEntityType(typeof(StockCountLine))!;
        var navigation = count.FindNavigation(nameof(StockCount.Lines))!;
        Assert.Equal("_lines", navigation.FieldInfo?.Name);
        Assert.Equal(PropertyAccessMode.Field, navigation.GetPropertyAccessMode());
        Assert.True(navigation.IsCollection);
        var parent = Assert.Single(line.GetForeignKeys(), item => item.PrincipalEntityType.ClrType == typeof(StockCount));
        Assert.Equal(new[] { "StockCountId" }, parent.Properties.Select(item => item.Name).ToArray());
        Assert.True(parent.IsRequired);
        Assert.Equal(DeleteBehavior.Restrict, parent.DeleteBehavior);
        Assert.Null(parent.DependentToPrincipal);
        foreach (var principalType in new[] { typeof(Product), typeof(InventoryEntity) })
        {
            var relationship = Assert.Single(line.GetForeignKeys(), item => item.PrincipalEntityType.ClrType == principalType);
            Assert.True(relationship.IsRequired);
            Assert.Equal(DeleteBehavior.Restrict, relationship.DeleteBehavior);
        }
        var warehouse = Assert.Single(count.GetForeignKeys(), item => item.PrincipalEntityType.ClrType == typeof(Warehouse));
        Assert.True(warehouse.IsRequired);
        Assert.Equal(DeleteBehavior.Restrict, warehouse.DeleteBehavior);
    }

    [Fact]
    public void Model_EnforcesPerCountProductAndInventoryUniquenessAndAddsListingIndexes()
    {
        using var context = CreateContext();
        var line = context.Model.FindEntityType(typeof(StockCountLine))!;
        foreach (var field in new[] { nameof(StockCountLine.ProductId), nameof(StockCountLine.InventoryId) })
        {
            var index = Assert.Single(line.GetIndexes(), item =>
                item.Properties.Select(property => property.Name).SequenceEqual(new[] { "StockCountId", field }));
            Assert.True(index.IsUnique);
        }
        var count = context.Model.FindEntityType(typeof(StockCount))!;
        Assert.Contains(count.GetIndexes(), item => item.Properties.Select(property => property.Name).SequenceEqual(
            new[] { nameof(StockCount.WarehouseId), nameof(StockCount.Status) }));
        Assert.Contains(count.GetIndexes(), item => item.Properties.Select(property => property.Name).SequenceEqual(
            new[] { nameof(StockCount.CreatedAt), nameof(StockCount.Id) }));
    }

    [Fact]
    public void Model_DefinesStatusAndNonnegativeQuantityCheckConstraints()
    {
        using var context = CreateContext();
        var model = context.GetService<IDesignTimeModel>().Model;
        var count = model.FindEntityType(typeof(StockCount))!;
        var line = model.FindEntityType(typeof(StockCountLine))!;
        Assert.Equal("\"Status\" IN (1, 2, 3, 4, 5)",
            Assert.Single(count.GetCheckConstraints(), item => item.Name == "CK_StockCounts_Status_Valid").Sql);
        Assert.Equal("\"CapturedQuantityOnHand\" >= 0",
            Assert.Single(line.GetCheckConstraints(), item => item.Name == "CK_StockCountLines_CapturedQuantity_NonNegative").Sql);
        Assert.Equal("\"CountedQuantity\" >= 0",
            Assert.Single(line.GetCheckConstraints(), item => item.Name == "CK_StockCountLines_CountedQuantity_NonNegative").Sql);
    }

    [Fact]
    public void Tracking_AssociatesExistingObservationWithParentWithoutExposingAMutableCollection()
    {
        using var context = CreateContext();
        var count = CreateCount();
        AddLine(count);

        context.StockCounts.Attach(count);

        var line = Assert.Single(count.Lines);
        Assert.Equal(EntityState.Unchanged, context.Entry(count).State);
        Assert.Equal(EntityState.Unchanged, context.Entry(line).State);
        Assert.Equal(count.Id, context.Entry(line).Property<Guid>("StockCountId").CurrentValue);
        Assert.Equal(-3, line.Variance);
        Assert.Equal("version-1", line.CapturedInventoryVersion);
    }

    [Fact]
    public void Tracking_NewObservationRequiresAnExplicitParentVersionChangeForConcurrency()
    {
        using var context = CreateContext();
        var count = CreateCount();
        context.StockCounts.Attach(count);
        var originalVersion = Guid.NewGuid();
        context.Entry(count).Property<Guid>("Version").CurrentValue = originalVersion;
        context.ChangeTracker.AcceptAllChanges();

        AddLine(count);
        context.ChangeTracker.DetectChanges();

        Assert.Equal(EntityState.Added, context.Entry(Assert.Single(count.Lines)).State);
        Assert.Equal(EntityState.Unchanged, context.Entry(count).State);
        context.Entry(count).Property<Guid>("Version").CurrentValue = Guid.NewGuid();
        context.ChangeTracker.DetectChanges();
        Assert.Equal(EntityState.Modified, context.Entry(count).State);
        Assert.Equal(originalVersion, context.Entry(count).Property<Guid>("Version").OriginalValue);
        Assert.True(context.Entry(count).Property<Guid>("Version").IsModified);
    }

    [Fact]
    public void Model_CanCompileAggregateQueryWithConstructorBindingAndProtectedLines()
    {
        using var context = CreateContext();

        var sql = context.StockCounts.AsNoTracking().Include(count => count.Lines).AsSingleQuery().ToQueryString();

        Assert.Contains("\"StockCounts\"", sql);
        Assert.Contains("\"StockCountLines\"", sql);
        Assert.Contains("\"CapturedInventoryVersion\"", sql);
        // SQL generation checks model/query compilation, not database materialization.
    }

    [Fact]
    public void Model_MapsNullableMovementAttributionAndCompilesItsReadQuery()
    {
        using var context = CreateContext();
        var movement = context.Model.FindEntityType(typeof(StockMovement))!;
        foreach (var name in new[] { nameof(StockMovement.StockCountId), nameof(StockMovement.StockCountLineId) })
        {
            var property = movement.FindProperty(name);
            Assert.NotNull(property);
            Assert.True(property.IsNullable);
            Assert.Equal(typeof(Guid?), property.ClrType);
        }
        var sql = context.StockMovements.AsNoTracking().ToQueryString();
        Assert.Contains("\"StockCountId\"", sql);
        Assert.Contains("\"StockCountLineId\"", sql);
    }

    [Fact]
    public void Model_IncludesSubmissionHistoryRequirementsInGeneratedSchema()
    {
        AssertLifecycleConstraint("CK_StockCounts_SubmissionHistory",
            "\"Status\" = 1",
            "\"SubmittedAt\" IS NULL",
            "\"SubmittedByUserId\" IS NULL",
            "\"Status\" IN (2, 3, 4, 5)",
            "\"SubmittedAt\" IS NOT NULL",
            "\"SubmittedByUserId\" IS NOT NULL",
            "\"SubmittedByUserId\" <> '00000000-0000-0000-0000-000000000000'::uuid",
            "\"SubmittedAt\" >= \"CreatedAt\"");
    }

    [Fact]
    public void Model_IncludesReviewHistoryAndSubmitterIndependenceInGeneratedSchema()
    {
        AssertLifecycleConstraint("CK_StockCounts_ReviewHistory",
            "\"Status\" IN (1, 2)",
            "\"ReviewedAt\" IS NULL",
            "\"ReviewedByUserId\" IS NULL",
            "\"ReviewReason\" IS NULL",
            "\"Status\" IN (3, 4, 5)",
            "\"ReviewedAt\" IS NOT NULL",
            "\"ReviewedByUserId\" IS NOT NULL",
            "\"ReviewedByUserId\" <> '00000000-0000-0000-0000-000000000000'::uuid",
            "\"ReviewReason\" IS NOT NULL",
            "length(btrim(\"ReviewReason\")) > 0",
            "\"SubmittedAt\" IS NOT NULL",
            "\"SubmittedByUserId\" IS NOT NULL",
            "\"ReviewedAt\" >= \"SubmittedAt\"",
            "\"ReviewedByUserId\" <> \"SubmittedByUserId\"");
    }

    [Fact]
    public void Model_IncludesApplicationHistoryRequirementsInGeneratedSchema()
    {
        AssertLifecycleConstraint("CK_StockCounts_ApplicationHistory",
            "\"Status\" <> 5",
            "\"AppliedAt\" IS NULL",
            "\"AppliedByUserId\" IS NULL",
            "\"Status\" = 5",
            "\"AppliedAt\" IS NOT NULL",
            "\"AppliedByUserId\" IS NOT NULL",
            "\"AppliedByUserId\" <> '00000000-0000-0000-0000-000000000000'::uuid",
            "\"ReviewedAt\" IS NOT NULL",
            "\"AppliedAt\" >= \"ReviewedAt\"");
    }

    [Fact]
    public void Model_ProvidesAnAlternateKeyForCompleteCountLineAndInventoryAttribution()
    {
        using var context = CreateContext();
        var line = context.Model.FindEntityType(typeof(StockCountLine))!;
        var key = Assert.Single(line.GetKeys(), item => item.Properties.Select(property => property.Name).SequenceEqual(
            new[] { "StockCountId", nameof(StockCountLine.Id), nameof(StockCountLine.InventoryId) }));
        Assert.NotSame(line.FindPrimaryKey(), key);
        Assert.All(key.Properties, property => Assert.False(property.IsNullable));
    }

    [Fact]
    public void Model_LinksMovementToTheSameCountObservationAndInventoryWithRestrictiveDeletion()
    {
        using var context = CreateContext();
        var movement = context.Model.FindEntityType(typeof(StockMovement))!;
        var relationship = Assert.Single(movement.GetForeignKeys(), item =>
            item.PrincipalEntityType.ClrType == typeof(StockCountLine));
        Assert.Equal(new[]
        {
            nameof(StockMovement.StockCountId), nameof(StockMovement.StockCountLineId), nameof(StockMovement.InventoryId)
        }, relationship.Properties.Select(item => item.Name).ToArray());
        Assert.Equal(new[]
        {
            "StockCountId", nameof(StockCountLine.Id), nameof(StockCountLine.InventoryId)
        }, relationship.PrincipalKey.Properties.Select(item => item.Name).ToArray());
        Assert.False(relationship.IsRequired);
        Assert.Equal(DeleteBehavior.Restrict, relationship.DeleteBehavior);
        var inventory = Assert.Single(movement.GetForeignKeys(), item =>
            item.PrincipalEntityType.ClrType == typeof(InventoryEntity));
        Assert.True(inventory.IsRequired);
        Assert.Equal(DeleteBehavior.Restrict, inventory.DeleteBehavior);
    }

    [Fact]
    public void Model_GeneratesAFilteredUniqueIndexForOneAdjustmentPerObservation()
    {
        using var context = CreateContext();
        var movement = context.Model.FindEntityType(typeof(StockMovement))!;
        var index = Assert.Single(movement.GetIndexes(), item => item.Properties.Select(property => property.Name)
            .SequenceEqual(new[] { nameof(StockMovement.StockCountLineId) }));
        Assert.True(index.IsUnique);
        Assert.Equal("\"StockCountLineId\" IS NOT NULL", index.GetFilter());
        Assert.Equal("IX_StockMovements_StockCountLineId", index.GetDatabaseName());
        var schema = context.Database.GenerateCreateScript();
        Assert.Contains("CREATE UNIQUE INDEX \"IX_StockMovements_StockCountLineId\"", schema);
        Assert.Contains("WHERE \"StockCountLineId\" IS NOT NULL", schema);
    }

    [Fact]
    public void Model_GeneratesAttributionRequirementsForAdjustmentMovements()
    {
        using var context = CreateContext();
        var model = context.GetService<IDesignTimeModel>().Model;
        var constraint = Assert.Single(model.FindEntityType(typeof(StockMovement))!.GetCheckConstraints(),
            item => item.Name == "CK_StockMovements_StockCountAttribution");
        foreach (var clause in new[]
        {
            "\"StockCountId\" IS NULL", "\"StockCountLineId\" IS NULL",
            "\"StockCountId\" IS NOT NULL", "\"StockCountLineId\" IS NOT NULL",
            "\"StockCountId\" <> '00000000-0000-0000-0000-000000000000'::uuid",
            "\"StockCountLineId\" <> '00000000-0000-0000-0000-000000000000'::uuid",
            "\"Type\" = 3"
        })
            Assert.Contains(clause, constraint.Sql);
        var schema = context.Database.GenerateCreateScript();
        Assert.Contains("CONSTRAINT \"CK_StockMovements_StockCountAttribution\" CHECK", schema);
        Assert.Contains("FOREIGN KEY (\"StockCountId\", \"StockCountLineId\", \"InventoryId\")", schema);
        Assert.Contains("REFERENCES \"StockCountLines\" (\"StockCountId\", \"Id\", \"InventoryId\")", schema);
    }

    [Fact]
    public void Tracking_StagesAttributedAdjustmentWithTheExistingCountLineCompositeKey()
    {
        using var context = CreateContext();
        var count = CreateCount();
        var inventory = new InventoryEntity(Guid.NewGuid(), count.WarehouseId);
        inventory.ReceiveStock(100, "Existing receipt", count.CreatedAt);
        inventory.AcknowledgePersistedMovements(inventory.PendingMovements.Select(item => item.Id).ToArray());
        count.AddLine(inventory.Id, inventory.ProductId, "CHAIR", "Office Chair", 100, 97,
            "version-1", count.CreatedAt, Guid.NewGuid(), "Shelf checked.");
        context.Inventories.Attach(inventory);
        context.StockCounts.Attach(count);
        var line = Assert.Single(count.Lines);
        count.Submit(count.CreatedAt, Guid.NewGuid());
        count.Approve(count.CreatedAt, Guid.NewGuid(), "Reviewed.");
        count.MarkApplied(count.CreatedAt, Guid.NewGuid());
        inventory.AdjustStock(-3, "Reviewed count", count.CreatedAt, count.Id, line.Id);
        var movement = Assert.Single(inventory.PendingMovements);

        context.StockMovements.Add(movement);

        Assert.Equal(EntityState.Added, context.Entry(movement).State);
        Assert.Equal(count.Id, context.Entry(line).Property<Guid>("StockCountId").CurrentValue);
        Assert.Equal(count.Id, movement.StockCountId);
        Assert.Equal(line.Id, movement.StockCountLineId);
        Assert.Equal(line.InventoryId, movement.InventoryId);
    }

    [Fact]
    public void Tracking_UnattributedMovementsRemainUnlinkedEvenWhenAnObservationUsesTheSameInventory()
    {
        using var context = CreateContext();
        var count = CreateCount();
        var inventoryId = Guid.NewGuid();
        count.AddLine(inventoryId, Guid.NewGuid(), "CHAIR", "Office Chair", 100, 97,
            "version-1", count.CreatedAt, Guid.NewGuid(), "Shelf checked.");
        context.StockCounts.Attach(count);
        var first = new StockMovement(inventoryId, 5, StockMovementType.Receipt, "Receipt", count.CreatedAt);
        var second = new StockMovement(inventoryId, -2, StockMovementType.Removal, "Removal", count.CreatedAt);

        context.StockMovements.AddRange(first, second);

        Assert.Null(first.StockCountId);
        Assert.Null(first.StockCountLineId);
        Assert.Null(second.StockCountId);
        Assert.Null(second.StockCountLineId);
        Assert.Equal(2, context.ChangeTracker.Entries<StockMovement>().Count());
        // Tracking does not enforce PostgreSQL's unique indexes; these assertions concern relationship fixup only.
    }

    private static void AssertLifecycleConstraint(string name, params string[] requiredClauses)
    {
        using var context = CreateContext();
        var model = context.GetService<IDesignTimeModel>().Model;
        var constraint = Assert.Single(model.FindEntityType(typeof(StockCount))!.GetCheckConstraints(),
            item => item.Name == name);
        foreach (var clause in requiredClauses) Assert.Contains(clause, constraint.Sql);
        var schema = context.Database.GenerateCreateScript();
        Assert.Contains($"CONSTRAINT \"{name}\" CHECK", schema);
        // This verifies schema generation only; no SQL is executed against PostgreSQL.
    }

    private static StockFlowDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<StockFlowDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_stock_count_model_test")
            .Options);

    private static StockCount CreateCount() =>
        new(Guid.NewGuid(), "DEMO-BRU", "Brussels Warehouse", "Cycle count",
            new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero), Guid.NewGuid());

    private static void AddLine(StockCount count) =>
        count.AddLine(Guid.NewGuid(), Guid.NewGuid(), "DEMO-CHAIR", "Office Chair",
            100, 97, "version-1", count.CreatedAt, Guid.NewGuid(), "Shelf checked.");
}
