using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MiniVentas.Data;
using MiniVentas.Dtos.Comun;
using MiniVentas.Dtos.Ventas;
using MiniVentas.Integrations.Sunat;
using MiniVentas.Models;
using MiniVentas.Models.Enums;
using MiniVentas.Security;
using MiniVentas.ViewModels.Shared;
using MiniVentas.ViewModels.Ventas;

namespace MiniVentas.Controllers
{
    [Authorize]
    public class VentaController : ControladorBase
    {
        private readonly VentaDao _ventaDao;
        private readonly ClienteDao _clienteDao;
        private readonly TiendaDao _tiendaDao;
        private readonly SunatOptions _sunatOptions;

        public VentaController(
            VentaDao ventaDao,
            ClienteDao clienteDao,
            TiendaDao tiendaDao,
            IOptions<SunatOptions> sunatOptions)
        {
            _ventaDao = ventaDao;
            _clienteDao = clienteDao;
            _tiendaDao = tiendaDao;
            _sunatOptions = sunatOptions.Value;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            string? busqueda,
            int? tiendaId,
            DateOnly? fechaDesde,
            DateOnly? fechaHasta,
            int? pagina,
            int? tamanoPagina)
        {
            bool esAdmin = User.IsInRole("ADMIN");
            int paginaActual = PaginacionViewModel.NormalizarPagina(pagina);
            int tamano = PaginacionViewModel.NormalizarTamano(tamanoPagina);
            int? tiendaFiltro = esAdmin ? tiendaId : SesionUsuario.ObtenerTiendaId(User);

            var vm = new VentaIndexViewModel
            {
                Busqueda = busqueda,
                TiendaId = esAdmin ? tiendaId : null,
                FechaDesde = fechaDesde,
                FechaHasta = fechaHasta,
                EsAdmin = esAdmin,
                Paginacion = new PaginacionViewModel
                {
                    PaginaActual = paginaActual,
                    TamanoPagina = tamano,
                    EtiquetaRegistros = "ventas",
                    Accion = "Index",
                    ParametrosRuta = new Dictionary<string, string?>
                    {
                        ["busqueda"] = busqueda,
                        ["tiendaId"] = esAdmin ? tiendaId?.ToString() : null,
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
                var (paginado, totalConfirmado) = await _ventaDao.ListarVentas(
                    busqueda,
                    tiendaFiltro,
                    null,
                    null,
                    fechaDesde,
                    fechaHasta,
                    paginaActual,
                    tamano);

                vm.Ventas = paginado.Items;
                vm.TotalAcumulado = totalConfirmado;
                vm.Paginacion.PaginaActual = paginado.PaginaActual;
                vm.Paginacion.TamanoPagina = paginado.TamanoPagina;
                vm.Paginacion.TotalRegistros = paginado.TotalRegistros;
            }

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> Pos()
        {
            var vendedorId = SesionUsuario.ObtenerVendedorId(User);
            var tiendaId = SesionUsuario.ObtenerTiendaId(User);

            var vm = new PosViewModel
            {
                VendedorId = vendedorId,
                VendedorNombre = SesionUsuario.ObtenerNombreCompleto(User)
            };

            if (!vendedorId.HasValue || !tiendaId.HasValue)
            {
                vm.PuedeVender = false;
                vm.MotivoBloqueo = "Tu usuario no tiene un perfil de vendedor ni tienda asignada para operar el punto de venta.";
                return View(vm);
            }

            var contexto = await _ventaDao.ObtenerContextoPos(tiendaId.Value);
            vm.Tienda = contexto.Tienda;
            vm.Series = contexto.Series;
            vm.MediosPago = contexto.MediosPago;
            vm.Transportistas = contexto.Transportistas;
            vm.ClienteVarios = contexto.ClienteVarios;

            if (contexto.Tienda is not { Activo: true })
            {
                vm.PuedeVender = false;
                vm.MotivoBloqueo = "Tu tienda asignada no existe o se encuentra inactiva.";
                return View(vm);
            }

            if (contexto.Series.Count == 0)
            {
                vm.PuedeVender = false;
                vm.MotivoBloqueo = "Tu tienda no tiene series activas de comprobantes configuradas.";
                return View(vm);
            }

            if (contexto.MediosPago.Count == 0)
            {
                vm.PuedeVender = false;
                vm.MotivoBloqueo = "No hay medios de pago activos configurados en el sistema.";
                return View(vm);
            }

            if (contexto.ClienteVarios == null)
            {
                vm.PuedeVender = false;
                vm.MotivoBloqueo = "No se encontró el cliente genérico (CLIENTES VARIOS) en la base de datos.";
                return View(vm);
            }

            vm.PuedeVender = true;
            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> BuscarProductos(string? termino)
        {
            var filtro = termino?.Trim();
            if (string.IsNullOrEmpty(filtro) || filtro.Length < 3)
                return Ok(Array.Empty<ProductoPosDto>());

            var tiendaId = SesionUsuario.ObtenerTiendaId(User);
            if (!tiendaId.HasValue)
                return Ok(Array.Empty<ProductoPosDto>());

            var resultado = await _ventaDao.BuscarProductosPos(tiendaId.Value, filtro);
            return Ok(resultado);
        }

        [HttpGet]
        public async Task<IActionResult> BuscarClientes(string? termino, string? tipoDocumento)
        {
            var clientes = await _clienteDao.Listar(termino, tipoDocumento);

            var resultado = clientes
                .Take(20)
                .Select(c => new ClientePosDto
                {
                    ClienteId = c.ClienteId,
                    TipoDocumento = c.TipoDocumento,
                    NumeroDocumento = c.NumeroDocumento,
                    Nombre = c.Nombre
                })
                .ToList();

            return Ok(resultado);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearClienteRapido([FromBody] CrearClienteRapidoDto? request)
        {
            if (request == null)
                return BadRequest(new RespuestaErrorDto("Los datos del cliente no son válidos."));

            if (!ModelState.IsValid)
                return BadRequest(new RespuestaErrorDto(ObtenerPrimerErrorModelo()));

            var cliente = new Cliente
            {
                TipoDocumento = request.TipoDocumento,
                NumeroDocumento = request.NumeroDocumento,
                Nombre = request.Nombre,
                OrigenDatos = "MANUAL"
            };

            var resultado = await _clienteDao.Crear(cliente);
            if (resultado == ResultadoOperacionCliente.DocumentoDuplicado)
                return Conflict(new RespuestaErrorDto("Este tipo y número de documento ya se encuentra registrado."));

            if (resultado != ResultadoOperacionCliente.Exito)
                return BadRequest(new RespuestaErrorDto("El tipo de documento seleccionado no es válido."));

            return Ok(new ClientePosDto
            {
                ClienteId = cliente.ClienteId,
                TipoDocumento = cliente.TipoDocumento.Trim(),
                NumeroDocumento = cliente.NumeroDocumento.Trim().ToUpperInvariant(),
                Nombre = cliente.Nombre.Trim().ToUpperInvariant()
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Registrar([FromBody] RegistrarVentaRequestDto? request)
        {
            if (request == null)
                return BadRequest(new RespuestaErrorDto("Los datos de la venta no son válidos."));

            var vendedorId = SesionUsuario.ObtenerVendedorId(User);
            var tiendaId = SesionUsuario.ObtenerTiendaId(User);

            if (!vendedorId.HasValue || !tiendaId.HasValue)
                return BadRequest(new RespuestaErrorDto("Tu usuario no tiene un perfil de vendedor y tienda válidos."));

            if (!SesionUsuario.TieneTiendaActiva(User))
                return BadRequest(new RespuestaErrorDto("Tu tienda asignada se encuentra inactiva."));

            if (!ModelState.IsValid)
                return BadRequest(new RespuestaErrorDto(ObtenerPrimerErrorModelo()));

            var registro = MapearRegistroVenta(request, tiendaId.Value, vendedorId.Value);
            var (resultado, venta) = await _ventaDao.RegistrarVenta(registro);

            if (resultado != ResultadoOperacionVenta.Exito || venta == null)
            {
                var error = new RespuestaErrorDto(ObtenerMensajeError(resultado));
                return resultado == ResultadoOperacionVenta.ConflictoConcurrencia
                    ? Conflict(error)
                    : BadRequest(error);
            }

            return Ok(new RespuestaVentaRegistradaDto(venta, Guid.NewGuid()));
        }

        [HttpGet]
        public async Task<IActionResult> DetalleJson(int id)
        {
            var venta = await _ventaDao.ObtenerVentaPorId(id);
            if (venta == null)
                return NotFound(new RespuestaErrorDto("No se encontró la venta solicitada."));

            if (!TieneAccesoATienda(venta.TiendaId))
                return Forbid();

            return Ok(venta);
        }

        [HttpGet]
        public async Task<IActionResult> Pedido(int id)
        {
            var venta = await _ventaDao.ObtenerVentaPorId(id);
            if (venta == null)
                return NotFound();

            if (!TieneAccesoATienda(venta.TiendaId))
                return Forbid();

            return View("Pedido", CrearTicketViewModel(venta));
        }

        [HttpGet]
        public async Task<IActionResult> Comprobante(int id)
        {
            var venta = await _ventaDao.ObtenerVentaPorId(id);
            if (venta == null)
                return NotFound();

            if (!TieneAccesoATienda(venta.TiendaId))
                return Forbid();

            return View("Comprobante", CrearTicketViewModel(venta));
        }

        private TicketViewModel CrearTicketViewModel(VentaRegistradaDto venta) => new()
        {
            Venta = venta,
            EmisorRuc = _sunatOptions.RucEmisor,
            EmisorRazonSocial = _sunatOptions.RazonSocialEmisor
        };

        [HttpGet]
        public Task<IActionResult> Ticket(int id) => Comprobante(id);

        private bool TieneAccesoATienda(int tiendaIdVenta)
        {
            if (User.IsInRole("ADMIN"))
                return true;

            var tiendaId = SesionUsuario.ObtenerTiendaId(User);
            return tiendaId.HasValue && tiendaId.Value == tiendaIdVenta;
        }

        private static RegistroVentaDto MapearRegistroVenta(
            RegistrarVentaRequestDto request,
            int tiendaId,
            int vendedorId) => new()
        {
            OperacionId = request.OperacionId,
            TiendaId = tiendaId,
            VendedorId = vendedorId,
            ClienteId = request.ClienteId,
            TipoComprobante = request.TipoComprobante,
            Detalles = request.Detalles.Select(d => new RegistroVentaDetalleDto
            {
                ProductoId = d.ProductoId,
                Cantidad = d.Cantidad
            }).ToList(),
            Pagos = request.Pagos.Select(p => new RegistroVentaPagoDto
            {
                MedioPagoId = p.MedioPagoId,
                Monto = p.Monto,
                Referencia = p.Referencia
            }).ToList(),
            Envio = request.Envio == null
                ? null
                : new RegistroVentaEnvioDto
                {
                    PuntoLlegada = request.Envio.PuntoLlegada,
                    Modalidad = request.Envio.Modalidad,
                    TransportistaId = request.Envio.TransportistaId,
                    FechaProgramada = request.Envio.FechaProgramada
                }
        };

        private static string ObtenerMensajeError(ResultadoOperacionVenta resultado) => resultado switch
        {
            ResultadoOperacionVenta.OperacionInvalida => "Los datos de la operación o el tipo de comprobante no son válidos.",
            ResultadoOperacionVenta.TiendaInvalida => "La tienda asignada no existe o se encuentra inactiva.",
            ResultadoOperacionVenta.VendedorInvalido => "El vendedor no está activo o no pertenece a la tienda asignada.",
            ResultadoOperacionVenta.DetalleInvalido => "Agrega al menos un producto con cantidad mayor a cero.",
            ResultadoOperacionVenta.ProductoInvalido => "Uno o más productos del pedido no existen o están inactivos.",
            ResultadoOperacionVenta.ClienteNoEncontrado => "El cliente seleccionado no existe.",
            ResultadoOperacionVenta.FacturaRequiereRuc => "La factura requiere un cliente con RUC.",
            ResultadoOperacionVenta.BoletaSuperaLimiteSinIdentificar => "Una boleta mayor a S/ 700.00 requiere identificar al cliente.",
            ResultadoOperacionVenta.PagoInvalido => "Registra al menos un pago con monto mayor a cero.",
            ResultadoOperacionVenta.MedioPagoInvalido => "Uno o más medios de pago no existen o están inactivos.",
            ResultadoOperacionVenta.ReferenciaPagoRequerida => "Los pagos digitales requieren número de operación.",
            ResultadoOperacionVenta.PagoDigitalExcedeTotal => "Los pagos digitales no pueden superar el total del pedido.",
            ResultadoOperacionVenta.PagoInsuficiente => "El monto pagado es insuficiente para cubrir el total del pedido.",
            ResultadoOperacionVenta.DireccionEnvioRequerida => "La dirección de entrega es obligatoria para registrar un envío.",
            ResultadoOperacionVenta.ModalidadEnvioInvalida => "La modalidad de envío debe ser Privado o Público.",
            ResultadoOperacionVenta.TransportistaInvalido => "Selecciona un transportista activo para envío público.",
            ResultadoOperacionVenta.SerieNoConfigurada => "La tienda no tiene una serie activa configurada para este comprobante.",
            ResultadoOperacionVenta.StockInsuficiente => "Stock insuficiente en tu tienda para uno o más productos del pedido.",
            ResultadoOperacionVenta.ConflictoConcurrencia => "La operación ya fue procesada o hubo un conflicto de serie. Verifica antes de reintentar.",
            _ => "No se pudo registrar la venta."
        };
    }
}
