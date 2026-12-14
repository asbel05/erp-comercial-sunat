using MiniVentas.Models;
using MiniVentas.ViewModels.Shared;

namespace MiniVentas.ViewModels.Clientes
{
    public class ClienteIndexViewModel
    {
        public string? Busqueda { get; set; }
        public string? TipoDocumento { get; set; }
        public List<Cliente> Clientes { get; set; } = [];
        public PaginacionViewModel Paginacion { get; set; } = new();
    }
}

