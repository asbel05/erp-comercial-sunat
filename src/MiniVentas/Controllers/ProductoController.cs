using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniVentas.Data;
using MiniVentas.Dtos.Comun;
using MiniVentas.Models;
using MiniVentas.Models.Enums;
using MiniVentas.Security;
using MiniVentas.ViewModels.Shared;
using MiniVentas.ViewModels.Productos;

namespace MiniVentas.Controllers
{
    [Authorize]
    public class ProductoController : ControladorBase
    {
        private readonly ProductoDao _productoDao;

        public ProductoController(ProductoDao productoDao)
        {
            _productoDao = productoDao;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? busqueda,
            bool? soloActivos,
            int? categoriaId,
            int? pagina,
            int? tamanoPagina)
        {
            int paginaActual = PaginacionViewModel.NormalizarPagina(pagina);
            int tamano = PaginacionViewModel.NormalizarTamano(tamanoPagina);

            var (paginado, totalActivos) = await _productoDao.ListarPaginado(
                busqueda,
                soloActivos,
                categoriaId,
                null,
                paginaActual,
                tamano);
            var categorias = await _productoDao.ListarCategorias();

            var vm = new ProductoIndexViewModel
            {
                Busqueda = busqueda,
                SoloActivos = soloActivos,
                CategoriaId = categoriaId,
                Categorias = categorias,
                Productos = paginado.Items,
                TotalActivos = totalActivos,
                Paginacion = new PaginacionViewModel
                {
                    PaginaActual = paginado.PaginaActual,
                    TamanoPagina = paginado.TamanoPagina,
                    TotalRegistros = paginado.TotalRegistros,
                    EtiquetaRegistros = "productos",
                    Accion = "Index",
                    ParametrosRuta = new Dictionary<string, string?>
                    {
                        ["busqueda"] = busqueda,
                        ["soloActivos"] = soloActivos?.ToString().ToLowerInvariant(),
                        ["categoriaId"] = categoriaId?.ToString()
                    }
                }
            };

            return View(vm);
        }

        [HttpGet]
        [Authorize(Roles = "ADMIN")]
        public async Task<IActionResult> HistorialPreciosJson(int id)
        {
            var producto = await _productoDao.ObtenerPorId(id);
            if (producto == null)
                return NotFound(new RespuestaErrorDto("No se encontró el producto solicitado."));

            var historial = await _productoDao.ListarHistorialPrecios(id);

            return Ok(new
            {
                producto = new
                {
                    producto.ProductoId,
                    producto.Sku,
                    producto.Nombre,
                    producto.PrecioVenta,
                    producto.PrecioCosto
                },
                historial = historial.Select(h => new
                {
                    h.HistorialPrecioId,
                    h.PrecioAnterior,
                    h.PrecioNuevo,
                    h.CostoAnterior,
                    h.CostoNuevo,
                    h.UsuarioNombre,
                    h.Motivo,
                    h.CambiadoEnUtc
                })
            });
        }

