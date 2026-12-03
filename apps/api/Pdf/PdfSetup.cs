using QuestPDF.Infrastructure;

namespace ImobiManager.Api.Pdf;

/// <summary>
/// Configura a licença Community do QuestPDF (gratuita para empresas com
/// receita anual &lt; US$ 1M; acima disso é necessária licença paga).
/// </summary>
internal static class PdfSetup
{
    private static readonly object Lock = new();
    private static bool _inicializado;

    public static void Inicializar()
    {
        lock (Lock)
        {
            if (_inicializado) return;
            QuestPDF.Settings.License = LicenseType.Community;
            _inicializado = true;
        }
    }
}
