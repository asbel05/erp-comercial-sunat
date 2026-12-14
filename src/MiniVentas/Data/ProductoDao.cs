using Microsoft.Data.SqlClient;
using MiniVentas.Dtos.Comun;
using MiniVentas.Dtos.Productos;
using MiniVentas.Models;
using MiniVentas.Models.Enums;
using System.Data;

namespace MiniVentas.Data
{
    public class ProductoDao
    {
        private readonly ConexionBD _conexion;

        public ProductoDao(ConexionBD conexion)
        {
            _conexion = conexion;
        }

        public async Task<List<Producto>> Listar(
            string? busqueda = null,
            bool? soloActivos = null,
            int? categoriaId = null,
            string? tipoAfectacionIgv = null)
        {
            var lista = new List<Producto>();
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("inventario.sp_ListarProductos", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@busqueda", SqlDbType.NVarChar, 120).Value =
                string.IsNullOrWhiteSpace(busqueda) ? DBNull.Value : busqueda;
            command.Parameters.Add("@solo_activos", SqlDbType.Bit).Value =
                soloActivos.HasValue ? soloActivos.Value : DBNull.Value;
            command.Parameters.Add("@categoria_id", SqlDbType.Int).Value =
                categoriaId.HasValue ? categoriaId.Value : DBNull.Value;
            command.Parameters.Add("@tipo_afectacion_igv", SqlDbType.Char, 2).Value =
                string.IsNullOrWhiteSpace(tipoAfectacionIgv) ? DBNull.Value : tipoAfectacionIgv.Trim();

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            while (await dr.ReadAsync())
            {
                lista.Add(MapearProducto(dr));
            }

            return lista;
        }

        public async Task<(ResultadoPaginadoDto<Producto> Paginado, int TotalActivos)> ListarPaginado(
            string? busqueda = null,
            bool? soloActivos = null,
            int? categoriaId = null,
            string? tipoAfectacionIgv = null,
            int pagina = 1,
            int tamanoPagina = 25)
        {
            var resultado = new ResultadoPaginadoDto<Producto>
            {
                PaginaActual = pagina,
                TamanoPagina = tamanoPagina
            };
            int totalActivos = 0;

            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("inventario.sp_ListarProductos", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@busqueda", SqlDbType.NVarChar, 120).Value =
                string.IsNullOrWhiteSpace(busqueda) ? DBNull.Value : busqueda;
            command.Parameters.Add("@solo_activos", SqlDbType.Bit).Value =
                soloActivos.HasValue ? soloActivos.Value : DBNull.Value;
            command.Parameters.Add("@categoria_id", SqlDbType.Int).Value =
                categoriaId.HasValue ? categoriaId.Value : DBNull.Value;
            command.Parameters.Add("@tipo_afectacion_igv", SqlDbType.Char, 2).Value =
                string.IsNullOrWhiteSpace(tipoAfectacionIgv) ? DBNull.Value : tipoAfectacionIgv.Trim();
            command.Parameters.Add("@pagina", SqlDbType.Int).Value = pagina;
            command.Parameters.Add("@tamano_pagina", SqlDbType.Int).Value = tamanoPagina;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            while (await dr.ReadAsync())
            {
                resultado.Items.Add(MapearProducto(dr));
            }

            if (await dr.NextResultAsync() && await dr.ReadAsync())
            {
                resultado.TotalRegistros = (int)dr["total_registros"];
                resultado.PaginaActual = (int)dr["pagina_actual"];
                resultado.TamanoPagina = (int)dr["tamano_pagina"];
                totalActivos = (int)dr["total_activos"];
            }

            return (resultado, totalActivos);
        }

        public async Task<Producto?> ObtenerPorId(int productoId)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("inventario.sp_ObtenerProductoPorId", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@producto_id", SqlDbType.Int).Value = productoId;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            if (!await dr.ReadAsync())
                return null;

            return MapearProducto(dr);
        }

        public async Task<ResultadoOperacionProducto> Crear(Producto producto)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("inventario.sp_CrearProducto", connection);

            command.CommandType = CommandType.StoredProcedure;
            AgregarParametrosProducto(command, producto);

            await connection.OpenAsync();

            try
            {
                producto.ProductoId = Convert.ToInt32(await command.ExecuteScalarAsync());
                return ResultadoOperacionProducto.Exito;
            }
            catch (SqlException ex) when (ex.Number == CodigosErrorSql.ProductoCategoriaInvalida)
            {
                return ResultadoOperacionProducto.CategoriaInvalida;
            }
            catch (SqlException ex) when (ex.Number is CodigosErrorSql.RestriccionUnica or CodigosErrorSql.IndiceUnico)
            {
                return ClasificarDuplicadoProducto(ex);
            }
        }

        public async Task<ResultadoOperacionProducto> Actualizar(Producto producto)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("inventario.sp_ActualizarProducto", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@producto_id", SqlDbType.Int).Value = producto.ProductoId;
            AgregarParametrosFichaProducto(command, producto);

            await connection.OpenAsync();

            try
            {
                var resultado = await command.ExecuteScalarAsync();
                bool actualizado = resultado is true;
                return actualizado ? ResultadoOperacionProducto.Exito : ResultadoOperacionProducto.NoEncontrado;
            }
            catch (SqlException ex) when (ex.Number == CodigosErrorSql.ProductoCategoriaInvalida)
            {
                return ResultadoOperacionProducto.CategoriaInvalida;
            }
            catch (SqlException ex) when (ex.Number is CodigosErrorSql.RestriccionUnica or CodigosErrorSql.IndiceUnico)
            {
                return ClasificarDuplicadoProducto(ex);
            }
        }

        public async Task<ResultadoOperacionProducto> ActualizarPrecio(
            int productoId,
            decimal precioVenta,
            decimal? precioCosto,
            int? usuarioId,
            string? motivo)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("inventario.sp_ActualizarPrecioProducto", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@producto_id", SqlDbType.Int).Value = productoId;

            var paramPrecio = command.Parameters.Add("@precio_venta", SqlDbType.Decimal);
            paramPrecio.Precision = 12;
            paramPrecio.Scale = 2;
            paramPrecio.Value = precioVenta;

            var paramCosto = command.Parameters.Add("@precio_costo", SqlDbType.Decimal);
            paramCosto.Precision = 12;
            paramCosto.Scale = 2;
            paramCosto.Value = precioCosto.HasValue ? precioCosto.Value : DBNull.Value;

            command.Parameters.Add("@usuario_id", SqlDbType.Int).Value =
                usuarioId.HasValue ? usuarioId.Value : DBNull.Value;
            command.Parameters.Add("@motivo", SqlDbType.NVarChar, 160).Value =
                string.IsNullOrWhiteSpace(motivo) ? DBNull.Value : motivo.Trim();

            await connection.OpenAsync();
            var resultado = await command.ExecuteScalarAsync();
            return resultado is true ? ResultadoOperacionProducto.Exito : ResultadoOperacionProducto.NoEncontrado;
        }

        public async Task<ResultadoOperacionProducto> CambiarEstado(int productoId, bool activo)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("inventario.sp_CambiarEstadoProducto", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@producto_id", SqlDbType.Int).Value = productoId;
            command.Parameters.Add("@activo", SqlDbType.Bit).Value = activo;

            await connection.OpenAsync();
            var resultado = await command.ExecuteScalarAsync();
            return resultado is true ? ResultadoOperacionProducto.Exito : ResultadoOperacionProducto.NoEncontrado;
        }

        public async Task<List<HistorialPrecioDto>> ListarHistorialPrecios(int productoId)
        {
            var lista = new List<HistorialPrecioDto>();
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("inventario.sp_ListarHistorialPreciosProducto", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@producto_id", SqlDbType.Int).Value = productoId;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            while (await dr.ReadAsync())
            {
                lista.Add(new HistorialPrecioDto
                {
                    HistorialPrecioId = (int)dr["historial_precio_id"],
                    ProductoId = (int)dr["producto_id"],
                    PrecioAnterior = (decimal)dr["precio_anterior"],
                    PrecioNuevo = (decimal)dr["precio_nuevo"],
                    CostoAnterior = dr["costo_anterior"] is DBNull ? null : (decimal)dr["costo_anterior"],
                    CostoNuevo = dr["costo_nuevo"] is DBNull ? null : (decimal)dr["costo_nuevo"],
                    UsuarioNombre = (string)dr["usuario_nombre"],
                    Motivo = dr["motivo"] is DBNull ? null : (string)dr["motivo"],
                    CambiadoEnUtc = (DateTime)dr["cambiado_en"]
                });
            }

            return lista;
        }

        public async Task<List<Categoria>> ListarCategorias(bool? soloActivas = null)
        {
            var lista = new List<Categoria>();
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("inventario.sp_ListarCategorias", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@solo_activas", SqlDbType.Bit).Value =
                soloActivas.HasValue ? soloActivas.Value : DBNull.Value;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            while (await dr.ReadAsync())
            {
                lista.Add(new Categoria
                {
                    CategoriaId = (int)dr["categoria_id"],
                    Codigo = (string)dr["codigo"],
                    Nombre = (string)dr["nombre"],
                    Activo = (bool)dr["activo"],
                    TotalProductos = (int)dr["total_productos"]
                });
            }

            return lista;
        }

        public async Task<ResultadoOperacionCategoria> CrearCategoria(Categoria categoria)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("inventario.sp_CrearCategoria", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@codigo", SqlDbType.VarChar, 24).Value = categoria.Codigo;
            command.Parameters.Add("@nombre", SqlDbType.NVarChar, 80).Value = categoria.Nombre;

            await connection.OpenAsync();

            try
            {
                categoria.CategoriaId = Convert.ToInt32(await command.ExecuteScalarAsync());
                return ResultadoOperacionCategoria.Exito;
            }
            catch (SqlException ex) when (ex.Number is CodigosErrorSql.RestriccionUnica or CodigosErrorSql.IndiceUnico)
            {
                return ResultadoOperacionCategoria.Duplicado;
            }
        }

        public async Task<ResultadoOperacionCategoria> CambiarEstadoCategoria(int categoriaId, bool activo)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("inventario.sp_CambiarEstadoCategoria", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@categoria_id", SqlDbType.Int).Value = categoriaId;
            command.Parameters.Add("@activo", SqlDbType.Bit).Value = activo;

            await connection.OpenAsync();
            var resultado = await command.ExecuteScalarAsync();
            return resultado is true ? ResultadoOperacionCategoria.Exito : ResultadoOperacionCategoria.NoEncontrado;
        }

        private static void AgregarParametrosFichaProducto(SqlCommand command, Producto producto)
        {
            command.Parameters.Add("@sku", SqlDbType.VarChar, 32).Value = producto.Sku;
            command.Parameters.Add("@nombre", SqlDbType.NVarChar, 120).Value = producto.Nombre;
            command.Parameters.Add("@activo", SqlDbType.Bit).Value = producto.Activo;
            command.Parameters.Add("@categoria_id", SqlDbType.Int).Value =
                producto.CategoriaId.HasValue ? producto.CategoriaId.Value : DBNull.Value;
            command.Parameters.Add("@codigo_barras", SqlDbType.VarChar, 32).Value =
                string.IsNullOrWhiteSpace(producto.CodigoBarras) ? DBNull.Value : producto.CodigoBarras.Trim();
            command.Parameters.Add("@marca", SqlDbType.NVarChar, 60).Value =
                string.IsNullOrWhiteSpace(producto.Marca) ? DBNull.Value : producto.Marca.Trim();
            command.Parameters.Add("@unidad_medida", SqlDbType.VarChar, 5).Value =
                string.IsNullOrWhiteSpace(producto.UnidadMedida) ? UnidadMedidaSunat.Unidad.Codigo : producto.UnidadMedida.Trim();
            command.Parameters.Add("@tipo_afectacion_igv", SqlDbType.Char, 2).Value =
                string.IsNullOrWhiteSpace(producto.TipoAfectacionIgv) ? TipoAfectacionIgvSunat.Gravado.Codigo : producto.TipoAfectacionIgv.Trim();
            command.Parameters.Add("@controla_stock", SqlDbType.Bit).Value = producto.ControlaStock;
        }

        private static void AgregarParametrosProducto(SqlCommand command, Producto producto)
        {
            AgregarParametrosFichaProducto(command, producto);

            var paramPrecio = command.Parameters.Add("@precio_venta", SqlDbType.Decimal);
            paramPrecio.Precision = 12;
            paramPrecio.Scale = 2;
            paramPrecio.Value = producto.PrecioVenta;

            var paramCosto = command.Parameters.Add("@precio_costo", SqlDbType.Decimal);
            paramCosto.Precision = 12;
            paramCosto.Scale = 2;
            paramCosto.Value = producto.PrecioCosto.HasValue ? producto.PrecioCosto.Value : DBNull.Value;
        }

        private static ResultadoOperacionProducto ClasificarDuplicadoProducto(SqlException ex)
        {
            return ex.Message.Contains("UX_PRODUCTO_codigo_barras", StringComparison.OrdinalIgnoreCase)
                ? ResultadoOperacionProducto.CodigoBarrasDuplicado
                : ResultadoOperacionProducto.SkuDuplicado;
        }

        private static Producto MapearProducto(SqlDataReader dr) => new()
        {
            ProductoId = (int)dr["producto_id"],
            Sku = (string)dr["sku"],
            Nombre = (string)dr["nombre"],
            PrecioVenta = (decimal)dr["precio_venta"],
            Activo = (bool)dr["activo"],
            CategoriaId = dr["categoria_id"] is DBNull ? null : (int)dr["categoria_id"],
            CategoriaCodigo = dr["categoria_codigo"] is DBNull ? null : (string)dr["categoria_codigo"],
            CategoriaNombre = dr["categoria_nombre"] is DBNull ? null : (string)dr["categoria_nombre"],
            CodigoBarras = dr["codigo_barras"] is DBNull ? null : (string)dr["codigo_barras"],
            Marca = dr["marca"] is DBNull ? null : (string)dr["marca"],
            UnidadMedida = (string)dr["unidad_medida"],
            TipoAfectacionIgv = (string)dr["tipo_afectacion_igv"],
            PrecioCosto = dr["precio_costo"] is DBNull ? null : (decimal)dr["precio_costo"],
            ControlaStock = (bool)dr["controla_stock"]
        };
    }
}
