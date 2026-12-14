using MiniVentas.Dtos.Ventas;
using MiniVentas.Models.Enums;

namespace MiniVentas.Services
{
    public interface IComprobanteSunatRepository
    {
        Task<VentaRegistradaDto?> ObtenerVentaPorPedidoIdAsync(int pedidoId);
        Task<ResultadoOperacionComprobante> RegistrarResultadoSunatAsync(
            int comprobanteId,
            string nuevoEstadoCodigo,
            string? sunatCodigoCdr,
            string? sunatMensaje);
    }
}
