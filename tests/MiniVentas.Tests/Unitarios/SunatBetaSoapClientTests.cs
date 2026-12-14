using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MiniVentas.Integrations.Sunat;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Xml.Linq;

namespace MiniVentas.Tests.Unitarios
{
    public class SunatBetaSoapClientTests
    {
        [Fact]
        public async Task EnviarComprobanteAsync_RespuestaCdrAceptado_DebeDevolverAceptadoYEnviarSoapValido()
        {
            var (pfxBase64, password, certPublico) = SunatXmlSignerTests.GenerarCertificadoPruebaPfx();
            using (certPublico)
            {
                string? soapEnviado = null;
                string? soapAction = null;

                var cdrZipBase64 = CrearCdrZipBase64("0", "La Boleta numero B001-00000001, ha sido aceptada");
                var respuestaSoap = $"""
                    <soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/">
                      <soap:Body>
                        <br:sendBillResponse xmlns:br="http://service.sunat.gob.pe">
                          <applicationResponse>{cdrZipBase64}</applicationResponse>
                        </br:sendBillResponse>
                      </soap:Body>
                    </soap:Envelope>
                    """;

                var handler = new FakeHttpMessageHandler(async (req, ct) =>
                {
                    soapAction = req.Headers.GetValues("SOAPAction").FirstOrDefault();
                    soapEnviado = await req.Content!.ReadAsStringAsync(ct);
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(respuestaSoap, Encoding.UTF8, "text/xml")
                    };
                });

                var cliente = CrearCliente(handler, pfxBase64, password);
                var resultado = await cliente.EnviarComprobanteAsync(SunatXmlSignerTests.CrearVentaEjemplo());

                Assert.Equal(TipoResultadoSunat.Aceptado, resultado.Tipo);
                Assert.Equal("0", resultado.CodigoCdr);
                Assert.Contains("aceptada", resultado.Mensaje, StringComparison.OrdinalIgnoreCase);

                Assert.Equal("\"urn:sendBill\"", soapAction);
                Assert.NotNull(soapEnviado);

                var soapDoc = XDocument.Parse(soapEnviado);
                Assert.Equal("20000000001MODDATOS", soapDoc.Descendants().First(e => e.Name.LocalName == "Username").Value);
                Assert.Equal("moddatos", soapDoc.Descendants().First(e => e.Name.LocalName == "Password").Value);
                Assert.Equal("20000000001-03-B001-00000001.zip", soapDoc.Descendants().First(e => e.Name.LocalName == "fileName").Value);

                var zipBase64Enviado = soapDoc.Descendants().First(e => e.Name.LocalName == "contentFile").Value;
                using var ms = new MemoryStream(Convert.FromBase64String(zipBase64Enviado));
                using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
                Assert.Single(zip.Entries);
                Assert.Equal("20000000001-03-B001-00000001.xml", zip.Entries[0].FullName);
            }
        }

