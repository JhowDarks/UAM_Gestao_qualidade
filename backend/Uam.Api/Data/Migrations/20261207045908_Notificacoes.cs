using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Uam.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Notificacoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "notificacao",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    usuario_id = table.Column<int>(type: "integer", nullable: false),
                    reserva_id = table.Column<int>(type: "integer", nullable: true),
                    inscricao_id = table.Column<int>(type: "integer", nullable: true),
                    tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    mensagem = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    agendada_para = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    enviada_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    lida = table.Column<bool>(type: "boolean", nullable: false),
                    lida_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notificacao", x => x.id);
                    table.CheckConstraint("ck_notificacao_tipo", "tipo IN ('CANCELAMENTO_RESERVA','CONFIRMACAO_INSCRICAO','LEMBRETE_24H','LEMBRETE_1H','ALTERACAO_RESERVA')");
                    table.ForeignKey(
                        name: "FK_notificacao_inscricao_inscricao_id",
                        column: x => x.inscricao_id,
                        principalTable: "inscricao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_notificacao_reserva_reserva_id",
                        column: x => x.reserva_id,
                        principalTable: "reserva",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_notificacao_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_notificacao_inscricao",
                table: "notificacao",
                column: "inscricao_id");

            migrationBuilder.CreateIndex(
                name: "ix_notificacao_nao_lidas",
                table: "notificacao",
                column: "usuario_id",
                filter: "enviada_em IS NOT NULL AND lida = false");

            migrationBuilder.CreateIndex(
                name: "ix_notificacao_pendentes",
                table: "notificacao",
                column: "agendada_para",
                filter: "enviada_em IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_notificacao_reserva",
                table: "notificacao",
                column: "reserva_id");

            migrationBuilder.CreateIndex(
                name: "ix_notificacao_usuario_enviada",
                table: "notificacao",
                columns: new[] { "usuario_id", "enviada_em" },
                filter: "enviada_em IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_notificacao_inscricao_tipo",
                table: "notificacao",
                columns: new[] { "inscricao_id", "tipo" },
                unique: true,
                filter: "tipo IN ('CONFIRMACAO_INSCRICAO','LEMBRETE_24H','LEMBRETE_1H')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "notificacao");
        }
    }
}
