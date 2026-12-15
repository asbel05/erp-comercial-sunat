using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MiniVentas.Dtos.Ventas;
using MiniVentas.Integrations.Sunat;
using MiniVentas.Models.Enums;
using MiniVentas.Services;

namespace MiniVentas.Tests.Unitarios
{
    public class ComprobanteSunatServiceTests
    {
        private static SunatOptions CrearOpcionesConfiguradas() => new()
        {
            EndpointUrl = "https://e-beta.sunat.gob.pe/ol-ti-itcpfegem-beta/billService",
            RucEmisor = "20000000001",
            RazonSocialEmisor = "MINIVENTAS DEMO S.A.C.",
            UsuarioSol = "20000000001MODDATOS",
            ClaveSol = "moddatos",
            CertificadoBase64 = "BASE64_DEMO"
        };

        private static VentaRegistradaDto CrearVenta(string estadoCodigo = "PENDIENTE", string estadoNombre = "Pendiente") => new()
        {
            PedidoId = 77,
            ComprobanteId = 55,
            TipoComprobante = "BOLETA",
            Serie = "B001",
            Correlativo = 12,
            ComprobanteEstadoCodigo = estadoCodigo,
            ComprobanteEstadoNombre = estadoNombre,
            Total = 59.00m
        };

        [Fact]
        public async Task EnviarPedidoAsync_SinConfiguracionSunat_DebeRetornarAvisoSinLlamarClienteNiBd()
        {
            var repo = new FakeRepository(CrearVenta());
            var sunat = new FakeSunatClient(new SunatEnvioResultado(TipoResultadoSunat.Aceptado, "0", "OK"));
            var service = new ComprobanteSunatService(
                repo,
                sunat,
                Options.Create(new SunatOptions()),
                NullLogger<ComprobanteSunatService>.Instance);

            var res = await service.EnviarPedidoAsync(77);

            Assert.False(res.Exito);
            Assert.Contains("credenciales", res.MensajeUsuario, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, repo.LlamadasLectura);
            Assert.Equal(0, repo.LlamadasReserva);
            Assert.Equal(0, repo.LlamadasPersistencia);
            Assert.Equal(0, sunat.Llamadas);
        }

        [Fact]
        public async Task EnviarPedidoAsync_ComprobanteNoExiste_DebeRetornarAvisoSinLlamarSunat()
        {
            var repo = new FakeRepository(null);
            var sunat = new FakeSunatClient(new SunatEnvioResultado(TipoResultadoSunat.Aceptado, "0", "OK"));
            var service = new ComprobanteSunatService(
                repo,
                sunat,
                Options.Create(CrearOpcionesConfiguradas()),
                NullLogger<ComprobanteSunatService>.Instance);

            var res = await service.EnviarPedidoAsync(999);

            Assert.False(res.Exito);
            Assert.Contains("No se encontró", res.MensajeUsuario);
            Assert.Equal(0, repo.LlamadasReserva);
            Assert.Equal(0, sunat.Llamadas);
            Assert.Equal(0, repo.LlamadasPersistencia);
        }

        [Fact]
        public async Task EnviarPedidoAsync_ComprobanteNoPendiente_DebeRechazarReenvioSinLlamarSunat()
        {
            var repo = new FakeRepository(CrearVenta("EMITIDO", "Emitido"));
            var sunat = new FakeSunatClient(new SunatEnvioResultado(TipoResultadoSunat.Aceptado, "0", "OK"));
            var service = new ComprobanteSunatService(
                repo,
                sunat,
                Options.Create(CrearOpcionesConfiguradas()),
                NullLogger<ComprobanteSunatService>.Instance);

            var res = await service.EnviarPedidoAsync(77);

            Assert.False(res.Exito);
            Assert.Equal("EMITIDO", res.EstadoFinalCodigo);
            Assert.Contains("Emitido", res.MensajeUsuario);
            Assert.Equal(0, repo.LlamadasReserva);
            Assert.Equal(0, sunat.Llamadas);
            Assert.Equal(0, repo.LlamadasPersistencia);
        }

