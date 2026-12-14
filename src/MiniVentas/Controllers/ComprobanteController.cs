using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniVentas.Data;
using MiniVentas.Security;
using MiniVentas.ViewModels.Comprobantes;
using MiniVentas.ViewModels.Shared;

namespace MiniVentas.Controllers
{
    [Authorize]
    public class ComprobanteController : ControladorBase
    {
        private readonly ComprobanteDao _comprobanteDao;
        private readonly TiendaDao _tiendaDao;

        public ComprobanteController(ComprobanteDao comprobanteDao, TiendaDao tiendaDao)
        {
            _comprobanteDao = comprobanteDao;
            _tiendaDao = tiendaDao;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? busqueda,
            int? tiendaId,
            string? tipoComprobante,
            string? estadoCodigo,
            DateOnly? fechaDesde,
            DateOnly? fechaHasta,
            int? pagina,
            int? tamanoPagina)
        {
            bool esAdmin = User.IsInRole("ADMIN");
            int paginaActual = PaginacionViewModel.NormalizarPagina(pagina);
            int tamano = PaginacionViewModel.NormalizarTamano(tamanoPagina);
            int? tiendaFiltro = esAdmin ? tiendaId : SesionUsuario.ObtenerTiendaId(User);

            var vm = new ComprobanteIndexViewModel
            {
                Busqueda = busqueda,
                TiendaId = esAdmin ? tiendaId : null,
                TipoComprobante = tipoComprobante,
                EstadoCodigo = estadoCodigo,
                FechaDesde = fechaDesde,
                FechaHasta = fechaHasta,
                EsAdmin = esAdmin,
                Paginacion = new PaginacionViewModel
                {
                    PaginaActual = paginaActual,
                    TamanoPagina = tamano,
                    EtiquetaRegistros = "comprobantes",
                    Accion = "Index",
                    ParametrosRuta = new Dictionary<string, string?>
                    {
                        ["busqueda"] = busqueda,
                        ["tiendaId"] = esAdmin ? tiendaId?.ToString() : null,
                        ["tipoComprobante"] = tipoComprobante,
                        ["estadoCodigo"] = estadoCodigo,
                        ["fechaDesde"] = fechaDesde?.ToString("yyyy-MM-dd"),
                        ["fechaHasta"] = fechaHasta?.ToString("yyyy-MM-dd")
                    }
                }
            };

            if (esAdmin)
            {
                vm.Tiendas = await _tiendaDao.Listar();
            }

            if (esAdmin || tiendaFiltro.HasValue)
            {
                var (paginado, totalPendientes, totalEmitidos, totalRechazados) = await _comprobanteDao.Listar(
                    busqueda,
                    tiendaFiltro,
                    tipoComprobante,
                    estadoCodigo,
                    fechaDesde,
                    fechaHasta,
                    paginaActual,
                    tamano);

                vm.Comprobantes = paginado.Items;
                vm.TotalPendientes = totalPendientes;
                vm.TotalEmitidos = totalEmitidos;
                vm.TotalRechazados = totalRechazados;
                vm.Paginacion.PaginaActual = paginado.PaginaActual;
                vm.Paginacion.TamanoPagina = paginado.TamanoPagina;
                vm.Paginacion.TotalRegistros = paginado.TotalRegistros;
            }

            return View(vm);
        }
    }
}
