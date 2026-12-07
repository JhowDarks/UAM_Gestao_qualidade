using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Uam.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Reservas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tipo_atividade",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    nome = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tipo_atividade", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "reserva",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    sala_id = table.Column<int>(type: "integer", nullable: false),
                    professor_id = table.Column<int>(type: "integer", nullable: false),
                    tipo_atividade_id = table.Column<int>(type: "integer", nullable: false),
                    nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    descricao = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    hora_inicio = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    hora_fim = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    limite_participantes = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    cancelada_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reserva", x => x.id);
                    table.CheckConstraint("ck_reserva_horario", "hora_fim > hora_inicio");
                    table.CheckConstraint("ck_reserva_limite", "limite_participantes > 0");
                    table.CheckConstraint("ck_reserva_status", "status IN ('CONFIRMADA','CANCELADA')");
                    table.ForeignKey(
                        name: "FK_reserva_sala_sala_id",
                        column: x => x.sala_id,
                        principalTable: "sala",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_reserva_tipo_atividade_tipo_atividade_id",
                        column: x => x.tipo_atividade_id,
                        principalTable: "tipo_atividade",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_reserva_usuario_professor_id",
                        column: x => x.professor_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "tipo_atividade",
                columns: new[] { "id", "nome" },
                values: new object[,]
                {
                    { 1, "Aula" },
                    { 2, "Workshop" },
                    { 3, "Monitoria" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_reserva_professor_id_data",
                table: "reserva",
                columns: new[] { "professor_id", "data" });

            migrationBuilder.CreateIndex(
                name: "IX_reserva_sala_id_data",
                table: "reserva",
                columns: new[] { "sala_id", "data" });

            migrationBuilder.CreateIndex(
                name: "IX_reserva_tipo_atividade_id",
                table: "reserva",
                column: "tipo_atividade_id");

            migrationBuilder.CreateIndex(
                name: "ux_tipo_atividade_nome",
                table: "tipo_atividade",
                column: "nome",
                unique: true);

            // RF13 e RF14: o banco recusa reservas confirmadas sobrepostas, mesmo sob concorrência.
            // O intervalo é [início, fim): encostar é permitido. btree_gist permite o "=" no índice GiST.
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS btree_gist;");
            foreach (var (nome, coluna) in new[] { ("ex_reserva_sala", "sala_id"), ("ex_reserva_professor", "professor_id") })
                migrationBuilder.Sql(
                    $"ALTER TABLE reserva ADD CONSTRAINT {nome} EXCLUDE USING gist " +
                    $"({coluna} WITH =, tsrange(data + hora_inicio, data + hora_fim) WITH &&) WHERE (status = 'CONFIRMADA');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reserva");

            migrationBuilder.DropTable(
                name: "tipo_atividade");
        }
    }
}
