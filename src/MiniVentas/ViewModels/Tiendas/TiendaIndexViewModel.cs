using MiniVentas.Models;
using MiniVentas.ViewModels.Shared;

namespace MiniVentas.ViewModels.Tiendas
{
    public class TiendaIndexViewModel
    {
        public string? Busqueda { get; set; }
        public bool? SoloActivos { get; set; }
        public List<Tienda> Tiendas { get; set; } = [];
        public PaginacionViewModel Paginacion { get; set; } = new();
    }
}
