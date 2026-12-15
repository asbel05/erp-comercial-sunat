using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MiniVentas.Data;
using MiniVentas.Dtos.Ventas;
using MiniVentas.Integrations.Sunat;
using MiniVentas.Models.Enums;
using MiniVentas.Services;
using System.Data;

namespace MiniVentas.Tests.Integracion
{
    [Collection(SqlServerTestCollection.Nombre)]
    [Trait("Categoria", "IntegracionSql")]
    public class ComprobanteSunatSqlIntegracionTests
    {
        private readonly SqlServerTestFixture _fixture;

        public ComprobanteSunatSqlIntegracionTests(SqlServerTestFixture fixture)
        {
            _fixture = fixture;
        }

        [Fact]
        public async Task RegistrarResultadoSunat_Aceptado_DebeMarcarEmitidoGrabarFechaYCdrYExponerEnConsultas()
        {
            var venta = await CrearVentaPendienteAsync("SUN-OK");

            var resultado = await EjecutarSpRegistrarResultadoAsync(
                venta.ComprobanteId,
                "EMITIDO",
                "0",
                $"La Boleta numero {venta.NumeroComprobante} ha sido aceptada");

            Assert.Equal("EMITIDO", resultado.EstadoCodigo);
            Assert.NotNull(resultado.EmitidoEnUtc);
            Assert.Equal("0", resultado.SunatCodigoCdr);
            Assert.Contains(venta.NumeroComprobante, resultado.SunatMensaje);

            var cdrEnObtenerVenta = await LeerCdrDesdeObtenerVentaPorIdAsync(venta.PedidoId);
            Assert.Equal("0", cdrEnObtenerVenta.Codigo);
            Assert.Equal(resultado.SunatMensaje, cdrEnObtenerVenta.Mensaje);

            var cdrEnListarComprobantes = await LeerCdrDesdeListarComprobantesAsync(venta.ComprobanteId);
            Assert.Equal("0", cdrEnListarComprobantes.Codigo);
            Assert.Equal(resultado.SunatMensaje, cdrEnListarComprobantes.Mensaje);
        }

        [Fact]
        public async Task RegistrarResultadoSunat_Rechazado_DebeMarcarRechazadoSinFechaEmision()
        {
            var venta = await CrearVentaPendienteAsync("SUN-REJ");

            var resultado = await EjecutarSpRegistrarResultadoAsync(
                venta.ComprobanteId,
                "RECHAZADO",
                "2017",
                "Numero de documento del receptor no valido");

            Assert.Equal("RECHAZADO", resultado.EstadoCodigo);
            Assert.Null(resultado.EmitidoEnUtc);
            Assert.Equal("2017", resultado.SunatCodigoCdr);
            Assert.Equal("Numero de documento del receptor no valido", resultado.SunatMensaje);
        }

        [Fact]
        public async Task RegistrarResultadoSunat_ErrorTransitorio_DebeConservarPendienteYPermitirReintento()
        {
            var venta = await CrearVentaPendienteAsync("SUN-TMP");

            var fallo = await EjecutarSpRegistrarResultadoAsync(
                venta.ComprobanteId,
                "PENDIENTE",
                "HTTP_503",
                "SUNAT Beta temporalmente no disponible");

            Assert.Equal("PENDIENTE", fallo.EstadoCodigo);
            Assert.Null(fallo.EmitidoEnUtc);
            Assert.Equal("HTTP_503", fallo.SunatCodigoCdr);
            Assert.Equal("SUNAT Beta temporalmente no disponible", fallo.SunatMensaje);

            var reintento = await EjecutarSpRegistrarResultadoAsync(
                venta.ComprobanteId,
                "EMITIDO",
                "0",
                "Aceptada en segundo intento");

            Assert.Equal("EMITIDO", reintento.EstadoCodigo);
            Assert.NotNull(reintento.EmitidoEnUtc);
            Assert.Equal("0", reintento.SunatCodigoCdr);
            Assert.Equal("Aceptada en segundo intento", reintento.SunatMensaje);
        }

