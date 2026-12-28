#if NET48
// Só compila na perna net48 — PXToolBoxDev (host) só existe lá. Caminho do arquivo .cdr de
// "peças tampa-buraco" nesta máquina (Integrations/Config/FillerPieceLibraryConfigStore.cs):
// sempre num arquivo temporário próprio, nunca o real em %LocalAppData%\PXToolBox\Dev\config\.
using System;
using System.IO;
using PXToolBoxDev.Integrations;
using Xunit;

namespace PXToolBox.Tests
{
    public class FillerPieceLibraryConfigStoreTests : IDisposable
    {
        private readonly string _tempDirectory = Path.Combine(
            Path.GetTempPath(), "pxtoolbox-tests", "filler-piece-library-" + Guid.NewGuid().ToString("N"));

        private string FilePath => Path.Combine(_tempDirectory, "config", "filler-piece-library-path.txt");

        public FillerPieceLibraryConfigStoreTests()
        {
            FillerPieceLibraryConfigStore.SetFilePathForTesting(FilePath);
        }

        public void Dispose()
        {
            FillerPieceLibraryConfigStore.SetFilePathForTesting(null);
            try { Directory.Delete(_tempDirectory, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        [Fact]
        public void NeverDefined_ReadsNull()
        {
            Assert.Null(FillerPieceLibraryConfigStore.ReadConfiguredPath());
        }

        [Fact]
        public void SaveAndRead_RoundTrips_CreatingTheFolder_AndTrims()
        {
            FillerPieceLibraryConfigStore.SaveConfiguredPath(@"  E:\Reserva\Peças tampa buraco.cdr  ");

            Assert.True(File.Exists(FilePath));
            Assert.Equal(@"E:\Reserva\Peças tampa buraco.cdr", FillerPieceLibraryConfigStore.ReadConfiguredPath());
        }

        [Fact]
        public void Clear_GoesBackToNull_AndIsSafeWhenNothingWasSaved()
        {
            FillerPieceLibraryConfigStore.ClearConfiguredPath();
            FillerPieceLibraryConfigStore.SaveConfiguredPath(@"E:\Reserva\Tampa buraco.cdr");
            FillerPieceLibraryConfigStore.ClearConfiguredPath();

            Assert.Null(FillerPieceLibraryConfigStore.ReadConfiguredPath());
            Assert.False(File.Exists(FilePath));
        }

        [Fact]
        public void BlankFile_CountsAsNotDefined()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, "   ");

            Assert.Null(FillerPieceLibraryConfigStore.ReadConfiguredPath());
        }
    }
}
#endif
