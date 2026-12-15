using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using MiniVentas.Data;
using MiniVentas.Dtos.Inventario;
using MiniVentas.Models;
using System.Data;
using System.Text.RegularExpressions;

namespace MiniVentas.Tests.Integracion
{
    [CollectionDefinition(Nombre)]
    public class SqlServerTestCollection : ICollectionFixture<SqlServerTestFixture>
    {
        public const string Nombre = "SqlServerIntegracion";
    }

    public partial class SqlServerTestFixture : IAsyncLifetime
    {
        private const string NombreBaseTest = "MiniVentas_Test";
        private string _cadenaMaster = string.Empty;
        private string _cadenaTest = string.Empty;

        public ConexionBD Conexion { get; private set; } = null!;
        public ProductoDao ProductoDao { get; private set; } = null!;
        public ClienteDao ClienteDao { get; private set; } = null!;
        public TiendaDao TiendaDao { get; private set; } = null!;
        public UsuarioDao UsuarioDao { get; private set; } = null!;
        public InventarioDao InventarioDao { get; private set; } = null!;
        public VentaDao VentaDao { get; private set; } = null!;
        public ComprobanteDao ComprobanteDao { get; private set; } = null!;

        public int TiendaId { get; private set; }
        public int VendedorId { get; private set; }
        public int UsuarioAdminId { get; private set; }
        public int ClienteVariosId { get; private set; }

        public async Task InitializeAsync()
        {
            var raizRepo = EncontrarRaizRepositorio();
            var cadenaBase = ObtenerCadenaBase(raizRepo);

            var builderTest = new SqlConnectionStringBuilder(cadenaBase)
            {
                InitialCatalog = NombreBaseTest
            };

            if (string.Equals(builderTest.InitialCatalog, "MiniVentas", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Los tests nunca deben ejecutarse sobre la base de datos principal 'MiniVentas'.");

            var builderMaster = new SqlConnectionStringBuilder(cadenaBase)
            {
                InitialCatalog = "master"
            };

            _cadenaTest = builderTest.ConnectionString;
            _cadenaMaster = builderMaster.ConnectionString;

            await RecrearBaseTestAsync();
            await EjecutarScriptsDatabaseAsync(Path.Combine(raizRepo, "database"));

            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:CadenaSql"] = _cadenaTest
                })
                .Build();

            Conexion = new ConexionBD(config);
            ProductoDao = new ProductoDao(Conexion);
            ClienteDao = new ClienteDao(Conexion);
            TiendaDao = new TiendaDao(Conexion);
            UsuarioDao = new UsuarioDao(Conexion);
            InventarioDao = new InventarioDao(Conexion);
            VentaDao = new VentaDao(Conexion);
            ComprobanteDao = new ComprobanteDao(Conexion);

            var hasher = new PasswordHasher<Usuario>();
            await UsuarioDao.AsegurarUsuarioAdmin(hasher, TiendaDao);

            var admin = await UsuarioDao.ObtenerPorNombreUsuario("admin")
                ?? throw new InvalidOperationException("No se pudo inicializar el usuario admin en MiniVentas_Test.");

            UsuarioAdminId = admin.UsuarioId;
            TiendaId = admin.TiendaId ?? throw new InvalidOperationException("El admin de prueba no tiene tienda asignada.");
            VendedorId = admin.VendedorId ?? throw new InvalidOperationException("El admin de prueba no tiene vendedor asignado.");

            var contextoPos = await VentaDao.ObtenerContextoPos(TiendaId);
            ClienteVariosId = contextoPos.ClienteVarios?.ClienteId
                ?? throw new InvalidOperationException("No se encontró CLIENTES VARIOS en MiniVentas_Test.");
        }

        public async Task DisposeAsync()
        {
            if (string.IsNullOrWhiteSpace(_cadenaMaster))
                return;

            SqlConnection.ClearAllPools();

            await using var conn = new SqlConnection(_cadenaMaster);
            await conn.OpenAsync();

            var sql = $"""
                IF DB_ID(N'{NombreBaseTest}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{NombreBaseTest}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{NombreBaseTest}];
                END
                """;
            await using var cmd = new SqlCommand(sql, conn);
            await cmd.ExecuteNonQueryAsync();
        }

