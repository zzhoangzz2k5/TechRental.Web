using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using TechRental.Web.Data;

#nullable disable

namespace TechRental.Web.Data.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261130170000_RemoveProductRegistrationRequests")]
public partial class RemoveProductRegistrationRequests : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(name: "ProductRegistrationRequests");

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ProductRegistrationRequests",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                Name = table.Column<string>(type: "nvarchar(180)", maxLength: 180, nullable: false),
                Model = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                DesiredCategory = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "nvarchar(1200)", maxLength: 1200, nullable: true),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                AdminNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                ProductId = table.Column<int>(type: "int", nullable: true),
                CreatedAtUtc = table.Column<System.DateTime>(type: "datetime2", nullable: false),
                ReviewedAtUtc = table.Column<System.DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProductRegistrationRequests", x => x.Id);
                table.ForeignKey("FK_ProductRegistrationRequests_AspNetUsers_UserId", x => x.UserId, "AspNetUsers", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_ProductRegistrationRequests_Products_ProductId", x => x.ProductId, "Products", "Id", onDelete: ReferentialAction.SetNull);
            });
        migrationBuilder.CreateIndex(name: "IX_ProductRegistrationRequests_UserId", table: "ProductRegistrationRequests", column: "UserId");
        migrationBuilder.CreateIndex(name: "IX_ProductRegistrationRequests_ProductId", table: "ProductRegistrationRequests", column: "ProductId");
    }
}
