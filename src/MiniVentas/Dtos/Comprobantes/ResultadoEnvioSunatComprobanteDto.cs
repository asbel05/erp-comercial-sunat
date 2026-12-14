namespace MiniVentas.Dtos.Comprobantes
{
    public class ResultadoEnvioSunatComprobanteDto
    {
        public bool Exito { get; init; }
        public bool EsReintentable { get; init; }
        public string EstadoFinalCodigo { get; init; } = string.Empty;
        public string? NumeroComprobante { get; init; }
        public string? CodigoCdr { get; init; }
        public string MensajeUsuario { get; init; } = string.Empty;
    }
}
