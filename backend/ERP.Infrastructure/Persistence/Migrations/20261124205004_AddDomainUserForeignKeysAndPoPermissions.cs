using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ERP.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDomainUserForeignKeysAndPoPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ApprovedByUserId",
                table: "PurchaseOrders",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReceivedByUserId",
                table: "PurchaseOrders",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UserId",
                table: "Employees",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_ApprovedByUserId",
                table: "PurchaseOrders",
                column: "ApprovedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PurchaseOrders_ReceivedByUserId",
                table: "PurchaseOrders",
                column: "ReceivedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Employees_UserId",
                table: "Employees",
                column: "UserId",
                unique: true,
                filter: "[UserId] IS NOT NULL AND [IsDeleted] = 0");

            migrationBuilder.AddForeignKey(
                name: "FK_Employees_Users_UserId",
                table: "Employees",
                column: "UserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOrders_Users_ApprovedByUserId",
                table: "PurchaseOrders",
                column: "ApprovedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PurchaseOrders_Users_ReceivedByUserId",
                table: "PurchaseOrders",
                column: "ReceivedByUserId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql(@"
                UPDATE [Roles]
                SET [Permissions] = JSON_MODIFY([Permissions], 'append $', N'PurchaseOrders.Approve')
                WHERE [IsDeleted] = 0
                  AND [NormalizedName] IN ('ADMINISTRATOR', 'PURCHASING')
                  AND ISJSON([Permissions]) = 1
                  AND [Permissions] NOT LIKE N'%""PurchaseOrders.Approve""%';

                UPDATE [Roles]
                SET [Permissions] = JSON_MODIFY([Permissions], 'append $', N'PurchaseOrders.Read')
                WHERE [IsDeleted] = 0
                  AND [NormalizedName] = 'WAREHOUSE'
                  AND ISJSON([Permissions]) = 1
                  AND [Permissions] NOT LIKE N'%""PurchaseOrders.Read""%';

                UPDATE [Roles]
                SET [Permissions] = JSON_MODIFY([Permissions], 'append $', N'PurchaseOrders.Receive')
                WHERE [IsDeleted] = 0
                  AND [NormalizedName] IN ('ADMINISTRATOR', 'WAREHOUSE')
                  AND ISJSON([Permissions]) = 1
                  AND [Permissions] NOT LIKE N'%""PurchaseOrders.Receive""%';
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Employees_Users_UserId",
                table: "Employees");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOrders_Users_ApprovedByUserId",
                table: "PurchaseOrders");

            migrationBuilder.DropForeignKey(
                name: "FK_PurchaseOrders_Users_ReceivedByUserId",
                table: "PurchaseOrders");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrders_ApprovedByUserId",
                table: "PurchaseOrders");

            migrationBuilder.DropIndex(
                name: "IX_PurchaseOrders_ReceivedByUserId",
                table: "PurchaseOrders");

            migrationBuilder.DropIndex(
                name: "IX_Employees_UserId",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "ApprovedByUserId",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "ReceivedByUserId",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "Employees");
        }
    }
}
