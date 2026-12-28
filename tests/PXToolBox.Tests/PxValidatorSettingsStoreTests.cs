#if NET48
// Só compila na perna net48 — PXToolBoxDev (host) só existe lá. Toggles + fontes aprovadas do PX
// Validator (Integrations/Config/PxValidatorSettingsStore.cs): sempre num arquivo temporário
// próprio, nunca o real em %LocalAppData%\PXToolBox\Dev\config\.
using System;
using System.IO;
using PXToolBox.Outputs.Tools;
using PXToolBoxDev.Integrations;
using Xunit;

namespace PXToolBox.Tests
{
    public class PxValidatorSettingsStoreTests : IDisposable
    {
        private readonly string _tempDirectory = Path.Combine(
            Path.GetTempPath(), "pxtoolbox-tests", "px-validator-" + Guid.NewGuid().ToString("N"));

        private string FilePath => Path.Combine(_tempDirectory, "px-validator.json");

        public PxValidatorSettingsStoreTests()
        {
            PxValidatorSettingsStore.SetFilePathForTesting(FilePath);
        }

        public void Dispose()
        {
            PxValidatorSettingsStore.SetFilePathForTesting(null);
            try { Directory.Delete(_tempDirectory, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        [Fact]
        public void NeverSaved_LoadsDefaults_EverythingOnAndNoApprovedFonts()
        {
            var loaded = PxValidatorSettingsStore.Load();

            Assert.True(loaded.CheckMissingPiece);
            Assert.True(loaded.CheckQuantity);
            Assert.True(loaded.CheckNameOutsideArea);
            Assert.True(loaded.CheckFont);
            Assert.True(loaded.CheckEmptyPowerClip);
            Assert.True(loaded.CheckOutsideMap);
            Assert.True(loaded.CheckDuplicate);
            Assert.True(loaded.CheckFabric);
            Assert.Empty(loaded.ApprovedFontFamilies);
        }

        [Fact]
        public void SaveAndLoad_RoundTripsTogglesAndApprovedFonts()
        {
            var options = new PxValidatorOptions
            {
                CheckMissingPiece = false,
                CheckQuantity = false,
                CheckNameOutsideArea = true,
                CheckFont = true,
                CheckEmptyPowerClip = false,
                CheckOutsideMap = true,
                CheckDuplicate = false,
                CheckFabric = true,
                ApprovedFontFamilies = new[] { "Arial", "Verdana" },
            };

            PxValidatorSettingsStore.Save(options);
            var loaded = PxValidatorSettingsStore.Load();

            Assert.False(loaded.CheckMissingPiece);
            Assert.False(loaded.CheckQuantity);
            Assert.True(loaded.CheckNameOutsideArea);
            Assert.True(loaded.CheckFont);
            Assert.False(loaded.CheckEmptyPowerClip);
            Assert.True(loaded.CheckOutsideMap);
            Assert.False(loaded.CheckDuplicate);
            Assert.True(loaded.CheckFabric);
            Assert.Equal(new[] { "Arial", "Verdana" }, loaded.ApprovedFontFamilies);
        }

        [Fact]
        public void Save_NeverPersistsExpectedQuantities()
        {
            var options = new PxValidatorOptions
            {
                ExpectedQuantitiesByPieceType = new System.Collections.Generic.Dictionary<string, int> { ["CAM1"] = 12 },
            };

            PxValidatorSettingsStore.Save(options);
            var fileContents = File.ReadAllText(FilePath);

            Assert.DoesNotContain("CAM1", fileContents);
            Assert.DoesNotContain("expectedQuantities", fileContents, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void UnreadableOrUnknownSchema_LoadsDefaults_NeverThrows()
        {
            Directory.CreateDirectory(_tempDirectory);
            File.WriteAllText(FilePath, "{ not json");
            Assert.True(PxValidatorSettingsStore.Load().CheckFabric);

            File.WriteAllText(FilePath, "{ \"schema\": 99, \"options\": {} }");
            Assert.True(PxValidatorSettingsStore.Load().CheckFabric);
        }
    }
}
#endif
