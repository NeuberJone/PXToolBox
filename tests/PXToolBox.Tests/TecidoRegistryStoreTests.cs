#if NET48
// Só compila na perna net48 — PXToolBoxDev (host) só existe lá. Tecidos cadastrados e se cada
// um aceita peça tampa-buraco (Integrations/Config/TecidoRegistryStore.cs): sempre num arquivo
// temporário próprio, nunca o real em %LocalAppData%\PXToolBox\Dev\config\.
using System;
using System.IO;
using System.Linq;
using PXToolBoxDev.Integrations;
using Xunit;

namespace PXToolBox.Tests
{
    public class TecidoRegistryStoreTests : IDisposable
    {
        private readonly string _tempDirectory = Path.Combine(
            Path.GetTempPath(), "pxtoolbox-tests", "tecidos-" + Guid.NewGuid().ToString("N"));

        private string FilePath => Path.Combine(_tempDirectory, "tecidos.json");

        public TecidoRegistryStoreTests()
        {
            TecidoRegistryStore.SetFilePathForTesting(FilePath);
        }

        public void Dispose()
        {
            TecidoRegistryStore.SetFilePathForTesting(null);
            try { Directory.Delete(_tempDirectory, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        [Fact]
        public void NeverSaved_LoadsEmpty()
        {
            Assert.Empty(TecidoRegistryStore.LoadAll());
        }

        [Fact]
        public void SaveAndLoad_RoundTripsNameAndFlag()
        {
            var tecidos = new[]
            {
                new TecidoSetting("Tactel", true),
                new TecidoSetting("Dry fit", false),
            };

            TecidoRegistryStore.SaveAll(tecidos);
            var loaded = TecidoRegistryStore.LoadAll();

            Assert.Equal(2, loaded.Count);
            Assert.Equal("Tactel", loaded[0].Name);
            Assert.True(loaded[0].AcceptsFillerPieces);
            Assert.Equal("Dry fit", loaded[1].Name);
            Assert.False(loaded[1].AcceptsFillerPieces);
        }

        [Fact]
        public void Save_TrimsNames_AndDropsBlankOnes()
        {
            TecidoRegistryStore.SaveAll(new[]
            {
                new TecidoSetting("  Tactel  ", true),
                new TecidoSetting("   ", true),
            });

            var loaded = TecidoRegistryStore.LoadAll();

            Assert.Equal(new[] { "Tactel" }, loaded.Select(t => t.Name));
        }

        [Fact]
        public void UnreadableOrUnknownSchema_LoadsEmpty_NeverThrows()
        {
            Directory.CreateDirectory(_tempDirectory);
            File.WriteAllText(FilePath, "{ not json");
            Assert.Empty(TecidoRegistryStore.LoadAll());

            File.WriteAllText(FilePath, "{ \"schema\": 99, \"tecidos\": [] }");
            Assert.Empty(TecidoRegistryStore.LoadAll());
        }

        [Theory]
        [InlineData("Tactel", true)]
        [InlineData(" tactel ", true)]
        [InlineData("TACTEL", true)]
        [InlineData("Dry fit", false)]
        [InlineData("Desconhecido", false)]
        [InlineData(null, false)]
        public void Accepts_MatchesByNameCaseAndSpaceInsensitive_UnknownOrUnmarkedNeverAccepts(string? tecidoName, bool expected)
        {
            var tecidos = new[] { new TecidoSetting("Tactel", true), new TecidoSetting("Dry fit", false) };

            Assert.Equal(expected, TecidoRegistryStore.Accepts(tecidos, tecidoName));
        }
    }
}
#endif
