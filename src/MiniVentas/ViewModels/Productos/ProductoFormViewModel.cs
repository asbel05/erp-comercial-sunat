using System.ComponentModel.DataAnnotations;
using MiniVentas.Models;
using MiniVentas.Models.Enums;

namespace MiniVentas.ViewModels.Productos
{
    public class ProductoFormViewModel : IValidatableObject
    {
        public int ProductoId { get; set; }

        [Required(ErrorMessage = "El código SKU es obligatorio.")]
        [StringLength(32, ErrorMessage = "El SKU no puede superar los 32 caracteres.")]
        [Display(Name = "Código SKU")]
        public string Sku { get; set; } = string.Empty;

        [StringLength(32, ErrorMessage = "El código de barras no puede superar los 32 caracteres.")]
        [Display(Name = "Código de Barras (EAN / UPC)")]
        public string? CodigoBarras { get; set; }

        [Required(ErrorMessage = "El nombre del producto es obligatorio.")]
        [StringLength(120, ErrorMessage = "El nombre no puede superar los 120 caracteres.")]
        [Display(Name = "Nombre del Producto")]
        public string Nombre { get; set; } = string.Empty;

        [StringLength(60, ErrorMessage = "La marca no puede superar los 60 caracteres.")]
        [Display(Name = "Marca")]
        public string? Marca { get; set; }

        [Display(Name = "Categoría")]
        public int? CategoriaId { get; set; }

        [Required(ErrorMessage = "La unidad de medida SUNAT es obligatoria.")]
        [Display(Name = "Unidad de Medida (Cat. 03 SUNAT)")]
        public string UnidadMedida { get; set; } = UnidadMedidaSunat.Unidad.Codigo;

        [Required(ErrorMessage = "La afectación IGV SUNAT es obligatoria.")]
        [Display(Name = "Afectación IGV (Cat. 07 SUNAT)")]
        public string TipoAfectacionIgv { get; set; } = TipoAfectacionIgvSunat.Gravado.Codigo;

        [Range(typeof(decimal), "0.00", "99999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "El precio de costo no puede ser negativo.")]
        [Display(Name = "Precio de Costo (S/)")]
        public decimal? PrecioCosto { get; set; }

        [Range(typeof(decimal), "0.10", "99999999.99", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true, ErrorMessage = "El precio de venta debe ser al menos S/ 0.10.")]
        [Display(Name = "Precio de Venta (S/)")]
        public decimal? PrecioVenta { get; set; }

        [Display(Name = "Controla stock en inventario")]
        public bool ControlaStock { get; set; } = true;

        [Display(Name = "Producto activo")]
        public bool Activo { get; set; } = true;

        public decimal? PrecioVentaActual { get; set; }
        public decimal? PrecioCostoActual { get; set; }

        public List<Categoria> Categorias { get; set; } = [];

        public bool EsEdicion => ProductoId > 0;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!EsEdicion && !PrecioVenta.HasValue)
            {
                yield return new ValidationResult(
                    "El precio de venta es obligatorio.",
                    [nameof(PrecioVenta)]);
            }

            if (!UnidadMedidaSunat.EsValida(UnidadMedida))
            {
                yield return new ValidationResult(
                    "Selecciona una unidad de medida SUNAT válida.",
                    [nameof(UnidadMedida)]);
            }

            if (!TipoAfectacionIgvSunat.EsValido(TipoAfectacionIgv))
            {
                yield return new ValidationResult(
                    "Selecciona un tipo de afectación IGV SUNAT válido.",
                    [nameof(TipoAfectacionIgv)]);
            }
        }
    }
}
