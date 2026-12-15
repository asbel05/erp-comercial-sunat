using Microsoft.Extensions.Options;
using MiniVentas.Dtos.Ventas;
using MiniVentas.Integrations.Sunat;
using System.Globalization;
using System.Xml.Linq;

namespace MiniVentas.Tests.Unitarios
{
    public class UblInvoiceXmlBuilderTests
    {
        private static readonly XNamespace NsInvoice = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
        private static readonly XNamespace NsCac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
        private static readonly XNamespace NsCbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";

        private static UblInvoiceXmlBuilder CrearBuilder() =>
            new(Options.Create(new SunatOptions
            {
                RucEmisor = "20000000001",
                RazonSocialEmisor = "MINIVENTAS DEMO S.A.C.",
                UbigeoEmisor = "150101"
            }));

        [Theory]
        [InlineData("BOLETA", "B002", 15, "20000000001-03-B002-00000015")]
        [InlineData("FACTURA", "F001", 3, "20000000001-01-F001-00000003")]
        public void ConstruirNombreBaseArchivo_DebeUsarRucTipoYCorrelativo8Digitos(
            string tipo,
            string serie,
            int correlativo,
            string esperado)
        {
            var builder = CrearBuilder();
            var venta = new VentaRegistradaDto
            {
                TipoComprobante = tipo,
                Serie = serie,
                Correlativo = correlativo
            };

            Assert.Equal(esperado, builder.ConstruirNombreBaseArchivo(venta));
        }

        [Fact]
        public void ConstruirXml_BoletaClientesVarios_DebeConvertirHoraLimaUsarUnidadesRealesYOmitirPaymentTerms()
        {
            var builder = CrearBuilder();
            var venta = new VentaRegistradaDto
            {
                PedidoId = 42,
                TipoComprobante = "BOLETA",
                Serie = "B001",
                Correlativo = 7,
                RegistradoEnUtc = new DateTime(2026, 12, 15, 2, 30, 0, DateTimeKind.Utc),
                Moneda = "PEN",
                Subtotal = 70.00m,
                Igv = 12.60m,
                Total = 82.60m,
                ReceptorTipoDoc = "0",
                ReceptorNumeroDoc = "00000000",
                ReceptorNombre = "CLIENTES VARIOS",
                Detalles =
                [
                    new VentaRegistradaDetalleDto
                    {
                        Sku = "POL-BAS-NG-M",
                        Descripcion = "Polo Basico Negro M",
                        UnidadMedida = "NIU",
                        TipoAfectacionIgv = "10",
                        Cantidad = 1m,
                        PrecioUnitario = 59.00m,
                        Importe = 59.00m
                    },
                    new VentaRegistradaDetalleDto
                    {
                        Sku = "SRV-EMP-REG",
                        Descripcion = "Servicio Empaque Regalo",
                        UnidadMedida = "ZZ",
                        TipoAfectacionIgv = "10",
                        Cantidad = 1m,
                        PrecioUnitario = 23.60m,
                        Importe = 23.60m
                    }
                ]
            };

            var doc = builder.ConstruirXml(venta);
            var root = doc.Root!;

            Assert.Equal(NsInvoice + "Invoice", root.Name);
            Assert.Equal("2.1", root.Element(NsCbc + "UBLVersionID")?.Value);
            Assert.Equal("B001-00000007", root.Element(NsCbc + "ID")?.Value);
            Assert.Equal("2026-12-14", root.Element(NsCbc + "IssueDate")?.Value);
            Assert.Equal("21:30:00", root.Element(NsCbc + "IssueTime")?.Value);
            Assert.Equal("03", root.Element(NsCbc + "InvoiceTypeCode")?.Value);
            Assert.Null(root.Element(NsCac + "PaymentTerms"));

            var clienteId = root
                .Element(NsCac + "AccountingCustomerParty")!
                .Element(NsCac + "Party")!
                .Element(NsCac + "PartyIdentification")!
                .Element(NsCbc + "ID")!;
            Assert.Equal("0", clienteId.Attribute("schemeID")?.Value);
            Assert.Equal("00000000", clienteId.Value);

            var lineas = root.Elements(NsCac + "InvoiceLine").ToList();
            Assert.Equal(2, lineas.Count);
            Assert.Equal("NIU", lineas[0].Element(NsCbc + "InvoicedQuantity")?.Attribute("unitCode")?.Value);
            Assert.Equal("50.00", lineas[0].Element(NsCbc + "LineExtensionAmount")?.Value);
            Assert.Equal("59.00", lineas[0].Element(NsCac + "PricingReference")!.Descendants(NsCbc + "PriceAmount").First().Value);
            Assert.Equal("50.00", lineas[0].Element(NsCac + "Price")!.Element(NsCbc + "PriceAmount")?.Value);
            Assert.Equal("POL-BAS-NG-M", lineas[0].Element(NsCac + "Item")!.Element(NsCac + "SellersItemIdentification")!.Element(NsCbc + "ID")?.Value);

            Assert.Equal("ZZ", lineas[1].Element(NsCbc + "InvoicedQuantity")?.Attribute("unitCode")?.Value);
            Assert.Equal("20.00", lineas[1].Element(NsCbc + "LineExtensionAmount")?.Value);
        }

