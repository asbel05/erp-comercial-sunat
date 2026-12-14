using MiniVentas.Models;
using MiniVentas.ViewModels.Shared;

namespace MiniVentas.ViewModels.Productos
{
    public class ProductoIndexViewModel
    {
        public string? Busqueda { get; set; }
        public bool? SoloActivos { get; set; }
        public int? CategoriaId { get; set; }

        public List<Categoria> Categorias { get; set; } = [];
        public List<Producto> Productos { get; set; } = [];
        public PaginacionViewModel Paginacion { get; set; } = new();

        public bool TieneFiltrosActivos =>
            !string.IsNullOrWhiteSpace(Busqueda)
            || SoloActivos.HasValue
            || CategoriaId.HasValue;

        public int TotalProductos => Paginacion.TotalRegistros;
        public int TotalActivos { get; set; }
    }
}
