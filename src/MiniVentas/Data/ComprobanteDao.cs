using Microsoft.Data.SqlClient;
using MiniVentas.Dtos.Comprobantes;
using MiniVentas.Dtos.Comun;
using MiniVentas.Models.Enums;
using System.Data;

namespace MiniVentas.Data
{
    public class ComprobanteDao
    {
        private readonly ConexionBD _conexion;

        public ComprobanteDao(ConexionBD conexion)
        {
            _conexion = conexion;
        }

        public async Task<(ResultadoPaginadoDto<ComprobanteResumenDto> Paginado, int TotalPendientes, int TotalEmitidos, int TotalRechazados)> Listar(
            string? busqueda = null,
            int? tiendaId = null,
            string? tipoComprobante = null,
            string? estadoCodigo = null,
            DateOnly? fechaDesde = null,
            DateOnly? fechaHasta = null,
            int pagina = 1,
            int tamanoPagina = 25)
        {
            var resultado = new ResultadoPaginadoDto<ComprobanteResumenDto>
            {
                PaginaActual = pagina,
                TamanoPagina = tamanoPagina
            };
            int totalPendientes = 0;
            int totalEmitidos = 0;
            int totalRechazados = 0;

            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("facturacion.sp_ListarComprobantes", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@busqueda", SqlDbType.NVarChar, 160).Value =
                string.IsNullOrWhiteSpace(busqueda) ? DBNull.Value : busqueda;
            command.Parameters.Add("@tienda_id", SqlDbType.Int).Value =
                tiendaId.HasValue ? tiendaId.Value : DBNull.Value;
            command.Parameters.Add("@tipo_comprobante", SqlDbType.VarChar, 8).Value =
                string.IsNullOrWhiteSpace(tipoComprobante) ? DBNull.Value : tipoComprobante.Trim();
            command.Parameters.Add("@comprobante_estado_codigo", SqlDbType.VarChar, 16).Value =
                string.IsNullOrWhiteSpace(estadoCodigo) ? DBNull.Value : estadoCodigo.Trim();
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
                resultado.Items.Add(new ComprobanteResumenDto
                {
                    ComprobanteId = (int)dr["comprobante_id"],
                    PedidoId = (int)dr["pedido_id"],
                    TipoComprobante = (string)dr["tipo_comprobante"],
                    Serie = (string)dr["serie"],
                    Correlativo = (int)dr["correlativo"],
                    ComprobanteEstadoCodigo = (string)dr["comprobante_estado_codigo"],
                    ComprobanteEstadoNombre = (string)dr["comprobante_estado_nombre"],
                    EmitidoEnUtc = dr["emitido_en"] is DBNull ? null : (DateTime)dr["emitido_en"],
                    SunatCodigoCdr = dr["sunat_codigo_cdr"] is DBNull ? null : (string)dr["sunat_codigo_cdr"],
                    SunatMensaje = dr["sunat_mensaje"] is DBNull ? null : (string)dr["sunat_mensaje"],
                    RegistradoEnUtc = (DateTime)dr["registrado_en"],
                    ReceptorTipoDoc = (string)dr["receptor_tipo_doc"],
                    ReceptorNumeroDoc = (string)dr["receptor_numero_doc"],
                    ReceptorNombre = (string)dr["receptor_nombre"],
                    Moneda = (string)dr["moneda"],
                    Subtotal = (decimal)dr["subtotal"],
                    Igv = (decimal)dr["igv"],
                    Total = (decimal)dr["total"],
                    PedidoEstadoCodigo = (string)dr["pedido_estado_codigo"],
                    PedidoEstadoNombre = (string)dr["pedido_estado_nombre"],
                    TiendaId = (int)dr["tienda_id"],
                    TiendaCodigo = (string)dr["tienda_codigo"],
                    TiendaNombre = (string)dr["tienda_nombre"],
                    CodigoVendedor = (string)dr["codigo_vendedor"],
                    VendedorNombre = (string)dr["vendedor_nombre"]
                });
            }

            if (await dr.NextResultAsync() && await dr.ReadAsync())
            {
                resultado.TotalRegistros = (int)dr["total_registros"];
                resultado.PaginaActual = (int)dr["pagina_actual"];
                resultado.TamanoPagina = (int)dr["tamano_pagina"];
                totalPendientes = (int)dr["total_pendientes"];
                totalEmitidos = (int)dr["total_emitidos"];
                totalRechazados = (int)dr["total_rechazados"];
            }

            return (resultado, totalPendientes, totalEmitidos, totalRechazados);
        }

