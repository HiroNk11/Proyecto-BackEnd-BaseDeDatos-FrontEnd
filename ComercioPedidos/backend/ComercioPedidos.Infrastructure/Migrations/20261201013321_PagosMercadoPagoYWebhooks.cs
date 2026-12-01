using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ComercioPedidos.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PagosMercadoPagoYWebhooks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PagosPedidos",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PedidoId = table.Column<int>(type: "int", nullable: false),
                    PagoId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PreferenciaId = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Proveedor = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    EstadoPago = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Monto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Moneda = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    ExternalReference = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    FechaAcreditacionUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MetodoPago = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    UltimoWebhookId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Simulado = table.Column<bool>(type: "bit", nullable: false),
                    RequiereRevision = table.Column<bool>(type: "bit", nullable: false),
                    InitPoint = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    SandboxInitPoint = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    PreferenceLeaseUntilUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Version = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PagosPedidos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PagosPedidos_Pedidos_PedidoId",
                        column: x => x.PedidoId,
                        principalTable: "Pedidos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WebhookPagoLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    NotificationKey = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false, collation: "Latin1_General_100_BIN2"),
                    PaymentId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    PedidoId = table.Column<int>(type: "int", nullable: true),
                    RequestId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    FechaUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Verificado = table.Column<bool>(type: "bit", nullable: false),
                    Simulado = table.Column<bool>(type: "bit", nullable: false),
                    Resultado = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Monto = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WebhookPagoLogs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PagosPedidos_PagoId",
                table: "PagosPedidos",
                column: "PagoId",
                unique: true,
                filter: "[PagoId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PagosPedidos_PedidoId",
                table: "PagosPedidos",
                column: "PedidoId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WebhookPagoLogs_NotificationKey",
                table: "WebhookPagoLogs",
                column: "NotificationKey",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PagosPedidos");

            migrationBuilder.DropTable(
                name: "WebhookPagoLogs");
        }
    }
}