        [HttpPost]
        [Authorize(Roles = "ADMIN")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearCategoria(string? codigo, string? nombre)
        {
            var cod = codigo?.Trim() ?? string.Empty;
            var nom = nombre?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(cod) || cod.Length > 24 || string.IsNullOrWhiteSpace(nom) || nom.Length > 80)
            {
                NotificarAviso("Ingresa un código (máx. 24) y nombre (máx. 80) válidos para la categoría.");
                return RedirectToAction(nameof(Index));
            }

            var categoria = new Categoria
            {
                Codigo = cod,
                Nombre = nom
            };

            var resultado = await _productoDao.CrearCategoria(categoria);
            if (resultado == ResultadoOperacionCategoria.Duplicado)
            {
                NotificarAviso("Ya existe una categoría con ese código o nombre.");
                return RedirectToAction(nameof(Index));
            }

            NotificarExito($"Categoría \"{nom}\" creada correctamente.");
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [Authorize(Roles = "ADMIN")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarEstadoCategoria(int id, bool? activo)
        {
            if (id <= 0 || activo is null)
                return BadRequest();

            var resultado = await _productoDao.CambiarEstadoCategoria(id, activo.Value);
            if (resultado == ResultadoOperacionCategoria.NoEncontrado)
                return NotFound();

            if (activo.Value)
                NotificarExito("Categoría activada correctamente.");
            else
                NotificarAviso("Categoría desactivada.");

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        [Authorize(Roles = "ADMIN")]
        public async Task<IActionResult> Crear()
        {
            var modelo = new ProductoFormViewModel
            {
                Activo = true,
                ControlaStock = true,
                UnidadMedida = UnidadMedidaSunat.Unidad.Codigo,
                TipoAfectacionIgv = TipoAfectacionIgvSunat.Gravado.Codigo,
                Categorias = await _productoDao.ListarCategorias(soloActivas: true)
            };

            return View("Formulario", modelo);
        }

        [HttpPost]
        [Authorize(Roles = "ADMIN")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear(ProductoFormViewModel modelo)
        {
            NormalizarReglasFormulario(modelo);

            if (!ModelState.IsValid)
            {
                modelo.Categorias = await _productoDao.ListarCategorias(soloActivas: true);
                return View("Formulario", modelo);
            }

            var producto = MapearProducto(modelo);
            var resultado = await _productoDao.Crear(producto);

            if (resultado != ResultadoOperacionProducto.Exito)
            {
                AgregarErrorOperacion(resultado, modelo);
                modelo.Categorias = await _productoDao.ListarCategorias(soloActivas: true);
                return View("Formulario", modelo);
            }

            NotificarExito($"Producto \"{producto.Nombre.Trim()}\" creado correctamente.");
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        [Authorize(Roles = "ADMIN")]
        public async Task<IActionResult> Editar(int id)
        {
            var producto = await _productoDao.ObtenerPorId(id);
            if (producto == null)
                return NotFound();

            var modelo = new ProductoFormViewModel
            {
                ProductoId = producto.ProductoId,
                Sku = producto.Sku,
                CodigoBarras = producto.CodigoBarras,
                Nombre = producto.Nombre,
                Marca = producto.Marca,
                CategoriaId = producto.CategoriaId,
                UnidadMedida = producto.UnidadMedida,
                TipoAfectacionIgv = producto.TipoAfectacionIgv,
                PrecioVentaActual = producto.PrecioVenta,
                PrecioCostoActual = producto.PrecioCosto,
                ControlaStock = producto.ControlaStock,
                Activo = producto.Activo,
                Categorias = await ObtenerCategoriasParaEdicion(producto.CategoriaId)
            };
            return View("Formulario", modelo);
        }

        [HttpPost]
        [Authorize(Roles = "ADMIN")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Editar(int id, ProductoFormViewModel modelo)
        {
            if (id != modelo.ProductoId)
                return BadRequest();

            NormalizarReglasFormulario(modelo);

            if (!ModelState.IsValid)
            {
                await CargarContextoEdicion(modelo);
                return View("Formulario", modelo);
            }

            var producto = MapearProducto(modelo);
            var resultado = await _productoDao.Actualizar(producto);

            if (resultado == ResultadoOperacionProducto.NoEncontrado)
                return NotFound();

            if (resultado != ResultadoOperacionProducto.Exito)
            {
                AgregarErrorOperacion(resultado, modelo);
                await CargarContextoEdicion(modelo);
                return View("Formulario", modelo);
            }

            NotificarExito($"Ficha del producto \"{producto.Nombre.Trim()}\" actualizada correctamente.");
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        [Authorize(Roles = "ADMIN")]
        public async Task<IActionResult> EditarPrecio(int id)
        {
            var producto = await _productoDao.ObtenerPorId(id);
            if (producto == null)
                return NotFound();

            var modelo = new ProductoPrecioViewModel
            {
                ProductoId = producto.ProductoId,
                Sku = producto.Sku,
                Nombre = producto.Nombre,
                Marca = producto.Marca,
                CategoriaNombre = producto.CategoriaNombre,
                TipoAfectacionIgv = producto.TipoAfectacionIgv,
                PrecioVentaActual = producto.PrecioVenta,
                PrecioCostoActual = producto.PrecioCosto,
                PrecioVenta = producto.PrecioVenta,
                PrecioCosto = producto.PrecioCosto,
                Historial = await _productoDao.ListarHistorialPrecios(producto.ProductoId)
            };

            return View(modelo);
        }

        [HttpPost]
        [Authorize(Roles = "ADMIN")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditarPrecio(int id, ProductoPrecioViewModel modelo)
        {
            if (id != modelo.ProductoId)
                return BadRequest();

            var productoActual = await _productoDao.ObtenerPorId(id);
            if (productoActual == null)
                return NotFound();

            if (!ModelState.IsValid)
            {
                await CompletarContextoPrecio(modelo, productoActual);
                return View(modelo);
            }

            bool sinCambios = productoActual.PrecioVenta == modelo.PrecioVenta!.Value
                && productoActual.PrecioCosto == modelo.PrecioCosto;

            if (sinCambios)
            {
                NotificarAviso($"No se detectaron cambios de precio ni costo para \"{productoActual.Sku}\".");
                return RedirectToAction(nameof(Index));
            }

            var usuarioId = SesionUsuario.ObtenerUsuarioId(User);
            var resultado = await _productoDao.ActualizarPrecio(
                id,
                modelo.PrecioVenta!.Value,
                modelo.PrecioCosto,
                usuarioId,
                modelo.Motivo);

            if (resultado == ResultadoOperacionProducto.NoEncontrado)
                return NotFound();

            NotificarExito($"Precio del producto \"{productoActual.Sku}\" actualizado a S/ {modelo.PrecioVenta.Value:N2}.");
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [Authorize(Roles = "ADMIN")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarEstado(
            int id,
            bool? activo,
            string? busqueda,
            bool? soloActivos,
            int? categoriaId,
            int? pagina,
            int? tamanoPagina)
        {
            if (id <= 0 || activo is null)
                return BadRequest();

            var resultado = await _productoDao.CambiarEstado(id, activo.Value);
            if (resultado == ResultadoOperacionProducto.NoEncontrado)
                return NotFound();

            if (activo.Value)
                NotificarExito("Producto activado correctamente.");
            else
                NotificarAviso("Producto desactivado.");

            return RedirectToAction(nameof(Index), new { busqueda, soloActivos, categoriaId, pagina, tamanoPagina });
        }

        private async Task CargarContextoEdicion(ProductoFormViewModel modelo)
        {
            modelo.Categorias = await ObtenerCategoriasParaEdicion(modelo.CategoriaId);
            var actual = await _productoDao.ObtenerPorId(modelo.ProductoId);
            if (actual != null)
            {
                modelo.PrecioVentaActual = actual.PrecioVenta;
                modelo.PrecioCostoActual = actual.PrecioCosto;
            }
        }

        private async Task CompletarContextoPrecio(ProductoPrecioViewModel modelo, Producto actual)
        {
            modelo.Sku = actual.Sku;
            modelo.Nombre = actual.Nombre;
            modelo.Marca = actual.Marca;
            modelo.CategoriaNombre = actual.CategoriaNombre;
            modelo.TipoAfectacionIgv = actual.TipoAfectacionIgv;
            modelo.PrecioVentaActual = actual.PrecioVenta;
            modelo.PrecioCostoActual = actual.PrecioCosto;
            modelo.Historial = await _productoDao.ListarHistorialPrecios(actual.ProductoId);
        }

        private async Task<List<Categoria>> ObtenerCategoriasParaEdicion(int? categoriaActualId)
        {
            var todas = await _productoDao.ListarCategorias();
            return todas
                .Where(c => c.Activo || c.CategoriaId == categoriaActualId)
                .ToList();
        }

        private static void NormalizarReglasFormulario(ProductoFormViewModel modelo)
        {
            modelo.TipoAfectacionIgv = (modelo.TipoAfectacionIgv ?? string.Empty).Trim();
            if (UnidadMedidaSunat.Obtener(modelo.UnidadMedida).EsServicio)
            {
                modelo.ControlaStock = false;
            }
        }

        private static Producto MapearProducto(ProductoFormViewModel modelo) => new()
        {
            ProductoId = modelo.ProductoId,
            Sku = modelo.Sku,
            CodigoBarras = modelo.CodigoBarras,
            Nombre = modelo.Nombre,
            Marca = modelo.Marca,
            CategoriaId = modelo.CategoriaId,
            UnidadMedida = modelo.UnidadMedida,
            TipoAfectacionIgv = modelo.TipoAfectacionIgv,
            PrecioCosto = modelo.PrecioCosto,
            PrecioVenta = modelo.PrecioVenta ?? 0m,
            ControlaStock = modelo.ControlaStock,
            Activo = modelo.Activo
        };

        private void AgregarErrorOperacion(ResultadoOperacionProducto resultado, ProductoFormViewModel modelo)
        {
            if (resultado == ResultadoOperacionProducto.SkuDuplicado)
            {
                ModelState.AddModelError(
                    nameof(modelo.Sku),
                    modelo.EsEdicion
                        ? "El código SKU ya pertenece a otro producto."
                        : "El código SKU ya se encuentra registrado en otro producto.");
            }
            else if (resultado == ResultadoOperacionProducto.CodigoBarrasDuplicado)
            {
                ModelState.AddModelError(
                    nameof(modelo.CodigoBarras),
                    "El código de barras ya pertenece a otro producto.");
            }
            else if (resultado == ResultadoOperacionProducto.CategoriaInvalida)
            {
                ModelState.AddModelError(
                    nameof(modelo.CategoriaId),
                    "La categoría seleccionada no existe o está inactiva.");
            }
        }
    }
}
