using MiniVentas.Models;
using MiniVentas.Security;
using System.Security.Claims;

namespace MiniVentas.Tests.Unitarios
{
    public class SesionUsuarioTests
    {
        [Fact]
        public void CalcularHuellaClave_DebeSerDeterministaYCambiarSiCambiaElHash()
        {
            var huella1 = SesionUsuario.CalcularHuellaClave("HASH_ORIGINAL_123");
            var huella1Repetida = SesionUsuario.CalcularHuellaClave("HASH_ORIGINAL_123");
            var huella2 = SesionUsuario.CalcularHuellaClave("HASH_NUEVO_456");

            Assert.NotEmpty(huella1);
            Assert.Equal(huella1, huella1Repetida);
            Assert.NotEqual(huella1, huella2);
            Assert.DoesNotContain("HASH_ORIGINAL_123", huella1);
        }

        [Fact]
        public void CrearPrincipal_DebeAsignarClaimsDeUsuarioTiendaYHuella()
        {
            var usuario = new Usuario
            {
                UsuarioId = 7,
                NombreUsuario = "vendedor1",
                PasswordHash = "AQAAAA_HASH_DEMO",
                Nombre = "Carlos Pérez",
                Activo = true,
                RolCodigo = "VENDEDOR",
                VendedorId = 3,
                TiendaId = 2,
                TiendaCodigo = "TDA-02",
                TiendaNombre = "SUCURSAL CENTRO",
                TiendaDireccion = "Av. Lima 123",
                TiendaActiva = true
            };

            var principal = SesionUsuario.CrearPrincipal(usuario);

            Assert.Equal(7, SesionUsuario.ObtenerUsuarioId(principal));
            Assert.Equal("Carlos Pérez", SesionUsuario.ObtenerNombreCompleto(principal));
            Assert.Equal(3, SesionUsuario.ObtenerVendedorId(principal));
            Assert.Equal(2, SesionUsuario.ObtenerTiendaId(principal));
            Assert.Equal("TDA-02 · SUCURSAL CENTRO", SesionUsuario.ObtenerTiendaEtiqueta(principal));
            Assert.True(SesionUsuario.TieneTiendaActiva(principal));
            Assert.Equal("VENDEDOR", principal.FindFirstValue(ClaimTypes.Role));
            Assert.Equal(
                SesionUsuario.CalcularHuellaClave(usuario.PasswordHash),
                principal.FindFirstValue(SesionUsuario.ClaimHuellaClave));
        }
    }
}