        [Fact]
        public async Task EnviarComprobanteAsync_CdrRechazadoYSoapFaultClient_DebeDevolverRechazado()
        {
            var (pfxBase64, password, certPublico) = SunatXmlSignerTests.GenerarCertificadoPruebaPfx();
            using (certPublico)
            {
                var faultClientSoap = """
                    <soap-env:Envelope xmlns:soap-env="http://schemas.xmlsoap.org/soap/envelope/">
                      <soap-env:Body>
                        <soap-env:Fault>
                          <faultcode>soap-env:Client.2017</faultcode>
                          <faultstring>El numero de RUC del receptor no existe</faultstring>
                        </soap-env:Fault>
                      </soap-env:Body>
                    </soap-env:Envelope>
                    """;

                var handler = new FakeHttpMessageHandler((_, _) =>
                    Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    {
                        Content = new StringContent(faultClientSoap, Encoding.UTF8, "text/xml")
                    }));

                var cliente = CrearCliente(handler, pfxBase64, password);
                var resultado = await cliente.EnviarComprobanteAsync(SunatXmlSignerTests.CrearVentaEjemplo());

                Assert.Equal(TipoResultadoSunat.Rechazado, resultado.Tipo);
                Assert.Equal("soap-env:Client.2017", resultado.CodigoCdr);
                Assert.Contains("RUC", resultado.Mensaje);
            }
        }

        [Fact]
        public async Task EnviarComprobanteAsync_Error503RedOTimeout_DebeDevolverErrorTransitorio()
        {
            var (pfxBase64, password, certPublico) = SunatXmlSignerTests.GenerarCertificadoPruebaPfx();
            using (certPublico)
            {
                var handler503 = new FakeHttpMessageHandler((_, _) =>
                    Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                    {
                        Content = new StringContent("Service Unavailable", Encoding.UTF8, "text/plain")
                    }));
                var cliente503 = CrearCliente(handler503, pfxBase64, password);
                var res503 = await cliente503.EnviarComprobanteAsync(SunatXmlSignerTests.CrearVentaEjemplo());

                Assert.Equal(TipoResultadoSunat.ErrorTransitorio, res503.Tipo);
                Assert.Equal("HTTP-503", res503.CodigoCdr);

                var handlerRed = new FakeHttpMessageHandler((_, _) =>
                    throw new HttpRequestException("No se pudo resolver e-beta.sunat.gob.pe"));
                var clienteRed = CrearCliente(handlerRed, pfxBase64, password);
                var resRed = await clienteRed.EnviarComprobanteAsync(SunatXmlSignerTests.CrearVentaEjemplo());

                Assert.Equal(TipoResultadoSunat.ErrorTransitorio, resRed.Tipo);
                Assert.Equal("NET-ERR", resRed.CodigoCdr);

                var handlerTimeout = new FakeHttpMessageHandler((_, _) =>
                    throw new TaskCanceledException("Request timed out"));
                var clienteTimeout = CrearCliente(handlerTimeout, pfxBase64, password);
                var resTimeout = await clienteTimeout.EnviarComprobanteAsync(SunatXmlSignerTests.CrearVentaEjemplo());

                Assert.Equal(TipoResultadoSunat.ErrorTransitorio, resTimeout.Tipo);
                Assert.Equal("TIMEOUT", resTimeout.CodigoCdr);
            }
        }

        [Fact]
        public void InterpretarRespuestaSoap_CdrCodigoDistintoDeCero_DebeDevolverRechazado()
        {
            var cdrZipBase64 = CrearCdrZipBase64("2325", "El certificado usado no esta autorizado");
            var soap = $"""
                <soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/">
                  <soap:Body>
                    <br:sendBillResponse xmlns:br="http://service.sunat.gob.pe">
                      <applicationResponse>{cdrZipBase64}</applicationResponse>
                    </br:sendBillResponse>
                  </soap:Body>
                </soap:Envelope>
                """;

            var cliente = CrearCliente(new FakeHttpMessageHandler((_, _) => throw new NotImplementedException()), string.Empty, string.Empty);
            var res = cliente.InterpretarRespuestaSoap(soap, 200);

            Assert.Equal(TipoResultadoSunat.Rechazado, res.Tipo);
            Assert.Equal("2325", res.CodigoCdr);
            Assert.Contains("certificado", res.Mensaje, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public async Task EnviarComprobanteAsync_SinCredencialesSol_DebeLanzarInvalidOperationException()
        {
            var options = Options.Create(new SunatOptions
            {
                UsuarioSol = string.Empty,
                ClaveSol = string.Empty
            });
            var cliente = new SunatBetaSoapClient(
                new HttpClient(new FakeHttpMessageHandler((_, _) => throw new NotImplementedException())),
                options,
                new UblInvoiceXmlBuilder(options),
                new SunatXmlSigner(options),
                NullLogger<SunatBetaSoapClient>.Instance);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                cliente.EnviarComprobanteAsync(SunatXmlSignerTests.CrearVentaEjemplo()));
        }

        private static SunatBetaSoapClient CrearCliente(HttpMessageHandler handler, string pfxBase64, string pfxPassword)
        {
            var options = Options.Create(new SunatOptions
            {
                EndpointUrl = "https://e-beta.sunat.gob.pe/ol-ti-itcpfegem-beta/billService",
                RucEmisor = "20000000001",
                RazonSocialEmisor = "MINIVENTAS DEMO S.A.C.",
                UbigeoEmisor = "150101",
                UsuarioSol = "20000000001MODDATOS",
                ClaveSol = "moddatos",
                CertificadoBase64 = pfxBase64,
                CertificadoPassword = pfxPassword
            });

            return new SunatBetaSoapClient(
                new HttpClient(handler),
                options,
                new UblInvoiceXmlBuilder(options),
                new SunatXmlSigner(options),
                NullLogger<SunatBetaSoapClient>.Instance);
        }

        private static string CrearCdrZipBase64(string responseCode, string description)
        {
            var xmlCdr = $"""
                <?xml version="1.0" encoding="UTF-8"?>
                <ar:ApplicationResponse xmlns:ar="urn:oasis:names:specification:ubl:schema:xsd:ApplicationResponse-2"
                                        xmlns:cac="urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2"
                                        xmlns:cbc="urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2">
                  <cac:DocumentResponse>
                    <cac:Response>
                      <cbc:ResponseCode>{responseCode}</cbc:ResponseCode>
                      <cbc:Description>{description}</cbc:Description>
                    </cac:Response>
                  </cac:DocumentResponse>
                </ar:ApplicationResponse>
                """;

            using var ms = new MemoryStream();
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            {
                var entry = zip.CreateEntry("R-20000000001-03-B001-00000001.xml");
                using var sw = new StreamWriter(entry.Open(), new UTF8Encoding(false));
                sw.Write(xmlCdr);
            }

            return Convert.ToBase64String(ms.ToArray());
        }

        private sealed class FakeHttpMessageHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;

            public FakeHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler)
            {
                _handler = handler;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
                _handler(request, cancellationToken);
        }
    }
}
