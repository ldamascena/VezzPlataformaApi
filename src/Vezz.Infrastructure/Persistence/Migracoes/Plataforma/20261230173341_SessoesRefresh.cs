using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vezz.Infrastructure.Persistence.Migracoes.Plataforma
{
    /// <inheritdoc />
    public partial class SessoesRefresh : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "sessoes_refresh",
                columns: table => new
                {
                    sessao_refresh_id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    conta_cliente_id = table.Column<Guid>(type: "uuid", nullable: true),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    familia_id = table.Column<Guid>(type: "uuid", nullable: false),
                    expira_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    usado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    revogado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    atualizado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    excluido_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sessoes_refresh", x => x.sessao_refresh_id);
                    table.CheckConstraint("ck_sessoes_refresh_dono", "(usuario_id IS NULL) <> (conta_cliente_id IS NULL)");
                    table.ForeignKey(
                        name: "fk_sessoes_refresh_contas_cliente_conta_cliente_id",
                        column: x => x.conta_cliente_id,
                        principalTable: "contas_cliente",
                        principalColumn: "conta_cliente_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_sessoes_refresh_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuarios",
                        principalColumn: "usuario_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_sessoes_refresh_conta_cliente_id",
                table: "sessoes_refresh",
                column: "conta_cliente_id");

            migrationBuilder.CreateIndex(
                name: "ix_sessoes_refresh_familia_id",
                table: "sessoes_refresh",
                column: "familia_id");

            migrationBuilder.CreateIndex(
                name: "ix_sessoes_refresh_token_hash",
                table: "sessoes_refresh",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sessoes_refresh_usuario_id",
                table: "sessoes_refresh",
                column: "usuario_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sessoes_refresh");
        }
    }
}
