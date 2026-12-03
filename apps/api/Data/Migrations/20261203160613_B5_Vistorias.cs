using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ImobiManager.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class B5_Vistorias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "vistorias",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ContratoId = table.Column<int>(type: "integer", nullable: false),
                    Tipo = table.Column<int>(type: "integer", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    ObservacoesGerais = table.Column<string>(type: "text", nullable: true),
                    AcompanhanteLocatario = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    RegistradoPorId = table.Column<int>(type: "integer", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RealizadaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vistorias", x => x.Id);
                    table.ForeignKey(
                        name: "FK_vistorias_contratos_ContratoId",
                        column: x => x.ContratoId,
                        principalTable: "contratos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "vistoria_fotos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    VistoriaId = table.Column<int>(type: "integer", nullable: false),
                    StorageKey = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    NomeArquivo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Ordem = table.Column<int>(type: "integer", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vistoria_fotos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_vistoria_fotos_vistorias_VistoriaId",
                        column: x => x.VistoriaId,
                        principalTable: "vistorias",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "vistoria_itens",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    VistoriaId = table.Column<int>(type: "integer", nullable: false),
                    Comodo = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Descricao = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vistoria_itens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_vistoria_itens_vistorias_VistoriaId",
                        column: x => x.VistoriaId,
                        principalTable: "vistorias",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_vistoria_fotos_VistoriaId",
                table: "vistoria_fotos",
                column: "VistoriaId");

            migrationBuilder.CreateIndex(
                name: "IX_vistoria_itens_VistoriaId",
                table: "vistoria_itens",
                column: "VistoriaId");

            migrationBuilder.CreateIndex(
                name: "IX_vistorias_ContratoId_Tipo",
                table: "vistorias",
                columns: new[] { "ContratoId", "Tipo" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "vistoria_fotos");

            migrationBuilder.DropTable(
                name: "vistoria_itens");

            migrationBuilder.DropTable(
                name: "vistorias");
        }
    }
}
