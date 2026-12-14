namespace MiniVentas.ViewModels.Shared
{
    public class PaginacionViewModel
    {
        public const int TamanoPorDefecto = 25;
        public static readonly int[] TamanosDisponibles = [25, 50, 100];

        public int PaginaActual { get; set; } = 1;
        public int TamanoPagina { get; set; } = TamanoPorDefecto;
        public int TotalRegistros { get; set; }
        public string EtiquetaRegistros { get; set; } = "registros";
        public string Accion { get; set; } = "Index";
        public string? Controlador { get; set; }
        public Dictionary<string, string?> ParametrosRuta { get; set; } = [];

        public int TotalPaginas => TotalRegistros <= 0
            ? 1
            : (int)Math.Ceiling((double)TotalRegistros / TamanoPagina);

        public bool TieneAnterior => PaginaActual > 1;
        public bool TieneSiguiente => PaginaActual < TotalPaginas;

        public int Desde => TotalRegistros <= 0 ? 0 : ((PaginaActual - 1) * TamanoPagina) + 1;
        public int Hasta => Math.Min(PaginaActual * TamanoPagina, TotalRegistros);

        public static int NormalizarPagina(int? pagina) => pagina is > 0 ? pagina.Value : 1;

        public static int NormalizarTamano(int? tamanoPagina) =>
            tamanoPagina.HasValue && TamanosDisponibles.Contains(tamanoPagina.Value)
                ? tamanoPagina.Value
                : TamanoPorDefecto;

        public Dictionary<string, string> ConstruirRuta(int pagina)
        {
            var ruta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in ParametrosRuta)
            {
                if (!string.IsNullOrWhiteSpace(kv.Value))
                    ruta[kv.Key] = kv.Value;
            }
            ruta["pagina"] = pagina.ToString();
            ruta["tamanoPagina"] = TamanoPagina.ToString();
            return ruta;
        }

        public List<int?> ObtenerPaginasVisibles()
        {
            var total = TotalPaginas;
            var actual = Math.Clamp(PaginaActual, 1, total);
            var resultado = new List<int?>();

            if (total <= 7)
            {
                for (int i = 1; i <= total; i++)
                    resultado.Add(i);
                return resultado;
            }

            resultado.Add(1);

            int inicio = Math.Max(2, actual - 1);
            int fin = Math.Min(total - 1, actual + 1);

            if (actual <= 3)
                fin = 4;
            else if (actual >= total - 2)
                inicio = total - 3;

            if (inicio > 2)
                resultado.Add(null);

            for (int i = inicio; i <= fin; i++)
                resultado.Add(i);

            if (fin < total - 1)
                resultado.Add(null);

            resultado.Add(total);
            return resultado;
        }
    }
}
