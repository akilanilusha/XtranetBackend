using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace IdentityService.Infrastructure.Repository
{
    /// <inheritdoc />
    public partial class AddUniqueIndexToRoleHierarchyLevel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AspNetRoles_HierarchyLevel",
                table: "AspNetRoles");

            migrationBuilder.CreateIndex(
                name: "IX_ApplicationRole_HierarchyLevel",
                table: "AspNetRoles",
                column: "HierarchyLevel",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ApplicationRole_HierarchyLevel",
                table: "AspNetRoles");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoles_HierarchyLevel",
                table: "AspNetRoles",
                column: "HierarchyLevel");
        }
    }
}
