using Microsoft.Extensions.Options;
using MiniVentas.Dtos.Ventas;
using MiniVentas.Integrations.Sunat;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Xml;

namespace MiniVentas.Tests.Unitarios
{
    public class SunatXmlSignerTests
    {
        [Fact]
        public void FirmarXml_ConCertificadoPfxEnMemoria_DebeGenerarFirmaXmlDsigValidaEnExtensionContent()
        {
            var (pfxBase64, password, certificadoPublico) = GenerarCertificadoPruebaPfx();
            using (certificadoPublico)
            {
                var options = Options.Create(new SunatOptions
                {
                    RucEmisor = "20000000001",
                    RazonSocialEmisor = "MINIVENTAS DEMO S.A.C.",
                    UbigeoEmisor = "150101",
                    CertificadoBase64 = pfxBase64,
                    CertificadoPassword = password
                });

                var builder = new UblInvoiceXmlBuilder(options);
                var signer = new SunatXmlSigner(options);

                var xmlSinFirma = builder.ConstruirXml(CrearVentaEjemplo());
                var xmlFirmadoBytes = signer.FirmarXml(xmlSinFirma);

                Assert.False(
                    xmlFirmadoBytes.Length >= 3 && xmlFirmadoBytes[0] == 0xEF && xmlFirmadoBytes[1] == 0xBB && xmlFirmadoBytes[2] == 0xBF,
                    "El XML firmado no debe contener BOM UTF-8.");

                var xmlDoc = new XmlDocument { PreserveWhitespace = true };
                using (var ms = new MemoryStream(xmlFirmadoBytes))
                {
                    xmlDoc.Load(ms);
                }

                var nsManager = new XmlNamespaceManager(xmlDoc.NameTable);
                nsManager.AddNamespace("ext", "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2");
                nsManager.AddNamespace("ds", SignedXml.XmlDsigNamespaceUrl);

                var signatureNode = xmlDoc.SelectSingleNode("//ext:ExtensionContent/ds:Signature", nsManager) as XmlElement;
                Assert.NotNull(signatureNode);
                Assert.Equal("SignSUNAT", signatureNode.GetAttribute("Id"));

                var verificador = new SignedXml(xmlDoc);
                verificador.LoadXml(signatureNode);
                Assert.True(verificador.CheckSignature(certificadoPublico, verifySignatureOnly: true));
            }
        }

        [Fact]
        public void FirmarXml_SinCertificadoConfigurado_DebeLanzarInvalidOperationException()
        {
            var options = Options.Create(new SunatOptions());
            var builder = new UblInvoiceXmlBuilder(options);
            var signer = new SunatXmlSigner(options);

            var xml = builder.ConstruirXml(CrearVentaEjemplo());

            Assert.Throws<InvalidOperationException>(() => signer.FirmarXml(xml));
        }

        internal static (string PfxBase64, string Password, X509Certificate2 CertPublico) GenerarCertificadoPruebaPfx()
        {
            const string password = "test-sunat-password";
            using var rsa = RSA.Create(2048);
            var req = new CertificateRequest(
                "CN=MINIVENTAS DEMO TEST, O=MINIVENTAS, C=PE",
                rsa,
                HashAlgorithmName.SHA256,
                RSASignaturePadding.Pkcs1);

            using var cert = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
            var pfxBytes = cert.Export(X509ContentType.Pfx, password);
            var certPublico = X509CertificateLoader.LoadCertificate(cert.Export(X509ContentType.Cert));

            return (Convert.ToBase64String(pfxBytes), password, certPublico);
        }

        internal static VentaRegistradaDto CrearVentaEjemplo() => new()
        {
            PedidoId = 10,
            TipoComprobante = "BOLETA",
            Serie = "B001",
            Correlativo = 1,
            RegistradoEnUtc = new DateTime(2026, 12, 14, 16, 0, 0, DateTimeKind.Utc),
            Moneda = "PEN",
            Subtotal = 50.00m,
            Igv = 9.00m,
            Total = 59.00m,
            ReceptorTipoDoc = "0",
            ReceptorNumeroDoc = "00000000",
            ReceptorNombre = "CLIENTES VARIOS",
            Detalles =
            [
                new VentaRegistradaDetalleDto
                {
                    Sku = "POL-BAS-01",
                    Descripcion = "Polo Basico Algodon",
                    UnidadMedida = "NIU",
                    TipoAfectacionIgv = "10",
                    Cantidad = 1m,
                    PrecioUnitario = 59.00m,
                    Importe = 59.00m
                }
            ]
        };
    }
}
