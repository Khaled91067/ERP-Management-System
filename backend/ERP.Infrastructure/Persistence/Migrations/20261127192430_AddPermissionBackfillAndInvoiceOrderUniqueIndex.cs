using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERP.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPermissionBackfillAndInvoiceOrderUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Invoices_OrderId",
                table: "Invoices");

            migrationBuilder.CreateIndex(
                name: "UX_Invoices_OrderId_Active",
                table: "Invoices",
                column: "OrderId",
                unique: true,
                filter: "[OrderId] IS NOT NULL AND [IsDeleted] = 0 AND [Status] <> N'Cancelled'");

            migrationBuilder.Sql(@"
                UPDATE [Roles]
                SET [Permissions] = JSON_MODIFY([Permissions], 'append $', N'AuditLogs.Read')
                WHERE [IsDeleted] = 0
                  AND [NormalizedName] = 'ADMINISTRATOR'
                  AND ISJSON([Permissions]) = 1
                  AND [Permissions] NOT LIKE N'%""AuditLogs.Read""%';

                UPDATE [Roles]
                SET [Permissions] = JSON_MODIFY([Permissions], 'append $', N'Reports.Read')
                WHERE [IsDeleted] = 0
                  AND [NormalizedName] IN ('ADMINISTRATOR', 'FINANCE')
                  AND ISJSON([Permissions]) = 1
                  AND [Permissions] NOT LIKE N'%""Reports.Read""%';
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_Invoices_OrderId_Active",
                table: "Invoices");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_OrderId",
                table: "Invoices",
                column: "OrderId");
        }
    }
}
