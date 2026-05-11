using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SearchEngine.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AlignProviderContracts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "Comments",
                table: "Contents",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string[]>(
                name: "Tags",
                table: "Contents",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<string>(
                name: "TagsText",
                table: "Contents",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("UPDATE \"Contents\" SET \"ContentType\" = 'Article' WHERE \"ContentType\" = 'Text';");

            migrationBuilder.UpdateData(
                table: "Providers",
                keyColumn: "Id",
                keyValue: new Guid("11111111-1111-1111-1111-111111111111"),
                column: "BaseUrl",
                value: "https://raw.githubusercontent.com/WEG-Technology/mock/refs/heads/main/v2/provider1");

            migrationBuilder.UpdateData(
                table: "Providers",
                keyColumn: "Id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222222"),
                column: "BaseUrl",
                value: "https://raw.githubusercontent.com/WEG-Technology/mock/refs/heads/main/v2/provider2");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Comments",
                table: "Contents");

            migrationBuilder.DropColumn(
                name: "Tags",
                table: "Contents");

            migrationBuilder.DropColumn(
                name: "TagsText",
                table: "Contents");

            migrationBuilder.Sql("UPDATE \"Contents\" SET \"ContentType\" = 'Text' WHERE \"ContentType\" = 'Article';");

            migrationBuilder.UpdateData(
                table: "Providers",
                keyColumn: "Id",
                keyValue: new Guid("11111111-1111-1111-1111-111111111111"),
                column: "BaseUrl",
                value: "http://localhost:5011/");

            migrationBuilder.UpdateData(
                table: "Providers",
                keyColumn: "Id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222222"),
                column: "BaseUrl",
                value: "http://localhost:5012/");
        }
    }
}
