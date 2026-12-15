namespace MiniVentas.Data
{
    public static class CodigosErrorSql
    {
        public const int IndiceUnico = 2601;
        public const int RestriccionUnica = 2627;

        public const int ReglaValidacionEntidad = 50001;
        public const int TiendaSerieBoletaInvalida = 50002;
        public const int TiendaSerieFacturaInvalida = 50003;
        public const int UsuarioTiendaInvalida = 50004;
        public const int UsuarioVendedorConVentas = 50005;
        public const int ProductoCategoriaInvalida = 50006;

        public const int VentaOperacionInvalida = 50010;
        public const int VentaTiendaInvalida = 50011;
        public const int VentaVendedorInvalido = 50012;
        public const int VentaDetalleInvalido = 50013;
        public const int VentaProductoInvalido = 50014;
        public const int VentaClienteNoEncontrado = 50015;
        public const int VentaFacturaRequiereRuc = 50016;
        public const int VentaBoletaSuperaLimite = 50017;
        public const int VentaPagoInvalido = 50018;
        public const int VentaMedioPagoInvalido = 50019;
        public const int VentaReferenciaPagoRequerida = 50020;
        public const int VentaPagoDigitalExcedeTotal = 50021;
        public const int VentaPagoInsuficiente = 50022;
        public const int VentaDireccionEnvioRequerida = 50023;
        public const int VentaModalidadEnvioInvalida = 50024;
        public const int VentaTransportistaInvalido = 50025;
        public const int VentaSerieNoConfigurada = 50026;
        public const int VentaStockInsuficiente = 50027;

        public const int InventarioStockInsuficiente = 50028;
        public const int InventarioCantidadInvalida = 50030;
        public const int InventarioTiendaInvalida = 50031;
        public const int InventarioProductoInvalido = 50032;
        public const int InventarioTipoMovimientoInvalido = 50033;
        public const int InventarioStockMinimoInvalido = 50034;

        public const int ComprobanteNoEncontrado = 50040;
        public const int ComprobanteEstadoNoPendiente = 50041;
        public const int ComprobanteEstadoInvalido = 50042;
        public const int ComprobanteEnProcesoEnvio = 50043;
    }
}
