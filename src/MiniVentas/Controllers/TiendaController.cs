using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniVentas.Data;
using MiniVentas.Models;
using MiniVentas.Models.Enums;
using MiniVentas.ViewModels.Shared;
using MiniVentas.ViewModels.Tiendas;

namespace MiniVentas.Controllers
{
    [Authorize(Roles = "ADMIN")]
    public class TiendaController : ControladorBase
    {
        private readonly TiendaDao _tiendaDao;

        public TiendaController(TiendaDao tiendaDao)
        {
            _tiendaDao = tiendaDao;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? busqueda,
            bool? soloActivos,
            int? pagina,
            int? tamanoPagina)
        {
            int paginaActual = PaginacionViewModel.NormalizarPagina(pagina);
            int tamano = PaginacionViewModel.NormalizarTamano(tamanoPagina);

            var paginado = await _tiendaDao.ListarPaginado(busqueda, soloActivos, paginaActual, tamano);
            var vm = new TiendaIndexViewModel
            {
                Busqueda = busqueda,
                SoloActivos = soloActivos,
                Tiendas = paginado.Items,
                Paginacion = new PaginacionViewModel
                {
                    PaginaActual = paginado.PaginaActual,
                    TamanoPagina = paginado.TamanoPagina,
                    TotalRegistros = paginado.TotalRegistros,
                    EtiquetaRegistros = "tiendas",
                    Accion = "Index",
                    ParametrosRuta = new Dictionary<string, string?>
                    {
                        ["busqueda"] = busqueda,
                        ["soloActivos"] = soloActivos?.ToString().ToLowerInvariant()
                    }
                }
            };
            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> Crear()
        {
            var (serieBoleta, serieFactura) = await _tiendaDao.SugerirProximasSeries();
            return View("Formulario", new TiendaFormViewModel
            {
                SerieBoleta = serieBoleta,
                SerieFactura = serieFactura,
                Activo = true
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear(TiendaFormViewModel modelo)
        {
            if (!ModelState.IsValid)
                return View("Formulario", modelo);

            var tienda = MapearTienda(modelo);
            var resultado = await _tiendaDao.Crear(tienda);

            if (resultado != ResultadoOperacionTienda.Exito)
            {
                AgregarErrorOperacion(resultado, modelo);
                return View("Formulario", modelo);
            }

            NotificarExito($"Tienda \"{tienda.Nombre.Trim().ToUpperInvariant()}\" creada correctamente con series {tienda.SerieBoleta!.Trim().ToUpperInvariant()} / {tienda.SerieFactura!.Trim().ToUpperInvariant()}.");
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Editar(int id)
        {
            var tienda = await _tiendaDao.ObtenerPorId(id);
            if (tienda == null)
                return NotFound();

            var modelo = new TiendaFormViewModel
            {
                TiendaId = tienda.TiendaId,
                Codigo = tienda.Codigo,
                Nombre = tienda.Nombre,
                Direccion = tienda.Direccion,
                Telefono = tienda.Telefono,
                SerieBoleta = tienda.SerieBoleta,
                CorrelativoBoleta = tienda.CorrelativoBoleta,
                SerieFactura = tienda.SerieFactura,
                CorrelativoFactura = tienda.CorrelativoFactura,
                Activo = tienda.Activo
            };

            return View("Formulario", modelo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Editar(int id, TiendaFormViewModel modelo)
        {
            if (id != modelo.TiendaId)
                return BadRequest();

            if (!ModelState.IsValid)
            {
                await CargarDatosSoloLectura(id, modelo);
                return View("Formulario", modelo);
            }

            var tienda = MapearTienda(modelo);
            var resultado = await _tiendaDao.Actualizar(tienda);

            if (resultado == ResultadoOperacionTienda.NoEncontrado)
                return NotFound();

            if (resultado != ResultadoOperacionTienda.Exito)
            {
                AgregarErrorOperacion(resultado, modelo);
                await CargarDatosSoloLectura(id, modelo);
                return View("Formulario", modelo);
            }

            NotificarExito($"Tienda \"{tienda.Nombre.Trim().ToUpperInvariant()}\" actualizada correctamente.");
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarEstado(int id, bool? activo, string? busqueda, bool? soloActivos, int? pagina, int? tamanoPagina)
        {
            if (id <= 0 || activo is null)
                return BadRequest();

            var resultado = await _tiendaDao.CambiarEstado(id, activo.Value);
            if (resultado == ResultadoOperacionTienda.NoEncontrado)
                return NotFound();

            if (resultado == ResultadoOperacionTienda.UltimaTiendaActiva)
            {
                NotificarAviso("No se puede desactivar la única tienda activa del sistema.");
            }
            else if (activo.Value)
            {
                NotificarExito("Tienda activada correctamente.");
            }
            else
            {
                NotificarAviso("Tienda desactivada.");
            }

            return RedirectToAction(nameof(Index), new { busqueda, soloActivos, pagina, tamanoPagina });
        }

        private static Tienda MapearTienda(TiendaFormViewModel modelo) => new()
        {
            TiendaId = modelo.TiendaId,
            Codigo = modelo.Codigo,
            Nombre = modelo.Nombre,
            Direccion = modelo.Direccion,
            Telefono = modelo.Telefono,
            SerieBoleta = modelo.SerieBoleta,
            SerieFactura = modelo.SerieFactura,
            Activo = modelo.Activo
        };

        private void AgregarErrorOperacion(ResultadoOperacionTienda resultado, TiendaFormViewModel modelo)
        {
            switch (resultado)
            {
                case ResultadoOperacionTienda.CodigoDuplicado:
                    ModelState.AddModelError(
                        nameof(modelo.Codigo),
                        modelo.EsEdicion
                            ? "El código de tienda ya pertenece a otra sucursal."
                            : "El código de tienda ya se encuentra registrado.");
                    break;
                case ResultadoOperacionTienda.SerieDuplicada:
                    ModelState.AddModelError(string.Empty, "Una de las series de comprobante (Boleta o Factura) ya está asignada a otra tienda.");
                    break;
                case ResultadoOperacionTienda.SerieInvalida:
                    ModelState.AddModelError(string.Empty, "Verifica el formato de las series (Boleta: B001, Factura: F001).");
                    break;
                case ResultadoOperacionTienda.UltimaTiendaActiva:
                    ModelState.AddModelError(nameof(modelo.Activo), "No puedes desactivar la única tienda activa del sistema.");
                    break;
            }
        }

        private async Task CargarDatosSoloLectura(int id, TiendaFormViewModel modelo)
        {
            var actual = await _tiendaDao.ObtenerPorId(id);
            if (actual == null)
                return;

            modelo.SerieBoleta = actual.SerieBoleta;
            modelo.CorrelativoBoleta = actual.CorrelativoBoleta;
            modelo.SerieFactura = actual.SerieFactura;
            modelo.CorrelativoFactura = actual.CorrelativoFactura;
        }
    }
}
