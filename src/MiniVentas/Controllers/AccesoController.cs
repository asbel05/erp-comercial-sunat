using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using MiniVentas.Data;
using MiniVentas.Models;
using MiniVentas.Security;
using MiniVentas.ViewModels.Acceso;

namespace MiniVentas.Controllers
{
    public class AccesoController : ControladorBase
    {
        private readonly UsuarioDao _usuarioDao;
        private readonly IPasswordHasher<Usuario> _passwordHasher;

        public AccesoController(UsuarioDao usuarioDao, IPasswordHasher<Usuario> passwordHasher)
        {
            _usuarioDao = usuarioDao;
            _passwordHasher = passwordHasher;
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult IniciarSesion(string? returnUrl = null)
        {
            if (User.Identity is { IsAuthenticated: true })
                return RedirectToAction("Index", "Home");

            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("LoginRateLimit")]
        public async Task<IActionResult> IniciarSesion(LoginViewModel modelo)
        {
            if (!ModelState.IsValid)
                return View(modelo);

            var usuario = await _usuarioDao.ObtenerPorNombreUsuario(modelo.NombreUsuario);
            if (usuario is not { Activo: true })
            {
                ModelState.AddModelError(string.Empty, "Usuario o contraseña incorrectos.");
                return View(modelo);
            }

            var verificacion = _passwordHasher.VerifyHashedPassword(usuario, usuario.PasswordHash, modelo.Password);
            if (verificacion == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError(string.Empty, "Usuario o contraseña incorrectos.");
                return View(modelo);
            }

            var principal = SesionUsuario.CrearPrincipal(usuario);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

            if (!string.IsNullOrEmpty(modelo.ReturnUrl) && Url.IsLocalUrl(modelo.ReturnUrl))
                return Redirect(modelo.ReturnUrl);

            return RedirectToAction("Index", "Home");
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CerrarSesion()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(IniciarSesion));
        }

        [HttpGet]
        [Authorize]
        public IActionResult Denegado()
        {
            return View();
        }
    }
}
