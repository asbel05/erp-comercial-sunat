using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniVentas.Data;
using MiniVentas.Models;
using MiniVentas.Models.Enums;
using MiniVentas.ViewModels.Clientes;
using MiniVentas.ViewModels.Shared;

namespace MiniVentas.Controllers
{
    [Authorize]
    public class ClienteController : ControladorBase
    {
        private readonly ClienteDao _clienteDao;

        public ClienteController(ClienteDao clienteDao)
        {
            _clienteDao = clienteDao;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? busqueda,
            string? tipoDocumento,
            int? pagina,
            int? tamanoPagina)
        {
            int paginaActual = PaginacionViewModel.NormalizarPagina(pagina);
            int tamano = PaginacionViewModel.NormalizarTamano(tamanoPagina);

            var paginado = await _clienteDao.ListarPaginado(busqueda, tipoDocumento, paginaActual, tamano);
            var vm = new ClienteIndexViewModel
            {
                Busqueda = busqueda,
                TipoDocumento = tipoDocumento,
                Clientes = paginado.Items,
                Paginacion = new PaginacionViewModel
                {
                    PaginaActual = paginado.PaginaActual,
                    TamanoPagina = paginado.TamanoPagina,
                    TotalRegistros = paginado.TotalRegistros,
                    EtiquetaRegistros = "clientes",
                    Accion = "Index",
                    ParametrosRuta = new Dictionary<string, string?>
                    {
                        ["busqueda"] = busqueda,
                        ["tipoDocumento"] = tipoDocumento
                    }
                }
            };
            return View(vm);
        }

        [HttpGet]
        public IActionResult Crear()
        {
            return View("Formulario", new ClienteFormViewModel { TipoDocumento = TipoDocumentoSunat.Dni.Codigo });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Crear(ClienteFormViewModel modelo)
        {
            if (!ModelState.IsValid)
                return View("Formulario", modelo);

            var cliente = MapearCliente(modelo);
            var resultado = await _clienteDao.Crear(cliente);

            if (resultado != ResultadoOperacionCliente.Exito)
            {
                AgregarErrorOperacion(resultado, modelo);
                return View("Formulario", modelo);
            }

            NotificarExito($"Cliente \"{cliente.Nombre.Trim().ToUpperInvariant()}\" registrado correctamente.");
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Editar(int id)
        {
            var cliente = await _clienteDao.ObtenerPorId(id);
            if (cliente == null)
                return NotFound();

            var modelo = new ClienteFormViewModel
            {
                ClienteId = cliente.ClienteId,
                TipoDocumento = cliente.TipoDocumento,
                NumeroDocumento = cliente.NumeroDocumento,
                Nombre = cliente.Nombre
            };
            return View("Formulario", modelo);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Editar(int id, ClienteFormViewModel modelo)
        {
            if (id != modelo.ClienteId)
                return BadRequest();

            if (!ModelState.IsValid)
                return View("Formulario", modelo);

            var cliente = MapearCliente(modelo);
            var resultado = await _clienteDao.Actualizar(cliente);

            if (resultado == ResultadoOperacionCliente.NoEncontrado)
                return NotFound();

            if (resultado != ResultadoOperacionCliente.Exito)
            {
                AgregarErrorOperacion(resultado, modelo);
                return View("Formulario", modelo);
            }

            NotificarExito($"Cliente \"{cliente.Nombre.Trim().ToUpperInvariant()}\" actualizado correctamente.");
            return RedirectToAction(nameof(Index));
        }

        private static Cliente MapearCliente(ClienteFormViewModel modelo) => new()
        {
            ClienteId = modelo.ClienteId,
            TipoDocumento = modelo.TipoDocumento,
            NumeroDocumento = modelo.NumeroDocumento,
            Nombre = modelo.Nombre,
            OrigenDatos = "MANUAL"
        };

        private void AgregarErrorOperacion(ResultadoOperacionCliente resultado, ClienteFormViewModel modelo)
        {
            switch (resultado)
            {
                case ResultadoOperacionCliente.DocumentoDuplicado:
                    ModelState.AddModelError(
                        nameof(modelo.NumeroDocumento),
                        modelo.EsEdicion
                            ? "Este tipo y número de documento ya pertenece a otro cliente."
                            : "Este tipo y número de documento ya se encuentra registrado.");
                    break;
                case ResultadoOperacionCliente.DocumentoInvalido:
                    ModelState.AddModelError(nameof(modelo.TipoDocumento), "El tipo de documento seleccionado no es válido.");
                    break;
            }
        }
    }
}
