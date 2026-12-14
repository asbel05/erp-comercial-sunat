using MiniVentas.Models;
using MiniVentas.Models.Enums;

namespace MiniVentas.Dtos.Comprobantes
{
    public class ComprobanteResumenDto
    {
        public int ComprobanteId { get; set; }
        public int PedidoId { get; set; }
        public string TipoComprobante { get; set; } = string.Empty;
        public string Serie { get; set; } = string.Empty;
        public int Correlativo { get; set; }
        public string NumeroComprobante => $"{Serie}-{Correlativo:D8}";
        public string NumeroPedido => $"PED-{PedidoId:D6}";

        public string ComprobanteEstadoCodigo { get; set; } = string.Empty;
        public string ComprobanteEstadoNombre { get; set; } = string.Empty;
        public DateTime? EmitidoEnUtc { get; set; }
        public string? SunatCodigoCdr { get; set; }
        public string? SunatMensaje { get; set; }
        public DateTime RegistradoEnUtc { get; set; }

        public string ReceptorTipoDoc { get; set; } = string.Empty;
        public string ReceptorNumeroDoc { get; set; } = string.Empty;
        public string ReceptorNombre { get; set; } = string.Empty;
        public string ReceptorDocumentoEtiqueta => TipoDocumentoSunat.Obtener(ReceptorTipoDoc).Abreviatura;

        public string Moneda { get; set; } = "PEN";
        public decimal Subtotal { get; set; }
        public decimal Igv { get; set; }
        public decimal Total { get; set; }

        public string PedidoEstadoCodigo { get; set; } = string.Empty;
        public string PedidoEstadoNombre { get; set; } = string.Empty;

        public int TiendaId { get; set; }
        public string TiendaCodigo { get; set; } = string.Empty;
        public string TiendaNombre { get; set; } = string.Empty;

        public string CodigoVendedor { get; set; } = string.Empty;
        public string VendedorNombre { get; set; } = string.Empty;

        public DateTime RegistradoEnPeru => ZonaHorariaPeru.ConvertirDesdeUtc(RegistradoEnUtc);
        public DateTime? EmitidoEnPeru => EmitidoEnUtc.HasValue
            ? ZonaHorariaPeru.ConvertirDesdeUtc(EmitidoEnUtc.Value)
            : null;
    }
}
