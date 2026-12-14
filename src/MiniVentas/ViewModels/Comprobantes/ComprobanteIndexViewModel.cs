using MiniVentas.Dtos.Comprobantes;
using MiniVentas.Models;
using MiniVentas.ViewModels.Shared;

namespace MiniVentas.ViewModels.Comprobantes
{
    public class ComprobanteIndexViewModel
    {
        public string? Busqueda { get; set; }
        public int? TiendaId { get; set; }
        public string? TipoComprobante { get; set; }
        public string? EstadoCodigo { get; set; }
        public DateOnly? FechaDesde { get; set; }
        public DateOnly? FechaHasta { get; set; }

        public bool EsAdmin { get; set; }
        public bool SunatConfigurado { get; set; }
        public List<Tienda> Tiendas { get; set; } = [];
        public List<ComprobanteResumenDto> Comprobantes { get; set; } = [];
        public PaginacionViewModel Paginacion { get; set; } = new();

        public int TotalPendientes { get; set; }
        public int TotalEmitidos { get; set; }
        public int TotalRechazados { get; set; }

        public bool TieneFiltrosActivos =>
            !string.IsNullOrWhiteSpace(Busqueda)
            || TiendaId.HasValue
            || !string.IsNullOrWhiteSpace(TipoComprobante)
            || !string.IsNullOrWhiteSpace(EstadoCodigo)
            || FechaDesde.HasValue
            || FechaHasta.HasValue;
    }
}