        [Fact]
        public async Task RegistrarResultadoSunat_ComprobanteYaEmitido_DebeRechazarCon50041()
        {
            var venta = await CrearVentaPendienteAsync("SUN-DUP");

            await EjecutarSpRegistrarResultadoAsync(
                venta.ComprobanteId,
                "EMITIDO",
                "0",
                "Aceptada");

            var ex = await Assert.ThrowsAsync<SqlException>(() =>
                EjecutarSpRegistrarResultadoAsync(
                    venta.ComprobanteId,
                    "RECHAZADO",
                    "9999",
                    "Intento de sobrescritura"));

            Assert.Equal(CodigosErrorSql.ComprobanteEstadoNoPendiente, ex.Number);
        }

        [Fact]
        public async Task RegistrarResultadoSunat_ComprobanteInexistenteOEstadoInvalido_DebeLanzarErroresControlados()
        {
            var exInexistente = await Assert.ThrowsAsync<SqlException>(() =>
                EjecutarSpRegistrarResultadoAsync(9999999, "EMITIDO", "0", "No existe"));
            Assert.Equal(CodigosErrorSql.ComprobanteNoEncontrado, exInexistente.Number);

            var venta = await CrearVentaPendienteAsync("SUN-INV");
            var exEstado = await Assert.ThrowsAsync<SqlException>(() =>
                EjecutarSpRegistrarResultadoAsync(venta.ComprobanteId, "ANULADO", "0", "Estado no soportado"));
            Assert.Equal(CodigosErrorSql.ComprobanteEstadoInvalido, exEstado.Number);
        }

        [Fact]
        public async Task ComprobanteDao_RegistrarResultadoSunat_DebeReflejarseEnListarYObtenerVentaPorId()
        {
            var venta = await CrearVentaPendienteAsync("SUN-DAO");

            var res = await _fixture.ComprobanteDao.RegistrarResultadoSunat(
                venta.ComprobanteId,
                "EMITIDO",
                "0",
                "Aceptada por SUNAT Beta");

            Assert.Equal(ResultadoOperacionComprobante.Exito, res);

            var resDuplicado = await _fixture.ComprobanteDao.RegistrarResultadoSunat(
                venta.ComprobanteId,
                "RECHAZADO",
                "9999",
                "No debe sobrescribir");
            Assert.Equal(ResultadoOperacionComprobante.EstadoNoPendiente, resDuplicado);

            var ventaActualizada = await _fixture.VentaDao.ObtenerVentaPorId(venta.PedidoId);
            Assert.NotNull(ventaActualizada);
            Assert.Equal("EMITIDO", ventaActualizada.ComprobanteEstadoCodigo);
            Assert.Equal("0", ventaActualizada.SunatCodigoCdr);
            Assert.Equal("Aceptada por SUNAT Beta", ventaActualizada.SunatMensaje);

            var (paginado, _, _, _) = await _fixture.ComprobanteDao.Listar(
                busqueda: venta.NumeroComprobante,
                tiendaId: _fixture.TiendaId);
            var item = Assert.Single(paginado.Items);
            Assert.Equal("EMITIDO", item.ComprobanteEstadoCodigo);
            Assert.Equal("0", item.SunatCodigoCdr);
            Assert.Equal("Aceptada por SUNAT Beta", item.SunatMensaje);
        }

        [Fact]
        public async Task EnviarPedidoAsync_DosSolicitudesSimultaneas_DebeLlamarSunatUnaSolaVez()
        {
            var venta = await CrearVentaPendienteAsync("SUN-CON");
            var llamadasSunat = 0;

            var sunatLento = new SunatClientConcurrenciaFake(async () =>
            {
                Interlocked.Increment(ref llamadasSunat);
                await Task.Delay(250);
                return new SunatEnvioResultado(TipoResultadoSunat.Aceptado, "0", $"La Boleta {venta.NumeroComprobante} fue aceptada");
            });

            var opciones = Options.Create(new SunatOptions
            {
                EndpointUrl = "https://e-beta.sunat.gob.pe/ol-ti-itcpfegem-beta/billService",
                RucEmisor = "20000000001",
                RazonSocialEmisor = "MINIVENTAS DEMO S.A.C.",
                UsuarioSol = "20000000001MODDATOS",
                ClaveSol = "moddatos",
                CertificadoBase64 = "BASE64_DEMO"
            });

            var repository = new ComprobanteSunatRepository(_fixture.VentaDao, _fixture.ComprobanteDao);
            var service = new ComprobanteSunatService(
                repository,
                sunatLento,
                opciones,
                NullLogger<ComprobanteSunatService>.Instance);

            var resultados = await Task.WhenAll(
                service.EnviarPedidoAsync(venta.PedidoId),
                service.EnviarPedidoAsync(venta.PedidoId));

            Assert.Equal(1, llamadasSunat);
            Assert.Equal(1, resultados.Count(r => r.Exito && r.EstadoFinalCodigo == "EMITIDO"));
            Assert.Equal(1, resultados.Count(r => !r.Exito && r.EstadoFinalCodigo == "ENVIANDO"));

            var ventaFinal = await _fixture.VentaDao.ObtenerVentaPorId(venta.PedidoId);
            Assert.NotNull(ventaFinal);
            Assert.Equal("EMITIDO", ventaFinal.ComprobanteEstadoCodigo);
            Assert.Equal("0", ventaFinal.SunatCodigoCdr);
        }

