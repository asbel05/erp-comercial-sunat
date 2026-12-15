using System.ComponentModel.DataAnnotations;
using MiniVentas.Dtos.Productos;
using MiniVentas.Models.Enums;

namespace MiniVentas.ViewModels.Productos
{
    public class ProductoPrecioViewModel
    {
        public int ProductoId { get; set; }
        public string Sku { get; set; } = string.Empty;
        public string Nombre { get; set; } = string.Empty;
        public string? Marca { get; set; }
        public string? CategoriaNombre { get; set; }
        public string TipoAfectacionIgv { get; set; } = TipoAfectacionIgvSunat.Gravado.Codigo;
        public decimal PrecioVentaActual { get; set; }
        public decimal? PrecioCostoActual { get; set; }

        public bool AplicaIgv => TipoAfectacionIgvSunat.Obtener(TipoAfectacionIgv).AplicaIgv;
        public string AfectacionEtiqueta => TipoAfectacionIgvSunat.Obtener(TipoAfectacionIgv).EtiquetaCorta;

        [Range(typeof(decimal), "0.00", "99999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "El precio de costo no puede ser negativo.")]
        [Display(Name = "Nuevo Precio de Costo (S/)")]
        public decimal? PrecioCosto { get; set; }

        [Required(ErrorMessage = "El precio de venta es obligatorio.")]
        [Range(typeof(decimal), "0.10", "99999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "El precio de venta debe ser al menos S/ 0.10.")]
        [Display(Name = "Nuevo Precio de Venta (S/)")]
        public decimal? PrecioVenta { get; set; }

        [StringLength(160, ErrorMessage = "El motivo no puede superar los 160 caracteres.")]
        [Display(Name = "Motivo del cambio (opcional)")]
        public string? Motivo { get; set; }

        public List<HistorialPrecioDto> Historial { get; set; } = [];
    }
}
