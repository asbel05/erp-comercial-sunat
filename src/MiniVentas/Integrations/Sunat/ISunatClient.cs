using MiniVentas.Dtos.Ventas;

namespace MiniVentas.Integrations.Sunat
{
    public interface ISunatClient
    {
        Task<SunatEnvioResultado> EnviarComprobanteAsync(VentaRegistradaDto venta, CancellationToken ct = default);
    }
}
