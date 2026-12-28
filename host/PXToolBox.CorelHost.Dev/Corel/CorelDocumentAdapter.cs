using System;
using System.Collections.Generic;
using Corel.Interop.VGCore;
using PXToolBox.Core.Measurement;
using PXToolBox.Outputs.Abstractions;
using PXToolBox.Outputs.Tools;

namespace PXToolBoxDev.Corel
{
    internal sealed class CorelDocumentAdapter : ICorelDocument
    {
        internal Document Native { get; }

        public CorelDocumentAdapter(Document native)
        {
            Native = native;
        }

        public string Name
        {
            get => Native.Name ?? string.Empty;
            set => Native.Name = value;
        }

        public string FullFileName => Native.FullFileName ?? string.Empty;

        public DocumentUnit? Unit => CorelUnitMapping.Map(Native.Unit);

        // Terceira tentativa — as duas anteriores (Document.Unit e Document.ToUnits, que usa
        // Document.Unit internamente) foram refutadas por evidência real: em documentos reais
        // (inclusive já salvos), Document.Unit e Application.Unit reportam cdrInch mesmo com a
        // régua/barra de propriedades mostrando cm. Document.Rulers.HUnits, ao contrário,
        // reportou cdrCentimeter corretamente nos mesmos testes — é essa a propriedade
        // sincronizada com o que a UI mostra. Application.ConvertUnits(Value, FromUnit, ToUnit)
        // é usado em vez de Document.ToUnits porque recebe os dois lados explicitamente, sem
        // depender de nenhum estado ambiente (nem Document.Unit, nem Application.Unit) — ver
        // StandardSizeService e docs/ARCHITECTURE.md.
        public void SaveSelectionAsCopy(string fullPath)
        {
            var options = Native.Application.CreateStructSaveAsOptions();
            options.Range = cdrExportRange.cdrSelection;
            options.Overwrite = true;
            Native.SaveAsCopy(fullPath, options);
        }

        // Assinatura conferida por reflexão no VGCore v27: ExportBitmap(FileName, Filter, Range, ImageType, Width,
        // Height, ResolutionX, ResolutionY, AntiAliasing, Dithered, Transparent, UseColorProfile, MaintainLayers,
        // Compression, PaletteOptions, ExportArea) : ExportFilter. ExportArea omitido = a seleção inteira (a conferir
        // no smoke test).
        public void ExportSelectionPng(string fullPath, int widthPixels, int heightPixels)
        {
            var filter = Native.ExportBitmap(fullPath, cdrFilter.cdrPNG, cdrExportRange.cdrSelection, cdrImageType.cdrRGBColorImage,
                widthPixels, heightPixels, 72, 72, cdrAntiAliasingType.cdrNormalAntiAliasing, false, true, true, false,
                cdrCompressionType.cdrCompressionNone, Native.Application.CreateStructPaletteOptions());
            filter.Finish();
        }

        // Assinaturas conferidas por reflexão no VGCore v27 instalado nesta máquina (não é automação ao
        // vivo — só leitura de metadados do assembly, ver docs/ARCHITECTURE.md):
        // Document.ExportBitmap (igual ao de ExportSelectionPng, mas com ImageType/Resolution/Compression
        // explícitos); Document.Export(FileName, Filter, Range, StructExportOptions, StructPaletteOptions)
        // para EPS; Document.PDFSettings (PDFVBASettings) + Document.PublishToPDF(FileName) para PDF —
        // PublishRange/pdfVersion/ColorMode/Downsample* ficam no objeto de configurações do PRÓPRIO
        // documento (o mesmo que o File > Exportar como PDF usa), por isso cada chamada define tudo de
        // novo em vez de supor o que ficou de uma exportação anterior.
        public void ExportSelectionAsImage(string fullPath, ImageExportSpec spec)
        {
            switch (ImageExportFormatCatalog.Get(spec.Format).Family)
            {
                case ImageExportFormatFamily.Raster:
                    ExportRaster(fullPath, spec);
                    break;
                case ImageExportFormatFamily.Pdf:
                    ExportPdf(fullPath, spec);
                    break;
                case ImageExportFormatFamily.Eps:
                    ExportEps(fullPath, spec);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(spec), spec.Format, "Família de formato de imagem desconhecida.");
            }
        }

        private void ExportRaster(string fullPath, ImageExportSpec spec)
        {
            var (filter, compression) = spec.Format switch
            {
                ImageExportFormat.Jpeg => (cdrFilter.cdrJPEG, cdrCompressionType.cdrCompressionNone),
                ImageExportFormat.Png => (cdrFilter.cdrPNG, cdrCompressionType.cdrCompressionNone),
                ImageExportFormat.TiffNone => (cdrFilter.cdrTIFF, cdrCompressionType.cdrCompressionNone),
                ImageExportFormat.TiffLzw => (cdrFilter.cdrTIFF, cdrCompressionType.cdrCompressionLZW),
                ImageExportFormat.TiffZip => (cdrFilter.cdrTIFF, cdrCompressionType.cdrCompressionZIP),
                _ => throw new ArgumentOutOfRangeException(nameof(spec), spec.Format, "Formato não é raster."),
            };
            var imageType = spec.ColorMode == ImageExportColorMode.Cmyk ? cdrImageType.cdrCMYKColorImage : cdrImageType.cdrRGBColorImage;
            var transparent = spec.Format == ImageExportFormat.Png && spec.PngTransparentBackground;

            var exportFilter = Native.ExportBitmap(fullPath, filter, cdrExportRange.cdrSelection, imageType,
                spec.WidthPixels, spec.HeightPixels, spec.Dpi, spec.Dpi, cdrAntiAliasingType.cdrNormalAntiAliasing,
                false, transparent, true, false, compression, Native.Application.CreateStructPaletteOptions());
            exportFilter.Finish();
        }

