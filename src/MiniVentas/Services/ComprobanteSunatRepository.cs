using MiniVentas.Data;
using MiniVentas.Dtos.Ventas;
using MiniVentas.Models.Enums;

namespace MiniVentas.Services
{
    public class ComprobanteSunatRepository : IComprobanteSunatRepository
    {
        private readonly VentaDao _ventaDao;
        private readonly ComprobanteDao _comprobanteDao;

        public ComprobanteSunatRepository(VentaDao ventaDao, ComprobanteDao comprobanteDao)
        {
            _ventaDao = ventaDao;
            _comprobanteDao = comprobanteDao;
        }

        public Task<VentaRegistradaDto?> ObtenerVentaPorPedidoIdAsync(int pedidoId) =>
            _ventaDao.ObtenerVentaPorId(pedidoId);

        public Task<ResultadoOperacionComprobante> ReservarEnvioSunatAsync(
            int comprobanteId,
            Guid envioToken,
            int minutosExpiracion = 2) =>
            _comprobanteDao.ReservarEnvioSunat(comprobanteId, envioToken, minutosExpiracion);

        public Task<ResultadoOperacionComprobante> RegistrarResultadoSunatAsync(
            int comprobanteId,
            string nuevoEstadoCodigo,
            string? sunatCodigoCdr,
            string? sunatMensaje,
            Guid? envioToken = null) =>
            _comprobanteDao.RegistrarResultadoSunat(comprobanteId, nuevoEstadoCodigo, sunatCodigoCdr, sunatMensaje, envioToken);
    }
}