        public async Task<Producto> CrearProductoConStockAsync(
            string prefijoSku,
            decimal precioVenta,
            decimal? stockInicial,
            string unidadMedida = "NIU",
            bool controlaStock = true,
            string tipoAfectacionIgv = "10")
        {
            var sufijo = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
            var producto = new Producto
            {
                Sku = $"{prefijoSku}-{sufijo}",
                Nombre = $"Producto Test {prefijoSku} {sufijo}",
                CategoriaId = 1,
                Marca = "TEST BRAND",
                UnidadMedida = unidadMedida,
                TipoAfectacionIgv = tipoAfectacionIgv,
                PrecioCosto = Math.Round(precioVenta * 0.5m, 2),
                PrecioVenta = precioVenta,
                ControlaStock = controlaStock,
                Activo = true
            };

            var resCrear = await ProductoDao.Crear(producto);
            if (resCrear != MiniVentas.Models.Enums.ResultadoOperacionProducto.Exito)
                throw new InvalidOperationException($"No se pudo crear producto de prueba: {resCrear}");

            if (controlaStock && stockInicial.HasValue && stockInicial.Value > 0)
            {
                var resMov = await InventarioDao.RegistrarMovimiento(new RegistroMovimientoStockDto
                {
                    TiendaId = TiendaId,
                    ProductoId = producto.ProductoId,
                    TipoMovimientoId = 1,
                    Cantidad = stockInicial.Value,
                    Referencia = $"TEST-INI-{sufijo}",
                    Observacion = "Stock inicial de prueba",
                    UsuarioId = UsuarioAdminId
                });

                if (resMov != MiniVentas.Models.Enums.ResultadoOperacionInventario.Exito)
                    throw new InvalidOperationException($"No se pudo cargar stock inicial de prueba: {resMov}");
            }

            return producto;
        }

        public async Task<decimal> ObtenerStockActualAsync(int productoId)
        {
            await using var conn = Conexion.ObtenerConexion();
            await conn.OpenAsync();
            await using var cmd = new SqlCommand(
                "SELECT ISNULL(stock_actual, 0) FROM inventario.STOCK_TIENDA WHERE tienda_id = @t AND producto_id = @p;",
                conn);
            cmd.Parameters.Add("@t", SqlDbType.Int).Value = TiendaId;
            cmd.Parameters.Add("@p", SqlDbType.Int).Value = productoId;
            var valor = await cmd.ExecuteScalarAsync();
            return valor is null or DBNull ? 0m : Convert.ToDecimal(valor);
        }

        private async Task RecrearBaseTestAsync()
        {
            SqlConnection.ClearAllPools();
            await using var conn = new SqlConnection(_cadenaMaster);
            await conn.OpenAsync();

            var sql = $"""
                IF DB_ID(N'{NombreBaseTest}') IS NOT NULL
                BEGIN
                    ALTER DATABASE [{NombreBaseTest}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
                    DROP DATABASE [{NombreBaseTest}];
                END
                CREATE DATABASE [{NombreBaseTest}] COLLATE Modern_Spanish_CI_AS;
                """;
            await using var cmd = new SqlCommand(sql, conn);
            await cmd.ExecuteNonQueryAsync();
        }

        private async Task EjecutarScriptsDatabaseAsync(string carpetaDatabase)
        {
            var archivos = Directory.GetFiles(carpetaDatabase, "*.sql")
                .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                .ToList();

            await using var conn = new SqlConnection(_cadenaTest);
            await conn.OpenAsync();

            foreach (var archivo in archivos)
            {
                var contenido = await File.ReadAllTextAsync(archivo);
                var lotes = SeparadorGoRegex().Split(contenido);

                foreach (var loteCrudo in lotes)
                {
                    var lote = loteCrudo.Trim();
                    if (string.IsNullOrWhiteSpace(lote))
                        continue;

                    if (lote.Contains("CREATE DATABASE", StringComparison.OrdinalIgnoreCase))
                        continue;

                    lote = UseMiniVentasRegex().Replace(lote, string.Empty).Trim();
                    if (string.IsNullOrWhiteSpace(lote))
                        continue;

                    await using var cmd = new SqlCommand(lote, conn)
                    {
                        CommandTimeout = 60
                    };
                    await cmd.ExecuteNonQueryAsync();
                }
            }
        }

        private static string EncontrarRaizRepositorio()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                if (Directory.Exists(Path.Combine(dir.FullName, "database"))
                    && File.Exists(Path.Combine(dir.FullName, "MiniVentas.slnx")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }
            throw new DirectoryNotFoundException("No se encontró la raíz del repositorio con la carpeta 'database/'.");
        }

        private static string ObtenerCadenaBase(string raizRepo)
        {
            var env = Environment.GetEnvironmentVariable("MINIVENTAS_TEST_SQL");
            if (!string.IsNullOrWhiteSpace(env))
                return env;

            var appSettingsDev = Path.Combine(raizRepo, "src", "MiniVentas", "appsettings.Development.json");
            if (File.Exists(appSettingsDev))
            {
                var config = new ConfigurationBuilder()
                    .AddJsonFile(appSettingsDev, optional: false)
                    .Build();
                var cadena = config.GetConnectionString("CadenaSql");
                if (!string.IsNullOrWhiteSpace(cadena))
                    return cadena;
            }

            throw new InvalidOperationException(
                "Configura la variable de entorno MINIVENTAS_TEST_SQL o ConnectionStrings:CadenaSql en appsettings.Development.json.");
        }

        [GeneratedRegex(@"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
        private static partial Regex SeparadorGoRegex();

        [GeneratedRegex(@"^\s*USE\s+MiniVentas\s*;?\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
        private static partial Regex UseMiniVentasRegex();
    }
}
