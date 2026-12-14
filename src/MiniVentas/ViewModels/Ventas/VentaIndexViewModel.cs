using MiniVentas.Dtos.Ventas;
using MiniVentas.Models;
using MiniVentas.ViewModels.Shared;

namespace MiniVentas.ViewModels.Ventas
{
    public class VentaIndexViewModel
    {
        public string? Busqueda { get; set; }
        public int? TiendaId { get; set; }
        public DateOnly? FechaDesde { get; set; }
        public DateOnly? FechaHasta { get; set; }

        public bool EsAdmin { get; set; }
        public List<Tienda> Tiendas { get; set; } = [];
        public List<VentaResumenDto> Ventas { get; set; } = [];
        public PaginacionViewModel Paginacion { get; set; } = new();

        public bool TieneFiltrosActivos =>
            !string.IsNullOrWhiteSpace(Busqueda)
            || TiendaId.HasValue
            || FechaDesde.HasValue
            || FechaHasta.HasValue;

        public decimal TotalAcumulado { get; set; }
    }
}
