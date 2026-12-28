using System.Collections.Generic;
using System.IO;
using PXToolBox.Outputs.Abstractions;
using PXToolBox.Outputs.Tools;
using PXToolBox.Tests.Fakes;
using Xunit;

namespace PXToolBox.Tests
{
    public sealed class ImageExportServiceTests : System.IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "px-image-export-" + System.Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private static FakeShape Piece(string name, double widthInches, double heightInches) =>
            new FakeShape { Name = name, Kind = ShapeKind.Group, Width = widthInches, Height = heightInches };

        [Fact]
        public void ExportUnits_OneFilePerShape_WidthHeightInPixels_FromPhysicalSizeTimesDpi()
        {
            var document = new FakeDocument();
            var units = new List<ICorelShape> { Piece("Frente", 10, 5), Piece("Costas", 4, 8) };
            var options = new ImageExportOptions { Format = ImageExportFormat.Jpeg, ColorMode = ImageExportColorMode.Cmyk, Dpi = 150 };

            var result = ImageExportService.ExportUnits(document, units, options, _folder);

            Assert.True(result.IsSuccess, result.Message);
            Assert.Equal(2, document.ExportedImages.Count);
            Assert.Equal((1500, 750), (document.ExportedImages[0].WidthPixels, document.ExportedImages[0].HeightPixels));
            Assert.Equal((600, 1200), (document.ExportedImages[1].WidthPixels, document.ExportedImages[1].HeightPixels));
            Assert.All(document.ExportedImages, spec => Assert.Equal(ImageExportFormat.Jpeg, spec.Format));
            Assert.True(((FakeShape)units[0]).SelectedAlone);
            Assert.True(((FakeShape)units[1]).SelectedAlone);
        }

        [Fact]
        public void ExportUnits_BlankFileName_UsesDataTecidoDocumentFolderPattern_AndDedupesRepeats()
        {
            // A pasta do nome é a do DOCUMENTO (.cdr), nunca a pasta de saída da exportação — por
            // isso são pastas deliberadamente diferentes aqui (pedido do usuário, 2026-11-27).
            var document = new FakeDocument { FullFileName = @"C:\Pedidos\Camisas\arte.cdr" };
            var units = new List<ICorelShape> { Piece("Frente", 1, 1), Piece("Frente", 1, 1), Piece("", 1, 1) };
            var options = new ImageExportOptions { Format = ImageExportFormat.Png, Dpi = 72 };

            var result = ImageExportService.ExportUnits(document, units, options, _folder);

            Assert.True(result.IsSuccess, result.Message);
            var names = document.ExportedImagePaths.ConvertAll(Path.GetFileName);
            Assert.Equal(new[]
            {
                "Data - Frente - Camisas.png",
                "Data - Frente - Camisas (2).png",
                "Data - Tecido - Camisas.png",
            }, names);
        }

        [Fact]
        public void ExportUnits_BlankFileName_DocumentNotYetSaved_UsesFallbackFolderName()
        {
            var document = new FakeDocument(); // FullFileName em branco = ainda não salvo.
            var units = new List<ICorelShape> { Piece("Frente", 1, 1) };
            var options = new ImageExportOptions { Format = ImageExportFormat.Png, Dpi = 72 };

            var result = ImageExportService.ExportUnits(document, units, options, _folder);

            Assert.True(result.IsSuccess, result.Message);
            var name = Path.GetFileName(document.ExportedImagePaths[0]);
            Assert.Equal("Data - Frente - Documento não salvo.png", name);
        }

        [Fact]
        public void ExportUnits_BlankFileName_ShapeNamedAsNestingBlock_ExtractsFabric_DropsPrefixAndSheetSuffix()
        {
            var document = new FakeDocument { FullFileName = @"C:\Pedidos\Camisas\arte.cdr" };
            var units = new List<ICorelShape> { Piece("bloco_Tactel — Folha 1", 1, 1) };
            var options = new ImageExportOptions { Format = ImageExportFormat.Png, Dpi = 72 };

            var result = ImageExportService.ExportUnits(document, units, options, _folder);

            Assert.True(result.IsSuccess, result.Message);
            var folderName = "Camisas";
            var name = Path.GetFileName(document.ExportedImagePaths[0]);
            Assert.Equal($"Data - Tactel - {folderName}.png", name);
        }

