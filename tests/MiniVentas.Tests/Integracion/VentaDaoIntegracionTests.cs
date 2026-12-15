using Microsoft.Extensions.Options;
using MiniVentas.Dtos.Ventas;
using MiniVentas.Integrations.Sunat;
using MiniVentas.Models;
using MiniVentas.Models.Enums;
using MiniVentas.ViewModels.Ventas;
using System.Xml.Linq;

namespace MiniVentas.Tests.Integracion
{
    [Collection(SqlServerTestCollection.Nombre)]
    [Trait("Categoria", "IntegracionSql")]
    public class VentaDaoIntegracionTests
    {
        private readonly SqlServerTestFixture _fx;

        public VentaDaoIntegracionTests(SqlServerTestFixture fixture)
        {
            _fx = fixture;
        }

        [Fact]
        public async Task RegistrarVenta_DebeDescontarStockRegistrarKardexYExcluirServicioZZ()
        {
            var prenda = await _fx.CrearProductoConStockAsync("PRN", 100.00m, stockInicial: 10m);
            var servicio = await _fx.CrearProductoConStockAsync("SRV", 20.00m, stockInicial: null, unidadMedida: "ZZ", controlaStock: false);

            var (resultado, venta) = await _fx.VentaDao.RegistrarVenta(new RegistroVentaDto
            {
                OperacionId = Guid.NewGuid(),
                TiendaId = _fx.TiendaId,
                VendedorId = _fx.VendedorId,
                ClienteId = _fx.ClienteVariosId,
                TipoComprobante = "BOLETA",
                Detalles =
                [
                    new RegistroVentaDetalleDto { ProductoId = prenda.ProductoId, Cantidad = 3m },
                    new RegistroVentaDetalleDto { ProductoId = servicio.ProductoId, Cantidad = 1m }
                ],
                Pagos =
                [
                    new RegistroVentaPagoDto { MedioPagoId = 1, Monto = 350.00m }
                ]
            });

            Assert.Equal(ResultadoOperacionVenta.Exito, resultado);
            Assert.NotNull(venta);
            Assert.Equal(320.00m, venta.Total);
            Assert.Equal(30.00m, venta.Vuelto);
            Assert.Equal(2, venta.Detalles.Count);
            Assert.Contains(venta.Detalles, d => d.ProductoId == prenda.ProductoId && d.UnidadMedida == "NIU" && d.TipoAfectacionIgv == "10");
            Assert.Contains(venta.Detalles, d => d.ProductoId == servicio.ProductoId && d.UnidadMedida == "ZZ" && d.TipoAfectacionIgv == "10");

            var stockFinal = await _fx.ObtenerStockActualAsync(prenda.ProductoId);
            Assert.Equal(7m, stockFinal);

            var kardexPrenda = await _fx.InventarioDao.ListarKardex(tiendaId: _fx.TiendaId, productoId: prenda.ProductoId);
            Assert.Contains(kardexPrenda.Items, m => m.TipoCodigo == "SALIDA_VENTA" && m.CantidadDelta == -3m && m.PedidoId == venta.PedidoId);

            var kardexServicio = await _fx.InventarioDao.ListarKardex(tiendaId: _fx.TiendaId, productoId: servicio.ProductoId);
            Assert.Empty(kardexServicio.Items);
        }

        [Fact]
        public async Task RegistrarVenta_ConMismaOperacionId_DebeSerIdempotenteSinDescontarStockDosVeces()
        {
            var producto = await _fx.CrearProductoConStockAsync("IDM", 50.00m, stockInicial: 5m);
            var operacionId = Guid.NewGuid();

            var registro = new RegistroVentaDto
            {
                OperacionId = operacionId,
                TiendaId = _fx.TiendaId,
                VendedorId = _fx.VendedorId,
                ClienteId = _fx.ClienteVariosId,
                TipoComprobante = "BOLETA",
                Detalles = [new RegistroVentaDetalleDto { ProductoId = producto.ProductoId, Cantidad = 2m }],
                Pagos = [new RegistroVentaPagoDto { MedioPagoId = 1, Monto = 100.00m }]
            };

            var (res1, venta1) = await _fx.VentaDao.RegistrarVenta(registro);
            var (res2, venta2) = await _fx.VentaDao.RegistrarVenta(registro);

            Assert.Equal(ResultadoOperacionVenta.Exito, res1);
            Assert.Equal(ResultadoOperacionVenta.Exito, res2);
            Assert.NotNull(venta1);
            Assert.NotNull(venta2);
            Assert.False(venta1.EsDuplicado);
            Assert.True(venta2.EsDuplicado);
            Assert.Equal(venta1.PedidoId, venta2.PedidoId);
            Assert.Equal(venta1.NumeroComprobante, venta2.NumeroComprobante);
            Assert.Equal(3m, await _fx.ObtenerStockActualAsync(producto.ProductoId));
        }

