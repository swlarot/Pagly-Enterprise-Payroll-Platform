using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vorluno.Planilla.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CedulaUnicaPorEmpresa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Empleado_NumeroIdentificacion",
                table: "Empleados");

            migrationBuilder.CreateIndex(
                name: "IX_Empleado_Tenant_NumeroIdentificacion",
                table: "Empleados",
                columns: new[] { "TenantId", "NumeroIdentificacion" },
                unique: true,
                filter: "\"IsDeleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Empleado_Tenant_NumeroIdentificacion",
                table: "Empleados");

            migrationBuilder.CreateIndex(
                name: "IX_Empleado_NumeroIdentificacion",
                table: "Empleados",
                column: "NumeroIdentificacion",
                unique: true);
        }
    }
}
