using Microsoft.Data.SqlClient;
using MiniVentas.Dtos.Comun;
using MiniVentas.Dtos.Ventas;
using MiniVentas.Models;
using MiniVentas.Models.Enums;
using System.Data;

namespace MiniVentas.Data
{
    public class VentaDao
    {
        private readonly ConexionBD _conexion;

        public VentaDao(ConexionBD conexion)
        {
            _conexion = conexion;
        }

        public async Task<ContextoPosDto> ObtenerContextoPos(int tiendaId)
        {
            var contexto = new ContextoPosDto();

            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_ObtenerContextoPos", connection);
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@tienda_id", SqlDbType.Int).Value = tiendaId;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            contexto.Tienda = await LeerTienda(dr);

            if (await dr.NextResultAsync())
                contexto.Series = await LeerSeries(dr);

            if (await dr.NextResultAsync())
                contexto.MediosPago = await LeerMediosPago(dr);

            if (await dr.NextResultAsync())
                contexto.Transportistas = await LeerTransportistas(dr);

            if (await dr.NextResultAsync())
                contexto.ClienteVarios = await LeerClienteVarios(dr);

            return contexto;
        }

        public async Task<List<ProductoPosDto>> BuscarProductosPos(int tiendaId, string? termino = null)
        {
            var lista = new List<ProductoPosDto>();

            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_BuscarProductosPos", connection);
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@tienda_id", SqlDbType.Int).Value = tiendaId;
            command.Parameters.Add("@termino", SqlDbType.NVarChar, 120).Value =
                string.IsNullOrWhiteSpace(termino) ? DBNull.Value : termino;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            while (await dr.ReadAsync())
            {
                lista.Add(new ProductoPosDto
                {
                    ProductoId = (int)dr["producto_id"],
                    Sku = (string)dr["sku"],
                    CodigoBarras = dr["codigo_barras"] is DBNull ? null : (string)dr["codigo_barras"],
                    Nombre = (string)dr["nombre"],
                    Marca = dr["marca"] is DBNull ? null : (string)dr["marca"],
                    UnidadMedida = (string)dr["unidad_medida"],
                    TipoAfectacionIgv = (string)dr["tipo_afectacion_igv"],
                    PrecioVenta = (decimal)dr["precio_venta"],
                    ControlaStock = (bool)dr["controla_stock"],
                    StockDisponible = dr["stock_disponible"] is DBNull ? null : (decimal)dr["stock_disponible"]
                });
            }

            return lista;
        }

        public async Task<VentaRegistradaDto?> ObtenerVentaPorId(int pedidoId)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_ObtenerVentaPorId", connection);
            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@pedido_id", SqlDbType.Int).Value = pedidoId;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();
            return await LeerVentaRegistrada(dr);
        }