        [Fact]
        public async Task RegistrarVenta_ConVueltoYReintentoIdempotente_DebeConservarRecibidoYVueltoExactos()
        {
            var producto = await _fx.CrearProductoConStockAsync("VLT", 80.00m, stockInicial: 10m);
            var operacionEfectivo = Guid.NewGuid();

            var registroEfectivo = new RegistroVentaDto
            {
                OperacionId = operacionEfectivo,
                TiendaId = _fx.TiendaId,
                VendedorId = _fx.VendedorId,
                ClienteId = _fx.ClienteVariosId,
                TipoComprobante = "BOLETA",
                Detalles = [new RegistroVentaDetalleDto { ProductoId = producto.ProductoId, Cantidad = 1m }],
                Pagos = [new RegistroVentaPagoDto { MedioPagoId = 1, Monto = 100.00m }]
            };

            var (res1, venta1) = await _fx.VentaDao.RegistrarVenta(registroEfectivo);
            var (res2, venta2) = await _fx.VentaDao.RegistrarVenta(registroEfectivo);
            var ventaConsultada = await _fx.VentaDao.ObtenerVentaPorId(venta1!.PedidoId);

            Assert.Equal(ResultadoOperacionVenta.Exito, res1);
            Assert.Equal(ResultadoOperacionVenta.Exito, res2);
            Assert.NotNull(venta2);
            Assert.NotNull(ventaConsultada);

            Assert.False(venta1.EsDuplicado);
            Assert.True(venta2.EsDuplicado);

            Assert.Equal(80.00m, venta1.Total);
            Assert.Equal(100.00m, venta1.TotalRecibido);
            Assert.Equal(20.00m, venta1.Vuelto);

            Assert.Equal(venta1.TotalRecibido, venta2.TotalRecibido);
            Assert.Equal(venta1.Vuelto, venta2.Vuelto);
            Assert.Equal(100.00m, ventaConsultada.TotalRecibido);
            Assert.Equal(20.00m, ventaConsultada.Vuelto);

            var pagoEfectivo = Assert.Single(ventaConsultada.Pagos);
            Assert.Equal(80.00m, pagoEfectivo.Monto);
            Assert.Equal(100.00m, pagoEfectivo.MontoEntregado);

            var operacionMixta = Guid.NewGuid();
            var registroMixto = new RegistroVentaDto
            {
                OperacionId = operacionMixta,
                TiendaId = _fx.TiendaId,
                VendedorId = _fx.VendedorId,
                ClienteId = _fx.ClienteVariosId,
                TipoComprobante = "BOLETA",
                Detalles = [new RegistroVentaDetalleDto { ProductoId = producto.ProductoId, Cantidad = 1m }],
                Pagos =
                [
                    new RegistroVentaPagoDto { MedioPagoId = 2, Monto = 30.00m, Referencia = "YAPE-998877" },
                    new RegistroVentaPagoDto { MedioPagoId = 1, Monto = 100.00m }
                ]
            };

            var (resMix1, ventaMix1) = await _fx.VentaDao.RegistrarVenta(registroMixto);
            var (resMix2, ventaMix2) = await _fx.VentaDao.RegistrarVenta(registroMixto);

            Assert.Equal(ResultadoOperacionVenta.Exito, resMix1);
            Assert.Equal(ResultadoOperacionVenta.Exito, resMix2);
            Assert.NotNull(ventaMix1);
            Assert.NotNull(ventaMix2);
            Assert.True(ventaMix2.EsDuplicado);

            Assert.Equal(130.00m, ventaMix1.TotalRecibido);
            Assert.Equal(50.00m, ventaMix1.Vuelto);
            Assert.Equal(130.00m, ventaMix2.TotalRecibido);
            Assert.Equal(50.00m, ventaMix2.Vuelto);

            var pagoDigital = ventaMix2.Pagos.Single(p => p.MedioCodigo == "YAPE");
            var pagoCashMixto = ventaMix2.Pagos.Single(p => p.MedioCodigo == "EFECTIVO");
            Assert.Equal(30.00m, pagoDigital.Monto);
            Assert.Equal(30.00m, pagoDigital.MontoEntregado);
            Assert.Equal(50.00m, pagoCashMixto.Monto);
            Assert.Equal(100.00m, pagoCashMixto.MontoEntregado);
        }

