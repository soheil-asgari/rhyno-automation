using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OfficeAutomation.Migrations.ContractingDb
{
    /// <inheritdoc />
    public partial class InitialContractingSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Cnt_ConstructionContracts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ContractNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    ProjectName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ProjectLocation = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    EmployerId = table.Column<int>(type: "int", nullable: true),
                    EmployerName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    EmployerNationalId = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    WorkshopCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ContractRowCode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    RahkaranDetailCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RahkaranContractCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    SignDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LandHandoverDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    InitialEndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EffectiveEndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    InitialDurationDays = table.Column<int>(type: "int", nullable: true),
                    InitialContractAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ApprovedAmendmentsDelta = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    EffectiveContractAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    InsuranceType = table.Column<int>(type: "int", nullable: false),
                    ContractorInsuranceRate = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: false),
                    EmployerInsuranceRate = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: false),
                    TotalInsuranceRate = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: false),
                    GoodPerformanceRetentionRate = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: false),
                    VatRate = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: false),
                    AdvancePaymentRate = table.Column<decimal>(type: "decimal(6,3)", precision: 6, scale: 3, nullable: false),
                    AdvancePaymentAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ContractorInsuranceAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    EmployerInsuranceAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalInsuranceCeilingAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    GoodPerformanceRetentionAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    VatAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TotalAmountWithVat = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    HasArticle38Clearance = table.Column<bool>(type: "bit", nullable: false),
                    ClearanceNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ClearanceDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cnt_ConstructionContracts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cnt_ConstructionContracts_Employers_EmployerId",
                        column: x => x.EmployerId,
                        principalTable: "Employers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Cnt_ConstructionContractAmendments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConstructionContractId = table.Column<int>(type: "int", nullable: false),
                    AmendmentNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    SignDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AmountDelta = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DurationDeltaDays = table.Column<int>(type: "int", nullable: false),
                    NewEffectiveEndDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsApproved = table.Column<bool>(type: "bit", nullable: false),
                    AttachmentPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cnt_ConstructionContractAmendments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cnt_ConstructionContractAmendments_Cnt_ConstructionContracts_ConstructionContractId",
                        column: x => x.ConstructionContractId,
                        principalTable: "Cnt_ConstructionContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Cnt_ConstructionContractClauses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConstructionContractId = table.Column<int>(type: "int", nullable: false),
                    ClauseNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Category = table.Column<int>(type: "int", nullable: false),
                    FullText = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    ObligationOwner = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DueDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ComplianceNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cnt_ConstructionContractClauses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cnt_ConstructionContractClauses_Cnt_ConstructionContracts_ConstructionContractId",
                        column: x => x.ConstructionContractId,
                        principalTable: "Cnt_ConstructionContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Cnt_ContractAlertSubscriptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConstructionContractId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    RecipientFullName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    MobileNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Channel = table.Column<int>(type: "int", nullable: false),
                    RialWarningThresholdsCsv = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    DaysWarningThresholdsCsv = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    NotifyOnOverrun = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cnt_ContractAlertSubscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cnt_ContractAlertSubscriptions_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Cnt_ContractAlertSubscriptions_Cnt_ConstructionContracts_ConstructionContractId",
                        column: x => x.ConstructionContractId,
                        principalTable: "Cnt_ConstructionContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Cnt_ContractGuaranteeItems",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConstructionContractId = table.Column<int>(type: "int", nullable: false),
                    GuaranteeType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    BankName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    GuaranteeNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    IssueDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiryDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    AttachmentPath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cnt_ContractGuaranteeItems", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cnt_ContractGuaranteeItems_Cnt_ConstructionContracts_ConstructionContractId",
                        column: x => x.ConstructionContractId,
                        principalTable: "Cnt_ConstructionContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Cnt_ContractInsuranceEntries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConstructionContractId = table.Column<int>(type: "int", nullable: false),
                    JalaliYear = table.Column<int>(type: "int", nullable: false),
                    JalaliMonth = table.Column<int>(type: "int", nullable: false),
                    PeriodLabel = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    ListReceiptNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    InsuredPersonnelCount = table.Column<int>(type: "int", nullable: false),
                    TotalInsurableWages = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DeclaredInsuranceAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PaidDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    IsOverrunAcknowledged = table.Column<bool>(type: "bit", nullable: false),
                    OverrunAmountAtEntry = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ReceiptFilePath = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreatedByUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cnt_ContractInsuranceEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cnt_ContractInsuranceEntries_Cnt_ConstructionContracts_ConstructionContractId",
                        column: x => x.ConstructionContractId,
                        principalTable: "Cnt_ConstructionContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Cnt_ContractProgressStatements",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConstructionContractId = table.Column<int>(type: "int", nullable: false),
                    SourceSystem = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    ExternalStatementId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    StatementNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StatementType = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    StatementDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    GrossCumulativeAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CurrentPeriodGrossAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ApprovedAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RetentionDeductionAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    EmployerInsuranceWithheldAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    AdvanceAmortizationAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    TaxOrOtherDeductions = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    VatAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NetPayableAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    RahkaranVoucherNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RahkaranVoucherDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    HasDiscrepancy = table.Column<bool>(type: "bit", nullable: false),
                    DiscrepancyNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    LastSyncedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cnt_ContractProgressStatements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cnt_ContractProgressStatements_Cnt_ConstructionContracts_ConstructionContractId",
                        column: x => x.ConstructionContractId,
                        principalTable: "Cnt_ConstructionContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Cnt_ContractAlertLogs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConstructionContractId = table.Column<int>(type: "int", nullable: false),
                    SubscriptionId = table.Column<int>(type: "int", nullable: true),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    MobileNumber = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    MetricType = table.Column<int>(type: "int", nullable: false),
                    ThresholdKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Channel = table.Column<int>(type: "int", nullable: false),
                    MessageBody = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    IsSuccess = table.Column<bool>(type: "bit", nullable: false),
                    ProviderResponse = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SentAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Cnt_ContractAlertLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Cnt_ContractAlertLogs_Cnt_ConstructionContracts_ConstructionContractId",
                        column: x => x.ConstructionContractId,
                        principalTable: "Cnt_ConstructionContracts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Cnt_ContractAlertLogs_Cnt_ContractAlertSubscriptions_SubscriptionId",
                        column: x => x.SubscriptionId,
                        principalTable: "Cnt_ContractAlertSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.NoAction);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ConstructionContractAmendments_ContractId",
                table: "Cnt_ConstructionContractAmendments",
                column: "ConstructionContractId");

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ConstructionContractClauses_ContractId",
                table: "Cnt_ConstructionContractClauses",
                column: "ConstructionContractId");

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ConstructionContracts_ContractNumber",
                table: "Cnt_ConstructionContracts",
                column: "ContractNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ConstructionContracts_ContractRowCode",
                table: "Cnt_ConstructionContracts",
                column: "ContractRowCode");

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ConstructionContracts_EmployerId",
                table: "Cnt_ConstructionContracts",
                column: "EmployerId");

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ConstructionContracts_RahkaranDetailCode",
                table: "Cnt_ConstructionContracts",
                column: "RahkaranDetailCode");

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ConstructionContracts_Status",
                table: "Cnt_ConstructionContracts",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ConstructionContracts_WorkshopCode",
                table: "Cnt_ConstructionContracts",
                column: "WorkshopCode");

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ContractAlertLogs_Contract_ThresholdKey",
                table: "Cnt_ContractAlertLogs",
                columns: new[] { "ConstructionContractId", "ThresholdKey" });

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ContractAlertLogs_SubscriptionId",
                table: "Cnt_ContractAlertLogs",
                column: "SubscriptionId");

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ContractAlertSubscriptions_ContractId",
                table: "Cnt_ContractAlertSubscriptions",
                column: "ConstructionContractId");

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ContractAlertSubscriptions_UserId",
                table: "Cnt_ContractAlertSubscriptions",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ContractGuaranteeItems_ContractId",
                table: "Cnt_ContractGuaranteeItems",
                column: "ConstructionContractId");

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ContractGuaranteeItems_GuaranteeNumber",
                table: "Cnt_ContractGuaranteeItems",
                column: "GuaranteeNumber");

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ContractInsuranceEntries_Contract_Year_Month",
                table: "Cnt_ContractInsuranceEntries",
                columns: new[] { "ConstructionContractId", "JalaliYear", "JalaliMonth" });

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ContractProgressStatements_ContractId",
                table: "Cnt_ContractProgressStatements",
                column: "ConstructionContractId");

            migrationBuilder.CreateIndex(
                name: "IX_Cnt_ContractProgressStatements_ExternalStatementId",
                table: "Cnt_ContractProgressStatements",
                column: "ExternalStatementId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Cnt_ConstructionContractAmendments");

            migrationBuilder.DropTable(
                name: "Cnt_ConstructionContractClauses");

            migrationBuilder.DropTable(
                name: "Cnt_ContractAlertLogs");

            migrationBuilder.DropTable(
                name: "Cnt_ContractGuaranteeItems");

            migrationBuilder.DropTable(
                name: "Cnt_ContractInsuranceEntries");

            migrationBuilder.DropTable(
                name: "Cnt_ContractProgressStatements");

            migrationBuilder.DropTable(
                name: "Cnt_ContractAlertSubscriptions");

            migrationBuilder.DropTable(
                name: "Cnt_ConstructionContracts");
        }
    }
}