        [Fact]
        public async Task EnviarPedidoAsync_ComprobanteYaEnProcesoEnvio_DebeAbortarSinLlamarSunat()
        {
            var repo = new FakeRepository(CrearVenta(), resultadoReserva: ResultadoOperacionComprobante.EnProcesoEnvio);
            var sunat = new FakeSunatClient(new SunatEnvioResultado(TipoResultadoSunat.Aceptado, "0", "OK"));
            var service = new ComprobanteSunatService(
                repo,
                sunat,
                Options.Create(CrearOpcionesConfiguradas()),
                NullLogger<ComprobanteSunatService>.Instance);

            var res = await service.EnviarPedidoAsync(77);

            Assert.False(res.Exito);
            Assert.Equal("ENVIANDO", res.EstadoFinalCodigo);
            Assert.Contains("proceso de envío", res.MensajeUsuario, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(1, repo.LlamadasReserva);
            Assert.Equal(0, sunat.Llamadas);
            Assert.Equal(0, repo.LlamadasPersistencia);
        }

        [Fact]
        public async Task EnviarPedidoAsync_SunatAcepta_DebeReservarYPersistirEmitidoConMismoToken()
        {
            var repo = new FakeRepository(CrearVenta());
            var sunat = new FakeSunatClient(new SunatEnvioResultado(TipoResultadoSunat.Aceptado, "0", "La Boleta fue aceptada"));
            var service = new ComprobanteSunatService(
                repo,
                sunat,
                Options.Create(CrearOpcionesConfiguradas()),
                NullLogger<ComprobanteSunatService>.Instance);

            var res = await service.EnviarPedidoAsync(77);

            Assert.True(res.Exito);
            Assert.False(res.EsReintentable);
            Assert.Equal("EMITIDO", res.EstadoFinalCodigo);
            Assert.Equal("0", res.CodigoCdr);
            Assert.Equal(1, repo.LlamadasReserva);
            Assert.Equal(1, sunat.Llamadas);
            Assert.NotNull(repo.UltimoTokenReserva);
            Assert.Equal(repo.UltimoTokenReserva, repo.UltimoTokenPersistencia);
            Assert.Equal("EMITIDO", repo.UltimoEstadoGuardado);
            Assert.Equal("0", repo.UltimoCodigoGuardado);
            Assert.Equal("La Boleta fue aceptada", repo.UltimoMensajeGuardado);
        }

        [Fact]
        public async Task EnviarPedidoAsync_SunatRechaza_DebePersistirRechazado()
        {
            var repo = new FakeRepository(CrearVenta());
            var sunat = new FakeSunatClient(new SunatEnvioResultado(TipoResultadoSunat.Rechazado, "2017", "RUC receptor invalido"));
            var service = new ComprobanteSunatService(
                repo,
                sunat,
                Options.Create(CrearOpcionesConfiguradas()),
                NullLogger<ComprobanteSunatService>.Instance);

            var res = await service.EnviarPedidoAsync(77);

            Assert.False(res.Exito);
            Assert.False(res.EsReintentable);
            Assert.Equal("RECHAZADO", res.EstadoFinalCodigo);
            Assert.Equal("2017", res.CodigoCdr);
            Assert.Equal("RECHAZADO", repo.UltimoEstadoGuardado);
            Assert.Equal("2017", repo.UltimoCodigoGuardado);
        }

        [Fact]
        public async Task EnviarPedidoAsync_ErrorTransitorio_DebeConservarPendienteYMarcarReintentable()
        {
            var repo = new FakeRepository(CrearVenta());
            var sunat = new FakeSunatClient(new SunatEnvioResultado(TipoResultadoSunat.ErrorTransitorio, "HTTP-503", "Servicio no disponible"));
            var service = new ComprobanteSunatService(
                repo,
                sunat,
                Options.Create(CrearOpcionesConfiguradas()),
                NullLogger<ComprobanteSunatService>.Instance);

            var res = await service.EnviarPedidoAsync(77);

            Assert.False(res.Exito);
            Assert.True(res.EsReintentable);
            Assert.Equal("PENDIENTE", res.EstadoFinalCodigo);
            Assert.Equal("HTTP-503", res.CodigoCdr);
            Assert.Equal("PENDIENTE", repo.UltimoEstadoGuardado);
            Assert.Equal("HTTP-503", repo.UltimoCodigoGuardado);
        }

        [Fact]
        public async Task EnviarPedidoAsync_ConcurrenciaEstadoNoPendienteEnBd_DebeInformarSinExito()
        {
            var repo = new FakeRepository(CrearVenta(), resultadoPersistencia: ResultadoOperacionComprobante.EstadoNoPendiente);
            var sunat = new FakeSunatClient(new SunatEnvioResultado(TipoResultadoSunat.Aceptado, "0", "Aceptada"));
            var service = new ComprobanteSunatService(
                repo,
                sunat,
                Options.Create(CrearOpcionesConfiguradas()),
                NullLogger<ComprobanteSunatService>.Instance);

            var res = await service.EnviarPedidoAsync(77);

            Assert.False(res.Exito);
            Assert.Contains("ya fue procesado", res.MensajeUsuario, StringComparison.OrdinalIgnoreCase);
        }

        private sealed class FakeRepository : IComprobanteSunatRepository
        {
            private readonly VentaRegistradaDto? _venta;
            private readonly ResultadoOperacionComprobante _resultadoReserva;
            private readonly ResultadoOperacionComprobante _resultadoPersistencia;

            public int LlamadasLectura { get; private set; }
            public int LlamadasReserva { get; private set; }
            public int LlamadasPersistencia { get; private set; }
            public Guid? UltimoTokenReserva { get; private set; }
            public Guid? UltimoTokenPersistencia { get; private set; }
            public string? UltimoEstadoGuardado { get; private set; }
            public string? UltimoCodigoGuardado { get; private set; }
            public string? UltimoMensajeGuardado { get; private set; }

            public FakeRepository(
                VentaRegistradaDto? venta,
                ResultadoOperacionComprobante resultadoReserva = ResultadoOperacionComprobante.Exito,
                ResultadoOperacionComprobante resultadoPersistencia = ResultadoOperacionComprobante.Exito)
            {
                _venta = venta;
                _resultadoReserva = resultadoReserva;
                _resultadoPersistencia = resultadoPersistencia;
            }

            public Task<VentaRegistradaDto?> ObtenerVentaPorPedidoIdAsync(int pedidoId)
            {
                LlamadasLectura++;
                return Task.FromResult(_venta);
            }

            public Task<ResultadoOperacionComprobante> ReservarEnvioSunatAsync(
                int comprobanteId,
                Guid envioToken,
                int minutosExpiracion = 2)
            {
                LlamadasReserva++;
                UltimoTokenReserva = envioToken;
                return Task.FromResult(_resultadoReserva);
            }

            public Task<ResultadoOperacionComprobante> RegistrarResultadoSunatAsync(
                int comprobanteId,
                string nuevoEstadoCodigo,
                string? sunatCodigoCdr,
                string? sunatMensaje,
                Guid? envioToken = null)
            {
                LlamadasPersistencia++;
                UltimoTokenPersistencia = envioToken;
                UltimoEstadoGuardado = nuevoEstadoCodigo;
                UltimoCodigoGuardado = sunatCodigoCdr;
                UltimoMensajeGuardado = sunatMensaje;
                return Task.FromResult(_resultadoPersistencia);
            }
        }

        private sealed class FakeSunatClient : ISunatClient
        {
            private readonly SunatEnvioResultado _resultado;
            public int Llamadas { get; private set; }

            public FakeSunatClient(SunatEnvioResultado resultado)
            {
                _resultado = resultado;
            }

            public Task<SunatEnvioResultado> EnviarComprobanteAsync(VentaRegistradaDto venta, CancellationToken ct = default)
            {
                Llamadas++;
                return Task.FromResult(_resultado);
            }
        }
    }
}
