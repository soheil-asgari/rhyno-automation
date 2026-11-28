using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using OfficeAutomation.Modules.Finance.Infrastructure.Persistence;

namespace OfficeAutomation.Migrations.FinanceDb;

/// <summary>
/// Restores NOT NULL column defaults on VoucherHeaders that drifted from the
/// EF model. EF omits a column from INSERT when its value equals the CLR
/// default and the model declares a default value; without the database
/// default SQL Server rejects the insert with "Cannot insert the value NULL
/// into column 'Status'". This affected every voucher creation path.
/// </summary>
[DbContext(typeof(FinanceDbContext))]
[Migration("20261128171500_RestoreVoucherHeaderStatusDefaults")]
public partial class RestoreVoucherHeaderStatusDefaults : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "Status",
            table: "VoucherHeaders",
            type: "nvarchar(20)",
            nullable: false,
            defaultValue: "Draft",
            oldClrType: typeof(string),
            oldType: "nvarchar(20)",
            oldNullable: false);

        migrationBuilder.AlterColumn<string>(
            name: "PostingStatus",
            table: "VoucherHeaders",
            type: "nvarchar(20)",
            nullable: false,
            defaultValue: "Draft",
            oldClrType: typeof(string),
            oldType: "nvarchar(20)",
            oldNullable: false);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<string>(
            name: "Status",
            table: "VoucherHeaders",
            type: "nvarchar(20)",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(20)",
            oldNullable: false,
            oldDefaultValue: "Draft");

        migrationBuilder.AlterColumn<string>(
            name: "PostingStatus",
            table: "VoucherHeaders",
            type: "nvarchar(20)",
            nullable: false,
            oldClrType: typeof(string),
            oldType: "nvarchar(20)",
            oldNullable: false,
            oldDefaultValue: "Draft");
    }
}
