using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Travel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DailyHotel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "HotelId",
                table: "Days",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Days_HotelId",
                table: "Days",
                column: "HotelId");

            migrationBuilder.AddForeignKey(
                name: "FK_Days_Places_HotelId",
                table: "Days",
                column: "HotelId",
                principalTable: "Places",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Days_Places_HotelId",
                table: "Days");

            migrationBuilder.DropIndex(
                name: "IX_Days_HotelId",
                table: "Days");

            migrationBuilder.DropColumn(
                name: "HotelId",
                table: "Days");
        }
    }
}
