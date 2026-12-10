using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LibraryManagementSystem.Migrations
{
    /// <inheritdoc />
    public partial class ConvertStatusToEnum : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                UPDATE BorrowRecords
                SET Status = CASE Status
                    WHEN 'Pending' THEN '0'
                    WHEN 'Borrowed' THEN '1'
                    WHEN 'Returned' THEN '2'
                    WHEN 'Overdue' THEN '3'
                    WHEN 'Rejected' THEN '4'
                    ELSE CASE WHEN TRY_CAST(Status AS INT) IS NOT NULL THEN Status ELSE '0' END
                END
            ");

            migrationBuilder.AlterColumn<int>(
                name: "Status",
                table: "BorrowRecords",
                type: "int",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "BorrowRecords",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.Sql(@"
                UPDATE BorrowRecords
                SET Status = CASE Status
                    WHEN '0' THEN 'Pending'
                    WHEN '1' THEN 'Borrowed'
                    WHEN '2' THEN 'Returned'
                    WHEN '3' THEN 'Overdue'
                    WHEN '4' THEN 'Rejected'
                    ELSE 'Pending'
                END
            ");
        }
    }
}
