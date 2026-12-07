using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Uam.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inscricoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "inscricao",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    reserva_id = table.Column<int>(type: "integer", nullable: false),
                    usuario_id = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    inscrito_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    cancelada_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inscricao", x => x.id);
                    table.CheckConstraint("ck_inscricao_status", "status IN ('ATIVA','CANCELADA')");
                    table.ForeignKey(
                        name: "FK_inscricao_reserva_reserva_id",
                        column: x => x.reserva_id,
                        principalTable: "reserva",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_inscricao_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_inscricao_usuario_id_status",
                table: "inscricao",
                columns: new[] { "usuario_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ux_inscricao_ativa",
                table: "inscricao",
                columns: new[] { "reserva_id", "usuario_id" },
                unique: true,
                filter: "status = 'ATIVA'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "inscricao");
        }
    }
}