        [Fact]
        public async Task RegistrarVenta_ConcurrenciaPorUltimoStock_SoloUnaDebeGanarYStockNuncaNegativo()
        {
            var producto = await _fx.CrearProductoConStockAsync("CON", 80.00m, stockInicial: 1m);

            Task<(ResultadoOperacionVenta Resultado, VentaRegistradaDto? Venta)> EjecutarVenta() =>
                _fx.VentaDao.RegistrarVenta(new RegistroVentaDto
                {
                    OperacionId = Guid.NewGuid(),
                    TiendaId = _fx.TiendaId,
                    VendedorId = _fx.VendedorId,
                    ClienteId = _fx.ClienteVariosId,
                    TipoComprobante = "BOLETA",
                    Detalles = [new RegistroVentaDetalleDto { ProductoId = producto.ProductoId, Cantidad = 1m }],
                    Pagos = [new RegistroVentaPagoDto { MedioPagoId = 1, Monto = 80.00m }]
                });

            var resultados = await Task.WhenAll(EjecutarVenta(), EjecutarVenta());

            Assert.Equal(1, resultados.Count(r => r.Resultado == ResultadoOperacionVenta.Exito));
            Assert.Equal(1, resultados.Count(r => r.Resultado == ResultadoOperacionVenta.StockInsuficiente));
            Assert.Equal(0m, await _fx.ObtenerStockActualAsync(producto.ProductoId));
        }

        [Fact]
        public async Task RegistrarVenta_ConcurrenciaMismaSerie_DebeAsignarCorrelativosUnicos()
        {
            var producto = await _fx.CrearProductoConStockAsync("SER", 25.00m, stockInicial: 20m);

            var tareas = Enumerable.Range(0, 5).Select(_ => _fx.VentaDao.RegistrarVenta(new RegistroVentaDto
            {
                OperacionId = Guid.NewGuid(),
                TiendaId = _fx.TiendaId,
                VendedorId = _fx.VendedorId,
                ClienteId = _fx.ClienteVariosId,
                TipoComprobante = "BOLETA",
                Detalles = [new RegistroVentaDetalleDto { ProductoId = producto.ProductoId, Cantidad = 1m }],
                Pagos = [new RegistroVentaPagoDto { MedioPagoId = 1, Monto = 25.00m }]
            }));

            var resultados = await Task.WhenAll(tareas);

            Assert.All(resultados, r => Assert.Equal(ResultadoOperacionVenta.Exito, r.Resultado));
            var numeros = resultados.Select(r => r.Venta!.NumeroComprobante).ToList();
            Assert.Equal(5, numeros.Distinct().Count());
            Assert.Equal(15m, await _fx.ObtenerStockActualAsync(producto.ProductoId));
        }

