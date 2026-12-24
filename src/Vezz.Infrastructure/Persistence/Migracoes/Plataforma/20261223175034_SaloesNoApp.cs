using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vezz.Infrastructure.Persistence.Migracoes.Plataforma
{
    /// <inheritdoc />
    public partial class SaloesNoApp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "visivel_no_app",
                table: "empresas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "saloes_favoritos",
                columns: table => new
                {
                    salao_favorito_id = table.Column<Guid>(type: "uuid", nullable: false),
                    conta_cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    empresa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    atualizado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    excluido_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_saloes_favoritos", x => x.salao_favorito_id);
                    table.ForeignKey(
                        name: "fk_saloes_favoritos_contas_cliente_conta_cliente_id",
                        column: x => x.conta_cliente_id,
                        principalTable: "contas_cliente",
                        principalColumn: "conta_cliente_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_saloes_favoritos_empresas_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresas",
                        principalColumn: "empresa_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_saloes_favoritos_conta_cliente_id_empresa_id",
                table: "saloes_favoritos",
                columns: new[] { "conta_cliente_id", "empresa_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_saloes_favoritos_empresa_id",
                table: "saloes_favoritos",
                column: "empresa_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "saloes_favoritos");

            migrationBuilder.DropColumn(
                name: "visivel_no_app",
                table: "empresas");
        }
    }
}
