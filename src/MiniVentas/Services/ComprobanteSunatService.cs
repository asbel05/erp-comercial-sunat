using Microsoft.Extensions.Options;
using MiniVentas.Dtos.Comprobantes;
using MiniVentas.Integrations.Sunat;
using MiniVentas.Models.Enums;

namespace MiniVentas.Services
{
    public class ComprobanteSunatService
    {
        private readonly IComprobanteSunatRepository _repository;
        private readonly ISunatClient _sunatClient;
        private readonly SunatOptions _sunatOptions;
        private readonly ILogger<ComprobanteSunatService> _logger;

        public ComprobanteSunatService(
            IComprobanteSunatRepository repository,
            ISunatClient sunatClient,
            IOptions<SunatOptions> sunatOptions,
            ILogger<ComprobanteSunatService> logger)
        {
            _repository = repository;
            _sunatClient = sunatClient;
            _sunatOptions = sunatOptions.Value;
            _logger = logger;
        }

        public async Task<ResultadoEnvioSunatComprobanteDto> EnviarPedidoAsync(int pedidoId, CancellationToken ct = default)
        {
            if (!_sunatOptions.EstaConfiguradoParaEnvio)
            {
                return new ResultadoEnvioSunatComprobanteDto
                {
                    Exito = false,
                    MensajeUsuario = "Falta configurar las credenciales SOL o el certificado digital de SUNAT Beta en la aplicación."
                };
            }

            var venta = await _repository.ObtenerVentaPorPedidoIdAsync(pedidoId);
            if (venta is null)
            {
                return new ResultadoEnvioSunatComprobanteDto
                {
                    Exito = false,
                    MensajeUsuario = "No se encontró el comprobante solicitado."
                };
            }

            if (!string.Equals(venta.ComprobanteEstadoCodigo, "PENDIENTE", StringComparison.OrdinalIgnoreCase))
            {
                return new ResultadoEnvioSunatComprobanteDto
                {
                    Exito = false,
                    EstadoFinalCodigo = venta.ComprobanteEstadoCodigo,
                    NumeroComprobante = venta.NumeroComprobante,
                    CodigoCdr = venta.SunatCodigoCdr,
                    MensajeUsuario = $"El comprobante {venta.NumeroComprobante} ya se encuentra en estado {venta.ComprobanteEstadoNombre} y no puede volver a enviarse."
                };
            }

            SunatEnvioResultado resultadoSunat;
            try
            {
                resultadoSunat = await _sunatClient.EnviarComprobanteAsync(venta, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error inesperado al preparar o enviar comprobante {Numero} a SUNAT Beta.", venta.NumeroComprobante);
                var mensajeError = $"Error al preparar el envío a SUNAT: {ex.Message}";
                if (mensajeError.Length > 500)
                    mensajeError = mensajeError[..500];

                resultadoSunat = new SunatEnvioResultado(
                    TipoResultadoSunat.ErrorTransitorio,
                    "APP-ERR",
                    mensajeError);
            }

            var nuevoEstadoCodigo = resultadoSunat.Tipo switch
            {
                TipoResultadoSunat.Aceptado => "EMITIDO",
                TipoResultadoSunat.Rechazado => "RECHAZADO",
                _ => "PENDIENTE"
            };

            var resultadoPersistencia = await _repository.RegistrarResultadoSunatAsync(
                venta.ComprobanteId,
                nuevoEstadoCodigo,
                resultadoSunat.CodigoCdr,
                resultadoSunat.Mensaje);

            if (resultadoPersistencia == ResultadoOperacionComprobante.EstadoNoPendiente)
            {
                return new ResultadoEnvioSunatComprobanteDto
                {
                    Exito = false,
                    NumeroComprobante = venta.NumeroComprobante,
                    MensajeUsuario = $"El comprobante {venta.NumeroComprobante} ya fue procesado por otra operación."
                };
            }

            if (resultadoPersistencia != ResultadoOperacionComprobante.Exito)
            {
                return new ResultadoEnvioSunatComprobanteDto
                {
                    Exito = false,
                    NumeroComprobante = venta.NumeroComprobante,
                    CodigoCdr = resultadoSunat.CodigoCdr,
                    MensajeUsuario = $"SUNAT respondió para {venta.NumeroComprobante}, pero no se pudo guardar el resultado ({resultadoPersistencia})."
                };
            }

            return resultadoSunat.Tipo switch
            {
                TipoResultadoSunat.Aceptado => new ResultadoEnvioSunatComprobanteDto
                {
                    Exito = true,
                    EstadoFinalCodigo = "EMITIDO",
                    NumeroComprobante = venta.NumeroComprobante,
                    CodigoCdr = resultadoSunat.CodigoCdr,
                    MensajeUsuario = $"Comprobante {venta.NumeroComprobante} aceptado por SUNAT (CDR {resultadoSunat.CodigoCdr}): {resultadoSunat.Mensaje}"
                },
                TipoResultadoSunat.Rechazado => new ResultadoEnvioSunatComprobanteDto
                {
                    Exito = false,
                    EstadoFinalCodigo = "RECHAZADO",
                    NumeroComprobante = venta.NumeroComprobante,
                    CodigoCdr = resultadoSunat.CodigoCdr,
                    MensajeUsuario = $"Comprobante {venta.NumeroComprobante} rechazado por SUNAT ({resultadoSunat.CodigoCdr}): {resultadoSunat.Mensaje}"
                },
                _ => new ResultadoEnvioSunatComprobanteDto
                {
                    Exito = false,
                    EsReintentable = true,
                    EstadoFinalCodigo = "PENDIENTE",
                    NumeroComprobante = venta.NumeroComprobante,
                    CodigoCdr = resultadoSunat.CodigoCdr,
                    MensajeUsuario = $"No se pudo completar el envío de {venta.NumeroComprobante} ({resultadoSunat.CodigoCdr}). Sigue en estado PENDIENTE para reintento: {resultadoSunat.Mensaje}"
                }
            };
        }
    }
}
