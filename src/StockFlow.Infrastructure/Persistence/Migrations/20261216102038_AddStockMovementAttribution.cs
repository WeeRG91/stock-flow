using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StockFlow.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStockMovementAttribution : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ActorUserId",
                table: "StockMovements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "GoodsReceiptId",
                table: "StockMovements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StockReservationId",
                table: "StockMovements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TransferId",
                table: "StockMovements",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TransferReceiptId",
                table: "StockMovements",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_GoodsReceiptId",
                table: "StockMovements",
                column: "GoodsReceiptId");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_StockReservationId",
                table: "StockMovements",
                column: "StockReservationId");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_TransferId",
                table: "StockMovements",
                column: "TransferId");

            migrationBuilder.CreateIndex(
                name: "IX_StockMovements_TransferReceiptId",
                table: "StockMovements",
                column: "TransferReceiptId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_ActorUserId_NotEmpty",
                table: "StockMovements",
                sql: "\"ActorUserId\" IS NULL\r\nOR \"ActorUserId\" <> '00000000-0000-0000-0000-000000000000'::uuid");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_SingleSource",
                table: "StockMovements",
                sql: "(\r\n    CASE WHEN \"StockCountId\" IS NOT NULL THEN 1 ELSE 0 END\r\n    +\r\n    CASE WHEN \"GoodsReceiptId\" IS NOT NULL THEN 1 ELSE 0 END\r\n    +\r\n    CASE WHEN \"TransferId\" IS NOT NULL THEN 1 ELSE 0 END\r\n    +\r\n    CASE WHEN \"TransferReceiptId\" IS NOT NULL THEN 1 ELSE 0 END\r\n    +\r\n    CASE WHEN \"StockReservationId\" IS NOT NULL THEN 1 ELSE 0 END\r\n) <= 1");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_SourceIds_NotEmpty",
                table: "StockMovements",
                sql: "(\"GoodsReceiptId\" IS NULL\r\n    OR \"GoodsReceiptId\" <> '00000000-0000-0000-0000-000000000000'::uuid)\r\nAND\r\n(\"TransferId\" IS NULL\r\n    OR \"TransferId\" <> '00000000-0000-0000-0000-000000000000'::uuid)\r\nAND\r\n(\"TransferReceiptId\" IS NULL\r\n    OR \"TransferReceiptId\" <> '00000000-0000-0000-0000-000000000000'::uuid)\r\nAND\r\n(\"StockReservationId\" IS NULL\r\n    OR \"StockReservationId\" <> '00000000-0000-0000-0000-000000000000'::uuid)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_SourceTypes",
                table: "StockMovements",
                sql: "(\"GoodsReceiptId\" IS NULL OR \"Type\" = 1)\r\nAND\r\n(\"TransferId\" IS NULL OR \"Type\" = 2)\r\nAND\r\n(\"TransferReceiptId\" IS NULL OR \"Type\" = 1)\r\nAND\r\n(\"StockReservationId\" IS NULL OR \"Type\" = 2)");

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_GoodsReceipts_GoodsReceiptId",
                table: "StockMovements",
                column: "GoodsReceiptId",
                principalTable: "GoodsReceipts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_StockReservations_StockReservationId",
                table: "StockMovements",
                column: "StockReservationId",
                principalTable: "StockReservations",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_TransferReceipts_TransferReceiptId",
                table: "StockMovements",
                column: "TransferReceiptId",
                principalTable: "TransferReceipts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StockMovements_Transfers_TransferId",
                table: "StockMovements",
                column: "TransferId",
                principalTable: "Transfers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_GoodsReceipts_GoodsReceiptId",
                table: "StockMovements");

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_StockReservations_StockReservationId",
                table: "StockMovements");

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_TransferReceipts_TransferReceiptId",
                table: "StockMovements");

            migrationBuilder.DropForeignKey(
                name: "FK_StockMovements_Transfers_TransferId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_GoodsReceiptId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_StockReservationId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_TransferId",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_StockMovements_TransferReceiptId",
                table: "StockMovements");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_ActorUserId_NotEmpty",
                table: "StockMovements");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_SingleSource",
                table: "StockMovements");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_SourceIds_NotEmpty",
                table: "StockMovements");

            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_SourceTypes",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "ActorUserId",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "GoodsReceiptId",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "StockReservationId",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "TransferId",
                table: "StockMovements");

            migrationBuilder.DropColumn(
                name: "TransferReceiptId",
                table: "StockMovements");
        }
    }
}
