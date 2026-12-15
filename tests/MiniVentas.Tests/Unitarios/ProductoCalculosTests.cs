using System.ComponentModel.DataAnnotations;
using MiniVentas.Models;
using MiniVentas.Models.Enums;
using MiniVentas.ViewModels.Productos;

namespace MiniVentas.Tests.Unitarios
{
    public class ProductoCalculosTests
    {
        [Fact]
        public void ProductoGravado_DebeCalcularValorSinIgvIgvYMargen()
        {
            var producto = new Producto
            {
                UnidadMedida = UnidadMedidaSunat.Unidad.Codigo,
                TipoAfectacionIgv = TipoAfectacionIgvSunat.Gravado.Codigo,
                PrecioCosto = 60.00m,
                PrecioVenta = 118.00m
            };

            Assert.False(producto.EsServicio);
            Assert.Equal(100.00m, producto.ValorVentaSinIgv);
            Assert.Equal(18.00m, producto.MontoIgv);
            Assert.Equal(49.2m, producto.MargenPorcentaje);
        }

        [Fact]
        public void ProductoServicio_DebeIdentificarseConUnidadZZ()
        {
            var servicio = new Producto
            {
                UnidadMedida = UnidadMedidaSunat.Servicio.Codigo,
                TipoAfectacionIgv = TipoAfectacionIgvSunat.Gravado.Codigo,
                PrecioVenta = 23.60m,
                ControlaStock = false
            };

            Assert.True(servicio.EsServicio);
            Assert.Equal(20.00m, servicio.ValorVentaSinIgv);
            Assert.Equal(3.60m, servicio.MontoIgv);
            Assert.Null(servicio.MargenPorcentaje);
        }

        [Theory]
        [InlineData("20", "Exonerado")]
        [InlineData("30", "Inafecto")]
        public void ProductoExoneradoOInafecto_DebeTenerIgvCeroYValorIgualAlPrecio(string codigoAfectacion, string etiquetaEsperada)
        {
            var producto = new Producto
            {
                UnidadMedida = UnidadMedidaSunat.Unidad.Codigo,
                TipoAfectacionIgv = codigoAfectacion,
                PrecioCosto = 15.00m,
                PrecioVenta = 25.00m
            };

            Assert.Equal(etiquetaEsperada, producto.AfectacionEtiqueta);
            Assert.Equal(25.00m, producto.ValorVentaSinIgv);
            Assert.Equal(0.00m, producto.MontoIgv);
            Assert.Equal(40.0m, producto.MargenPorcentaje);
        }

        [Fact]
        public void ProductoFormViewModel_DebeRechazarTipoAfectacionIgvInvalido()
        {
            var vm = new ProductoFormViewModel
            {
                Sku = "LIB-001",
                Nombre = "Libro de Contabilidad",
                UnidadMedida = UnidadMedidaSunat.Unidad.Codigo,
                TipoAfectacionIgv = "99",
                PrecioVenta = 45.00m
            };

            var errores = vm.Validate(new ValidationContext(vm)).ToList();

            Assert.Contains(errores, e => e.MemberNames.Contains(nameof(ProductoFormViewModel.TipoAfectacionIgv)));
        }
    }
}
