namespace MiniVentas.Dtos.Comun
{
    public class ResultadoPaginadoDto<T>
    {
        public List<T> Items { get; set; } = [];
        public int TotalRegistros { get; set; }
        public int PaginaActual { get; set; } = 1;
        public int TamanoPagina { get; set; } = 25;
    }
}