        [Fact]
        public void ConstruirXml_FacturaConRuc_DebeIncluirPaymentTermsContadoYTipo01()
        {
            var builder = CrearBuilder();
            var venta = new VentaRegistradaDto
            {
                PedidoId = 99,
                TipoComprobante = "FACTURA",
                Serie = "F002",
                Correlativo = 123,
                RegistradoEnUtc = new DateTime(2026, 12, 14, 18, 0, 0, DateTimeKind.Utc),
                Moneda = "PEN",
                Subtotal = 100.00m,
                Igv = 18.00m,
                Total = 118.00m,
                ReceptorTipoDoc = "6",
                ReceptorNumeroDoc = "20555666777",
                ReceptorNombre = "EMPRESA CLIENTE S.A.C.",
                Detalles =
                [
                    new VentaRegistradaDetalleDto
                    {
                        Sku = "PCK-MED-03",
                        Descripcion = "Pack Medias x3",
                        UnidadMedida = "BX",
                        TipoAfectacionIgv = "10",
                        Cantidad = 2m,
                        PrecioUnitario = 59.00m,
                        Importe = 118.00m
                    }
                ]
            };

            var doc = builder.ConstruirXml(venta);
            var root = doc.Root!;

            Assert.Equal("01", root.Element(NsCbc + "InvoiceTypeCode")?.Value);
            Assert.Equal("F002-00000123", root.Element(NsCbc + "ID")?.Value);

            var paymentTerms = root.Element(NsCac + "PaymentTerms");
            Assert.NotNull(paymentTerms);
            Assert.Equal("FormaPago", paymentTerms.Element(NsCbc + "ID")?.Value);
            Assert.Equal("Contado", paymentTerms.Element(NsCbc + "PaymentMeansID")?.Value);

            var clienteId = root
                .Element(NsCac + "AccountingCustomerParty")!
                .Descendants(NsCbc + "ID")
                .First();
            Assert.Equal("6", clienteId.Attribute("schemeID")?.Value);
            Assert.Equal("20555666777", clienteId.Value);

            var linea = root.Element(NsCac + "InvoiceLine")!;
            Assert.Equal("BX", linea.Element(NsCbc + "InvoicedQuantity")?.Attribute("unitCode")?.Value);
            Assert.Equal("2", linea.Element(NsCbc + "InvoicedQuantity")?.Value);
        }

        [Fact]
        public void ConstruirXml_VariasLineasConRedondeoIgv_DebeCuadrarExactoConCabecera()
        {
            var builder = CrearBuilder();
            var venta = new VentaRegistradaDto
            {
                PedidoId = 105,
                TipoComprobante = "BOLETA",
                Serie = "B001",
                Correlativo = 88,
                RegistradoEnUtc = new DateTime(2026, 12, 14, 15, 0, 0, DateTimeKind.Utc),
                Moneda = "PEN",
                Subtotal = 25.42m,
                Igv = 4.58m,
                Total = 30.00m,
                ReceptorTipoDoc = "0",
                ReceptorNumeroDoc = "00000000",
                ReceptorNombre = "CLIENTES VARIOS",
                Detalles =
                [
                    new VentaRegistradaDetalleDto { Sku = "A1", Descripcion = "Item 1", UnidadMedida = "NIU", TipoAfectacionIgv = "10", Cantidad = 1m, PrecioUnitario = 10.00m, Importe = 10.00m },
                    new VentaRegistradaDetalleDto { Sku = "A2", Descripcion = "Item 2", UnidadMedida = "NIU", TipoAfectacionIgv = "10", Cantidad = 1m, PrecioUnitario = 10.00m, Importe = 10.00m },
                    new VentaRegistradaDetalleDto { Sku = "A3", Descripcion = "Item 3", UnidadMedida = "NIU", TipoAfectacionIgv = "10", Cantidad = 1m, PrecioUnitario = 10.00m, Importe = 10.00m }
                ]
            };

            var doc = builder.ConstruirXml(venta);
            var root = doc.Root!;

            var lineas = root.Elements(NsCac + "InvoiceLine").ToList();
            var sumaBase = lineas.Sum(l => decimal.Parse(l.Element(NsCbc + "LineExtensionAmount")!.Value, CultureInfo.InvariantCulture));
            var sumaIgv = lineas.Sum(l => decimal.Parse(l.Element(NsCac + "TaxTotal")!.Element(NsCbc + "TaxAmount")!.Value, CultureInfo.InvariantCulture));

            Assert.Equal(25.42m, sumaBase);
            Assert.Equal(4.58m, sumaIgv);
            Assert.Equal("25.42", root.Element(NsCac + "LegalMonetaryTotal")!.Element(NsCbc + "LineExtensionAmount")?.Value);
            Assert.Equal("4.58", root.Element(NsCac + "TaxTotal")!.Element(NsCbc + "TaxAmount")?.Value);
            Assert.Equal("30.00", root.Element(NsCac + "LegalMonetaryTotal")!.Element(NsCbc + "PayableAmount")?.Value);
        }