        [Fact]
        public void ExportUnits_CustomFileName_SingleUnit_UsesPlainNameWithoutSuffix()
        {
            var document = new FakeDocument();
            var units = new List<ICorelShape> { Piece("Frente", 1, 1) };
            var options = new ImageExportOptions { Format = ImageExportFormat.Png, Dpi = 72, CustomFileName = "Pedido 123" };

            var result = ImageExportService.ExportUnits(document, units, options, _folder);

            Assert.True(result.IsSuccess, result.Message);
            var names = document.ExportedImagePaths.ConvertAll(Path.GetFileName);
            Assert.Equal(new[] { "Pedido 123.png" }, names);
        }

        [Fact]
        public void ExportUnits_CustomFileName_MultipleUnits_NumbersEachFileStartingAt1()
        {
            var document = new FakeDocument();
            var units = new List<ICorelShape> { Piece("Frente", 1, 1), Piece("Costas", 2, 2), Piece("Manga", 3, 3) };
            var options = new ImageExportOptions { Format = ImageExportFormat.Png, Dpi = 72, CustomFileName = "Pedido 123" };

            var result = ImageExportService.ExportUnits(document, units, options, _folder);

            Assert.True(result.IsSuccess, result.Message);
            var names = document.ExportedImagePaths.ConvertAll(Path.GetFileName);
            Assert.Equal(new[] { "Pedido 123 (1).png", "Pedido 123 (2).png", "Pedido 123 (3).png" }, names);
        }

        [Fact]
        public void ExportUnits_CustomFileName_SkippedUnitNeverLeavesAGapInNumbering()
        {
            var document = new FakeDocument();
            var units = new List<ICorelShape> { Piece("Linha reta", 0, 10), Piece("Frente", 1, 1), Piece("Costas", 2, 2) };
            var options = new ImageExportOptions { Format = ImageExportFormat.Png, Dpi = 72, CustomFileName = "Pedido 123" };

            var result = ImageExportService.ExportUnits(document, units, options, _folder);

            Assert.True(result.IsSuccess, result.Message);
            var names = document.ExportedImagePaths.ConvertAll(Path.GetFileName);
            Assert.Equal(new[] { "Pedido 123 (1).png", "Pedido 123 (2).png" }, names);
        }

        // Modo Reposição: nome fixo "Operador e Número da Reposição - <tecido do bloco>" — ignora
        // CustomFileName e usa o tecido de cada bloco (não um só tecido global).
        [Fact]
        public void ExportUnits_ReplacementMode_UsesPlaceholderAndEachShapesBlockFabric()
        {
            var document = new FakeDocument();
            var units = new List<ICorelShape> { Piece("bloco_Algodão — Folha 1", 1, 1), Piece("bloco_Malha PV — Folha 1", 2, 2) };
            var options = new ImageExportOptions { Format = ImageExportFormat.Png, Dpi = 72, ReplacementMode = true };

            var result = ImageExportService.ExportUnits(document, units, options, _folder);

            Assert.True(result.IsSuccess, result.Message);
            var names = document.ExportedImagePaths.ConvertAll(Path.GetFileName);
            Assert.Equal(new[]
            {
                "Operador e Número da Reposição - Algodão.png",
                "Operador e Número da Reposição - Malha PV.png",
            }, names);
        }

        [Fact]
        public void ExportUnits_ReplacementMode_IgnoresCustomFileName()
        {
            var document = new FakeDocument();
            var units = new List<ICorelShape> { Piece("Frente", 1, 1) };
            var options = new ImageExportOptions { Format = ImageExportFormat.Png, Dpi = 72, CustomFileName = "Pedido 123", ReplacementMode = true };

            var result = ImageExportService.ExportUnits(document, units, options, _folder);

            Assert.True(result.IsSuccess, result.Message);
            var name = Path.GetFileName(document.ExportedImagePaths[0]);
            Assert.Equal("Operador e Número da Reposição - Frente.png", name);
        }

