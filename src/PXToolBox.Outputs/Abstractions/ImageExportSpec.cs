namespace PXToolBox.Outputs.Abstractions
{
    /// <summary>
    /// O que <see cref="ICorelDocument.ExportSelectionAsImage"/> precisa para gerar um arquivo a partir
    /// da seleção atual. Largura/altura em pixels já vêm calculadas por quem chama (a partir do tamanho
    /// físico real da seleção e do DPI pedido) — a própria exportação nunca recalcula nem reduz esses
    /// números sozinha, ao contrário do diálogo "Exportar" do CorelDRAW com peças muito grandes (ver
    /// ImageExportService).
    /// </summary>
    public sealed class ImageExportSpec
    {
        public ImageExportFormat Format { get; set; }
        public ImageExportColorMode ColorMode { get; set; }

        /// <summary>DPI pedido — usado como ResolutionX/Y (formatos raster) ou como resolução de
        /// downsample de bitmaps embutidos (PDF).</summary>
        public int Dpi { get; set; }

        /// <summary>Só para formatos raster (JPEG/PNG/TIFF). Ignorado para PDF/EPS (vetoriais).</summary>
        public int WidthPixels { get; set; }

        /// <summary>Só para formatos raster. Ignorado para PDF/EPS.</summary>
        public int HeightPixels { get; set; }

        /// <summary>Só para PNG: fundo transparente em vez de branco.</summary>
        public bool PngTransparentBackground { get; set; }
    }
}
