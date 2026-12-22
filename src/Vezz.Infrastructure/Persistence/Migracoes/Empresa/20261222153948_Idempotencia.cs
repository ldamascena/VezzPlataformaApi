using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vezz.Infrastructure.Persistence.Migracoes.Empresa
{
    /// <inheritdoc />
    public partial class Idempotencia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "idempotencias",
                columns: table => new
                {
                    registro_idempotencia_id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    chave_cliente = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    impressao = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    estado = table.Column<int>(type: "integer", nullable: false),
                    iniciado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expira_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    status_code = table.Column<int>(type: "integer", nullable: true),
                    corpo = table.Column<string>(type: "text", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    atualizado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    excluido_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_idempotencias", x => x.registro_idempotencia_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_idempotencias_usuario_id_chave_cliente",
                table: "idempotencias",
                columns: new[] { "usuario_id", "chave_cliente" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "idempotencias");
        }
    }
}