        [Fact]
        public void ConstruirXml_SoloExoneradoOInafecto_DebeEmitirIgvCeroYTributoCorrespondiente()
        {
            var builder = CrearBuilder();

            var ventaExo = new VentaRegistradaDto
            {
                PedidoId = 110,
                TipoComprobante = "BOLETA",
                Serie = "B001",
                Correlativo = 90,
                RegistradoEnUtc = new DateTime(2026, 12, 14, 15, 0, 0, DateTimeKind.Utc),
                Moneda = "PEN",
                Subtotal = 25.00m,
                Igv = 0.00m,
                Total = 25.00m,
                ReceptorTipoDoc = "0",
                ReceptorNumeroDoc = "00000000",
                ReceptorNombre = "CLIENTES VARIOS",
                Detalles =
                [
                    new VentaRegistradaDetalleDto
                    {
                        Sku = "LIB-01",
                        Descripcion = "Libro Exonerado",
                        UnidadMedida = "NIU",
                        TipoAfectacionIgv = "20",
                        Cantidad = 1m,
                        PrecioUnitario = 25.00m,
                        Importe = 25.00m
                    }
                ]
            };

            var rootExo = builder.ConstruirXml(ventaExo).Root!;
            Assert.Equal("0.00", rootExo.Element(NsCac + "TaxTotal")!.Element(NsCbc + "TaxAmount")?.Value);
            var subtotalesExo = rootExo.Element(NsCac + "TaxTotal")!.Elements(NsCac + "TaxSubtotal").ToList();
            Assert.Single(subtotalesExo);
            Assert.Equal("9997", subtotalesExo[0].Descendants(NsCbc + "ID").First().Value);
            Assert.Equal("25.00", subtotalesExo[0].Element(NsCbc + "TaxableAmount")?.Value);
            Assert.Equal("25.00", rootExo.Element(NsCac + "LegalMonetaryTotal")!.Element(NsCbc + "LineExtensionAmount")?.Value);
            Assert.Equal("25.00", rootExo.Element(NsCac + "LegalMonetaryTotal")!.Element(NsCbc + "PayableAmount")?.Value);

            var ventaIna = new VentaRegistradaDto
            {
                PedidoId = 111,
                TipoComprobante = "BOLETA",
                Serie = "B001",
                Correlativo = 91,
                RegistradoEnUtc = new DateTime(2026, 12, 14, 15, 5, 0, DateTimeKind.Utc),
                Moneda = "PEN",
                Subtotal = 16.00m,
                Igv = 0.00m,
                Total = 16.00m,
                ReceptorTipoDoc = "0",
                ReceptorNumeroDoc = "00000000",
                ReceptorNombre = "CLIENTES VARIOS",
                Detalles =
                [
                    new VentaRegistradaDetalleDto
                    {
                        Sku = "INA-01",
                        Descripcion = "Servicio Inafecto",
                        UnidadMedida = "ZZ",
                        TipoAfectacionIgv = "30",
                        Cantidad = 1m,
                        PrecioUnitario = 16.00m,
                        Importe = 16.00m
                    }
                ]
            };

            var rootIna = builder.ConstruirXml(ventaIna).Root!;
            Assert.Equal("0.00", rootIna.Element(NsCac + "TaxTotal")!.Element(NsCbc + "TaxAmount")?.Value);
            var subtotalesIna = rootIna.Element(NsCac + "TaxTotal")!.Elements(NsCac + "TaxSubtotal").ToList();
            Assert.Single(subtotalesIna);
            Assert.Equal("9998", subtotalesIna[0].Descendants(NsCbc + "ID").First().Value);
            Assert.Equal("16.00", subtotalesIna[0].Element(NsCbc + "TaxableAmount")?.Value);
        }

