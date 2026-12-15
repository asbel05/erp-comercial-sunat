namespace MiniVentas.Dtos.Ventas
{
    public class ProductoPosDto
    {
        public int ProductoId { get; set; }
        public string Sku { get; set; } = string.Empty;
        public string? CodigoBarras { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public string? Marca { get; set; }
        public string UnidadMedida { get; set; } = "NIU";
        public string TipoAfectacionIgv { get; set; } = "10";
        public decimal PrecioVenta { get; set; }
        public bool ControlaStock { get; set; } = true;
        public decimal? StockDisponible { get; set; }
    }
}
