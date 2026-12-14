using Microsoft.Data.SqlClient;
using MiniVentas.Dtos.Comun;
using MiniVentas.Models;
using MiniVentas.Models.Enums;
using System.Data;

namespace MiniVentas.Data
{
    public class ClienteDao
    {
        private readonly ConexionBD _conexion;

        public ClienteDao(ConexionBD conexion)
        {
            _conexion = conexion;
        }

        public async Task<List<Cliente>> Listar(string? busqueda = null, string? tipoDocumento = null)
        {
            var lista = new List<Cliente>();
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_ListarClientes", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@busqueda", SqlDbType.NVarChar, 160).Value =
                string.IsNullOrWhiteSpace(busqueda) ? DBNull.Value : busqueda;
            command.Parameters.Add("@tipo_documento", SqlDbType.Char, 1).Value =
                string.IsNullOrWhiteSpace(tipoDocumento) ? DBNull.Value : tipoDocumento;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            while (await dr.ReadAsync())
            {
                lista.Add(MapearCliente(dr));
            }

            return lista;
        }

        public async Task<ResultadoPaginadoDto<Cliente>> ListarPaginado(
            string? busqueda = null,
            string? tipoDocumento = null,
            int pagina = 1,
            int tamanoPagina = 25)
        {
            var resultado = new ResultadoPaginadoDto<Cliente>
            {
                PaginaActual = pagina,
                TamanoPagina = tamanoPagina
            };

            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_ListarClientes", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@busqueda", SqlDbType.NVarChar, 160).Value =
                string.IsNullOrWhiteSpace(busqueda) ? DBNull.Value : busqueda;
            command.Parameters.Add("@tipo_documento", SqlDbType.Char, 1).Value =
                string.IsNullOrWhiteSpace(tipoDocumento) ? DBNull.Value : tipoDocumento;
            command.Parameters.Add("@pagina", SqlDbType.Int).Value = pagina;
            command.Parameters.Add("@tamano_pagina", SqlDbType.Int).Value = tamanoPagina;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            while (await dr.ReadAsync())
            {
                resultado.Items.Add(MapearCliente(dr));
            }

            if (await dr.NextResultAsync() && await dr.ReadAsync())
            {
                resultado.TotalRegistros = (int)dr["total_registros"];
                resultado.PaginaActual = (int)dr["pagina_actual"];
                resultado.TamanoPagina = (int)dr["tamano_pagina"];
            }

            return resultado;
        }

        public async Task<Cliente?> ObtenerPorId(int clienteId)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_ObtenerClientePorId", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@cliente_id", SqlDbType.Int).Value = clienteId;

            await connection.OpenAsync();
            using var dr = await command.ExecuteReaderAsync();

            if (!await dr.ReadAsync())
                return null;

            return MapearCliente(dr);
        }

        public async Task<ResultadoOperacionCliente> Crear(Cliente cliente)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_CrearCliente", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@tipo_documento", SqlDbType.Char, 1).Value = cliente.TipoDocumento;
            command.Parameters.Add("@numero_documento", SqlDbType.VarChar, 12).Value = cliente.NumeroDocumento;
            command.Parameters.Add("@nombre", SqlDbType.NVarChar, 160).Value = cliente.Nombre;
            command.Parameters.Add("@origen_datos", SqlDbType.VarChar, 12).Value = cliente.OrigenDatos;
            command.Parameters.Add("@consultado_en", SqlDbType.DateTime2).Value =
                cliente.ConsultadoEn.HasValue ? cliente.ConsultadoEn.Value : DBNull.Value;

            await connection.OpenAsync();

            try
            {
                cliente.ClienteId = Convert.ToInt32(await command.ExecuteScalarAsync());
                return ResultadoOperacionCliente.Exito;
            }
            catch (SqlException ex) when (ex.Number is CodigosErrorSql.RestriccionUnica or CodigosErrorSql.IndiceUnico)
            {
                return ResultadoOperacionCliente.DocumentoDuplicado;
            }
            catch (SqlException ex) when (ex.Number == CodigosErrorSql.ReglaValidacionEntidad)
            {
                return ResultadoOperacionCliente.DocumentoInvalido;
            }
        }

        public async Task<ResultadoOperacionCliente> Actualizar(Cliente cliente)
        {
            using var connection = _conexion.ObtenerConexion();
            using var command = new SqlCommand("ventas.sp_ActualizarCliente", connection);

            command.CommandType = CommandType.StoredProcedure;
            command.Parameters.Add("@cliente_id", SqlDbType.Int).Value = cliente.ClienteId;
            command.Parameters.Add("@tipo_documento", SqlDbType.Char, 1).Value = cliente.TipoDocumento;
            command.Parameters.Add("@numero_documento", SqlDbType.VarChar, 12).Value = cliente.NumeroDocumento;
            command.Parameters.Add("@nombre", SqlDbType.NVarChar, 160).Value = cliente.Nombre;

            await connection.OpenAsync();

            try
            {
                var resultado = await command.ExecuteScalarAsync();
                bool actualizado = resultado is true;
                return actualizado ? ResultadoOperacionCliente.Exito : ResultadoOperacionCliente.NoEncontrado;
            }
            catch (SqlException ex) when (ex.Number is CodigosErrorSql.RestriccionUnica or CodigosErrorSql.IndiceUnico)
            {
                return ResultadoOperacionCliente.DocumentoDuplicado;
            }
            catch (SqlException ex) when (ex.Number == CodigosErrorSql.ReglaValidacionEntidad)
            {
                return ResultadoOperacionCliente.DocumentoInvalido;
            }
        }

        private static Cliente MapearCliente(SqlDataReader dr) => new()
        {
            ClienteId = (int)dr["cliente_id"],
            TipoDocumento = (string)dr["tipo_documento"],
            NumeroDocumento = (string)dr["numero_documento"],
            Nombre = (string)dr["nombre"],
            OrigenDatos = (string)dr["origen_datos"],
            ConsultadoEn = dr["consultado_en"] is DBNull ? null : (DateTime)dr["consultado_en"]
        };
    }
}