        [Fact]
        public async Task ReservarEnvioSunat_ReservaExpirada_DebePermitirRecuperacionYRechazarTokenViejo()
        {
            var venta = await CrearVentaPendienteAsync("SUN-EXP");
            var tokenViejo = Guid.NewGuid();
            var tokenNuevo = Guid.NewGuid();

            var res1 = await _fixture.ComprobanteDao.ReservarEnvioSunat(venta.ComprobanteId, tokenViejo, minutosExpiracion: 2);
            Assert.Equal(ResultadoOperacionComprobante.Exito, res1);

            var resBloqueado = await _fixture.ComprobanteDao.ReservarEnvioSunat(venta.ComprobanteId, tokenNuevo, minutosExpiracion: 2);
            Assert.Equal(ResultadoOperacionComprobante.EnProcesoEnvio, resBloqueado);

            await using (var conn = _fixture.Conexion.ObtenerConexion())
            {
                await conn.OpenAsync();
                await using var cmd = new SqlCommand(
                    "UPDATE facturacion.COMPROBANTE SET envio_iniciado_en = DATEADD(MINUTE, -5, SYSUTCDATETIME()) WHERE comprobante_id = @id;",
                    conn);
                cmd.Parameters.Add("@id", SqlDbType.Int).Value = venta.ComprobanteId;
                await cmd.ExecuteNonQueryAsync();
            }

            var resRecuperado = await _fixture.ComprobanteDao.ReservarEnvioSunat(venta.ComprobanteId, tokenNuevo, minutosExpiracion: 2);
            Assert.Equal(ResultadoOperacionComprobante.Exito, resRecuperado);

            var resTokenViejo = await _fixture.ComprobanteDao.RegistrarResultadoSunat(
                venta.ComprobanteId,
                "PENDIENTE",
                "TIMEOUT",
                "Respuesta tardía del intento anterior",
                tokenViejo);
            Assert.Equal(ResultadoOperacionComprobante.EstadoNoPendiente, resTokenViejo);

            var resTokenNuevo = await _fixture.ComprobanteDao.RegistrarResultadoSunat(
                venta.ComprobanteId,
                "EMITIDO",
                "0",
                "Aceptada tras recuperación de reserva",
                tokenNuevo);
            Assert.Equal(ResultadoOperacionComprobante.Exito, resTokenNuevo);

            var ventaFinal = await _fixture.VentaDao.ObtenerVentaPorId(venta.PedidoId);
            Assert.NotNull(ventaFinal);
            Assert.Equal("EMITIDO", ventaFinal.ComprobanteEstadoCodigo);
            Assert.Equal("0", ventaFinal.SunatCodigoCdr);
        }

        private sealed class SunatClientConcurrenciaFake : ISunatClient
        {
            private readonly Func<Task<SunatEnvioResultado>> _accion;

            public SunatClientConcurrenciaFake(Func<Task<SunatEnvioResultado>> accion)
            {
                _accion = accion;
            }

            public Task<SunatEnvioResultado> EnviarComprobanteAsync(VentaRegistradaDto venta, CancellationToken ct = default) =>
                _accion();
        }

