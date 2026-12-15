using MiniVentas.Dtos.Ventas;
using MiniVentas.Models;
using MiniVentas.Models.Enums;

namespace MiniVentas.ViewModels.Ventas
{
    public class TicketViewModel
    {
        public VentaRegistradaDto Venta { get; set; } = new();
        public string EmisorRuc { get; set; } = string.Empty;
        public string EmisorRazonSocial { get; set; } = string.Empty;

        public string NumeroPedido => $"PED-{Venta.PedidoId:D6}";

        public string TipoComprobanteTitulo => Venta.TipoComprobante == "FACTURA"
            ? "FACTURA ELECTRÓNICA"
            : "BOLETA DE VENTA ELECTRÓNICA";

        public string ReceptorDocumentoEtiqueta => TipoDocumentoSunat.Obtener(Venta.ReceptorTipoDoc).Abreviatura;

        public DateTime FechaHoraPeru => ZonaHorariaPeru.ConvertirDesdeUtc(Venta.RegistradoEnUtc);

        public decimal OperacionExonerada => Venta.Detalles
            .Where(d => d.TipoAfectacionIgv == TipoAfectacionIgvSunat.Exonerado.Codigo)
            .Sum(d => d.Importe);

        public decimal OperacionInafecta => Venta.Detalles
            .Where(d => d.TipoAfectacionIgv == TipoAfectacionIgvSunat.Inafecto.Codigo)
            .Sum(d => d.Importe);

        public decimal OperacionGravada => Math.Max(0m, Venta.Subtotal - OperacionExonerada - OperacionInafecta);
    }
}
