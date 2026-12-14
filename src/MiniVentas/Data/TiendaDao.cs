using Microsoft.Data.SqlClient;
using MiniVentas.Dtos.Comun;
using MiniVentas.Models;
using MiniVentas.Models.Enums;
using System.Data;

namespace MiniVentas.Data
{
    public class TiendaDao
    {
        private readonly ConexionBD _conexion;

        public TiendaDao(ConexionBD conexion)
        {
            _conexion = conexion;
        }

        public async Task<List<Tienda>> Listar(string? busqueda = null, bool? soloActivos = null)
        {
            var lista = new List<Tienda>();
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_ListarTiendas", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@busqueda", SqlDbType.NVarChar, 120).Value =
                string.IsNullOrWhiteSpace(busqueda) ? DBNull.Value : busqueda;
            command.Parameters.Add("@solo_activos", SqlDbType.Bit).Value =
                soloActivos.HasValue ? soloActivos.Value : DBNull.Value;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            while (await dr.ReadAsync())
            {
                lista.Add(new Tienda
                {
                    TiendaId = (int)dr["tienda_id"],
                    Codigo = (string)dr["codigo"],
                    Nombre = (string)dr["nombre"],
                    Direccion = (string)dr["direccion"],
                    Telefono = dr["telefono"] is DBNull ? null : (string)dr["telefono"],
                    Activo = (bool)dr["activo"],
                    SerieBoleta = dr["serie_boleta"] is DBNull ? null : (string)dr["serie_boleta"],
                    SerieFactura = dr["serie_factura"] is DBNull ? null : (string)dr["serie_factura"],
                    TotalVendedores = (int)dr["total_vendedores"]
                });
            }

            return lista;
        }

        public async Task<ResultadoPaginadoDto<Tienda>> ListarPaginado(
            string? busqueda = null,
            bool? soloActivos = null,
            int pagina = 1,
            int tamanoPagina = 25)
        {
            var resultado = new ResultadoPaginadoDto<Tienda>
            {
                PaginaActual = pagina,
                TamanoPagina = tamanoPagina
            };

            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_ListarTiendas", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@busqueda", SqlDbType.NVarChar, 120).Value =
                string.IsNullOrWhiteSpace(busqueda) ? DBNull.Value : busqueda;
            command.Parameters.Add("@solo_activos", SqlDbType.Bit).Value =
                soloActivos.HasValue ? soloActivos.Value : DBNull.Value;
            command.Parameters.Add("@pagina", SqlDbType.Int).Value = pagina;
            command.Parameters.Add("@tamano_pagina", SqlDbType.Int).Value = tamanoPagina;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            while (await dr.ReadAsync())
            {
                resultado.Items.Add(new Tienda
                {
                    TiendaId = (int)dr["tienda_id"],
                    Codigo = (string)dr["codigo"],
                    Nombre = (string)dr["nombre"],
                    Direccion = (string)dr["direccion"],
                    Telefono = dr["telefono"] is DBNull ? null : (string)dr["telefono"],
                    Activo = (bool)dr["activo"],
                    SerieBoleta = dr["serie_boleta"] is DBNull ? null : (string)dr["serie_boleta"],
                    SerieFactura = dr["serie_factura"] is DBNull ? null : (string)dr["serie_factura"],
                    TotalVendedores = (int)dr["total_vendedores"]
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

        public async Task<Tienda?> ObtenerPorId(int tiendaId)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_ObtenerTiendaPorId", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@tienda_id", SqlDbType.Int).Value = tiendaId;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            if (!await dr.ReadAsync())
                return null;

            return new Tienda
            {
                TiendaId = (int)dr["tienda_id"],
                Codigo = (string)dr["codigo"],
                Nombre = (string)dr["nombre"],
                Direccion = (string)dr["direccion"],
                Telefono = dr["telefono"] is DBNull ? null : (string)dr["telefono"],
                Activo = (bool)dr["activo"],
                SerieBoleta = dr["serie_boleta"] is DBNull ? null : (string)dr["serie_boleta"],
                CorrelativoBoleta = (int)dr["correlativo_boleta"],
                SerieFactura = dr["serie_factura"] is DBNull ? null : (string)dr["serie_factura"],
                CorrelativoFactura = (int)dr["correlativo_factura"],
                TotalVendedores = (int)dr["total_vendedores"]
            };
        }

        public async Task<(string SerieBoleta, string SerieFactura)> SugerirProximasSeries()
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_SugerirProximasSeries", connection);
            command.CommandType = CommandType.StoredProcedure;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            if (await dr.ReadAsync())
            {
                return ((string)dr["serie_boleta"], (string)dr["serie_factura"]);
            }

            return ("B001", "F001");
        }

