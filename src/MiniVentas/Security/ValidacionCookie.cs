using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using MiniVentas.Data;
using MiniVentas.Models;
using System.Security.Claims;

namespace MiniVentas.Security
{
    public class ValidacionCookie : CookieAuthenticationEvents
    {
        private readonly UsuarioDao _usuarioDao;

        public ValidacionCookie(UsuarioDao usuarioDao)
        {
            _usuarioDao = usuarioDao;
        }

        public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
        {
            var principal = context.Principal;
            Usuario? usuario = null;

            if (int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
            {
                usuario = await _usuarioDao.ObtenerPorId(id);
            }

            if (usuario is not { Activo: true })
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(context.Scheme.Name);
                return;
            }

            var huellaCookie = principal?.FindFirstValue(SesionUsuario.ClaimHuellaClave);
            var huellaActual = SesionUsuario.CalcularHuellaClave(usuario.PasswordHash);

            if (string.IsNullOrEmpty(huellaCookie)
                || string.IsNullOrEmpty(huellaActual)
                || !string.Equals(huellaCookie, huellaActual, StringComparison.Ordinal))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(context.Scheme.Name);
                return;
            }

            if (principal?.FindFirstValue(ClaimTypes.Name) == usuario.NombreUsuario &&
                principal?.FindFirstValue(SesionUsuario.ClaimNombreCompleto) == usuario.Nombre &&
                principal?.FindFirstValue(ClaimTypes.Role) == usuario.RolCodigo &&
                principal?.FindFirstValue(SesionUsuario.ClaimVendedorId) == usuario.VendedorId?.ToString() &&
                principal?.FindFirstValue(SesionUsuario.ClaimTiendaId) == usuario.TiendaId?.ToString() &&
                principal?.FindFirstValue(SesionUsuario.ClaimTiendaCodigo) == usuario.TiendaCodigo &&
                principal?.FindFirstValue(SesionUsuario.ClaimTiendaNombre) == usuario.TiendaNombre &&
                principal?.FindFirstValue(SesionUsuario.ClaimTiendaDireccion) == usuario.TiendaDireccion &&
                principal?.FindFirstValue(SesionUsuario.ClaimTiendaActiva) == usuario.TiendaActiva?.ToString())
            {
                return;
            }

            context.ReplacePrincipal(SesionUsuario.CrearPrincipal(usuario));
            context.ShouldRenew = true;
        }
    }
}