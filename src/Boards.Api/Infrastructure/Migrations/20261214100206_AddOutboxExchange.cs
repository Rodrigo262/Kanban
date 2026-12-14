using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Boards.Api.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOutboxExchange : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Messages written before this migration all went to boards.events.
            migrationBuilder.AddColumn<string>(
                name: "Exchange",
                table: "outbox_messages",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "boards.events");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Exchange",
                table: "outbox_messages");
        }
    }
}
