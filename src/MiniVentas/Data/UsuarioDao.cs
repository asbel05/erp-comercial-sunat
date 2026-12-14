using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using MiniVentas.Dtos.Comun;
using MiniVentas.Models;
using MiniVentas.Models.Enums;
using System.Data;

namespace MiniVentas.Data
{
    public class UsuarioDao
    {
        private readonly ConexionBD _conexion;

        public UsuarioDao(ConexionBD conexion)
        {
            _conexion = conexion;
        }

        public async Task<Usuario?> ObtenerPorNombreUsuario(string nombreUsuario)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("seguridad.sp_ObtenerUsuarioLogin", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@nombre_usuario", SqlDbType.NVarChar, 100).Value = nombreUsuario;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            if (!await dr.ReadAsync())
                return null;

            return new Usuario
            {
                UsuarioId = (int)dr["usuario_id"],
                NombreUsuario = (string)dr["nombre_usuario"],
                PasswordHash = (string)dr["password_hash"],
                Nombre = (string)dr["nombre"],
                Activo = (bool)dr["activo"],
                RolId = (byte)dr["rol_id"],
                RolCodigo = (string)dr["rol_codigo"],
                RolNombre = (string)dr["rol_nombre"],
                VendedorId = dr["vendedor_id"] is DBNull ? null : (int)dr["vendedor_id"],
                TiendaId = dr["tienda_id"] is DBNull ? null : (int)dr["tienda_id"],
                TiendaCodigo = dr["tienda_codigo"] is DBNull ? null : (string)dr["tienda_codigo"],
                TiendaNombre = dr["tienda_nombre"] is DBNull ? null : (string)dr["tienda_nombre"],
                TiendaDireccion = dr["tienda_direccion"] is DBNull ? null : (string)dr["tienda_direccion"],
                TiendaActiva = dr["tienda_activo"] is DBNull ? null : (bool)dr["tienda_activo"]
            };
        }

