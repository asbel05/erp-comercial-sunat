using Microsoft.Extensions.Options;
using MiniVentas.Dtos.Ventas;
using System.Globalization;
using System.Xml.Linq;

namespace MiniVentas.Integrations.Sunat
{
    public class UblInvoiceXmlBuilder
    {
        private static readonly XNamespace NsInvoice = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";
        private static readonly XNamespace NsCac = "urn:oasis:names:specification:ubl:schema:xsd:CommonAggregateComponents-2";
        private static readonly XNamespace NsCbc = "urn:oasis:names:specification:ubl:schema:xsd:CommonBasicComponents-2";
        private static readonly XNamespace NsExt = "urn:oasis:names:specification:ubl:schema:xsd:CommonExtensionComponents-2";
        private static readonly XNamespace NsDs = "http://www.w3.org/2000/09/xmldsig#";
        private static readonly TimeZoneInfo ZonaLima = ResolverZonaLima();

        private readonly SunatOptions _options;

        public UblInvoiceXmlBuilder(IOptions<SunatOptions> options)
        {
            _options = options.Value;
        }

        public string ConstruirNombreBaseArchivo(VentaRegistradaDto venta)
        {
            ArgumentNullException.ThrowIfNull(venta);
            var tipoCodigo = ObtenerCodigoTipo(venta.TipoComprobante);
            return $"{_options.RucEmisor}-{tipoCodigo}-{venta.NumeroComprobante}";
        }

