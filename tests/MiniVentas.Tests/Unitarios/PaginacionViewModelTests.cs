using MiniVentas.ViewModels.Shared;

namespace MiniVentas.Tests.Unitarios
{
    public class PaginacionViewModelTests
    {
        [Theory]
        [InlineData(null, 1)]
        [InlineData(0, 1)]
        [InlineData(-5, 1)]
        [InlineData(3, 3)]
        public void NormalizarPagina_DebeDevolverMinimoUno(int? entrada, int esperado)
        {
            Assert.Equal(esperado, PaginacionViewModel.NormalizarPagina(entrada));
        }

        [Theory]
        [InlineData(null, 25)]
        [InlineData(10, 25)]
        [InlineData(25, 25)]
        [InlineData(50, 50)]
        [InlineData(100, 100)]
        [InlineData(500, 25)]
        public void NormalizarTamano_DebePermitirSoloTamanosValidos(int? entrada, int esperado)
        {
            Assert.Equal(esperado, PaginacionViewModel.NormalizarTamano(entrada));
        }

        [Fact]
        public void PropiedadesCalculadas_DebenReflejarRangoYTotalesCorrectos()
        {
            var vm = new PaginacionViewModel
            {
                PaginaActual = 2,
                TamanoPagina = 25,
                TotalRegistros = 63
            };

            Assert.Equal(3, vm.TotalPaginas);
            Assert.Equal(26, vm.Desde);
            Assert.Equal(50, vm.Hasta);
            Assert.True(vm.TieneAnterior);
            Assert.True(vm.TieneSiguiente);
        }

        [Fact]
        public void ObtenerPaginasVisibles_ConMuchasPaginas_DebeIncluirElipsis()
        {
            var vm = new PaginacionViewModel
            {
                PaginaActual = 6,
                TamanoPagina = 25,
                TotalRegistros = 303
            };

            var paginas = vm.ObtenerPaginasVisibles();

            Assert.Equal([1, null, 5, 6, 7, null, 13], paginas);
        }

        [Fact]
        public void ConstruirRuta_DebeConservarFiltrosActivosYOmitirVacios()
        {
            var vm = new PaginacionViewModel
            {
                TamanoPagina = 50,
                ParametrosRuta = new Dictionary<string, string?>
                {
                    ["busqueda"] = "POLO",
                    ["categoriaId"] = "1",
                    ["soloActivos"] = null,
                    ["vacio"] = "   "
                }
            };

            var ruta = vm.ConstruirRuta(4);

            Assert.Equal("POLO", ruta["busqueda"]);
            Assert.Equal("1", ruta["categoriaId"]);
            Assert.Equal("4", ruta["pagina"]);
            Assert.Equal("50", ruta["tamanoPagina"]);
            Assert.False(ruta.ContainsKey("soloActivos"));
            Assert.False(ruta.ContainsKey("vacio"));
        }
    }
}
