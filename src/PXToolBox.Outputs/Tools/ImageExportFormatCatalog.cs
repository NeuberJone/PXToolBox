using System;
using System.Collections.Generic;
using System.Linq;
using PXToolBox.Outputs.Abstractions;

namespace PXToolBox.Outputs.Tools
{
    /// <summary>Metadados de cada <see cref="ImageExportFormat"/>: fonte única, usada tanto pela janela
    /// (rótulo do combo) quanto por <see cref="ImageExportService"/> (extensão do arquivo) e pelo adaptador
    /// real (família — qual caminho do COM usar).</summary>
    public sealed class ImageExportFormatInfo
    {
        public ImageExportFormat Format { get; }

        /// <summary>Rótulo do combo "Formato de imagem", igual ao do SISBolt (ver Referência/).</summary>
        public string DisplayLabel { get; }

        public string FileExtension { get; }

        public ImageExportFormatFamily Family { get; }

        /// <summary>Só true para PNG: o único formato com a opção "Exportar com fundo transparente".</summary>
        public bool SupportsTransparentBackground { get; }

        /// <summary>PDF/X-1a, X-3 e X-4: perfis de prova gráfica que exigem CMYK — "Modo de cor" é
        /// ignorado e a exportação força CMYK, não importa o que esteja selecionado.</summary>
        public bool ColorModeIsFixedCmyk { get; }

        public ImageExportFormatInfo(ImageExportFormat format, string displayLabel, string fileExtension,
            ImageExportFormatFamily family, bool supportsTransparentBackground, bool colorModeIsFixedCmyk)
        {
            Format = format;
            DisplayLabel = displayLabel;
            FileExtension = fileExtension;
            Family = family;
            SupportsTransparentBackground = supportsTransparentBackground;
            ColorModeIsFixedCmyk = colorModeIsFixedCmyk;
        }
    }

    public static class ImageExportFormatCatalog
    {
        public static IReadOnlyList<ImageExportFormatInfo> All { get; } = new[]
        {
            new ImageExportFormatInfo(ImageExportFormat.Jpeg, "JPEG", ".jpg", ImageExportFormatFamily.Raster, false, false),
            new ImageExportFormatInfo(ImageExportFormat.Png, "PNG", ".png", ImageExportFormatFamily.Raster, true, false),
            new ImageExportFormatInfo(ImageExportFormat.PdfAcrobatDc, "PDF (Acrobat DC)", ".pdf", ImageExportFormatFamily.Pdf, false, false),
            new ImageExportFormatInfo(ImageExportFormat.PdfRgbCmyk, "PDF (RGB CMYK)", ".pdf", ImageExportFormatFamily.Pdf, false, false),
            new ImageExportFormatInfo(ImageExportFormat.PdfAcrobat9, "PDF (Acrobat 9)", ".pdf", ImageExportFormatFamily.Pdf, false, false),
            new ImageExportFormatInfo(ImageExportFormat.PdfX1a2001, "PDF (X-1a:2001)", ".pdf", ImageExportFormatFamily.Pdf, false, true),
            new ImageExportFormatInfo(ImageExportFormat.PdfX32002, "PDF (X-3:2002)", ".pdf", ImageExportFormatFamily.Pdf, false, true),
            new ImageExportFormatInfo(ImageExportFormat.PdfX42010, "PDF (X-4:2010)", ".pdf", ImageExportFormatFamily.Pdf, false, true),
            new ImageExportFormatInfo(ImageExportFormat.PdfA1b, "PDF (A-1b)", ".pdf", ImageExportFormatFamily.Pdf, false, false),
            new ImageExportFormatInfo(ImageExportFormat.Eps, "EPS", ".eps", ImageExportFormatFamily.Eps, false, false),
            new ImageExportFormatInfo(ImageExportFormat.TiffNone, "TIF (Sem Compressão)", ".tif", ImageExportFormatFamily.Raster, false, false),
            new ImageExportFormatInfo(ImageExportFormat.TiffLzw, "TIF (Compressão LZW)", ".tif", ImageExportFormatFamily.Raster, false, false),
            new ImageExportFormatInfo(ImageExportFormat.TiffZip, "TIF (Compressão ZIP)", ".tif", ImageExportFormatFamily.Raster, false, false),
        };

        public static ImageExportFormatInfo Get(ImageExportFormat format) =>
            All.FirstOrDefault(f => f.Format == format)
            ?? throw new ArgumentOutOfRangeException(nameof(format), format, "Formato de imagem desconhecido.");
    }
}
