using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Crm.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddIntakeReplyStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IntakeReplyNote",
                table: "Cases",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "IntakeReplyStatus",
                table: "Cases",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // 由既有 CaseStatus 回填回覆狀態：結案→其他、不收案→不符合收案條件
            migrationBuilder.Sql("""
                UPDATE [Cases] SET [IntakeReplyStatus] = CASE [Status]
                    WHEN 0 THEN 0
                    WHEN 1 THEN 1
                    WHEN 2 THEN 3
                    WHEN 3 THEN 2
                    ELSE 0
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IntakeReplyNote",
                table: "Cases");

            migrationBuilder.DropColumn(
                name: "IntakeReplyStatus",
                table: "Cases");
        }
    }
}
