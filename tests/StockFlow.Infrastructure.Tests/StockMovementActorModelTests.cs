using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.Infrastructure.Tests;

public sealed class StockMovementActorModelTests
{
    [Fact]
    public void Model_MapsActorAsNullableUuidWithoutIdentityRelationship()
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(StockMovement))!;
        var actor = entity.FindProperty(nameof(StockMovement.ActorUserId));

        Assert.NotNull(actor);
        Assert.True(actor.IsNullable);
        Assert.Equal(typeof(Guid?), actor.ClrType);
        Assert.Equal("uuid", actor.GetColumnType());
        Assert.False(actor.IsShadowProperty());
        Assert.Equal(ValueGenerated.Never, actor.ValueGenerated);
        Assert.DoesNotContain(entity.GetForeignKeys(), foreignKey => foreignKey.Properties.Contains(actor));
    }

    [Fact]
    public void Model_BindsActorConstructorParameterToMappedProperty()
    {
        using var context = CreateContext();
        var entity = context.Model.FindEntityType(typeof(StockMovement))!;

        Assert.NotNull(entity.ConstructorBinding);
        Assert.Contains(entity.ConstructorBinding.ParameterBindings,
            binding => binding.ConsumedProperties.Any(property => property.Name == nameof(StockMovement.ActorUserId)));
    }

    [Fact]
    public void Model_DeclaresOptionalNonEmptyActorConstraint()
    {
        using var context = CreateContext();
        var entity = context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(StockMovement))!;
        var constraint = Assert.Single(entity.GetCheckConstraints(),
            item => item.Name == "CK_StockMovements_ActorUserId_NotEmpty");

        Assert.Contains("\"ActorUserId\" IS NULL", constraint.Sql);
        Assert.Contains("\"ActorUserId\" <>", constraint.Sql);
        Assert.Contains("00000000-0000-0000-0000-000000000000", constraint.Sql);
        // This verifies the declared model constraint, not PostgreSQL enforcement.
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tracking_ReadsGetOnlyActorWithoutChangingIt(bool knownActor)
    {
        using var context = CreateContext();
        Guid? actor = knownActor ? Guid.NewGuid() : null;
        var movement = new StockMovement(Guid.NewGuid(), 5, StockMovementType.Receipt,
            "Receipt", new DateTimeOffset(2026, 12, 15, 10, 0, 0, TimeSpan.Zero), actorUserId: actor);
        var entry = context.Entry(movement);
        entry.State = EntityState.Added;

        Assert.Equal(actor, entry.Property(item => item.ActorUserId).CurrentValue);
        Assert.Equal(actor, movement.ActorUserId);
        Assert.Null(typeof(StockMovement).GetProperty(nameof(StockMovement.ActorUserId))!.SetMethod);
    }

    private static StockFlowDbContext CreateContext() => new(
        new DbContextOptionsBuilder<StockFlowDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_actor_model_test").Options);
}
