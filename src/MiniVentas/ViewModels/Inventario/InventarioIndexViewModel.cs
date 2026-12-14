using MiniVentas.Dtos.Inventario;
using MiniVentas.Models;
using MiniVentas.ViewModels.Shared;

namespace MiniVentas.ViewModels.Inventario
{
    public class InventarioIndexViewModel
    {
        public int? TiendaId { get; set; }
        public string? Busqueda { get; set; }
        public int? CategoriaId { get; set; }
        public string? EstadoStock { get; set; }

        public bool EsAdmin { get; set; }
        public Tienda? TiendaSeleccionada { get; set; }
        public List<Tienda> Tiendas { get; set; } = [];
        public List<Categoria> Categorias { get; set; } = [];
        public List<TipoMovimientoStockDto> TiposMovimientoManuales { get; set; } = [];
        public List<StockTiendaDto> Items { get; set; } = [];
        public PaginacionViewModel Paginacion { get; set; } = new();

        public bool TieneFiltrosActivos =>
            !string.IsNullOrWhiteSpace(Busqueda)
            || CategoriaId.HasValue
            || !string.IsNullOrWhiteSpace(EstadoStock);

        public int TotalItems => Paginacion.TotalRegistros;
        public int TotalAgotados { get; set; }
        public int TotalBajoMinimo { get; set; }
    }
}