        public async Task<ResultadoOperacionComprobante> ReservarEnvioSunat(
            int comprobanteId,
            Guid envioToken,
            int minutosExpiracion = 2)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("facturacion.sp_ReservarEnvioSunat", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@comprobante_id", SqlDbType.Int).Value = comprobanteId;
            command.Parameters.Add("@envio_token", SqlDbType.UniqueIdentifier).Value = envioToken;
            command.Parameters.Add("@minutos_expiracion", SqlDbType.Int).Value = minutosExpiracion;

            await connection.OpenAsync();

            try
            {
                await command.ExecuteNonQueryAsync();
                return ResultadoOperacionComprobante.Exito;
            }
            catch (SqlException ex) when (ex.Number == CodigosErrorSql.ComprobanteNoEncontrado)
            {
                return ResultadoOperacionComprobante.NoEncontrado;
            }
            catch (SqlException ex) when (ex.Number == CodigosErrorSql.ComprobanteEstadoNoPendiente)
            {
                return ResultadoOperacionComprobante.EstadoNoPendiente;
            }
            catch (SqlException ex) when (ex.Number == CodigosErrorSql.ComprobanteEstadoInvalido)
            {
                return ResultadoOperacionComprobante.EstadoInvalido;
            }
            catch (SqlException ex) when (ex.Number == CodigosErrorSql.ComprobanteEnProcesoEnvio)
            {
                return ResultadoOperacionComprobante.EnProcesoEnvio;
            }
        }

        public async Task<ResultadoOperacionComprobante> RegistrarResultadoSunat(
            int comprobanteId,
            string nuevoEstadoCodigo,
            string? sunatCodigoCdr,
            string? sunatMensaje,
            Guid? envioToken = null)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("facturacion.sp_RegistrarResultadoSunat", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@comprobante_id", SqlDbType.Int).Value = comprobanteId;
            command.Parameters.Add("@nuevo_estado_codigo", SqlDbType.VarChar, 16).Value = nuevoEstadoCodigo;
            command.Parameters.Add("@sunat_codigo_cdr", SqlDbType.VarChar, 30).Value =
                string.IsNullOrWhiteSpace(sunatCodigoCdr) ? DBNull.Value : sunatCodigoCdr.Trim();
            command.Parameters.Add("@sunat_mensaje", SqlDbType.NVarChar, 500).Value =
                string.IsNullOrWhiteSpace(sunatMensaje) ? DBNull.Value : sunatMensaje.Trim();
            command.Parameters.Add("@envio_token", SqlDbType.UniqueIdentifier).Value =
                envioToken.HasValue ? envioToken.Value : DBNull.Value;

            await connection.OpenAsync();

            try
            {
                await command.ExecuteNonQueryAsync();
                return ResultadoOperacionComprobante.Exito;
            }
            catch (SqlException ex) when (ex.Number == CodigosErrorSql.ComprobanteNoEncontrado)
            {
                return ResultadoOperacionComprobante.NoEncontrado;
            }
            catch (SqlException ex) when (ex.Number == CodigosErrorSql.ComprobanteEstadoNoPendiente)
            {
                return ResultadoOperacionComprobante.EstadoNoPendiente;
            }
            catch (SqlException ex) when (ex.Number == CodigosErrorSql.ComprobanteEstadoInvalido)
            {
                return ResultadoOperacionComprobante.EstadoInvalido;
            }
        }
    }
}