        public XDocument ConstruirXml(VentaRegistradaDto venta)
        {
            ArgumentNullException.ThrowIfNull(venta);

            if (venta.Detalles.Count == 0)
                throw new InvalidOperationException($"El pedido {venta.PedidoId} no tiene líneas de detalle para generar XML UBL.");

            if (venta.Total <= 0)
                throw new InvalidOperationException($"El pedido {venta.PedidoId} debe tener un total mayor a cero.");

            var tipoCodigo = ObtenerCodigoTipo(venta.TipoComprobante);
            var moneda = string.IsNullOrWhiteSpace(venta.Moneda) ? "PEN" : venta.Moneda.Trim().ToUpperInvariant();
            var fechaLima = ConvertirAHoraLima(venta.RegistradoEnUtc);
            var lineasCalculadas = CalcularLineas(venta);

            var totalGravado = lineasCalculadas
                .Where(l => l.TipoAfectacionIgv == "10")
                .Sum(l => l.ValorVenta);
            var totalExonerado = lineasCalculadas
                .Where(l => l.TipoAfectacionIgv == "20")
                .Sum(l => l.ValorVenta);
            var totalInafecto = lineasCalculadas
                .Where(l => l.TipoAfectacionIgv == "30")
                .Sum(l => l.ValorVenta);
            var totalIgv = lineasCalculadas.Sum(l => l.Igv);
            var totalLineExtension = totalGravado + totalExonerado + totalInafecto;
            var totalPagar = totalLineExtension + totalIgv;

            var invoice = new XElement(NsInvoice + "Invoice",
                new XAttribute(XNamespace.Xmlns + "cac", NsCac),
                new XAttribute(XNamespace.Xmlns + "cbc", NsCbc),
                new XAttribute(XNamespace.Xmlns + "ext", NsExt),
                new XAttribute(XNamespace.Xmlns + "ds", NsDs),
                new XElement(NsExt + "UBLExtensions",
                    new XElement(NsExt + "UBLExtension",
                        new XElement(NsExt + "ExtensionContent"))),
                new XElement(NsCbc + "UBLVersionID", "2.1"),
                new XElement(NsCbc + "CustomizationID", "2.0"),
                new XElement(NsCbc + "ID", venta.NumeroComprobante),
                new XElement(NsCbc + "IssueDate", fechaLima.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                new XElement(NsCbc + "IssueTime", fechaLima.ToString("HH:mm:ss", CultureInfo.InvariantCulture)),
                new XElement(NsCbc + "InvoiceTypeCode",
                    new XAttribute("listID", "0101"),
                    new XAttribute("listAgencyName", "PE:SUNAT"),
                    new XAttribute("listName", "Tipo de Documento"),
                    new XAttribute("listURI", "urn:pe:gob:sunat:cpe:see:gem:catalogos:catalogo01"),
                    tipoCodigo),
                new XElement(NsCbc + "DocumentCurrencyCode",
                    new XAttribute("listID", "ISO 4217 Alpha"),
                    new XAttribute("listName", "Currency"),
                    new XAttribute("listAgencyName", "United Nations Economic Commission for Europe"),
                    moneda),
                new XElement(NsCac + "Signature",
                    new XElement(NsCbc + "ID", "SignSUNAT"),
                    new XElement(NsCac + "SignatoryParty",
                        new XElement(NsCac + "PartyIdentification",
                            new XElement(NsCbc + "ID", _options.RucEmisor)),
                        new XElement(NsCac + "PartyName",
                            new XElement(NsCbc + "Name", _options.RazonSocialEmisor))),
                    new XElement(NsCac + "DigitalSignatureAttachment",
                        new XElement(NsCac + "ExternalReference",
                            new XElement(NsCbc + "URI", "#SignSUNAT")))),
                new XElement(NsCac + "AccountingSupplierParty",
                    new XElement(NsCac + "Party",
                        new XElement(NsCac + "PartyIdentification",
                            new XElement(NsCbc + "ID",
                                new XAttribute("schemeID", "6"),
                                new XAttribute("schemeName", "Documento de Identidad"),
                                new XAttribute("schemeAgencyName", "PE:SUNAT"),
                                new XAttribute("schemeURI", "urn:pe:gob:sunat:cpe:see:gem:catalogos:catalogo06"),
                                _options.RucEmisor)),
                        new XElement(NsCac + "PartyName",
                            new XElement(NsCbc + "Name", _options.RazonSocialEmisor)),
                        new XElement(NsCac + "PartyLegalEntity",
                            new XElement(NsCbc + "RegistrationName", _options.RazonSocialEmisor),
                            new XElement(NsCac + "RegistrationAddress",
                                new XElement(NsCbc + "ID", _options.UbigeoEmisor),
                                new XElement(NsCbc + "AddressTypeCode", "0000"))))),
                new XElement(NsCac + "AccountingCustomerParty",
                    new XElement(NsCac + "Party",
                        new XElement(NsCac + "PartyIdentification",
                            new XElement(NsCbc + "ID",
                                new XAttribute("schemeID", venta.ReceptorTipoDoc.Trim()),
                                new XAttribute("schemeName", "Documento de Identidad"),
                                new XAttribute("schemeAgencyName", "PE:SUNAT"),
                                new XAttribute("schemeURI", "urn:pe:gob:sunat:cpe:see:gem:catalogos:catalogo06"),
                                venta.ReceptorNumeroDoc.Trim())),
                        new XElement(NsCac + "PartyLegalEntity",
                            new XElement(NsCbc + "RegistrationName", venta.ReceptorNombre.Trim()))))
            );

            if (string.Equals(tipoCodigo, "01", StringComparison.Ordinal))
            {
                invoice.Add(new XElement(NsCac + "PaymentTerms",
                    new XElement(NsCbc + "ID", "FormaPago"),
                    new XElement(NsCbc + "PaymentMeansID", "Contado")));
            }

            var taxTotal = new XElement(NsCac + "TaxTotal",
                new XElement(NsCbc + "TaxAmount",
                    new XAttribute("currencyID", moneda),
                    FormatearMonto(totalIgv)));

            if (totalGravado > 0 || (totalExonerado == 0 && totalInafecto == 0))
            {
                taxTotal.Add(CrearTaxSubtotalCabecera(moneda, totalGravado, totalIgv, "1000", "IGV", "VAT"));
            }

            if (totalExonerado > 0)
            {
                taxTotal.Add(CrearTaxSubtotalCabecera(moneda, totalExonerado, 0m, "9997", "EXO", "VAT"));
            }

            if (totalInafecto > 0)
            {
                taxTotal.Add(CrearTaxSubtotalCabecera(moneda, totalInafecto, 0m, "9998", "INA", "FRE"));
            }

            invoice.Add(
                taxTotal,
                new XElement(NsCac + "LegalMonetaryTotal",
                    new XElement(NsCbc + "LineExtensionAmount",
                        new XAttribute("currencyID", moneda),
                        FormatearMonto(totalLineExtension)),
                    new XElement(NsCbc + "TaxInclusiveAmount",
                        new XAttribute("currencyID", moneda),
                        FormatearMonto(totalPagar)),
                    new XElement(NsCbc + "PayableAmount",
                        new XAttribute("currencyID", moneda),
                        FormatearMonto(totalPagar)))
            );

            var numeroLinea = 1;
            foreach (var linea in lineasCalculadas)
            {
                var (tributoId, tributoNombre, tributoCodigo, porcentaje) = ObtenerMetadatosTributo(linea.TipoAfectacionIgv);

                var itemElement = new XElement(NsCac + "Item",
                    new XElement(NsCbc + "Description", linea.Descripcion));

                if (!string.IsNullOrWhiteSpace(linea.Sku))
                {
                    itemElement.Add(new XElement(NsCac + "SellersItemIdentification",
                        new XElement(NsCbc + "ID", linea.Sku)));
                }

                invoice.Add(new XElement(NsCac + "InvoiceLine",
                    new XElement(NsCbc + "ID", numeroLinea++),
                    new XElement(NsCbc + "InvoicedQuantity",
                        new XAttribute("unitCode", linea.UnidadMedida),
                        new XAttribute("unitCodeListID", "UN/ECE rec 20"),
                        new XAttribute("unitCodeListAgencyName", "United Nations Economic Commission for Europe"),
                        linea.Cantidad.ToString("0.###", CultureInfo.InvariantCulture)),
                    new XElement(NsCbc + "LineExtensionAmount",
                        new XAttribute("currencyID", moneda),
                        FormatearMonto(linea.ValorVenta)),
                    new XElement(NsCac + "PricingReference",
                        new XElement(NsCac + "AlternativeConditionPrice",
                            new XElement(NsCbc + "PriceAmount",
                                new XAttribute("currencyID", moneda),
                                FormatearMonto(linea.PrecioUnitarioConIgv)),
                            new XElement(NsCbc + "PriceTypeCode",
                                new XAttribute("listName", "Tipo de Precio"),
                                new XAttribute("listAgencyName", "PE:SUNAT"),
                                new XAttribute("listURI", "urn:pe:gob:sunat:cpe:see:gem:catalogos:catalogo16"),
                                "01"))),
                    new XElement(NsCac + "TaxTotal",
                        new XElement(NsCbc + "TaxAmount",
                            new XAttribute("currencyID", moneda),
                            FormatearMonto(linea.Igv)),
                        new XElement(NsCac + "TaxSubtotal",
                            new XElement(NsCbc + "TaxableAmount",
                                new XAttribute("currencyID", moneda),
                                FormatearMonto(linea.ValorVenta)),
                            new XElement(NsCbc + "TaxAmount",
                                new XAttribute("currencyID", moneda),
                                FormatearMonto(linea.Igv)),
                            new XElement(NsCac + "TaxCategory",
                                new XElement(NsCbc + "Percent", porcentaje),
                                new XElement(NsCbc + "TaxExemptionReasonCode",
                                    new XAttribute("listAgencyName", "PE:SUNAT"),
                                    new XAttribute("listName", "Afectacion del IGV"),
                                    new XAttribute("listURI", "urn:pe:gob:sunat:cpe:see:gem:catalogos:catalogo07"),
                                    linea.TipoAfectacionIgv),
                                new XElement(NsCac + "TaxScheme",
                                    new XElement(NsCbc + "ID",
                                        new XAttribute("schemeID", "UN/ECE 5153"),
                                        new XAttribute("schemeAgencyID", "6"),
                                        tributoId),
                                    new XElement(NsCbc + "Name", tributoNombre),
                                    new XElement(NsCbc + "TaxTypeCode", tributoCodigo))))),
                    itemElement,
                    new XElement(NsCac + "Price",
                        new XElement(NsCbc + "PriceAmount",
                            new XAttribute("currencyID", moneda),
                            FormatearPrecioUnitario(linea.ValorUnitarioSinIgv)))));
            }

            return new XDocument(new XDeclaration("1.0", "utf-8", null), invoice);
        }

        private static List<LineaCalculada> CalcularLineas(VentaRegistradaDto venta)
        {
            var lineas = new List<LineaCalculada>(venta.Detalles.Count);

            foreach (var detalle in venta.Detalles)
            {
                if (detalle.Cantidad <= 0)
                    throw new InvalidOperationException($"La cantidad del producto '{detalle.Descripcion}' debe ser mayor a cero.");

                var afectacion = string.IsNullOrWhiteSpace(detalle.TipoAfectacionIgv)
                    ? "10"
                    : detalle.TipoAfectacionIgv.Trim();

                var unidad = string.IsNullOrWhiteSpace(detalle.UnidadMedida)
                    ? "NIU"
                    : detalle.UnidadMedida.Trim().ToUpperInvariant();

                var importeConIgv = detalle.Importe > 0
                    ? Math.Round(detalle.Importe, 2, MidpointRounding.AwayFromZero)
                    : Math.Round(detalle.Cantidad * detalle.PrecioUnitario, 2, MidpointRounding.AwayFromZero);

                decimal valorVenta;
                decimal igvLinea;

                if (afectacion == "10")
                {
                    valorVenta = Math.Round(importeConIgv / 1.18m, 2, MidpointRounding.AwayFromZero);
                    igvLinea = importeConIgv - valorVenta;
                }
                else
                {
                    valorVenta = importeConIgv;
                    igvLinea = 0m;
                }

                var valorUnitarioSinIgv = Math.Round(valorVenta / detalle.Cantidad, 6, MidpointRounding.AwayFromZero);

                lineas.Add(new LineaCalculada
                {
                    Sku = detalle.Sku?.Trim() ?? string.Empty,
                    Descripcion = detalle.Descripcion.Trim(),
                    UnidadMedida = unidad,
                    TipoAfectacionIgv = afectacion,
                    Cantidad = detalle.Cantidad,
                    PrecioUnitarioConIgv = Math.Round(detalle.PrecioUnitario, 2, MidpointRounding.AwayFromZero),
                    ValorUnitarioSinIgv = valorUnitarioSinIgv,
                    ValorVenta = valorVenta,
                    Igv = igvLinea
                });
            }

            var lineasGravadas = lineas.Where(l => l.TipoAfectacionIgv == "10").ToList();
            if (lineasGravadas.Count > 0 && venta.Subtotal > 0)
            {
                var totalNoGravado = lineas
                    .Where(l => l.TipoAfectacionIgv != "10")
                    .Sum(l => l.ValorVenta);
                var baseGravadaEsperada = venta.Subtotal - totalNoGravado;
                var sumaValorVentaGravado = lineasGravadas.Sum(l => l.ValorVenta);
                var diferencia = baseGravadaEsperada - sumaValorVentaGravado;
                if (diferencia != 0m && Math.Abs(diferencia) <= 0.10m)
                {
                    var ultimaGravada = lineasGravadas[^1];
                    ultimaGravada.ValorVenta += diferencia;
                    ultimaGravada.Igv -= diferencia;
                    ultimaGravada.ValorUnitarioSinIgv = Math.Round(
                        ultimaGravada.ValorVenta / ultimaGravada.Cantidad,
                        6,
                        MidpointRounding.AwayFromZero);
                }
            }

            return lineas;
        }

        private static XElement CrearTaxSubtotalCabecera(
            string moneda,
            decimal montoBase,
            decimal montoImpuesto,
            string tributoId,
            string tributoNombre,
            string tributoCodigo)
        {
            return new XElement(NsCac + "TaxSubtotal",
                new XElement(NsCbc + "TaxableAmount",
                    new XAttribute("currencyID", moneda),
                    FormatearMonto(montoBase)),
                new XElement(NsCbc + "TaxAmount",
                    new XAttribute("currencyID", moneda),
                    FormatearMonto(montoImpuesto)),
                new XElement(NsCac + "TaxCategory",
                    new XElement(NsCac + "TaxScheme",
                        new XElement(NsCbc + "ID",
                            new XAttribute("schemeID", "UN/ECE 5153"),
                            new XAttribute("schemeAgencyID", "6"),
                            tributoId),
                        new XElement(NsCbc + "Name", tributoNombre),
                        new XElement(NsCbc + "TaxTypeCode", tributoCodigo))));
        }

        private static (string Id, string Nombre, string Codigo, string Porcentaje) ObtenerMetadatosTributo(string tipoAfectacionIgv) =>
            tipoAfectacionIgv switch
            {
                "10" => ("1000", "IGV", "VAT", "18.00"),
                "20" => ("9997", "EXO", "VAT", "0.00"),
                "30" => ("9998", "INA", "FRE", "0.00"),
                _ => throw new ArgumentOutOfRangeException(nameof(tipoAfectacionIgv), $"Tipo de afectación IGV no soportado: {tipoAfectacionIgv}")
            };

        private static string ObtenerCodigoTipo(string tipoComprobante)
        {
            return tipoComprobante?.Trim().ToUpperInvariant() switch
            {
                "FACTURA" => "01",
                "BOLETA" => "03",
                _ => throw new ArgumentOutOfRangeException(nameof(tipoComprobante), $"Tipo de comprobante no soportado: {tipoComprobante}")
            };
        }

        private static DateTime ConvertirAHoraLima(DateTime fechaUtc)
        {
            var utc = fechaUtc.Kind == DateTimeKind.Utc
                ? fechaUtc
                : DateTime.SpecifyKind(fechaUtc, DateTimeKind.Utc);
            return TimeZoneInfo.ConvertTimeFromUtc(utc, ZonaLima);
        }

        private static TimeZoneInfo ResolverZonaLima()
        {
            foreach (var id in new[] { "SA Pacific Standard Time", "America/Lima" })
            {
                try
                {
                    return TimeZoneInfo.FindSystemTimeZoneById(id);
                }
                catch (TimeZoneNotFoundException)
                {
                }
                catch (InvalidTimeZoneException)
                {
                }
            }

            return TimeZoneInfo.CreateCustomTimeZone("America/Lima", TimeSpan.FromHours(-5), "America/Lima", "America/Lima");
        }

        private static string FormatearMonto(decimal valor) =>
            valor.ToString("0.00", CultureInfo.InvariantCulture);

        private static string FormatearPrecioUnitario(decimal valor) =>
            valor.ToString("0.00####", CultureInfo.InvariantCulture);

        private sealed class LineaCalculada
        {
            public string Sku { get; init; } = string.Empty;
            public string Descripcion { get; init; } = string.Empty;
            public string UnidadMedida { get; init; } = "NIU";
            public string TipoAfectacionIgv { get; init; } = "10";
            public decimal Cantidad { get; init; }
            public decimal PrecioUnitarioConIgv { get; init; }
            public decimal ValorUnitarioSinIgv { get; set; }
            public decimal ValorVenta { get; set; }
            public decimal Igv { get; set; }
        }
    }
}