        public async Task<ResultadoOperacionTienda> Crear(Tienda tienda)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_CrearTienda", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@codigo", SqlDbType.VarChar, 24).Value = tienda.Codigo;
            command.Parameters.Add("@nombre", SqlDbType.NVarChar, 120).Value = tienda.Nombre;
            command.Parameters.Add("@direccion", SqlDbType.NVarChar, 220).Value = tienda.Direccion;
            command.Parameters.Add("@telefono", SqlDbType.VarChar, 20).Value =
                string.IsNullOrWhiteSpace(tienda.Telefono) ? DBNull.Value : tienda.Telefono;
            command.Parameters.Add("@serie_boleta", SqlDbType.Char, 4).Value = tienda.SerieBoleta ?? string.Empty;
            command.Parameters.Add("@serie_factura", SqlDbType.Char, 4).Value = tienda.SerieFactura ?? string.Empty;
            command.Parameters.Add("@activo", SqlDbType.Bit).Value = tienda.Activo;

            await connection.OpenAsync();

            try
            {
                tienda.TiendaId = Convert.ToInt32(await command.ExecuteScalarAsync());
                return ResultadoOperacionTienda.Exito;
            }
            catch (SqlException ex) when (ex.Number is CodigosErrorSql.RestriccionUnica or CodigosErrorSql.IndiceUnico)
            {
                if (ex.Message.Contains("UQ_SERIE_tipo_serie", StringComparison.OrdinalIgnoreCase))
                    return ResultadoOperacionTienda.SerieDuplicada;

                return ResultadoOperacionTienda.CodigoDuplicado;
            }
            catch (SqlException ex) when (ex.Number is CodigosErrorSql.TiendaSerieBoletaInvalida or CodigosErrorSql.TiendaSerieFacturaInvalida)
            {
                return ResultadoOperacionTienda.SerieInvalida;
            }
        }

        public async Task<ResultadoOperacionTienda> Actualizar(Tienda tienda)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_ActualizarTienda", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@tienda_id", SqlDbType.Int).Value = tienda.TiendaId;
            command.Parameters.Add("@codigo", SqlDbType.VarChar, 24).Value = tienda.Codigo;
            command.Parameters.Add("@nombre", SqlDbType.NVarChar, 120).Value = tienda.Nombre;
            command.Parameters.Add("@direccion", SqlDbType.NVarChar, 220).Value = tienda.Direccion;
            command.Parameters.Add("@telefono", SqlDbType.VarChar, 20).Value =
                string.IsNullOrWhiteSpace(tienda.Telefono) ? DBNull.Value : tienda.Telefono;
            command.Parameters.Add("@activo", SqlDbType.Bit).Value = tienda.Activo;

            await connection.OpenAsync();

            try
            {
                int resultado = Convert.ToInt32(await command.ExecuteScalarAsync());
                return MapearResultadoEstado(resultado);
            }
            catch (SqlException ex) when (ex.Number is CodigosErrorSql.RestriccionUnica or CodigosErrorSql.IndiceUnico)
            {
                return ResultadoOperacionTienda.CodigoDuplicado;
            }
        }

        public async Task<ResultadoOperacionTienda> CambiarEstado(int tiendaId, bool activo)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_CambiarEstadoTienda", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@tienda_id", SqlDbType.Int).Value = tiendaId;
            command.Parameters.Add("@activo", SqlDbType.Bit).Value = activo;

            await connection.OpenAsync();
            int resultado = Convert.ToInt32(await command.ExecuteScalarAsync());
            return MapearResultadoEstado(resultado);
        }

        private static ResultadoOperacionTienda MapearResultadoEstado(int codigo) => codigo switch
        {
            1 => ResultadoOperacionTienda.Exito,
            -1 => ResultadoOperacionTienda.UltimaTiendaActiva,
            _ => ResultadoOperacionTienda.NoEncontrado
        };
    }
}
