using MiniVentas.Dtos.Inventario;
using MiniVentas.Models;
using MiniVentas.ViewModels.Shared;

namespace MiniVentas.ViewModels.Inventario
{
    public class KardexIndexViewModel
    {
        public int? TiendaId { get; set; }
        public int? ProductoId { get; set; }
        public string? ProductoEtiqueta { get; set; }
        public byte? TipoMovimientoId { get; set; }
        public string? Busqueda { get; set; }
        public DateOnly? FechaDesde { get; set; }
        public DateOnly? FechaHasta { get; set; }

        public bool EsAdmin { get; set; }
        public List<Tienda> Tiendas { get; set; } = [];
        public List<TipoMovimientoStockDto> TiposMovimiento { get; set; } = [];
        public List<MovimientoStockDto> Movimientos { get; set; } = [];
        public PaginacionViewModel Paginacion { get; set; } = new();

        public bool TieneFiltrosActivos =>
            (EsAdmin && TiendaId.HasValue)
            || ProductoId.HasValue
            || TipoMovimientoId.HasValue
            || !string.IsNullOrWhiteSpace(Busqueda)
            || FechaDesde.HasValue
            || FechaHasta.HasValue;
    }
}
