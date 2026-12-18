using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Travel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SharedSlots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "Creator",
                table: "ItineraryItems",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "FinalId",
                table: "ItineraryItems",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "Revision",
                table: "ItineraryItems",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "SlotOptions",
                columns: table => new
                {
                    SlotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PlaceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Author = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Note = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Created = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SlotOptions", x => new { x.SlotId, x.Id });
                    table.ForeignKey(
                        name: "FK_SlotOptions_ItineraryItems_SlotId",
                        column: x => x.SlotId,
                        principalTable: "ItineraryItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SlotOptions_Places_PlaceId",
                        column: x => x.PlaceId,
                        principalTable: "Places",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SlotMembers",
                columns: table => new
                {
                    SlotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Actor = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Vote = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Choice = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Skip = table.Column<bool>(type: "bit", nullable: false),
                    Proposed = table.Column<bool>(type: "bit", nullable: false),
                    VoteVersion = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChoiceVersion = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SlotMembers", x => new { x.SlotId, x.Actor });
                    table.ForeignKey(
                        name: "FK_SlotMembers_ItineraryItems_SlotId",
                        column: x => x.SlotId,
                        principalTable: "ItineraryItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_SlotMembers_SlotOptions_SlotId_Choice",
                        columns: x => new { x.SlotId, x.Choice },
                        principalTable: "SlotOptions",
                        principalColumns: new[] { "SlotId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SlotMembers_SlotOptions_SlotId_Vote",
                        columns: x => new { x.SlotId, x.Vote },
                        principalTable: "SlotOptions",
                        principalColumns: new[] { "SlotId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SlotMembers_SlotId_Choice",
                table: "SlotMembers",
                columns: new[] { "SlotId", "Choice" });

            migrationBuilder.CreateIndex(
                name: "IX_SlotMembers_SlotId_Vote",
                table: "SlotMembers",
                columns: new[] { "SlotId", "Vote" });

            migrationBuilder.CreateIndex(
                name: "IX_SlotOptions_PlaceId",
                table: "SlotOptions",
                column: "PlaceId");

            migrationBuilder.CreateIndex(
                name: "IX_SlotOptions_SlotId_PlaceId",
                table: "SlotOptions",
                columns: new[] { "SlotId", "PlaceId" },
                unique: true);
            migrationBuilder.Sql("""
                UPDATE ItineraryItems SET Revision = NEWID();
                INSERT INTO SlotOptions (SlotId, Id, PlaceId, Note, Created, Version)
                SELECT i.Id, i.Id, i.PlaceId, i.Note, d.UpdatedAt, NEWID()
                FROM ItineraryItems i JOIN Days d ON i.DayId=d.Id;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SlotMembers");

            migrationBuilder.DropTable(
                name: "SlotOptions");

            migrationBuilder.DropColumn(
                name: "Creator",
                table: "ItineraryItems");

            migrationBuilder.DropColumn(
                name: "FinalId",
                table: "ItineraryItems");

            migrationBuilder.DropColumn(
                name: "Revision",
                table: "ItineraryItems");
        }
    }
}
