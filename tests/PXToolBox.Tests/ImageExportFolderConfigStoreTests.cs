#if NET48
// Só compila na perna net48 — PXToolBoxDev (host) só existe lá. Pasta de saída padrão de
// "Exportar imagem" nesta máquina (Integrations/Config/ImageExportFolderConfigStore.cs): sempre
// num arquivo temporário próprio, nunca o real em %LocalAppData%\PXToolBox\Dev\config\.
using System;
using System.IO;
using PXToolBoxDev.Integrations;
using Xunit;

namespace PXToolBox.Tests
{
    public class ImageExportFolderConfigStoreTests : IDisposable
    {
        private readonly string _tempDirectory = Path.Combine(
            Path.GetTempPath(), "pxtoolbox-tests", "image-export-folder-" + Guid.NewGuid().ToString("N"));

        private string FilePath => Path.Combine(_tempDirectory, "config", "image-export-folder.txt");

        public ImageExportFolderConfigStoreTests()
        {
            ImageExportFolderConfigStore.SetFilePathForTesting(FilePath);
        }

        public void Dispose()
        {
            ImageExportFolderConfigStore.SetFilePathForTesting(null);
            try { Directory.Delete(_tempDirectory, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        [Fact]
        public void NeverDefined_ReadsNull()
        {
            Assert.Null(ImageExportFolderConfigStore.ReadConfiguredPath());
        }

        [Fact]
        public void SaveAndRead_RoundTrips_CreatingTheFolder_AndTrims()
        {
            ImageExportFolderConfigStore.SaveConfiguredPath(@"  \\servidor\Exportação Com Espaço  ");

            Assert.True(File.Exists(FilePath));
            Assert.Equal(@"\\servidor\Exportação Com Espaço", ImageExportFolderConfigStore.ReadConfiguredPath());
        }

        [Fact]
        public void Clear_GoesBackToNull_AndIsSafeWhenNothingWasSaved()
        {
            ImageExportFolderConfigStore.ClearConfiguredPath();
            ImageExportFolderConfigStore.SaveConfiguredPath(@"E:\Exportacoes");
            ImageExportFolderConfigStore.ClearConfiguredPath();

            Assert.Null(ImageExportFolderConfigStore.ReadConfiguredPath());
            Assert.False(File.Exists(FilePath));
        }

        [Fact]
        public void BlankFile_CountsAsNotDefined()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, "   ");

            Assert.Null(ImageExportFolderConfigStore.ReadConfiguredPath());
        }
    }
}
#endif
