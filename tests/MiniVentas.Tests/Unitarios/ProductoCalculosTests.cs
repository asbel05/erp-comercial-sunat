using MiniVentas.Models;
using MiniVentas.Models.Enums;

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
    }
}
