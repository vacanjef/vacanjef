using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace VacanJef.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class HU018Chat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Conversaciones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ClienteId = table.Column<int>(type: "int", nullable: false),
                    Asunto = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Estado = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    CreadaEn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UltimoMensajeEn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CerradaEn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CerradaPorId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Conversaciones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Conversaciones_Usuarios_CerradaPorId",
                        column: x => x.CerradaPorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Conversaciones_Usuarios_ClienteId",
                        column: x => x.ClienteId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MensajesChat",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ConversacionId = table.Column<int>(type: "int", nullable: false),
                    AutorId = table.Column<int>(type: "int", nullable: false),
                    DelPersonal = table.Column<bool>(type: "bit", nullable: false),
                    Texto = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    EnviadoEn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LeidoEn = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MensajesChat", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MensajesChat_Conversaciones_ConversacionId",
                        column: x => x.ConversacionId,
                        principalTable: "Conversaciones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MensajesChat_Usuarios_AutorId",
                        column: x => x.AutorId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Conversaciones_CerradaPorId",
                table: "Conversaciones",
                column: "CerradaPorId");

            migrationBuilder.CreateIndex(
                name: "IX_Conversaciones_ClienteId_Estado_UltimoMensajeEn",
                table: "Conversaciones",
                columns: new[] { "ClienteId", "Estado", "UltimoMensajeEn" });

            migrationBuilder.CreateIndex(
                name: "IX_Conversaciones_Estado_UltimoMensajeEn",
                table: "Conversaciones",
                columns: new[] { "Estado", "UltimoMensajeEn" });

            migrationBuilder.CreateIndex(
                name: "IX_MensajesChat_AutorId",
                table: "MensajesChat",
                column: "AutorId");

            migrationBuilder.CreateIndex(
                name: "IX_MensajesChat_ConversacionId_EnviadoEn",
                table: "MensajesChat",
                columns: new[] { "ConversacionId", "EnviadoEn" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MensajesChat");

            migrationBuilder.DropTable(
                name: "Conversaciones");
        }
    }
}