        // Mesmo tecido em mais de um bloco: numeração evita sobrescrever (mesma regra de
        // UniqueFileName usada em CustomFileName/nome automático).
        [Fact]
        public void ExportUnits_ReplacementMode_SameFabricTwice_Numbers()
        {
            var document = new FakeDocument();
            var units = new List<ICorelShape> { Piece("bloco_Algodão — Folha 1", 1, 1), Piece("bloco_Algodão — Folha 2", 2, 2) };
            var options = new ImageExportOptions { Format = ImageExportFormat.Png, Dpi = 72, ReplacementMode = true };

            var result = ImageExportService.ExportUnits(document, units, options, _folder);

            Assert.True(result.IsSuccess, result.Message);
            var names = document.ExportedImagePaths.ConvertAll(Path.GetFileName);
            Assert.Equal(new[]
            {
                "Operador e Número da Reposição - Algodão.png",
                "Operador e Número da Reposição - Algodão (2).png",
            }, names);
        }

        [Fact]
        public void ExportUnits_SkipsShapesWithoutWidthOrHeight_ButStillExportsTheOthers()
        {
            var document = new FakeDocument();
            var units = new List<ICorelShape> { Piece("Linha reta", 0, 10), Piece("Frente", 5, 5) };
            var options = new ImageExportOptions { Format = ImageExportFormat.Jpeg, Dpi = 72 };

            var result = ImageExportService.ExportUnits(document, units, options, _folder);

            Assert.True(result.IsSuccess, result.Message);
            Assert.Contains("Ignorado(s): Linha reta", result.Message);
            Assert.Single(document.ExportedImages);
        }

        [Fact]
        public void ExportUnits_EmptySelection_Fails_WithoutTouchingTheDocument()
        {
            var document = new FakeDocument();

            var result = ImageExportService.ExportUnits(document, new List<ICorelShape>(), new ImageExportOptions(), _folder);

            Assert.False(result.IsSuccess);
            Assert.Empty(document.ExportedImages);
        }

        [Fact]
        public void ExportUnits_PdfConvertToBitmapBeforeExport_DuplicatesConvertsAndDeletes_NeverTouchesTheOriginal()
        {
            var document = new FakeDocument();
            var original = Piece("Frente", 10, 5);
            var options = new ImageExportOptions
            {
                Format = ImageExportFormat.PdfAcrobatDc,
                ColorMode = ImageExportColorMode.Cmyk,
                Dpi = 300,
                PdfConvertToBitmapBeforeExport = true,
                PdfBitmapWithTransparency = true,
            };

            var result = ImageExportService.ExportUnits(document, new List<ICorelShape> { original }, options, _folder);

            Assert.True(result.IsSuccess, result.Message);
            Assert.False(original.IsDeleted);
            Assert.False(original.SelectedAlone);
            var duplicate = Assert.Single(original.Duplicates);
            var conversion = Assert.Single(duplicate.BitmapConversions);
            Assert.Equal((true, true, 300), conversion);
            Assert.True(duplicate.SelectedAlone);
            Assert.True(duplicate.IsDeleted);
        }

        [Fact]
        public void ExportUnits_PdfWithoutBitmapConversion_ExportsTheShapeItself_NoDuplicate()
        {
            var document = new FakeDocument();
            var original = Piece("Frente", 10, 5);
            var options = new ImageExportOptions { Format = ImageExportFormat.PdfX1a2001, Dpi = 150 };

            var result = ImageExportService.ExportUnits(document, new List<ICorelShape> { original }, options, _folder);

            Assert.True(result.IsSuccess, result.Message);
            Assert.True(original.SelectedAlone);
            Assert.Empty(original.Duplicates);
            Assert.False(original.IsDeleted);
        }

    }
}
