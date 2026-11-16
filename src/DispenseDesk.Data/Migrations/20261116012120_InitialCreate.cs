using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DispenseDesk.Data.Migrations;

/// <inheritdoc />
public partial class _20261116012120_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AuditEntries",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                AtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                Category = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                Message = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditEntries", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Patients",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                FirstName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                LastName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                DateOfBirth = table.Column<DateOnly>(type: "date", nullable: false),
                MedicareNumber = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: true),
                ConcessionCardNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Patients", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Prescribers",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                PrescriberNumber = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Prescribers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Products",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Barcode = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Category = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Schedule = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                RetailPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                GstFree = table.Column<bool>(type: "bit", nullable: false),
                PbsListed = table.Column<bool>(type: "bit", nullable: false),
                PbsDispensedPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                ReorderLevel = table.Column<int>(type: "int", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                Version = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Products", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Sales",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                CompletedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                PaymentMethod = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                Total = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                GstTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                RoundingAdjustment = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                AmountDue = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Tendered = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Change = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                ApprovedByPharmacist = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Sales", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Prescriptions",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PatientId = table.Column<int>(type: "int", nullable: false),
                PrescriberId = table.Column<int>(type: "int", nullable: false),
                ProductId = table.Column<int>(type: "int", nullable: false),
                Directions = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                DosesPerDay = table.Column<decimal>(type: "decimal(9,3)", precision: 9, scale: 3, nullable: false),
                QuantityPerSupply = table.Column<int>(type: "int", nullable: false),
                RepeatsAuthorised = table.Column<int>(type: "int", nullable: false),
                SuppliesDispensed = table.Column<int>(type: "int", nullable: false),
                DateWritten = table.Column<DateOnly>(type: "date", nullable: false),
                IsCancelled = table.Column<bool>(type: "bit", nullable: false),
                Version = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Prescriptions", x => x.Id);
                table.CheckConstraint("CK_Prescriptions_Supplies", "SuppliesDispensed >= 0 AND SuppliesDispensed <= RepeatsAuthorised + 1");
                table.ForeignKey(
                    name: "FK_Prescriptions_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_Prescriptions_Prescribers_PrescriberId",
                    column: x => x.PrescriberId,
                    principalTable: "Prescribers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Prescriptions_Products_ProductId",
                    column: x => x.ProductId,
                    principalTable: "Products",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "StockBatches",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                ProductId = table.Column<int>(type: "int", nullable: false),
                BatchNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                ExpiryDate = table.Column<DateOnly>(type: "date", nullable: false),
                Quantity = table.Column<int>(type: "int", nullable: false),
                Version = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StockBatches", x => x.Id);
                table.CheckConstraint("CK_StockBatches_Quantity", "Quantity >= 0");
                table.ForeignKey(
                    name: "FK_StockBatches_Products_ProductId",
                    column: x => x.ProductId,
                    principalTable: "Products",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SaleLine",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                SaleId = table.Column<int>(type: "int", nullable: false),
                ProductId = table.Column<int>(type: "int", nullable: false),
                Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Quantity = table.Column<int>(type: "int", nullable: false),
                UnitPrice = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                DiscountPercent = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                DiscountAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                LineTotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                GstAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SaleLine", x => x.Id);
                table.ForeignKey(
                    name: "FK_SaleLine_Products_ProductId",
                    column: x => x.ProductId,
                    principalTable: "Products",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_SaleLine_Sales_SaleId",
                    column: x => x.SaleId,
                    principalTable: "Sales",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DispenseRecords",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                PrescriptionId = table.Column<int>(type: "int", nullable: false),
                DispensedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                SupplyNumber = table.Column<int>(type: "int", nullable: false),
                Quantity = table.Column<int>(type: "int", nullable: false),
                PatientCharge = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                PbsSubsidised = table.Column<bool>(type: "bit", nullable: false),
                PharmacistInitials = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false),
                LabelText = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DispenseRecords", x => x.Id);
                table.ForeignKey(
                    name: "FK_DispenseRecords_Prescriptions_PrescriptionId",
                    column: x => x.PrescriptionId,
                    principalTable: "Prescriptions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DispenseAllocation",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                DispenseRecordId = table.Column<int>(type: "int", nullable: false),
                StockBatchId = table.Column<int>(type: "int", nullable: false),
                BatchNumber = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                ExpiryDate = table.Column<DateOnly>(type: "date", nullable: false),
                Quantity = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DispenseAllocation", x => x.Id);
                table.ForeignKey(
                    name: "FK_DispenseAllocation_DispenseRecords_DispenseRecordId",
                    column: x => x.DispenseRecordId,
                    principalTable: "DispenseRecords",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_DispenseAllocation_StockBatches_StockBatchId",
                    column: x => x.StockBatchId,
                    principalTable: "StockBatches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_AuditEntries_AtUtc",
            table: "AuditEntries",
            column: "AtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_DispenseAllocation_DispenseRecordId",
            table: "DispenseAllocation",
            column: "DispenseRecordId");

        migrationBuilder.CreateIndex(
            name: "IX_DispenseAllocation_StockBatchId",
            table: "DispenseAllocation",
            column: "StockBatchId");

        migrationBuilder.CreateIndex(
            name: "IX_DispenseRecords_DispensedAtUtc",
            table: "DispenseRecords",
            column: "DispensedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_DispenseRecords_PrescriptionId",
            table: "DispenseRecords",
            column: "PrescriptionId");

        migrationBuilder.CreateIndex(
            name: "IX_Patients_LastName_FirstName",
            table: "Patients",
            columns: new[] { "LastName", "FirstName" });

        migrationBuilder.CreateIndex(
            name: "IX_Prescribers_PrescriberNumber",
            table: "Prescribers",
            column: "PrescriberNumber",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Prescriptions_PatientId",
            table: "Prescriptions",
            column: "PatientId");

        migrationBuilder.CreateIndex(
            name: "IX_Prescriptions_PrescriberId",
            table: "Prescriptions",
            column: "PrescriberId");

        migrationBuilder.CreateIndex(
            name: "IX_Prescriptions_ProductId",
            table: "Prescriptions",
            column: "ProductId");

        migrationBuilder.CreateIndex(
            name: "IX_Products_Barcode",
            table: "Products",
            column: "Barcode",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Products_Name",
            table: "Products",
            column: "Name");

        migrationBuilder.CreateIndex(
            name: "IX_SaleLine_ProductId",
            table: "SaleLine",
            column: "ProductId");

        migrationBuilder.CreateIndex(
            name: "IX_SaleLine_SaleId",
            table: "SaleLine",
            column: "SaleId");

        migrationBuilder.CreateIndex(
            name: "IX_Sales_CompletedAtUtc",
            table: "Sales",
            column: "CompletedAtUtc");

        migrationBuilder.CreateIndex(
            name: "IX_StockBatches_ExpiryDate",
            table: "StockBatches",
            column: "ExpiryDate");

        migrationBuilder.CreateIndex(
            name: "IX_StockBatches_ProductId_BatchNumber",
            table: "StockBatches",
            columns: new[] { "ProductId", "BatchNumber" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "AuditEntries");

        migrationBuilder.DropTable(
            name: "DispenseAllocation");

        migrationBuilder.DropTable(
            name: "SaleLine");

        migrationBuilder.DropTable(
            name: "DispenseRecords");

        migrationBuilder.DropTable(
            name: "StockBatches");

        migrationBuilder.DropTable(
            name: "Sales");

        migrationBuilder.DropTable(
            name: "Prescriptions");

        migrationBuilder.DropTable(
            name: "Patients");

        migrationBuilder.DropTable(
            name: "Prescribers");

        migrationBuilder.DropTable(
            name: "Products");
    }
}
