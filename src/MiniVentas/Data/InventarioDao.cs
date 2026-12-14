using Microsoft.Data.SqlClient;
using MiniVentas.Dtos.Comun;
using MiniVentas.Dtos.Inventario;
using MiniVentas.Models.Enums;
using System.Data;

namespace MiniVentas.Data
{
    public class InventarioDao
    {
        private readonly ConexionBD _conexion;

        public InventarioDao(ConexionBD conexion)
        {
            _conexion = conexion;
        }

        public async Task<List<TipoMovimientoStockDto>> ListarTiposMovimiento(bool soloManuales = false)
        {
            var lista = new List<TipoMovimientoStockDto>();
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("inventario.sp_ListarTiposMovimiento", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@solo_manuales", SqlDbType.Bit).Value = soloManuales;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            while (await dr.ReadAsync())
            {
                lista.Add(new TipoMovimientoStockDto
                {
                    TipoMovimientoId = (byte)dr["tipo_movimiento_id"],
                    Codigo = (string)dr["codigo"],
                    Nombre = (string)dr["nombre"],
                    Signo = (short)dr["signo"]
                });
            }

            return lista;
        }

        public async Task<(ResultadoPaginadoDto<StockTiendaDto> Paginado, int TotalAgotados, int TotalBajoMinimo)> ListarStockPorTienda(
            int tiendaId,
            string? busqueda = null,
            int? categoriaId = null,
            string? estadoStock = null,
            int pagina = 1,
            int tamanoPagina = 25)
        {
            var resultado = new ResultadoPaginadoDto<StockTiendaDto>
            {
                PaginaActual = pagina,
                TamanoPagina = tamanoPagina
            };
            int totalAgotados = 0;
            int totalBajoMinimo = 0;

            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("inventario.sp_ListarStockPorTienda", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@tienda_id", SqlDbType.Int).Value = tiendaId;
            command.Parameters.Add("@busqueda", SqlDbType.NVarChar, 120).Value =
                string.IsNullOrWhiteSpace(busqueda) ? DBNull.Value : busqueda;
            command.Parameters.Add("@categoria_id", SqlDbType.Int).Value =
                categoriaId.HasValue ? categoriaId.Value : DBNull.Value;
            command.Parameters.Add("@estado_stock", SqlDbType.VarChar, 16).Value =
                string.IsNullOrWhiteSpace(estadoStock) ? DBNull.Value : estadoStock.Trim();
            command.Parameters.Add("@pagina", SqlDbType.Int).Value = pagina;
            command.Parameters.Add("@tamano_pagina", SqlDbType.Int).Value = tamanoPagina;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            while (await dr.ReadAsync())
            {
                resultado.Items.Add(new StockTiendaDto
                {
                    TiendaId = (int)dr["tienda_id"],
                    TiendaCodigo = (string)dr["tienda_codigo"],
                    TiendaNombre = (string)dr["tienda_nombre"],
                    ProductoId = (int)dr["producto_id"],
                    Sku = (string)dr["sku"],
                    CodigoBarras = dr["codigo_barras"] is DBNull ? null : (string)dr["codigo_barras"],
                    Nombre = (string)dr["nombre"],
                    Marca = dr["marca"] is DBNull ? null : (string)dr["marca"],
                    CategoriaId = dr["categoria_id"] is DBNull ? null : (int)dr["categoria_id"],
                    CategoriaNombre = dr["categoria_nombre"] is DBNull ? null : (string)dr["categoria_nombre"],
                    UnidadMedida = (string)dr["unidad_medida"],
                    PrecioVenta = (decimal)dr["precio_venta"],
                    StockActual = (decimal)dr["stock_actual"],
                    StockMinimo = (decimal)dr["stock_minimo"],
                    ActualizadoEnUtc = dr["actualizado_en"] is DBNull ? null : (DateTime)dr["actualizado_en"]
                });
            }

            if (await dr.NextResultAsync() && await dr.ReadAsync())
            {
                resultado.TotalRegistros = (int)dr["total_registros"];
                resultado.PaginaActual = (int)dr["pagina_actual"];
                resultado.TamanoPagina = (int)dr["tamano_pagina"];
                totalAgotados = (int)dr["total_agotados"];
                totalBajoMinimo = (int)dr["total_bajo_minimo"];
            }

            return (resultado, totalAgotados, totalBajoMinimo);
        }

        public async Task<ResultadoOperacionInventario> RegistrarMovimiento(RegistroMovimientoStockDto dto)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("inventario.sp_RegistrarMovimientoStock", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@tienda_id", SqlDbType.Int).Value = dto.TiendaId;
            command.Parameters.Add("@producto_id", SqlDbType.Int).Value = dto.ProductoId;
            command.Parameters.Add("@tipo_movimiento_id", SqlDbType.TinyInt).Value = dto.TipoMovimientoId;

            var paramCantidad = command.Parameters.Add("@cantidad", SqlDbType.Decimal);
            paramCantidad.Precision = 12;
            paramCantidad.Scale = 3;
            paramCantidad.Value = dto.Cantidad;

            command.Parameters.Add("@referencia", SqlDbType.VarChar, 60).Value =
                string.IsNullOrWhiteSpace(dto.Referencia) ? DBNull.Value : dto.Referencia.Trim();
            command.Parameters.Add("@observacion", SqlDbType.NVarChar, 200).Value =
                string.IsNullOrWhiteSpace(dto.Observacion) ? DBNull.Value : dto.Observacion.Trim();
            command.Parameters.Add("@usuario_id", SqlDbType.Int).Value =
                dto.UsuarioId.HasValue ? dto.UsuarioId.Value : DBNull.Value;

            await connection.OpenAsync();

            try
            {
                await command.ExecuteScalarAsync();
                return ResultadoOperacionInventario.Exito;
            }
            catch (SqlException ex) when (MapearErrorSql(ex.Number) is { } resultadoError)
            {
                return resultadoError;
            }
        }

        public async Task<ResultadoOperacionInventario> ActualizarStockMinimo(
            int tiendaId,
            int productoId,
            decimal stockMinimo)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("inventario.sp_ActualizarStockMinimo", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@tienda_id", SqlDbType.Int).Value = tiendaId;
            command.Parameters.Add("@producto_id", SqlDbType.Int).Value = productoId;

            var paramMinimo = command.Parameters.Add("@stock_minimo", SqlDbType.Decimal);
            paramMinimo.Precision = 12;
            paramMinimo.Scale = 3;
            paramMinimo.Value = stockMinimo;

            await connection.OpenAsync();

            try
            {
                await command.ExecuteScalarAsync();
                return ResultadoOperacionInventario.Exito;
            }
            catch (SqlException ex) when (MapearErrorSql(ex.Number) is { } resultadoError)
            {
                return resultadoError;
            }
        }

        public async Task<ResultadoPaginadoDto<MovimientoStockDto>> ListarKardex(
            int? tiendaId = null,
            int? productoId = null,
            byte? tipoMovimientoId = null,
            string? busqueda = null,
            DateOnly? fechaDesde = null,
            DateOnly? fechaHasta = null,
            int pagina = 1,
            int tamanoPagina = 25)
        {
            var resultado = new ResultadoPaginadoDto<MovimientoStockDto>
            {
                PaginaActual = pagina,
                TamanoPagina = tamanoPagina
            };

            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("inventario.sp_ListarKardex", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@tienda_id", SqlDbType.Int).Value =
                tiendaId.HasValue ? tiendaId.Value : DBNull.Value;
            command.Parameters.Add("@producto_id", SqlDbType.Int).Value =
                productoId.HasValue ? productoId.Value : DBNull.Value;
            command.Parameters.Add("@tipo_movimiento_id", SqlDbType.TinyInt).Value =
                tipoMovimientoId.HasValue ? tipoMovimientoId.Value : DBNull.Value;
            command.Parameters.Add("@busqueda", SqlDbType.NVarChar, 120).Value =
                string.IsNullOrWhiteSpace(busqueda) ? DBNull.Value : busqueda;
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
                resultado.Items.Add(new MovimientoStockDto
                {
                    MovimientoStockId = (int)dr["movimiento_stock_id"],
                    RegistradoEnUtc = (DateTime)dr["registrado_en"],
                    TiendaId = (int)dr["tienda_id"],
                    TiendaCodigo = (string)dr["tienda_codigo"],
                    TiendaNombre = (string)dr["tienda_nombre"],
                    ProductoId = (int)dr["producto_id"],
                    Sku = (string)dr["sku"],
                    ProductoNombre = (string)dr["producto_nombre"],
                    UnidadMedida = (string)dr["unidad_medida"],
                    TipoMovimientoId = (byte)dr["tipo_movimiento_id"],
                    TipoCodigo = (string)dr["tipo_codigo"],
                    TipoNombre = (string)dr["tipo_nombre"],
                    Signo = (short)dr["signo"],
                    CantidadDelta = (decimal)dr["cantidad_delta"],
                    StockAnterior = (decimal)dr["stock_anterior"],
                    StockPosterior = (decimal)dr["stock_posterior"],
                    PedidoId = dr["pedido_id"] is DBNull ? null : (int)dr["pedido_id"],
                    Referencia = dr["referencia"] is DBNull ? null : (string)dr["referencia"],
                    Observacion = dr["observacion"] is DBNull ? null : (string)dr["observacion"],
                    UsuarioNombre = (string)dr["usuario_nombre"]
                });
            }

            if (await dr.NextResultAsync() && await dr.ReadAsync())
            {
                resultado.TotalRegistros = (int)dr["total_registros"];
                resultado.PaginaActual = (int)dr["pagina_actual"];
                resultado.TamanoPagina = (int)dr["tamano_pagina"];
            }

            return resultado;
        }

        private static ResultadoOperacionInventario? MapearErrorSql(int codigo) => codigo switch
        {
            CodigosErrorSql.InventarioStockInsuficiente => ResultadoOperacionInventario.StockInsuficiente,
            CodigosErrorSql.InventarioCantidadInvalida => ResultadoOperacionInventario.CantidadInvalida,
            CodigosErrorSql.InventarioTiendaInvalida => ResultadoOperacionInventario.TiendaInvalida,
            CodigosErrorSql.InventarioProductoInvalido => ResultadoOperacionInventario.ProductoInvalido,
            CodigosErrorSql.InventarioTipoMovimientoInvalido => ResultadoOperacionInventario.TipoMovimientoInvalido,
            CodigosErrorSql.InventarioStockMinimoInvalido => ResultadoOperacionInventario.StockMinimoInvalido,
            _ => null
        };
    }
}
