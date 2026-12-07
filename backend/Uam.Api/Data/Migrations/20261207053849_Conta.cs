using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Uam.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Conta : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "pedido_recuperacao_senha",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    usuario_id = table.Column<int>(type: "integer", nullable: false),
                    solicitado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atendido_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    atendido_por_id = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pedido_recuperacao_senha", x => x.id);
                    table.ForeignKey(
                        name: "FK_pedido_recuperacao_senha_usuario_atendido_por_id",
                        column: x => x.atendido_por_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_pedido_recuperacao_senha_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_pedido_recuperacao_senha_atendido_por_id",
                table: "pedido_recuperacao_senha",
                column: "atendido_por_id");

            migrationBuilder.CreateIndex(
                name: "ux_pedido_senha_pendente",
                table: "pedido_recuperacao_senha",
                column: "usuario_id",
                unique: true,
                filter: "atendido_em IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pedido_recuperacao_senha");
        }
    }
}
