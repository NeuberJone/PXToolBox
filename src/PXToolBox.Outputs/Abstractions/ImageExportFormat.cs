namespace PXToolBox.Outputs.Abstractions
{
    /// <summary>
    /// Formatos de arquivo de "Exportar imagem em alta resolução" — o mesmo conjunto de opções do
    /// diálogo "Formato de Imagem" do SISBolt (prints em Referência/, 2026-11-24), para quem já
    /// conhece esse fluxo de exportação de peças de formato grande. Metadados de cada um (rótulo,
    /// extensão, família) em <see cref="ImageExportFormatCatalog"/> — este tipo nunca aparece na UI.
    /// </summary>
    public enum ImageExportFormat
    {
        Jpeg,
        Png,

        /// <summary>PDF 1.7, cor nativa de cada objeto (sem forçar RGB nem CMYK).</summary>
        PdfAcrobatDc,

        /// <summary>PDF 1.7, cor forçada no modo escolhido (CMYK/RGB) — ao contrário de
        /// <see cref="PdfAcrobatDc"/>, que preserva a cor nativa de cada objeto.</summary>
        PdfRgbCmyk,

        PdfAcrobat9,
        PdfX1a2001,
        PdfX32002,
        PdfX42010,
        PdfA1b,
        Eps,
        TiffNone,
        TiffLzw,
        TiffZip,
    }

    public enum ImageExportFormatFamily
    {
        /// <summary>JPEG/PNG/TIFF: Document.ExportBitmap, com largura/altura em pixels explícitas.</summary>
        Raster,

        /// <summary>Document.PDFSettings + Document.PublishToPDF.</summary>
        Pdf,

        /// <summary>EPS: Document.Export (vetorial).</summary>
        Eps,
    }
}
