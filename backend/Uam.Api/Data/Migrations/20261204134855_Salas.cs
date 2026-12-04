using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Uam.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Salas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "tipo_sala",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    nome = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tipo_sala", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "sala",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    tipo_sala_id = table.Column<int>(type: "integer", nullable: false),
                    nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    capacidade = table.Column<int>(type: "integer", nullable: false),
                    localizacao = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    ativa = table.Column<bool>(type: "boolean", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sala", x => x.id);
                    table.CheckConstraint("ck_sala_capacidade", "capacidade > 0");
                    table.ForeignKey(
                        name: "FK_sala_tipo_sala_tipo_sala_id",
                        column: x => x.tipo_sala_id,
                        principalTable: "tipo_sala",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "tipo_sala",
                columns: new[] { "id", "nome" },
                values: new object[,]
                {
                    { 1, "Laboratório" },
                    { 2, "Auditório" },
                    { 3, "Sala de aula" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_sala_tipo_sala_id",
                table: "sala",
                column: "tipo_sala_id");

            migrationBuilder.CreateIndex(
                name: "ux_tipo_sala_nome",
                table: "tipo_sala",
                column: "nome",
                unique: true);

            // Índice sobre expressão (o EF não o modela): nome de sala único sem diferenciar maiúsculas.
            migrationBuilder.Sql("CREATE UNIQUE INDEX ux_sala_nome ON sala (lower(nome));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "sala");

            migrationBuilder.DropTable(
                name: "tipo_sala");
        }
    }
}
