using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TechRental.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddChatConversationIsClosed : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsClosed",
                table: "ChatConversations",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsClosed",
                table: "ChatConversations");
        }
    }
}