        public async Task<(ResultadoPaginadoDto<VentaResumenDto> Paginado, decimal TotalConfirmado)> ListarVentas(
            string? busqueda = null,
            int? tiendaId = null,
            string? tipoComprobante = null,
            string? estadoComprobante = null,
            DateOnly? fechaDesde = null,
            DateOnly? fechaHasta = null,
            int pagina = 1,
            int tamanoPagina = 25)
        {
            var resultado = new ResultadoPaginadoDto<VentaResumenDto>
            {
                PaginaActual = pagina,
                TamanoPagina = tamanoPagina
            };
            decimal totalConfirmado = 0m;

            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_ListarVentas", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@busqueda", SqlDbType.NVarChar, 160).Value =
                string.IsNullOrWhiteSpace(busqueda) ? DBNull.Value : busqueda;
            command.Parameters.Add("@tienda_id", SqlDbType.Int).Value =
                tiendaId.HasValue ? tiendaId.Value : DBNull.Value;
            command.Parameters.Add("@tipo_comprobante", SqlDbType.VarChar, 8).Value =
                string.IsNullOrWhiteSpace(tipoComprobante) ? DBNull.Value : tipoComprobante;
            command.Parameters.Add("@comprobante_estado_codigo", SqlDbType.VarChar, 16).Value =
                string.IsNullOrWhiteSpace(estadoComprobante) ? DBNull.Value : estadoComprobante;
            command.Parameters.Add("@fecha_desde", SqlDbType.Date).Value =
                fechaDesde.HasValue ? fechaDesde.Value.ToDateTime(TimeOnly.MinValue) : DBNull.Value;
            command.Parameters.Add("@fecha_hasta", SqlDbType.Date).Value =
                fechaHasta.HasValue ? fechaHasta.Value.ToDateTime(TimeOnly.MinValue) : DBNull.Value;
            command.Parameters.Add("@pagina", SqlDbType.Int).Value = pagina;
            command.Parameters.Add("@tamano_pagina", SqlDbType.Int).Value = tamanoPagina;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            while (await dr.ReadAsync())
            {
                resultado.Items.Add(new VentaResumenDto
                {
                    PedidoId = (int)dr["pedido_id"],
                    RegistradoEnUtc = (DateTime)dr["registrado_en"],
                    Moneda = (string)dr["moneda"],
                    Subtotal = (decimal)dr["subtotal"],
                    Igv = (decimal)dr["igv"],
                    Total = (decimal)dr["total"],
                    PedidoEstadoCodigo = (string)dr["pedido_estado_codigo"],
                    PedidoEstadoNombre = (string)dr["pedido_estado_nombre"],
                    ComprobanteId = (int)dr["comprobante_id"],
                    TipoComprobante = (string)dr["tipo_comprobante"],
                    Serie = (string)dr["serie"],
                    Correlativo = (int)dr["correlativo"],
                    ComprobanteEstadoCodigo = (string)dr["comprobante_estado_codigo"],
                    ComprobanteEstadoNombre = (string)dr["comprobante_estado_nombre"],
                    ReceptorTipoDoc = (string)dr["receptor_tipo_doc"],
                    ReceptorNumeroDoc = (string)dr["receptor_numero_doc"],
                    ReceptorNombre = (string)dr["receptor_nombre"],
                    TiendaId = (int)dr["tienda_id"],
                    TiendaCodigo = (string)dr["tienda_codigo"],
                    TiendaNombre = (string)dr["tienda_nombre"],
                    CodigoVendedor = (string)dr["codigo_vendedor"],
                    VendedorNombre = (string)dr["vendedor_nombre"],
                    MediosPagoResumen = (string)dr["medios_pago_resumen"],
                    TieneEnvio = (bool)dr["tiene_envio"],
                    EnvioModalidad = dr["envio_modalidad"] is DBNull ? null : (string)dr["envio_modalidad"],
                    EnvioEstadoCodigo = dr["envio_estado_codigo"] is DBNull ? null : (string)dr["envio_estado_codigo"]
                });
            }

            if (await dr.NextResultAsync() && await dr.ReadAsync())
            {
                resultado.TotalRegistros = (int)dr["total_registros"];
                resultado.PaginaActual = (int)dr["pagina_actual"];
                resultado.TamanoPagina = (int)dr["tamano_pagina"];
                totalConfirmado = (decimal)dr["total_confirmado"];
            }

