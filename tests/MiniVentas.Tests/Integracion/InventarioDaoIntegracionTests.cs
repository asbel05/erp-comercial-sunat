using MiniVentas.Dtos.Inventario;
using MiniVentas.Models.Enums;

namespace MiniVentas.Tests.Integracion
{
    [Collection(SqlServerTestCollection.Nombre)]
    [Trait("Categoria", "IntegracionSql")]
    public class InventarioDaoIntegracionTests
    {
        private readonly SqlServerTestFixture _fx;

        public InventarioDaoIntegracionTests(SqlServerTestFixture fixture)
        {
            _fx = fixture;
        }

        [Fact]
        public async Task RegistrarMovimiento_AjusteNegativoSuperiorAlStock_DebeDevolverStockInsuficiente()
        {
            var producto = await _fx.CrearProductoConStockAsync("INV", 45.00m, stockInicial: 3m);

            var resultado = await _fx.InventarioDao.RegistrarMovimiento(new RegistroMovimientoStockDto
            {
                TiendaId = _fx.TiendaId,
                ProductoId = producto.ProductoId,
                TipoMovimientoId = 5,
                Cantidad = 10m,
                Referencia = "AJUSTE-TEST",
                Observacion = "Intento de salida mayor al stock",
                UsuarioId = _fx.UsuarioAdminId
            });

            Assert.Equal(ResultadoOperacionInventario.StockInsuficiente, resultado);
            Assert.Equal(3m, await _fx.ObtenerStockActualAsync(producto.ProductoId));
        }

        [Fact]
        public async Task RegistrarMovimiento_IngresoCompraYAjustePositivo_DebeActualizarStockYKardex()
        {
            var producto = await _fx.CrearProductoConStockAsync("ING", 60.00m, stockInicial: 2m);

            var resIngreso = await _fx.InventarioDao.RegistrarMovimiento(new RegistroMovimientoStockDto
            {
                TiendaId = _fx.TiendaId,
                ProductoId = producto.ProductoId,
                TipoMovimientoId = 2,
                Cantidad = 5m,
                Referencia = "OC-001",
                Observacion = "Compra de reposición",
                UsuarioId = _fx.UsuarioAdminId
            });

            Assert.Equal(ResultadoOperacionInventario.Exito, resIngreso);
            Assert.Equal(7m, await _fx.ObtenerStockActualAsync(producto.ProductoId));

            var kardex = await _fx.InventarioDao.ListarKardex(tiendaId: _fx.TiendaId, productoId: producto.ProductoId);
            Assert.Equal(2, kardex.TotalRegistros);
            Assert.Equal("INGRESO_COMPRA", kardex.Items[0].TipoCodigo);
            Assert.Equal(2m, kardex.Items[0].StockAnterior);
            Assert.Equal(7m, kardex.Items[0].StockPosterior);
        }
    }
}
