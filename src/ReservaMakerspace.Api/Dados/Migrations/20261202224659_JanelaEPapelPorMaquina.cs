using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ReservaMakerspace.Api.Dados.Migrations
{
    /// <inheritdoc />
    public partial class JanelaEPapelPorMaquina : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "exige_treinamento",
                table: "tipos_de_equipamento",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "abre_as",
                table: "equipamentos",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AddColumn<int[]>(
                name: "dias_disponiveis",
                table: "equipamentos",
                type: "integer[]",
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "fecha_as",
                table: "equipamentos",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "papel_minimo",
                table: "equipamentos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Usuario");

            migrationBuilder.AddCheckConstraint(
                name: "ck_equipamentos_janela",
                table: "equipamentos",
                sql: "(dias_disponiveis IS NULL AND abre_as IS NULL AND fecha_as IS NULL) OR (dias_disponiveis IS NOT NULL AND cardinality(dias_disponiveis) > 0 AND abre_as IS NOT NULL AND fecha_as IS NOT NULL AND abre_as < fecha_as)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_equipamentos_janela",
                table: "equipamentos");

            migrationBuilder.DropColumn(
                name: "exige_treinamento",
                table: "tipos_de_equipamento");

            migrationBuilder.DropColumn(
                name: "abre_as",
                table: "equipamentos");

            migrationBuilder.DropColumn(
                name: "dias_disponiveis",
                table: "equipamentos");

            migrationBuilder.DropColumn(
                name: "fecha_as",
                table: "equipamentos");

            migrationBuilder.DropColumn(
                name: "papel_minimo",
                table: "equipamentos");
        }
    }
}