        [Fact]
        public void ConstruirXml_MixtoGravadoExoneradoInafectoConRedondeo_DebeReconciliarGravadasYGenerarTresTaxSubtotals()
        {
            var builder = CrearBuilder();
            var venta = new VentaRegistradaDto
            {
                PedidoId = 112,
                TipoComprobante = "BOLETA",
                Serie = "B001",
                Correlativo = 92,
                RegistradoEnUtc = new DateTime(2026, 12, 14, 16, 0, 0, DateTimeKind.Utc),
                Moneda = "PEN",
                Subtotal = 66.42m,
                Igv = 4.58m,
                Total = 71.00m,
                ReceptorTipoDoc = "0",
                ReceptorNumeroDoc = "00000000",
                ReceptorNombre = "CLIENTES VARIOS",
                Detalles =
                [
                    new VentaRegistradaDetalleDto { Sku = "G1", Descripcion = "Gravado 1", UnidadMedida = "NIU", TipoAfectacionIgv = "10", Cantidad = 1m, PrecioUnitario = 10.00m, Importe = 10.00m },
                    new VentaRegistradaDetalleDto { Sku = "G2", Descripcion = "Gravado 2", UnidadMedida = "NIU", TipoAfectacionIgv = "10", Cantidad = 1m, PrecioUnitario = 10.00m, Importe = 10.00m },
                    new VentaRegistradaDetalleDto { Sku = "G3", Descripcion = "Gravado 3", UnidadMedida = "NIU", TipoAfectacionIgv = "10", Cantidad = 1m, PrecioUnitario = 10.00m, Importe = 10.00m },
                    new VentaRegistradaDetalleDto { Sku = "E1", Descripcion = "Libro Exonerado", UnidadMedida = "NIU", TipoAfectacionIgv = "20", Cantidad = 1m, PrecioUnitario = 25.00m, Importe = 25.00m },
                    new VentaRegistradaDetalleDto { Sku = "I1", Descripcion = "Inafecto 1", UnidadMedida = "ZZ", TipoAfectacionIgv = "30", Cantidad = 1m, PrecioUnitario = 16.00m, Importe = 16.00m }
                ]
            };

            var root = builder.ConstruirXml(venta).Root!;

            var subtotales = root.Element(NsCac + "TaxTotal")!.Elements(NsCac + "TaxSubtotal").ToList();
            Assert.Equal(3, subtotales.Count);
            Assert.Contains(subtotales, s => s.Descendants(NsCbc + "ID").First().Value == "1000" && s.Element(NsCbc + "TaxableAmount")?.Value == "25.42" && s.Element(NsCbc + "TaxAmount")?.Value == "4.58");
            Assert.Contains(subtotales, s => s.Descendants(NsCbc + "ID").First().Value == "9997" && s.Element(NsCbc + "TaxableAmount")?.Value == "25.00" && s.Element(NsCbc + "TaxAmount")?.Value == "0.00");
            Assert.Contains(subtotales, s => s.Descendants(NsCbc + "ID").First().Value == "9998" && s.Element(NsCbc + "TaxableAmount")?.Value == "16.00" && s.Element(NsCbc + "TaxAmount")?.Value == "0.00");

            Assert.Equal("66.42", root.Element(NsCac + "LegalMonetaryTotal")!.Element(NsCbc + "LineExtensionAmount")?.Value);
            Assert.Equal("4.58", root.Element(NsCac + "TaxTotal")!.Element(NsCbc + "TaxAmount")?.Value);
            Assert.Equal("71.00", root.Element(NsCac + "LegalMonetaryTotal")!.Element(NsCbc + "PayableAmount")?.Value);
        }

        [Fact]
        public void ConstruirXml_SinDetallesOTipoInvalido_DebeLanzarExcepcion()
        {
            var builder = CrearBuilder();

            Assert.Throws<InvalidOperationException>(() => builder.ConstruirXml(new VentaRegistradaDto
            {
                PedidoId = 1,
                TipoComprobante = "BOLETA",
                Serie = "B001",
                Correlativo = 1,
                Total = 10m,
                Detalles = []
            }));

            Assert.Throws<ArgumentOutOfRangeException>(() => builder.ConstruirNombreBaseArchivo(new VentaRegistradaDto
            {
                TipoComprobante = "NOTA_CREDITO",
                Serie = "BC01",
                Correlativo = 1
            }));
        }
    }
}
