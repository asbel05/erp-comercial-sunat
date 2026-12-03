namespace MiniVentas.Models.Enums
{
    public enum ResultadoOperacionVenta
    {
        Exito,
        OperacionInvalida,
        TiendaInvalida,
        VendedorInvalido,
        DetalleInvalido,
        ProductoInvalido,
        ClienteNoEncontrado,
        FacturaRequiereRuc,
        BoletaSuperaLimiteSinIdentificar,
        PagoInvalido,
        MedioPagoInvalido,
        ReferenciaPagoRequerida,
        PagoDigitalExcedeTotal,
        PagoInsuficiente,
        DireccionEnvioRequerida,
        ModalidadEnvioInvalida,
        TransportistaInvalido,
        SerieNoConfigurada,
        StockInsuficiente,
        ConflictoConcurrencia,
        ErrorRegistro
    }
}