        [Fact]
        public async Task RegistrarVenta_FacturaSinRuc_DebeRechazarConFacturaRequiereRuc()
        {
            var producto = await _fx.CrearProductoConStockAsync("FAC", 100.00m, stockInicial: 5m);

            var (resultado, venta) = await _fx.VentaDao.RegistrarVenta(new RegistroVentaDto
            {
                OperacionId = Guid.NewGuid(),
                TiendaId = _fx.TiendaId,
                VendedorId = _fx.VendedorId,
                ClienteId = _fx.ClienteVariosId,
                TipoComprobante = "FACTURA",
                Detalles = [new RegistroVentaDetalleDto { ProductoId = producto.ProductoId, Cantidad = 1m }],
                Pagos = [new RegistroVentaPagoDto { MedioPagoId = 1, Monto = 100.00m }]
            });

            Assert.Equal(ResultadoOperacionVenta.FacturaRequiereRuc, resultado);
            Assert.Null(venta);
            Assert.Equal(5m, await _fx.ObtenerStockActualAsync(producto.ProductoId));
        }

        [Fact]
        public async Task RegistrarVenta_BoletaMayorA700SinIdentificar_DebeRechazar()
        {
            var producto = await _fx.CrearProductoConStockAsync("BOL", 750.00m, stockInicial: 5m);

            var (resultado, venta) = await _fx.VentaDao.RegistrarVenta(new RegistroVentaDto
            {
                OperacionId = Guid.NewGuid(),
                TiendaId = _fx.TiendaId,
                VendedorId = _fx.VendedorId,
                ClienteId = _fx.ClienteVariosId,
                TipoComprobante = "BOLETA",
                Detalles = [new RegistroVentaDetalleDto { ProductoId = producto.ProductoId, Cantidad = 1m }],
                Pagos = [new RegistroVentaPagoDto { MedioPagoId = 1, Monto = 750.00m }]
            });

            Assert.Equal(ResultadoOperacionVenta.BoletaSuperaLimiteSinIdentificar, resultado);
            Assert.Null(venta);
            Assert.Equal(5m, await _fx.ObtenerStockActualAsync(producto.ProductoId));
        }

        [Fact]
        public async Task RegistrarVenta_FacturaConClienteRuc_DebeEmitirYAparecerEnBandejaComprobantes()
        {
            var clienteRuc = new Cliente
            {
                TipoDocumento = TipoDocumentoSunat.Ruc.Codigo,
                NumeroDocumento = "20601234567",
                Nombre = "EMPRESA PRUEBA TEST SAC",
                OrigenDatos = "MANUAL"
            };
            var resCli = await _fx.ClienteDao.Crear(clienteRuc);
            Assert.Equal(ResultadoOperacionCliente.Exito, resCli);

            var producto = await _fx.CrearProductoConStockAsync("FOK", 118.00m, stockInicial: 4m);

            var (resultado, venta) = await _fx.VentaDao.RegistrarVenta(new RegistroVentaDto
            {
                OperacionId = Guid.NewGuid(),
                TiendaId = _fx.TiendaId,
                VendedorId = _fx.VendedorId,
                ClienteId = clienteRuc.ClienteId,
                TipoComprobante = "FACTURA",
                Detalles = [new RegistroVentaDetalleDto { ProductoId = producto.ProductoId, Cantidad = 1m }],
                Pagos = [new RegistroVentaPagoDto { MedioPagoId = 1, Monto = 118.00m }]
            });

            Assert.Equal(ResultadoOperacionVenta.Exito, resultado);
            Assert.NotNull(venta);
            Assert.Matches(@"^F\d{3}-\d{8}$", venta.NumeroComprobante);

            var (bandeja, pendientes, _, _) = await _fx.ComprobanteDao.Listar(
                busqueda: venta.NumeroComprobante,
                tipoComprobante: "FACTURA");

            Assert.Single(bandeja.Items);
            Assert.Equal(1, pendientes);
            Assert.Equal(venta.ComprobanteId, bandeja.Items[0].ComprobanteId);
        }