            return (resultado, totalConfirmado);
        }

        public async Task<(ResultadoOperacionVenta Resultado, VentaRegistradaDto? Venta)> RegistrarVenta(RegistroVentaDto registro)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_RegistrarVenta", connection);
            command.CommandType = CommandType.StoredProcedure;

            command.Parameters.Add("@operacion_id", SqlDbType.UniqueIdentifier).Value = registro.OperacionId;
            command.Parameters.Add("@tienda_id", SqlDbType.Int).Value = registro.TiendaId;
            command.Parameters.Add("@vendedor_id", SqlDbType.Int).Value = registro.VendedorId;
            command.Parameters.Add("@cliente_id", SqlDbType.Int).Value = registro.ClienteId;
            command.Parameters.Add("@tipo_comprobante", SqlDbType.VarChar, 8).Value = registro.TipoComprobante;

            var paramDetalles = command.Parameters.Add("@detalles", SqlDbType.Structured);
            paramDetalles.TypeName = "ventas.TVP_PedidoDetalle";
            paramDetalles.Value = CrearTablaDetalles(registro.Detalles);

            var paramPagos = command.Parameters.Add("@pagos", SqlDbType.Structured);
            paramPagos.TypeName = "ventas.TVP_Pago";
            paramPagos.Value = CrearTablaPagos(registro.Pagos);

            bool conEnvio = registro.Envio != null;
            command.Parameters.Add("@con_envio", SqlDbType.Bit).Value = conEnvio;
            command.Parameters.Add("@punto_llegada", SqlDbType.NVarChar, 220).Value =
                conEnvio && !string.IsNullOrWhiteSpace(registro.Envio!.PuntoLlegada)
                    ? registro.Envio.PuntoLlegada
                    : DBNull.Value;
            command.Parameters.Add("@modalidad", SqlDbType.VarChar, 12).Value =
                conEnvio && !string.IsNullOrWhiteSpace(registro.Envio!.Modalidad)
                    ? registro.Envio.Modalidad
                    : DBNull.Value;
            command.Parameters.Add("@transportista_id", SqlDbType.Int).Value =
                conEnvio && registro.Envio!.TransportistaId.HasValue
                    ? registro.Envio.TransportistaId.Value
                    : DBNull.Value;
            command.Parameters.Add("@fecha_programada", SqlDbType.Date).Value =
                conEnvio && registro.Envio!.FechaProgramada.HasValue
                    ? registro.Envio.FechaProgramada.Value.ToDateTime(TimeOnly.MinValue)
                    : DBNull.Value;

            await connection.OpenAsync();

            try
            {
                using var dr = await command.ExecuteReaderAsync();
                var venta = await LeerVentaRegistrada(dr);
                if (venta == null)
                    return (ResultadoOperacionVenta.ErrorRegistro, null);

                return (ResultadoOperacionVenta.Exito, venta);
            }
            catch (SqlException ex) when (ex.Number is >= CodigosErrorSql.VentaOperacionInvalida and <= CodigosErrorSql.VentaStockInsuficiente)
            {
                return (MapearErrorNegocio(ex.Number), null);
            }
            catch (SqlException ex) when (ex.Number is CodigosErrorSql.RestriccionUnica or CodigosErrorSql.IndiceUnico)
            {
                return (ResultadoOperacionVenta.ConflictoConcurrencia, null);
            }
        }

        private static ResultadoOperacionVenta MapearErrorNegocio(int numeroError) => numeroError switch
        {
            CodigosErrorSql.VentaOperacionInvalida => ResultadoOperacionVenta.OperacionInvalida,
            CodigosErrorSql.VentaTiendaInvalida => ResultadoOperacionVenta.TiendaInvalida,
            CodigosErrorSql.VentaVendedorInvalido => ResultadoOperacionVenta.VendedorInvalido,
            CodigosErrorSql.VentaDetalleInvalido => ResultadoOperacionVenta.DetalleInvalido,
            CodigosErrorSql.VentaProductoInvalido => ResultadoOperacionVenta.ProductoInvalido,
            CodigosErrorSql.VentaClienteNoEncontrado => ResultadoOperacionVenta.ClienteNoEncontrado,
            CodigosErrorSql.VentaFacturaRequiereRuc => ResultadoOperacionVenta.FacturaRequiereRuc,
            CodigosErrorSql.VentaBoletaSuperaLimite => ResultadoOperacionVenta.BoletaSuperaLimiteSinIdentificar,
            CodigosErrorSql.VentaPagoInvalido => ResultadoOperacionVenta.PagoInvalido,
            CodigosErrorSql.VentaMedioPagoInvalido => ResultadoOperacionVenta.MedioPagoInvalido,
            CodigosErrorSql.VentaReferenciaPagoRequerida => ResultadoOperacionVenta.ReferenciaPagoRequerida,
            CodigosErrorSql.VentaPagoDigitalExcedeTotal => ResultadoOperacionVenta.PagoDigitalExcedeTotal,
            CodigosErrorSql.VentaPagoInsuficiente => ResultadoOperacionVenta.PagoInsuficiente,
            CodigosErrorSql.VentaDireccionEnvioRequerida => ResultadoOperacionVenta.DireccionEnvioRequerida,
            CodigosErrorSql.VentaModalidadEnvioInvalida => ResultadoOperacionVenta.ModalidadEnvioInvalida,
            CodigosErrorSql.VentaTransportistaInvalido => ResultadoOperacionVenta.TransportistaInvalido,
            CodigosErrorSql.VentaSerieNoConfigurada => ResultadoOperacionVenta.SerieNoConfigurada,
            CodigosErrorSql.VentaStockInsuficiente => ResultadoOperacionVenta.StockInsuficiente,
            _ => ResultadoOperacionVenta.ErrorRegistro
        };

        private static DataTable CrearTablaDetalles(List<RegistroVentaDetalleDto> detalles)
        {
            var tabla = new DataTable();
            tabla.Columns.Add("producto_id", typeof(int));
            tabla.Columns.Add("descripcion", typeof(string));
            tabla.Columns.Add("cantidad", typeof(decimal));
            tabla.Columns.Add("precio_unitario", typeof(decimal));

            foreach (var item in detalles)
            {
                tabla.Rows.Add(item.ProductoId, string.Empty, item.Cantidad, 0m);
            }

            return tabla;
        }

        private static DataTable CrearTablaPagos(List<RegistroVentaPagoDto> pagos)
        {
            var tabla = new DataTable();
            tabla.Columns.Add("medio_pago_id", typeof(byte));
            tabla.Columns.Add("monto", typeof(decimal));
            tabla.Columns.Add("referencia", typeof(string));

            foreach (var pago in pagos)
            {
                tabla.Rows.Add(
                    pago.MedioPagoId,
                    pago.Monto,
                    string.IsNullOrWhiteSpace(pago.Referencia) ? DBNull.Value : pago.Referencia);
            }

            return tabla;
        }

        private static async Task<Tienda?> LeerTienda(SqlDataReader dr)
        {
            if (!await dr.ReadAsync())
                return null;

            return new Tienda
            {
                TiendaId = (int)dr["tienda_id"],
                Codigo = (string)dr["codigo"],
                Nombre = (string)dr["nombre"],
                Direccion = (string)dr["direccion"],
                Telefono = dr["telefono"] is DBNull ? null : (string)dr["telefono"],
                Activo = (bool)dr["activo"]
            };
        }

        private static async Task<List<SeriePosDto>> LeerSeries(SqlDataReader dr)
        {
            var lista = new List<SeriePosDto>();
            while (await dr.ReadAsync())
            {
                lista.Add(new SeriePosDto
                {
                    SerieComprobanteId = (int)dr["serie_comprobante_id"],
                    Tipo = (string)dr["tipo"],
                    Serie = (string)dr["serie"],
                    UltimoCorrelativo = (int)dr["ultimo_correlativo"]
                });
            }
            return lista;
        }

        private static async Task<List<MedioPagoPosDto>> LeerMediosPago(SqlDataReader dr)
        {
            var lista = new List<MedioPagoPosDto>();
            while (await dr.ReadAsync())
            {
                lista.Add(new MedioPagoPosDto
                {
                    MedioPagoId = (byte)dr["medio_pago_id"],
                    Codigo = (string)dr["codigo"],
                    Nombre = (string)dr["nombre"]
                });
            }
            return lista;
        }

        private static async Task<List<TransportistaPosDto>> LeerTransportistas(SqlDataReader dr)
        {
            var lista = new List<TransportistaPosDto>();
            while (await dr.ReadAsync())
            {
                lista.Add(new TransportistaPosDto
                {
                    TransportistaId = (int)dr["transportista_id"],
                    Ruc = (string)dr["ruc"],
                    RazonSocial = (string)dr["razon_social"]
                });
            }
            return lista;
        }

        private static async Task<ClientePosDto?> LeerClienteVarios(SqlDataReader dr)
        {
            if (!await dr.ReadAsync())
                return null;

            return new ClientePosDto
            {
                ClienteId = (int)dr["cliente_id"],
                TipoDocumento = (string)dr["tipo_documento"],
                NumeroDocumento = (string)dr["numero_documento"],
                Nombre = (string)dr["nombre"]
            };
        }

        private static async Task<VentaRegistradaDto?> LeerVentaRegistrada(SqlDataReader dr)
        {
            if (!await dr.ReadAsync())
                return null;

            var venta = new VentaRegistradaDto
            {
                PedidoId = (int)dr["pedido_id"],
                OperacionId = (Guid)dr["operacion_id"],
                RegistradoEnUtc = (DateTime)dr["registrado_en"],
                Moneda = (string)dr["moneda"],
                Subtotal = (decimal)dr["subtotal"],
                Igv = (decimal)dr["igv"],
                Total = (decimal)dr["total"],
                TotalRecibido = (decimal)dr["total_recibido"],
                Vuelto = (decimal)dr["vuelto"],
                EsDuplicado = (bool)dr["es_duplicado"],
                PedidoEstadoCodigo = (string)dr["pedido_estado_codigo"],
                PedidoEstadoNombre = (string)dr["pedido_estado_nombre"],
                ComprobanteId = (int)dr["comprobante_id"],
                TipoComprobante = (string)dr["tipo_comprobante"],
                Serie = (string)dr["serie"],
                Correlativo = (int)dr["correlativo"],
                ComprobanteEstadoCodigo = (string)dr["comprobante_estado_codigo"],
                ComprobanteEstadoNombre = (string)dr["comprobante_estado_nombre"],
                EmitidoEnUtc = dr["emitido_en"] is DBNull ? null : (DateTime)dr["emitido_en"],
                SunatCodigoCdr = dr["sunat_codigo_cdr"] is DBNull ? null : (string)dr["sunat_codigo_cdr"],
                SunatMensaje = dr["sunat_mensaje"] is DBNull ? null : (string)dr["sunat_mensaje"],
                ReceptorTipoDoc = (string)dr["receptor_tipo_doc"],
                ReceptorNumeroDoc = (string)dr["receptor_numero_doc"],
                ReceptorNombre = (string)dr["receptor_nombre"],
                TiendaId = (int)dr["tienda_id"],
                TiendaCodigo = (string)dr["tienda_codigo"],
                TiendaNombre = (string)dr["tienda_nombre"],
                TiendaDireccion = (string)dr["tienda_direccion"],
                TiendaTelefono = dr["tienda_telefono"] is DBNull ? null : (string)dr["tienda_telefono"],
                VendedorId = (int)dr["vendedor_id"],
                CodigoVendedor = (string)dr["codigo_vendedor"],
                VendedorNombre = (string)dr["vendedor_nombre"]
            };

            if (dr["envio_id"] is not DBNull)
            {
                venta.Envio = new VentaRegistradaEnvioDto
                {
                    EnvioId = (int)dr["envio_id"],
                    PuntoPartida = (string)dr["punto_partida"],
                    PuntoLlegada = (string)dr["punto_llegada"],
                    FechaProgramada = dr["fecha_programada"] is DBNull
                        ? null
                        : DateOnly.FromDateTime((DateTime)dr["fecha_programada"]),
                    Modalidad = (string)dr["modalidad"],
                    EnvioEstadoCodigo = (string)dr["envio_estado_codigo"],
                    TransportistaRazonSocial = dr["transportista_razon_social"] is DBNull
                        ? null
                        : (string)dr["transportista_razon_social"]
                };
            }

            if (await dr.NextResultAsync())
                venta.Detalles = await LeerDetallesVenta(dr);

            if (await dr.NextResultAsync())
                venta.Pagos = await LeerPagosVenta(dr);

            return venta;
        }

        private static async Task<List<VentaRegistradaDetalleDto>> LeerDetallesVenta(SqlDataReader dr)
        {
            var lista = new List<VentaRegistradaDetalleDto>();
            while (await dr.ReadAsync())
            {
                lista.Add(new VentaRegistradaDetalleDto
                {
                    PedidoDetalleId = (int)dr["pedido_detalle_id"],
                    ProductoId = (int)dr["producto_id"],
                    Sku = (string)dr["sku"],
                    Descripcion = (string)dr["descripcion"],
                    UnidadMedida = (string)dr["unidad_medida"],
                    TipoAfectacionIgv = (string)dr["tipo_afectacion_igv"],
                    Cantidad = (decimal)dr["cantidad"],
                    PrecioUnitario = (decimal)dr["precio_unitario"],
                    Importe = (decimal)dr["importe"]
                });
            }
            return lista;
        }

        private static async Task<List<VentaRegistradaPagoDto>> LeerPagosVenta(SqlDataReader dr)
        {
            var lista = new List<VentaRegistradaPagoDto>();
            while (await dr.ReadAsync())
            {
                lista.Add(new VentaRegistradaPagoDto
                {
                    PagoId = (int)dr["pago_id"],
                    MedioPagoId = (byte)dr["medio_pago_id"],
                    MedioCodigo = (string)dr["medio_codigo"],
                    MedioNombre = (string)dr["medio_nombre"],
                    Monto = (decimal)dr["monto"],
                    MontoEntregado = (decimal)dr["monto_entregado"],
                    Referencia = dr["referencia"] is DBNull ? null : (string)dr["referencia"]
                });
            }
            return lista;
        }
    }
}