        public async Task<ResultadoPaginadoDto<Usuario>> ListarPaginado(
            string? busqueda = null,
            byte? rolId = null,
            int? tiendaId = null,
            bool? soloActivos = null,
            int pagina = 1,
            int tamanoPagina = 25)
        {
            var resultado = new ResultadoPaginadoDto<Usuario>
            {
                PaginaActual = pagina,
                TamanoPagina = tamanoPagina
            };

            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("seguridad.sp_ListarUsuarios", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@busqueda", SqlDbType.NVarChar, 120).Value =
                string.IsNullOrWhiteSpace(busqueda) ? DBNull.Value : busqueda;
            command.Parameters.Add("@rol_id", SqlDbType.TinyInt).Value =
                rolId.HasValue ? rolId.Value : DBNull.Value;
            command.Parameters.Add("@tienda_id", SqlDbType.Int).Value =
                tiendaId.HasValue ? tiendaId.Value : DBNull.Value;
            command.Parameters.Add("@solo_activos", SqlDbType.Bit).Value =
                soloActivos.HasValue ? soloActivos.Value : DBNull.Value;
            command.Parameters.Add("@pagina", SqlDbType.Int).Value = pagina;
            command.Parameters.Add("@tamano_pagina", SqlDbType.Int).Value = tamanoPagina;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            while (await dr.ReadAsync())
            {
                resultado.Items.Add(new Usuario
                {
                    UsuarioId = (int)dr["usuario_id"],
                    NombreUsuario = (string)dr["nombre_usuario"],
                    Nombre = (string)dr["nombre"],
                    Activo = (bool)dr["activo"],
                    RolId = (byte)dr["rol_id"],
                    RolCodigo = (string)dr["rol_codigo"],
                    RolNombre = (string)dr["rol_nombre"],
                    VendedorId = dr["vendedor_id"] is DBNull ? null : (int)dr["vendedor_id"],
                    CodigoVendedor = dr["codigo_vendedor"] is DBNull ? null : (string)dr["codigo_vendedor"],
                    ZonaVentas = dr["zona_ventas"] is DBNull ? null : (string)dr["zona_ventas"],
                    TiendaId = dr["tienda_id"] is DBNull ? null : (int)dr["tienda_id"],
                    TiendaCodigo = dr["tienda_codigo"] is DBNull ? null : (string)dr["tienda_codigo"],
                    TiendaNombre = dr["tienda_nombre"] is DBNull ? null : (string)dr["tienda_nombre"],
                    TiendaActiva = dr["tienda_activo"] is DBNull ? null : (bool)dr["tienda_activo"]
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

        public async Task<List<Usuario>> Listar(string? busqueda = null, byte? rolId = null, int? tiendaId = null, bool? soloActivos = null)
        {
            var lista = new List<Usuario>();
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("seguridad.sp_ListarUsuarios", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@busqueda", SqlDbType.NVarChar, 120).Value =
                string.IsNullOrWhiteSpace(busqueda) ? DBNull.Value : busqueda;
            command.Parameters.Add("@rol_id", SqlDbType.TinyInt).Value =
                rolId.HasValue ? rolId.Value : DBNull.Value;
            command.Parameters.Add("@tienda_id", SqlDbType.Int).Value =
                tiendaId.HasValue ? tiendaId.Value : DBNull.Value;
            command.Parameters.Add("@solo_activos", SqlDbType.Bit).Value =
                soloActivos.HasValue ? soloActivos.Value : DBNull.Value;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            while (await dr.ReadAsync())
            {
                lista.Add(new Usuario
                {
                    UsuarioId = (int)dr["usuario_id"],
                    NombreUsuario = (string)dr["nombre_usuario"],
                    Nombre = (string)dr["nombre"],
                    Activo = (bool)dr["activo"],
                    RolId = (byte)dr["rol_id"],
                    RolCodigo = (string)dr["rol_codigo"],
                    RolNombre = (string)dr["rol_nombre"],
                    VendedorId = dr["vendedor_id"] is DBNull ? null : (int)dr["vendedor_id"],
                    CodigoVendedor = dr["codigo_vendedor"] is DBNull ? null : (string)dr["codigo_vendedor"],
                    ZonaVentas = dr["zona_ventas"] is DBNull ? null : (string)dr["zona_ventas"],
                    TiendaId = dr["tienda_id"] is DBNull ? null : (int)dr["tienda_id"],
                    TiendaCodigo = dr["tienda_codigo"] is DBNull ? null : (string)dr["tienda_codigo"],
                    TiendaNombre = dr["tienda_nombre"] is DBNull ? null : (string)dr["tienda_nombre"],
                    TiendaActiva = dr["tienda_activo"] is DBNull ? null : (bool)dr["tienda_activo"]
                });
            }

            return lista;
        }

        public async Task<Usuario?> ObtenerPorId(int usuarioId)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("seguridad.sp_ObtenerUsuarioPorId", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@usuario_id", SqlDbType.Int).Value = usuarioId;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            if (!await dr.ReadAsync())
                return null;

            return new Usuario
            {
                UsuarioId = (int)dr["usuario_id"],
                NombreUsuario = (string)dr["nombre_usuario"],
                PasswordHash = (string)dr["password_hash"],
                Nombre = (string)dr["nombre"],
                Activo = (bool)dr["activo"],
                RolId = (byte)dr["rol_id"],
                RolCodigo = (string)dr["rol_codigo"],
                RolNombre = (string)dr["rol_nombre"],
                VendedorId = dr["vendedor_id"] is DBNull ? null : (int)dr["vendedor_id"],
                CodigoVendedor = dr["codigo_vendedor"] is DBNull ? null : (string)dr["codigo_vendedor"],
                ZonaVentas = dr["zona_ventas"] is DBNull ? null : (string)dr["zona_ventas"],
                TiendaId = dr["tienda_id"] is DBNull ? null : (int)dr["tienda_id"],
                TiendaCodigo = dr["tienda_codigo"] is DBNull ? null : (string)dr["tienda_codigo"],
                TiendaNombre = dr["tienda_nombre"] is DBNull ? null : (string)dr["tienda_nombre"],
                TiendaDireccion = dr["tienda_direccion"] is DBNull ? null : (string)dr["tienda_direccion"],
                TiendaActiva = dr["tienda_activo"] is DBNull ? null : (bool)dr["tienda_activo"]
            };
        }

        public async Task<ResultadoOperacionUsuario> Crear(Usuario usuario)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("seguridad.sp_CrearUsuario", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@nombre_usuario", SqlDbType.NVarChar, 100).Value = usuario.NombreUsuario;
            command.Parameters.Add("@password_hash", SqlDbType.VarChar, 255).Value = usuario.PasswordHash;
            command.Parameters.Add("@rol_id", SqlDbType.TinyInt).Value = usuario.RolId;
            command.Parameters.Add("@nombre", SqlDbType.NVarChar, 120).Value = usuario.Nombre;
            command.Parameters.Add("@activo", SqlDbType.Bit).Value = usuario.Activo;
            command.Parameters.Add("@codigo_vendedor", SqlDbType.VarChar, 24).Value =
                string.IsNullOrWhiteSpace(usuario.CodigoVendedor) ? DBNull.Value : usuario.CodigoVendedor;
            command.Parameters.Add("@zona_ventas", SqlDbType.NVarChar, 80).Value =
                string.IsNullOrWhiteSpace(usuario.ZonaVentas) ? DBNull.Value : usuario.ZonaVentas;
            command.Parameters.Add("@tienda_id", SqlDbType.Int).Value =
                usuario.TiendaId.HasValue ? usuario.TiendaId.Value : DBNull.Value;

            await connection.OpenAsync();

            try
            {
                usuario.UsuarioId = Convert.ToInt32(await command.ExecuteScalarAsync());
                return ResultadoOperacionUsuario.Exito;
            }
            catch (SqlException ex) when (ex.Number is CodigosErrorSql.RestriccionUnica or CodigosErrorSql.IndiceUnico)
            {
                if (ex.Message.Contains("UQ_VENDEDOR_codigo", StringComparison.OrdinalIgnoreCase))
                    return ResultadoOperacionUsuario.CodigoVendedorDuplicado;

                return ResultadoOperacionUsuario.UsuarioDuplicado;
            }
            catch (SqlException ex) when (ex.Number == CodigosErrorSql.ReglaValidacionEntidad)
            {
                return ResultadoOperacionUsuario.DatosVentasIncompletos;
            }
            catch (SqlException ex) when (ex.Number == CodigosErrorSql.UsuarioTiendaInvalida)
            {
                return ResultadoOperacionUsuario.TiendaInvalida;
            }
        }

        public async Task<ResultadoOperacionUsuario> Actualizar(Usuario usuario, string? nuevoPasswordHash)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("seguridad.sp_ActualizarUsuario", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@usuario_id", SqlDbType.Int).Value = usuario.UsuarioId;
            command.Parameters.Add("@nombre_usuario", SqlDbType.NVarChar, 100).Value = usuario.NombreUsuario;
            command.Parameters.Add("@password_hash", SqlDbType.VarChar, 255).Value =
                string.IsNullOrEmpty(nuevoPasswordHash) ? DBNull.Value : nuevoPasswordHash;
            command.Parameters.Add("@rol_id", SqlDbType.TinyInt).Value = usuario.RolId;
            command.Parameters.Add("@nombre", SqlDbType.NVarChar, 120).Value = usuario.Nombre;
            command.Parameters.Add("@activo", SqlDbType.Bit).Value = usuario.Activo;
            command.Parameters.Add("@codigo_vendedor", SqlDbType.VarChar, 24).Value =
                string.IsNullOrWhiteSpace(usuario.CodigoVendedor) ? DBNull.Value : usuario.CodigoVendedor;
            command.Parameters.Add("@zona_ventas", SqlDbType.NVarChar, 80).Value =
                string.IsNullOrWhiteSpace(usuario.ZonaVentas) ? DBNull.Value : usuario.ZonaVentas;
            command.Parameters.Add("@tienda_id", SqlDbType.Int).Value =
                usuario.TiendaId.HasValue ? usuario.TiendaId.Value : DBNull.Value;

            await connection.OpenAsync();

            try
            {
                var resultado = await command.ExecuteScalarAsync();
                return resultado is true ? ResultadoOperacionUsuario.Exito : ResultadoOperacionUsuario.NoEncontrado;
            }
            catch (SqlException ex) when (ex.Number is CodigosErrorSql.RestriccionUnica or CodigosErrorSql.IndiceUnico)
            {
                if (ex.Message.Contains("UQ_VENDEDOR_codigo", StringComparison.OrdinalIgnoreCase))
                    return ResultadoOperacionUsuario.CodigoVendedorDuplicado;

                return ResultadoOperacionUsuario.UsuarioDuplicado;
            }
            catch (SqlException ex) when (ex.Number == CodigosErrorSql.ReglaValidacionEntidad)
            {
                return ResultadoOperacionUsuario.DatosVentasIncompletos;
            }
            catch (SqlException ex) when (ex.Number == CodigosErrorSql.UsuarioTiendaInvalida)
            {
                return ResultadoOperacionUsuario.TiendaInvalida;
            }
            catch (SqlException ex) when (ex.Number == CodigosErrorSql.UsuarioVendedorConVentas)
            {
                return ResultadoOperacionUsuario.VendedorConVentas;
            }
        }

        public async Task<ResultadoOperacionUsuario> CambiarEstado(int usuarioId, bool activo)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("seguridad.sp_CambiarEstadoUsuario", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@usuario_id", SqlDbType.Int).Value = usuarioId;
            command.Parameters.Add("@activo", SqlDbType.Bit).Value = activo;

            await connection.OpenAsync();
            var resultado = await command.ExecuteScalarAsync();
            return resultado is true ? ResultadoOperacionUsuario.Exito : ResultadoOperacionUsuario.NoEncontrado;
        }

        public async Task AsegurarUsuarioAdmin(IPasswordHasher<Usuario> hasher, TiendaDao tiendaDao)
        {
            if ((await Listar()).Count > 0)
                return;

            var tiendasActivas = await tiendaDao.Listar(soloActivos: true);
            var tiendaInicial = tiendasActivas.FirstOrDefault(t => t.Codigo == "TDA-01")
                                ?? tiendasActivas.FirstOrDefault();

            var admin = new Usuario
            {
                NombreUsuario = "admin",
                Nombre = "Administrador",
                RolId = 1,
                Activo = true,
                CodigoVendedor = tiendaInicial != null ? "VEN-ADMIN" : null,
                ZonaVentas = tiendaInicial != null ? "CAJA 01" : null,
                TiendaId = tiendaInicial?.TiendaId
            };
            admin.PasswordHash = hasher.HashPassword(admin, "Admin123!");

            await Crear(admin);
        }
    }
}
