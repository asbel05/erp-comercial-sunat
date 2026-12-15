namespace MiniVentas.Dtos.Ventas
{
    public record RespuestaVentaRegistradaDto(
        VentaRegistradaDto Venta,
        Guid SiguienteOperacionId);

    public class VentaRegistradaDto
    {
        public int PedidoId { get; set; }
        public Guid OperacionId { get; set; }
        public DateTime RegistradoEnUtc { get; set; }
        public string Moneda { get; set; } = "PEN";
        public decimal Subtotal { get; set; }
        public decimal Igv { get; set; }
        public decimal Total { get; set; }
        public decimal TotalRecibido { get; set; }
        public decimal Vuelto { get; set; }
        public bool EsDuplicado { get; set; }
        public string PedidoEstadoCodigo { get; set; } = string.Empty;
        public string PedidoEstadoNombre { get; set; } = string.Empty;

        public int ComprobanteId { get; set; }
        public string TipoComprobante { get; set; } = string.Empty;
        public string Serie { get; set; } = string.Empty;
        public int Correlativo { get; set; }
        public string NumeroComprobante => $"{Serie}-{Correlativo:D8}";
        public string ComprobanteEstadoCodigo { get; set; } = string.Empty;
        public string ComprobanteEstadoNombre { get; set; } = string.Empty;
        public DateTime? EmitidoEnUtc { get; set; }
        public string? SunatCodigoCdr { get; set; }
        public string? SunatMensaje { get; set; }

        public string ReceptorTipoDoc { get; set; } = string.Empty;
        public string ReceptorNumeroDoc { get; set; } = string.Empty;
        public string ReceptorNombre { get; set; } = string.Empty;

        public int TiendaId { get; set; }
        public string TiendaCodigo { get; set; } = string.Empty;
        public string TiendaNombre { get; set; } = string.Empty;
        public string TiendaDireccion { get; set; } = string.Empty;
        public string? TiendaTelefono { get; set; }

        public int VendedorId { get; set; }
        public string CodigoVendedor { get; set; } = string.Empty;
        public string VendedorNombre { get; set; } = string.Empty;

        public VentaRegistradaEnvioDto? Envio { get; set; }
        public List<VentaRegistradaDetalleDto> Detalles { get; set; } = [];
        public List<VentaRegistradaPagoDto> Pagos { get; set; } = [];
    }

    public class VentaRegistradaDetalleDto
    {
        public int PedidoDetalleId { get; set; }
        public int ProductoId { get; set; }
        public string Sku { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string UnidadMedida { get; set; } = "NIU";
        public string TipoAfectacionIgv { get; set; } = "10";
        public decimal Cantidad { get; set; }
        public decimal PrecioUnitario { get; set; }
        public decimal Importe { get; set; }
    }

    public class VentaRegistradaPagoDto
    {
        public int PagoId { get; set; }
        public byte MedioPagoId { get; set; }
        public string MedioCodigo { get; set; } = string.Empty;
        public string MedioNombre { get; set; } = string.Empty;
        public decimal Monto { get; set; }
        public decimal MontoEntregado { get; set; }
        public string? Referencia { get; set; }
    }

    public class VentaRegistradaEnvioDto
    {
        public int EnvioId { get; set; }
        public string PuntoPartida { get; set; } = string.Empty;
        public string PuntoLlegada { get; set; } = string.Empty;
        public DateOnly? FechaProgramada { get; set; }
        public string Modalidad { get; set; } = string.Empty;
        public string EnvioEstadoCodigo { get; set; } = string.Empty;
        public string? TransportistaRazonSocial { get; set; }
    }
}