        [Fact]
        public async Task BuscarProductosPosYRegistrarVenta_ConAfectacionesIgvReales_DebeCalcularSoloSobreGravados()
        {
            var gravado = await _fx.CrearProductoConStockAsync("IGV", 59.00m, stockInicial: 10m, tipoAfectacionIgv: TipoAfectacionIgvSunat.Gravado.Codigo);
            var exonerado = await _fx.CrearProductoConStockAsync("EXO", 25.00m, stockInicial: 10m, tipoAfectacionIgv: TipoAfectacionIgvSunat.Exonerado.Codigo);
            var inafecto = await _fx.CrearProductoConStockAsync("INA", 16.00m, stockInicial: null, unidadMedida: "ZZ", controlaStock: false, tipoAfectacionIgv: TipoAfectacionIgvSunat.Inafecto.Codigo);

            var busqExo = await _fx.VentaDao.BuscarProductosPos(_fx.TiendaId, exonerado.Sku);
            var itemPosExo = Assert.Single(busqExo, p => p.ProductoId == exonerado.ProductoId);
            Assert.Equal("20", itemPosExo.TipoAfectacionIgv);

            var busqIna = await _fx.VentaDao.BuscarProductosPos(_fx.TiendaId, inafecto.Sku);
            var itemPosIna = Assert.Single(busqIna, p => p.ProductoId == inafecto.ProductoId);
            Assert.Equal("30", itemPosIna.TipoAfectacionIgv);

            var (resExo, ventaExo) = await _fx.VentaDao.RegistrarVenta(new RegistroVentaDto
            {
                OperacionId = Guid.NewGuid(),
                TiendaId = _fx.TiendaId,
                VendedorId = _fx.VendedorId,
                ClienteId = _fx.ClienteVariosId,
                TipoComprobante = "BOLETA",
                Detalles = [new RegistroVentaDetalleDto { ProductoId = exonerado.ProductoId, Cantidad = 1m }],
                Pagos = [new RegistroVentaPagoDto { MedioPagoId = 1, Monto = 25.00m }]
            });

            Assert.Equal(ResultadoOperacionVenta.Exito, resExo);
            Assert.NotNull(ventaExo);
            Assert.Equal(25.00m, ventaExo.Subtotal);
            Assert.Equal(0.00m, ventaExo.Igv);
            Assert.Equal(25.00m, ventaExo.Total);

            var (resMix, ventaMix) = await _fx.VentaDao.RegistrarVenta(new RegistroVentaDto
            {
                OperacionId = Guid.NewGuid(),
                TiendaId = _fx.TiendaId,
                VendedorId = _fx.VendedorId,
                ClienteId = _fx.ClienteVariosId,
                TipoComprobante = "BOLETA",
                Detalles =
                [
                    new RegistroVentaDetalleDto { ProductoId = gravado.ProductoId, Cantidad = 1m },
                    new RegistroVentaDetalleDto { ProductoId = exonerado.ProductoId, Cantidad = 1m },
                    new RegistroVentaDetalleDto { ProductoId = inafecto.ProductoId, Cantidad = 1m }
                ],
                Pagos = [new RegistroVentaPagoDto { MedioPagoId = 1, Monto = 100.00m }]
            });

            Assert.Equal(ResultadoOperacionVenta.Exito, resMix);
            Assert.NotNull(ventaMix);
            Assert.Equal(91.00m, ventaMix.Subtotal);
            Assert.Equal(9.00m, ventaMix.Igv);
            Assert.Equal(100.00m, ventaMix.Total);

            var ticketVm = new TicketViewModel { Venta = ventaMix };
            Assert.Equal(50.00m, ticketVm.OperacionGravada);
            Assert.Equal(25.00m, ticketVm.OperacionExonerada);
            Assert.Equal(16.00m, ticketVm.OperacionInafecta);

            var builder = new UblInvoiceXmlBuilder(Options.Create(new SunatOptions
            {
                RucEmisor = "20000000001",
                RazonSocialEmisor = "MINIVENTAS DEMO S.A.C.",
                UbigeoEmisor = "150101"
            }));
            var xmlRoot = builder.ConstruirXml(ventaMix).Root!;
            XNamespace cac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
            XNamespace cbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
            Assert.Equal("91.00", xmlRoot.Element(cac + "LegalMonetaryTotal")!.Element(cbc + "LineExtensionAmount")?.Value);
            Assert.Equal("9.00", xmlRoot.Element(cac + "TaxTotal")!.Element(cbc + "TaxAmount")?.Value);
            Assert.Equal("100.00", xmlRoot.Element(cac + "LegalMonetaryTotal")!.Element(cbc + "PayableAmount")?.Value);
        }
    }
}
