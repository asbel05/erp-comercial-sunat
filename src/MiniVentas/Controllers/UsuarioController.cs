using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MiniVentas.Data;
using MiniVentas.Models;
using MiniVentas.Models.Enums;
using MiniVentas.Security;
using MiniVentas.ViewModels.Shared;
using MiniVentas.ViewModels.Usuarios;

namespace MiniVentas.Controllers
{
    [Authorize(Roles = "ADMIN")]
    public class UsuarioController : ControladorBase
    {
        private readonly UsuarioDao _usuarioDao;
        private readonly TiendaDao _tiendaDao;
        private readonly IPasswordHasher<Usuario> _passwordHasher;

        public UsuarioController(UsuarioDao usuarioDao, TiendaDao tiendaDao, IPasswordHasher<Usuario> passwordHasher)
        {
            _usuarioDao = usuarioDao;
            _tiendaDao = tiendaDao;
            _passwordHasher = passwordHasher;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? busqueda,
            byte? rolId,
            int? tiendaId,
            bool? soloActivos,
            int? pagina,
            int? tamanoPagina)
        {
            int paginaActual = PaginacionViewModel.NormalizarPagina(pagina);
            int tamano = PaginacionViewModel.NormalizarTamano(tamanoPagina);

            var paginado = await _usuarioDao.ListarPaginado(busqueda, rolId, tiendaId, soloActivos, paginaActual, tamano);
            var tiendas = await _tiendaDao.Listar();
            var vm = new UsuarioIndexViewModel
            {
                Busqueda = busqueda,
                RolId = rolId,
                TiendaId = tiendaId,
                SoloActivos = soloActivos,
                Tiendas = tiendas,
                Usuarios = paginado.Items,
                Paginacion = new PaginacionViewModel
                {
                    PaginaActual = paginado.PaginaActual,
                    TamanoPagina = paginado.TamanoPagina,
                    TotalRegistros = paginado.TotalRegistros,
                    EtiquetaRegistros = "usuarios",
                    Accion = "Index",
                    ParametrosRuta = new Dictionary<string, string?>
                    {
                        ["busqueda"] = busqueda,
                        ["rolId"] = rolId?.ToString(),
                        ["tiendaId"] = tiendaId?.ToString(),
                        ["soloActivos"] = soloActivos?.ToString().ToLowerInvariant()
                    }
                }
            };
            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> Crear()
        {
            var tiendasActivas = await _tiendaDao.Listar(soloActivos: true);
            return View("Formulario", new UsuarioFormViewModel
            {
                RolId = 2,
                Activo = true,
                HabilitarVentas = true,
                TiendaId = tiendasActivas.FirstOrDefault()?.TiendaId,
                TiendasDisponibles = tiendasActivas
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear(UsuarioFormViewModel modelo)
        {
            if (!ModelState.IsValid)
            {
                modelo.TiendasDisponibles = await _tiendaDao.Listar(soloActivos: true);
                return View("Formulario", modelo);
            }

            var usuario = MapearUsuario(modelo);
            usuario.PasswordHash = _passwordHasher.HashPassword(usuario, modelo.Password!);

            var resultado = await _usuarioDao.Crear(usuario);
            if (resultado != ResultadoOperacionUsuario.Exito)
            {
                AgregarErrorOperacion(resultado, modelo);
                modelo.TiendasDisponibles = await _tiendaDao.Listar(soloActivos: true);
                return View("Formulario", modelo);
            }

            NotificarExito($"Usuario \"{usuario.NombreUsuario.Trim().ToLowerInvariant()}\" creado correctamente.");
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Editar(int id)
        {
            var usuario = await _usuarioDao.ObtenerPorId(id);
            if (usuario == null)
                return NotFound();

            var modelo = new UsuarioFormViewModel
            {
                UsuarioId = usuario.UsuarioId,
                NombreUsuario = usuario.NombreUsuario,
                Nombre = usuario.Nombre,
                RolId = usuario.RolId,
                Activo = usuario.Activo,
                HabilitarVentas = usuario.VendedorId.HasValue,
                CodigoVendedor = usuario.CodigoVendedor,
                ZonaVentas = usuario.ZonaVentas,
                TiendaId = usuario.TiendaId,
                TiendasDisponibles = await ObtenerTiendasParaEdicion(usuario.TiendaId)
            };
            return View("Formulario", modelo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Editar(int id, UsuarioFormViewModel modelo)
        {
            if (id != modelo.UsuarioId)
                return BadRequest();

            if (!modelo.Activo && EsUsuarioActual(id))
            {
                ModelState.AddModelError(string.Empty, "No puedes desactivar tu propia cuenta mientras tienes sesión iniciada.");
            }

            if (!ModelState.IsValid)
            {
                modelo.TiendasDisponibles = await ObtenerTiendasParaEdicion(modelo.TiendaId);
                return View("Formulario", modelo);
            }

            var usuario = MapearUsuario(modelo);
            string? nuevoHash = string.IsNullOrEmpty(modelo.Password)
                ? null
                : _passwordHasher.HashPassword(usuario, modelo.Password);

            var resultado = await _usuarioDao.Actualizar(usuario, nuevoHash);
            if (resultado == ResultadoOperacionUsuario.NoEncontrado)
                return NotFound();

            if (resultado != ResultadoOperacionUsuario.Exito)
            {
                AgregarErrorOperacion(resultado, modelo);
                modelo.TiendasDisponibles = await ObtenerTiendasParaEdicion(modelo.TiendaId);
                return View("Formulario", modelo);
            }

            NotificarExito($"Usuario \"{usuario.NombreUsuario.Trim().ToLowerInvariant()}\" actualizado correctamente.");
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CambiarEstado(int id, bool? activo, string? busqueda, byte? rolId, int? tiendaId, bool? soloActivos, int? pagina, int? tamanoPagina)
        {
            if (id <= 0 || activo is null)
                return BadRequest();

            if (!activo.Value && EsUsuarioActual(id))
            {
                NotificarAviso("No puedes desactivar tu propia cuenta en sesión.");
                return RedirectToAction(nameof(Index), new { busqueda, rolId, tiendaId, soloActivos, pagina, tamanoPagina });
            }

            var resultado = await _usuarioDao.CambiarEstado(id, activo.Value);
            if (resultado == ResultadoOperacionUsuario.NoEncontrado)
                return NotFound();

            if (activo.Value)
                NotificarExito("Usuario activado correctamente.");
            else
                NotificarAviso("Usuario desactivado.");

            return RedirectToAction(nameof(Index), new { busqueda, rolId, tiendaId, soloActivos, pagina, tamanoPagina });
        }

        private async Task<List<Tienda>> ObtenerTiendasParaEdicion(int? tiendaActualId)
        {
            var tiendas = await _tiendaDao.Listar(soloActivos: true);
            if (tiendaActualId.HasValue && tiendas.All(t => t.TiendaId != tiendaActualId.Value))
            {
                var tiendaActual = await _tiendaDao.ObtenerPorId(tiendaActualId.Value);
                if (tiendaActual != null)
                {
                    tiendas.Insert(0, tiendaActual);
                }
            }
            return tiendas;
        }

        private static Usuario MapearUsuario(UsuarioFormViewModel modelo)
        {
            bool conVentas = modelo.RolId == 2 || modelo.HabilitarVentas;
            return new Usuario
            {
                UsuarioId = modelo.UsuarioId,
                NombreUsuario = modelo.NombreUsuario,
                Nombre = modelo.Nombre,
                RolId = modelo.RolId!.Value,
                Activo = modelo.Activo,
                CodigoVendedor = conVentas ? modelo.CodigoVendedor : null,
                ZonaVentas = conVentas ? modelo.ZonaVentas : null,
                TiendaId = conVentas ? modelo.TiendaId : null
            };
        }

        private void AgregarErrorOperacion(ResultadoOperacionUsuario resultado, UsuarioFormViewModel modelo)
        {
            switch (resultado)
            {
                case ResultadoOperacionUsuario.UsuarioDuplicado:
                    ModelState.AddModelError(
                        nameof(modelo.NombreUsuario),
                        modelo.EsEdicion
                            ? "El nombre de usuario ya pertenece a otra cuenta."
                            : "El nombre de usuario ya está en uso.");
                    break;
                case ResultadoOperacionUsuario.CodigoVendedorDuplicado:
                    ModelState.AddModelError(nameof(modelo.CodigoVendedor), "El código de vendedor ya pertenece a otro usuario.");
                    break;
                case ResultadoOperacionUsuario.DatosVentasIncompletos:
                    ModelState.AddModelError(string.Empty, "Completa el código de vendedor y la tienda asignada para el perfil de ventas.");
                    break;
                case ResultadoOperacionUsuario.TiendaInvalida:
                    ModelState.AddModelError(nameof(modelo.TiendaId), "La tienda seleccionada no existe o está inactiva.");
                    break;
                case ResultadoOperacionUsuario.VendedorConVentas:
                    ModelState.AddModelError(nameof(modelo.HabilitarVentas), "No puedes deshabilitar el perfil de ventas porque este usuario ya registró pedidos.");
                    break;
            }
        }

        private bool EsUsuarioActual(int usuarioId)
        {
            return SesionUsuario.ObtenerUsuarioId(User) == usuarioId;
        }
    }
}
