using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vezz.Infrastructure.Persistence.Migracoes.Plataforma
{
    /// <inheritdoc />
    public partial class NomeBancoDaEmpresa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "nome_banco",
                table: "empresas",
                type: "text",
                nullable: false,
                defaultValue: "");

            // Quem já existia continua no banco atual: "vezz_" + "empresa_{id sem hífens}".
            migrationBuilder.Sql(
                "UPDATE empresas SET nome_banco = 'empresa_' || replace(empresa_id::text, '-', '');");

            migrationBuilder.CreateIndex(
                name: "ix_empresas_nome_banco",
                table: "empresas",
                column: "nome_banco",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_empresas_nome_banco",
                table: "empresas");

            migrationBuilder.DropColumn(
                name: "nome_banco",
                table: "empresas");
        }
    }
}
