using MiniVentas.Models;
using MiniVentas.Models.Enums;

namespace MiniVentas.Dtos.Ventas
{
    public class VentaResumenDto
    {
        public int PedidoId { get; set; }
        public DateTime RegistradoEnUtc { get; set; }
        public string Moneda { get; set; } = "PEN";
        public decimal Subtotal { get; set; }
        public decimal Igv { get; set; }
        public decimal Total { get; set; }
        public string PedidoEstadoCodigo { get; set; } = string.Empty;
        public string PedidoEstadoNombre { get; set; } = string.Empty;

        public int ComprobanteId { get; set; }
        public string TipoComprobante { get; set; } = string.Empty;
        public string Serie { get; set; } = string.Empty;
        public int Correlativo { get; set; }
        public string NumeroComprobante => $"{Serie}-{Correlativo:D8}";
        public string ComprobanteEstadoCodigo { get; set; } = string.Empty;
        public string ComprobanteEstadoNombre { get; set; } = string.Empty;

        public string ReceptorTipoDoc { get; set; } = string.Empty;
        public string ReceptorNumeroDoc { get; set; } = string.Empty;
        public string ReceptorNombre { get; set; } = string.Empty;
        public string ReceptorDocumentoEtiqueta => TipoDocumentoSunat.Obtener(ReceptorTipoDoc).Abreviatura;

        public int TiendaId { get; set; }
        public string TiendaCodigo { get; set; } = string.Empty;
        public string TiendaNombre { get; set; } = string.Empty;

        public string CodigoVendedor { get; set; } = string.Empty;
        public string VendedorNombre { get; set; } = string.Empty;

        public string MediosPagoResumen { get; set; } = string.Empty;
        public bool TieneEnvio { get; set; }
        public string? EnvioModalidad { get; set; }
        public string? EnvioEstadoCodigo { get; set; }

        public DateTime FechaHoraPeru => ZonaHorariaPeru.ConvertirDesdeUtc(RegistradoEnUtc);
    }
}
