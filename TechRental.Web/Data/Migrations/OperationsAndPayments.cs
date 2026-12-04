using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TechRental.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class OperationsAndPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Reviews_UserId",
                table: "Reviews");

            migrationBuilder.AddColumn<decimal>(
                name: "BookingFeeAmount",
                table: "RentalOrders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "HandedOverAtUtc",
                table: "RentalOrders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HandoverStaffId",
                table: "RentalOrders",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PenaltyAmount",
                table: "RentalOrders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "RefundAmount",
                table: "RentalOrders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReturnReminderSentAtUtc",
                table: "RentalOrders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReturnStaffId",
                table: "RentalOrders",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReturnedAtUtc",
                table: "RentalOrders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MerchantReference",
                table: "PaymentTransactions",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OrderAccessoryChecklists",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RentalOrderDetailId = table.Column<int>(type: "int", nullable: false),
                    AccessoryName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    ExpectedQuantity = table.Column<int>(type: "int", nullable: false),
                    HandedOverQuantity = table.Column<int>(type: "int", nullable: false),
                    ReturnedQuantity = table.Column<int>(type: "int", nullable: false),
                    DamageFee = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ReturnConditionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderAccessoryChecklists", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderAccessoryChecklists_RentalOrderDetails_RentalOrderDetailId",
                        column: x => x.RentalOrderDetailId,
                        principalTable: "RentalOrderDetails",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RentalExtensionRequests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RentalOrderId = table.Column<int>(type: "int", nullable: false),
                    RequestedEndDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    QuotedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RequestedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DecidedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StaffNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RentalExtensionRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RentalExtensionRequests_RentalOrders_RentalOrderId",
                        column: x => x.RentalOrderId,
                        principalTable: "RentalOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_UserId_ProductId",
                table: "Reviews",
                columns: new[] { "UserId", "ProductId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RentalOrders_Status_StartDate_EndDate",
                table: "RentalOrders",
                columns: new[] { "Status", "StartDate", "EndDate" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_MerchantReference",
                table: "PaymentTransactions",
                column: "MerchantReference",
                unique: true,
                filter: "[MerchantReference] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OrderAccessoryChecklists_RentalOrderDetailId",
                table: "OrderAccessoryChecklists",
                column: "RentalOrderDetailId");

            migrationBuilder.CreateIndex(
                name: "IX_RentalExtensionRequests_RentalOrderId",
                table: "RentalExtensionRequests",
                column: "RentalOrderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderAccessoryChecklists");

            migrationBuilder.DropTable(
                name: "RentalExtensionRequests");

            migrationBuilder.DropIndex(
                name: "IX_Reviews_UserId_ProductId",
                table: "Reviews");

            migrationBuilder.DropIndex(
                name: "IX_RentalOrders_Status_StartDate_EndDate",
                table: "RentalOrders");

            migrationBuilder.DropIndex(
                name: "IX_PaymentTransactions_MerchantReference",
                table: "PaymentTransactions");

            migrationBuilder.DropColumn(
                name: "BookingFeeAmount",
                table: "RentalOrders");

            migrationBuilder.DropColumn(
                name: "HandedOverAtUtc",
                table: "RentalOrders");

            migrationBuilder.DropColumn(
                name: "HandoverStaffId",
                table: "RentalOrders");

            migrationBuilder.DropColumn(
                name: "PenaltyAmount",
                table: "RentalOrders");

            migrationBuilder.DropColumn(
                name: "RefundAmount",
                table: "RentalOrders");

            migrationBuilder.DropColumn(
                name: "ReturnReminderSentAtUtc",
                table: "RentalOrders");

            migrationBuilder.DropColumn(
                name: "ReturnStaffId",
                table: "RentalOrders");

            migrationBuilder.DropColumn(
                name: "ReturnedAtUtc",
                table: "RentalOrders");

            migrationBuilder.DropColumn(
                name: "MerchantReference",
                table: "PaymentTransactions");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_UserId",
                table: "Reviews",
                column: "UserId");
        }
    }
}
