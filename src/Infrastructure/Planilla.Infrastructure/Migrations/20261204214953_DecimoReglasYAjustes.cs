using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vorluno.Planilla.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class DecimoReglasYAjustes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "DecimoConSeguroEducativo",
                table: "PayrollTaxConfigurations",
                type: "boolean",
                nullable: false,
                // Todas las empresas existentes siguen como hasta hoy (con SE en el
                // décimo); solo cambia la que lo apague en Configuración.
                defaultValue: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AjusteManual",
                table: "DetallesDecimo",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DecimoSinDeducciones",
                table: "DetallesDecimo",
                type: "numeric(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "MotivoAjuste",
                table: "DetallesDecimo",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DecimoConSeguroEducativo",
                table: "PayrollTaxConfigurations");

            migrationBuilder.DropColumn(
                name: "AjusteManual",
                table: "DetallesDecimo");

            migrationBuilder.DropColumn(
                name: "DecimoSinDeducciones",
                table: "DetallesDecimo");

            migrationBuilder.DropColumn(
                name: "MotivoAjuste",
                table: "DetallesDecimo");
        }
    }
}
