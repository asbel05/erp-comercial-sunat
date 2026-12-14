namespace MiniVentas.Integrations.Sunat
{
    public enum TipoResultadoSunat
    {
        Aceptado = 1,
        Rechazado = 2,
        ErrorTransitorio = 3
    }

    public record SunatEnvioResultado(
        TipoResultadoSunat Tipo,
        string? CodigoCdr,
        string? Mensaje);
}
