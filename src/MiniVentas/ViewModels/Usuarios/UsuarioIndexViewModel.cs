using MiniVentas.Models;
using MiniVentas.ViewModels.Shared;

namespace MiniVentas.ViewModels.Usuarios
{
    public class UsuarioIndexViewModel
    {
        public string? Busqueda { get; set; }
        public byte? RolId { get; set; }
        public int? TiendaId { get; set; }
        public bool? SoloActivos { get; set; }
        public List<Tienda> Tiendas { get; set; } = [];
        public List<Usuario> Usuarios { get; set; } = [];
        public PaginacionViewModel Paginacion { get; set; } = new();
    }
}