        private async Task<VentaRegistradaDto> CrearVentaPendienteAsync(string prefijo)
        {
            var producto = await _fixture.CrearProductoConStockAsync(prefijo, 59.00m, 10m);
            var (res, venta) = await _fixture.VentaDao.RegistrarVenta(new RegistroVentaDto
            {
                OperacionId = Guid.NewGuid(),
                TiendaId = _fixture.TiendaId,
                VendedorId = _fixture.VendedorId,
                ClienteId = _fixture.ClienteVariosId,
                TipoComprobante = "BOLETA",
                Detalles =
                [
                    new RegistroVentaDetalleDto { ProductoId = producto.ProductoId, Cantidad = 1m }
                ],
                Pagos =
                [
                    new RegistroVentaPagoDto { MedioPagoId = 1, Monto = 59.00m }
                ]
            });

            Assert.Equal(ResultadoOperacionVenta.Exito, res);
            Assert.NotNull(venta);
            Assert.Equal("PENDIENTE", venta.ComprobanteEstadoCodigo);
            return venta;
        }

        private async Task<(string EstadoCodigo, DateTime? EmitidoEnUtc, string? SunatCodigoCdr, string? SunatMensaje)>
            EjecutarSpRegistrarResultadoAsync(int comprobanteId, string nuevoEstado, string? codigoCdr, string? mensaje)
        {
            await using var conn = _fixture.Conexion.ObtenerConexion();
            await using var cmd = new SqlCommand("facturacion.sp_RegistrarResultadoSunat", conn)
            {
                CommandType = CommandType.StoredProcedure
            };
            cmd.Parameters.Add("@comprobante_id", SqlDbType.Int).Value = comprobanteId;
            cmd.Parameters.Add("@nuevo_estado_codigo", SqlDbType.VarChar, 16).Value = nuevoEstado;
            cmd.Parameters.Add("@sunat_codigo_cdr", SqlDbType.VarChar, 30).Value =
                string.IsNullOrWhiteSpace(codigoCdr) ? DBNull.Value : codigoCdr;
            cmd.Parameters.Add("@sunat_mensaje", SqlDbType.NVarChar, 500).Value =
                string.IsNullOrWhiteSpace(mensaje) ? DBNull.Value : mensaje;

            await conn.OpenAsync();
            await using var dr = await cmd.ExecuteReaderAsync();
            Assert.True(await dr.ReadAsync());

            return (
                (string)dr["comprobante_estado_codigo"],
                dr["emitido_en"] is DBNull ? null : (DateTime)dr["emitido_en"],
                dr["sunat_codigo_cdr"] is DBNull ? null : (string)dr["sunat_codigo_cdr"],
                dr["sunat_mensaje"] is DBNull ? null : (string)dr["sunat_mensaje"]
            );
        }

        private async Task<(string? Codigo, string? Mensaje)> LeerCdrDesdeObtenerVentaPorIdAsync(int pedidoId)
        {
            await using var conn = _fixture.Conexion.ObtenerConexion();
            await using var cmd = new SqlCommand("ventas.sp_ObtenerVentaPorId", conn)
            {
                CommandType = CommandType.StoredProcedure
            };
            cmd.Parameters.Add("@pedido_id", SqlDbType.Int).Value = pedidoId;

            await conn.OpenAsync();
            await using var dr = await cmd.ExecuteReaderAsync();
            Assert.True(await dr.ReadAsync());

            return (
                dr["sunat_codigo_cdr"] is DBNull ? null : (string)dr["sunat_codigo_cdr"],
                dr["sunat_mensaje"] is DBNull ? null : (string)dr["sunat_mensaje"]
            );
        }

        private async Task<(string? Codigo, string? Mensaje)> LeerCdrDesdeListarComprobantesAsync(int comprobanteId)
        {
            await using var conn = _fixture.Conexion.ObtenerConexion();
            await using var cmd = new SqlCommand("facturacion.sp_ListarComprobantes", conn)
            {
                CommandType = CommandType.StoredProcedure
            };
            cmd.Parameters.Add("@pagina", SqlDbType.Int).Value = 1;
            cmd.Parameters.Add("@tamano_pagina", SqlDbType.Int).Value = 100;

            await conn.OpenAsync();
            await using var dr = await cmd.ExecuteReaderAsync();
            while (await dr.ReadAsync())
            {
                if ((int)dr["comprobante_id"] == comprobanteId)
                {
                    return (
                        dr["sunat_codigo_cdr"] is DBNull ? null : (string)dr["sunat_codigo_cdr"],
                        dr["sunat_mensaje"] is DBNull ? null : (string)dr["sunat_mensaje"]
                    );
                }
            }

            throw new InvalidOperationException($"No se encontró el comprobante {comprobanteId} en sp_ListarComprobantes.");
        }
    }
}
