using PXToolBox.Outputs.Abstractions;

namespace PXToolBox.Outputs.Tools
{
    /// <summary>Opções escolhidas na janela de "Exportar imagem em alta resolução" — igual ao diálogo
    /// "Formato de Imagem" do SISBolt (prints em Referência/, 2026-11-24).</summary>
    public sealed class ImageExportOptions
    {
        public ImageExportFormat Format { get; set; }
        public ImageExportColorMode ColorMode { get; set; }
        public int Dpi { get; set; } = 150;

        /// <summary>"[PNG] Exportar com fundo transparente".</summary>
        public bool PngTransparentBackground { get; set; }

        /// <summary>"[PDF] Converter em Bitmap antes de exportar".</summary>
        public bool PdfConvertToBitmapBeforeExport { get; set; }

        /// <summary>"[PDF] Bitmap com transparência" — só importa com
        /// <see cref="PdfConvertToBitmapBeforeExport"/> marcado.</summary>
        public bool PdfBitmapWithTransparency { get; set; }

        /// <summary>Nome escolhido pra arquivo exportado, em vez do nome de cada objeto/grupo no
        /// Corel. Null/vazio = usa o nome do objeto (comportamento original). Com um nome
        /// escolhido e mais de um arquivo sendo exportado junto, cada um recebe o MESMO nome com
        /// " (1)", " (2)"… (ver <see cref="ImageExportService"/>) — nunca o nome puro repetido
        /// (sobrescreveria um arquivo no outro).</summary>
        public string? CustomFileName { get; set; }

        /// <summary>Modo Reposição (pedido do usuário, 2026-12-28): ignora <see
        /// cref="CustomFileName"/> e nomeia cada arquivo "&lt;<see
        /// cref="OutputPreparationService.ReplacementFileNamePlaceholder"/>&gt; - &lt;tecido do
        /// bloco&gt;" — o operador e o número da reposição não vêm do PX, ficam como texto
        /// literal pro usuário trocar ao renomear o arquivo depois.</summary>
        public bool ReplacementMode { get; set; }
    }
}
