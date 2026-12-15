using MiniVentas.Dtos.Ventas;
using MiniVentas.Models.Enums;

namespace MiniVentas.Services
{
    public interface IComprobanteSunatRepository
    {
        Task<VentaRegistradaDto?> ObtenerVentaPorPedidoIdAsync(int pedidoId);
        Task<ResultadoOperacionComprobante> ReservarEnvioSunatAsync(
            int comprobanteId,
            Guid envioToken,
            int minutosExpiracion = 2);
        Task<ResultadoOperacionComprobante> RegistrarResultadoSunatAsync(
            int comprobanteId,
            string nuevoEstadoCodigo,
            string? sunatCodigoCdr,
            string? sunatMensaje,
            Guid? envioToken = null);
    }
}
