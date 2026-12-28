#if NET48
// Só compila na perna net48 — PXToolBoxDev (host) só existe lá. Preferências da última
// exportação de "Exportar imagem" (Integrations/Config/ImageExportPreferencesStore.cs): sempre
// num arquivo temporário próprio, nunca o real em %LocalAppData%\PXToolBox\Dev\config\.
using System;
using System.IO;
using PXToolBox.Outputs.Abstractions;
using PXToolBox.Outputs.Tools;
using PXToolBoxDev.Integrations;
using Xunit;

namespace PXToolBox.Tests
{
    public class ImageExportPreferencesStoreTests : IDisposable
    {
        private readonly string _tempDirectory = Path.Combine(
            Path.GetTempPath(), "pxtoolbox-tests", "image-export-last-" + Guid.NewGuid().ToString("N"));

        private string FilePath => Path.Combine(_tempDirectory, "image-export-last.json");

        public ImageExportPreferencesStoreTests()
        {
            ImageExportPreferencesStore.SetFilePathForTesting(FilePath);
        }

        public void Dispose()
        {
            ImageExportPreferencesStore.SetFilePathForTesting(null);
            try { Directory.Delete(_tempDirectory, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        [Fact]
        public void NeverSaved_LoadsNull()
        {
            Assert.Null(ImageExportPreferencesStore.LoadLast());
        }

        [Fact]
        public void SaveAndLoad_RoundTripsEveryField()
        {
            var preferences = new ImageExportPreferences
            {
                Source = ImageExportSource.ActivePage,
                Format = ImageExportFormat.PdfX1a2001,
                ColorMode = ImageExportColorMode.Rgb,
                Dpi = 300,
                PngTransparentBackground = true,
                PdfConvertToBitmapBeforeExport = true,
                PdfBitmapWithTransparency = true,
                OutputFolder = @"E:\Exportações",
                OpenFolderAfterExport = true,
                CloseWindowAfterExport = true,
            };

            ImageExportPreferencesStore.SaveLast(preferences);
            var loaded = ImageExportPreferencesStore.LoadLast();

            Assert.NotNull(loaded);
            Assert.Equal(preferences.Source, loaded!.Source);
            Assert.Equal(preferences.Format, loaded.Format);
            Assert.Equal(preferences.ColorMode, loaded.ColorMode);
            Assert.Equal(preferences.Dpi, loaded.Dpi);
            Assert.True(loaded.PngTransparentBackground);
            Assert.True(loaded.PdfConvertToBitmapBeforeExport);
            Assert.True(loaded.PdfBitmapWithTransparency);
            Assert.Equal(preferences.OutputFolder, loaded.OutputFolder);
            Assert.True(loaded.OpenFolderAfterExport);
            Assert.True(loaded.CloseWindowAfterExport);
        }

        [Fact]
        public void UnreadableOrUnknownSchema_LoadsNull_NeverThrows()
        {
            Directory.CreateDirectory(_tempDirectory);
            File.WriteAllText(FilePath, "{ not json");
            Assert.Null(ImageExportPreferencesStore.LoadLast());

            File.WriteAllText(FilePath, "{ \"schema\": 99, \"last\": {} }");
            Assert.Null(ImageExportPreferencesStore.LoadLast());
        }

        [Fact]
        public void UnknownEnumValue_FallsBackToDefault_NeverThrows()
        {
            Directory.CreateDirectory(_tempDirectory);
            File.WriteAllText(FilePath, "{ \"schema\": 1, \"last\": { \"format\": \"NaoExiste\", \"outputFolder\": \"C:\\\\Saida\" } }");

            var loaded = ImageExportPreferencesStore.LoadLast();

            Assert.NotNull(loaded);
            Assert.Equal(new ImageExportPreferences().Format, loaded!.Format);
            Assert.Equal(@"C:\Saida", loaded.OutputFolder);
        }
    }
}
#endif