        private void ExportEps(string fullPath, ImageExportSpec spec)
        {
            var options = Native.Application.CreateStructExportOptions();
            options.ImageType = spec.ColorMode == ImageExportColorMode.Cmyk ? cdrImageType.cdrCMYKColorImage : cdrImageType.cdrRGBColorImage;
            options.ResolutionX = spec.Dpi;
            options.ResolutionY = spec.Dpi;
            options.Overwrite = true;
            Native.Export(fullPath, cdrFilter.cdrEPS, cdrExportRange.cdrSelection, options, Native.Application.CreateStructPaletteOptions());
        }

        private void ExportPdf(string fullPath, ImageExportSpec spec)
        {
            var settings = Native.PDFSettings;
            settings.PublishRange = pdfExportRange.pdfSelection;
            settings.pdfVersion = MapPdfVersion(spec.Format);
            settings.ColorMode = ResolvePdfColorMode(spec);
            settings.DownsampleColor = true;
            settings.DownsampleGray = true;
            settings.ColorResolution = spec.Dpi;
            settings.GrayResolution = spec.Dpi;
            Native.PublishToPDF(fullPath);
        }

        // "PDF (Acrobat DC)" e "PDF (Acrobat 9)" são os dois rótulos do SISBolt com correspondência
        // direta e inequívoca no enum pdfVersion do VGCore. "PDF (RGB CMYK)" NÃO tem — é a melhor
        // interpretação deste projeto (mesma versão do Acrobat DC, mas forçando o modo de cor escolhido
        // em vez de preservar a cor nativa de cada objeto; ver ResolvePdfColorMode) e precisa ser
        // confirmada/corrigida por quem conhece o SISBolt por dentro.
        private static pdfVersion MapPdfVersion(ImageExportFormat format) => format switch
        {
            ImageExportFormat.PdfAcrobatDc => pdfVersion.pdfVersion17,
            ImageExportFormat.PdfRgbCmyk => pdfVersion.pdfVersion17,
            ImageExportFormat.PdfAcrobat9 => pdfVersion.pdfVersion17_Acrobat9,
            ImageExportFormat.PdfX1a2001 => pdfVersion.pdfVersionPDFX1a,
            ImageExportFormat.PdfX32002 => pdfVersion.pdfVersionPDFX3,
            ImageExportFormat.PdfX42010 => pdfVersion.pdfVersionPDFX4,
            ImageExportFormat.PdfA1b => pdfVersion.pdfVersionPDFA1b,
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Formato não é PDF."),
        };

        // PDF/X (prova gráfica) exige CMYK: "Modo de cor" é ignorado para esses três, não importa o que
        // esteja selecionado. "PDF (Acrobat DC)" preserva a cor nativa de cada objeto (pdfNative) — só
        // "PDF (RGB CMYK)" força o modo escolhido (ver MapPdfVersion).
        private static pdfColorMode ResolvePdfColorMode(ImageExportSpec spec)
        {
            var info = ImageExportFormatCatalog.Get(spec.Format);
            if (info.ColorModeIsFixedCmyk) return pdfColorMode.pdfCMYK;
            if (spec.Format == ImageExportFormat.PdfAcrobatDc) return pdfColorMode.pdfNative;
            return spec.ColorMode == ImageExportColorMode.Cmyk ? pdfColorMode.pdfCMYK : pdfColorMode.pdfRGB;
        }

        // CORRIGIDO em 2026-11-25 (ver ICorelDocument.ConvertFromDocumentUnit): origem era
        // cdrInch fixo; a origem real de Shape.Width/Height é Native.Unit (Document.Unit).
        public double ConvertFromDocumentUnit(double value) =>
            Native.Application.ConvertUnits(value, Native.Unit, Native.Rulers.HUnits);

        public double ConvertToInches(double value) =>
            Native.Application.ConvertUnits(value, Native.Unit, cdrUnit.cdrInch);

        public ICorelPage ActivePage => new CorelPageAdapter(Native.ActivePage, Native);

        public ICorelLayer? ActiveLayer => Native.ActiveLayer == null ? null : new CorelLayerAdapter(Native.ActiveLayer);

        public IReadOnlyList<ICorelPage> Pages => CorelCollections.ToPageList(Native.Pages, Native);

        // Camadas mestras (Layer.Master, confirmado por reflexão) vêm só da página mestra —
        // puladas nas páginas comuns, para cada camada aparecer uma única vez mesmo que
        // Page.Layers também as liste.
        public IReadOnlyList<ICorelLayer> AllLayers
        {
            get
            {
                var list = new List<ICorelLayer>(CorelCollections.ToLayerList(Native.MasterPage.Layers));
                var pages = Native.Pages;
                for (var i = 1; i <= pages.Count; i++)
                {
                    var layers = pages[i].Layers;
                    for (var j = 1; j <= layers.Count; j++)
                    {
                        var layer = layers[j];
                        if (!layer.Master)
                        {
                            list.Add(new CorelLayerAdapter(layer));
                        }
                    }
                }

                return list;
            }
        }

        // Ver CorelLayerAdapter.Identity.
        public object Identity => Native;

        public void SaveAsCdr(string fullPath)
        {
            var options = new StructSaveAsOptionsClass
            {
                EmbedVBAProject = false,
                Filter = cdrFilter.cdrCDR,
                IncludeCMXData = false,
                Range = cdrExportRange.cdrAllPages,
                EmbedICCProfile = false,
                KeepAppearance = true
            };

            Native.SaveAs(fullPath, options);
        }

    }
}
