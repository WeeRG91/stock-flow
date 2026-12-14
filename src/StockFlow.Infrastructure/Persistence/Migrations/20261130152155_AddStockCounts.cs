using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStockCounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "StockCountId",
                table: "StockMovements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StockCountLineId",
                table: "StockMovements",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "StockCounts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseId = table.Column<Guid>(type: "uuid", nullable: false),
                    WarehouseCode = table.Column<string>(type: "text", nullable: false),
                    WarehouseName = table.Column<string>(type: "text", nullable: false),
                    Reference = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SubmittedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ReviewedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewReason = table.Column<string>(type: "text", nullable: true),
                    AppliedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AppliedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockCounts", x => x.Id);
                    table.CheckConstraint("CK_StockCounts_ApplicationHistory", "(\r\n    \"Status\" <> 5\r\n    AND \"AppliedAt\" IS NULL\r\n    AND \"AppliedByUserId\" IS NULL\r\n)\r\nOR\r\n(\r\n    \"Status\" = 5\r\n    AND \"AppliedAt\" IS NOT NULL\r\n    AND \"AppliedByUserId\" IS NOT NULL\r\n    AND \"AppliedByUserId\" <> '00000000-0000-0000-0000-000000000000'::uuid\r\n    AND \"ReviewedAt\" IS NOT NULL\r\n    AND \"AppliedAt\" >= \"ReviewedAt\"\r\n)");
                    table.CheckConstraint("CK_StockCounts_ReviewHistory", "(\r\n    \"Status\" IN (1, 2)\r\n    AND \"ReviewedAt\" IS NULL\r\n    AND \"ReviewedByUserId\" IS NULL\r\n    AND \"ReviewReason\" IS NULL\r\n)\r\nOR\r\n(\r\n    \"Status\" IN (3, 4, 5)\r\n    AND \"ReviewedAt\" IS NOT NULL\r\n    AND \"ReviewedByUserId\" IS NOT NULL\r\n    AND \"ReviewedByUserId\" <> '00000000-0000-0000-0000-000000000000'::uuid\r\n    AND \"ReviewReason\" IS NOT NULL\r\n    AND length(btrim(\"ReviewReason\")) > 0\r\n    AND \"SubmittedAt\" IS NOT NULL\r\n    AND \"SubmittedByUserId\" IS NOT NULL\r\n    AND \"ReviewedAt\" >= \"SubmittedAt\"\r\n    AND \"ReviewedByUserId\" <> \"SubmittedByUserId\"\r\n)");
                    table.CheckConstraint("CK_StockCounts_Status_Valid", "\"Status\" IN (1, 2, 3, 4, 5)");
                    table.CheckConstraint("CK_StockCounts_SubmissionHistory", "(\r\n    \"Status\" = 1\r\n    AND \"SubmittedAt\" IS NULL\r\n    AND \"SubmittedByUserId\" IS NULL\r\n)\r\nOR\r\n(\r\n    \"Status\" IN (2, 3, 4, 5)\r\n    AND \"SubmittedAt\" IS NOT NULL\r\n    AND \"SubmittedByUserId\" IS NOT NULL\r\n    AND \"SubmittedByUserId\" <> '00000000-0000-0000-0000-000000000000'::uuid\r\n    AND \"SubmittedAt\" >= \"CreatedAt\"\r\n)");
                    table.ForeignKey(
                        name: "FK_StockCounts_Warehouses_WarehouseId",
                        column: x => x.WarehouseId,
                        principalTable: "Warehouses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StockCountLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InventoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductSku = table.Column<string>(type: "text", nullable: false),
                    ProductName = table.Column<string>(type: "text", nullable: false),
                    CapturedQuantityOnHand = table.Column<int>(type: "integer", nullable: false),
                    CountedQuantity = table.Column<int>(type: "integer", nullable: false),
                    CapturedInventoryVersion = table.Column<string>(type: "text", nullable: false),
                    CountedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CountedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Notes = table.Column<string>(type: "text", nullable: false),
                    StockCountId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockCountLines", x => x.Id);
                    table.UniqueConstraint("AK_StockCountLines_StockCountId_Id_InventoryId", x => new { x.StockCountId, x.Id, x.InventoryId });
                    table.CheckConstraint("CK_StockCountLines_CapturedQuantity_NonNegative", "\"CapturedQuantityOnHand\" >= 0");
                    table.CheckConstraint("CK_StockCountLines_CountedQuantity_NonNegative", "\"CountedQuantity\" >= 0");
                    table.ForeignKey(
                        name: "FK_StockCountLines_Inventories_InventoryId",
                        column: x => x.InventoryId,
                        principalTable: "Inventories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockCountLines_Products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_StockCountLines_StockCounts_StockCountId",
                        column: x => x.StockCountId,
                        principalTable: "StockCounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_StockCountId_StockCountLineId_InventoryId",
                table: "StockMovements",
                columns: new[] { "StockCountId", "StockCountLineId", "InventoryId" });

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_StockCountLineId",
                table: "StockMovements",
                column: "StockCountLineId",
                unique: true,
                filter: "\"StockCountLineId\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_StockCountAttribution",
                table: "StockMovements",
                sql: "(\r\n    \"StockCountId\" IS NULL\r\n    AND \"StockCountLineId\" IS NULL\r\n)\r\nOR\r\n(\r\n    \"StockCountId\" IS NOT NULL\r\n    AND \"StockCountLineId\" IS NOT NULL\r\n    AND \"StockCountId\" <> '00000000-0000-0000-0000-000000000000'::uuid\r\n    AND \"StockCountLineId\" <> '00000000-0000-0000-0000-000000000000'::uuid\r\n    AND \"Type\" = 3\r\n)");

            migrationBuilder.CreateIndex(
                name: "IX_StockCountLines_InventoryId",
                table: "StockCountLines",
                column: "InventoryId");

            migrationBuilder.CreateIndex(
                name: "IX_StockCountLines_ProductId",
                table: "StockCountLines",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_StockCountLines_StockCountId_InventoryId",
                table: "StockCountLines",
                columns: new[] { "StockCountId", "InventoryId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockCountLines_StockCountId_ProductId",
                table: "StockCountLines",
                columns: new[] { "StockCountId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockCounts_CreatedAt_Id",
                table: "StockCounts",
                columns: new[] { "CreatedAt", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_StockCounts_WarehouseId_Status",
                table: "StockCounts",
                columns: new[] { "WarehouseId", "Status" });

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_StockCountLines_StockCountId_StockCountLineI~",
                table: "StockMovements",
                columns: new[] { "StockCountId", "StockCountLineId", "InventoryId" },
                principalTable: "StockCountLines",
                principalColumns: new[] { "StockCountId", "Id", "InventoryId" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_StockCountLines_StockCountId_StockCountLineI~",
                table: "StockMovements");

            migrationBuilder.DropTable(
                name: "StockCountLines");

            migrationBuilder.DropTable(
                name: "StockCounts");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_StockCountId_StockCountLineId_InventoryId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_StockCountLineId",
                table: "StockMovements");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_StockCountAttribution",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "StockCountId",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "StockCountLineId",
                table: "StockMovements");
        }
    }
}
