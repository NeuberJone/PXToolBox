#if NET48
// Só compila na perna net48 — PXToolBoxDev.Integrations só existe lá. Testa
// Integrations/PxSettingsPortability.cs (pedido do usuário, 2026-11-30: exportar/importar TODAS
// as configurações das ferramentas do PX Tool Box, incluindo favoritos/layout/personalização do
// painel — distinto de PortablePreferencesService, que é sobre o ListForge Integrado).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PXToolBox.Core.Molds;
using PXToolBox.Core.Nesting;
using PXToolBox.Outputs.Tools;
using PXToolBoxDev.Integrations;
using PXToolBoxDev.Nesting;
using PXToolBoxDev.PanelLayout;
using Xunit;

namespace PXToolBox.Tests
{
    [Collection("PXToolBox Dev shared filesystem resources")]
    public sealed class PxSettingsPortabilityTests : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "px-settings-portability-" + Guid.NewGuid().ToString("N"));

        public PxSettingsPortabilityTests()
        {
            NestingProfileStore.SetFilePathForTesting(Path.Combine(_directory, "nesting-profiles.json"));
            MoldSettingsStore.SetFilePathForTesting(Path.Combine(_directory, "mold-settings.json"));
            TecidoRegistryStore.SetFilePathForTesting(Path.Combine(_directory, "tecidos.json"));
            PxValidatorSettingsStore.SetFilePathForTesting(Path.Combine(_directory, "px-validator.json"));
            ImageExportPreferencesStore.SetFilePathForTesting(Path.Combine(_directory, "image-export-last.json"));
            ListForgeIntegratedSettingsStore.SetConfigDirectoryForTesting(_directory);
        }

        public void Dispose()
        {
            NestingProfileStore.SetFilePathForTesting(null);
            MoldSettingsStore.SetFilePathForTesting(null);
            TecidoRegistryStore.SetFilePathForTesting(null);
            PxValidatorSettingsStore.SetFilePathForTesting(null);
            ImageExportPreferencesStore.SetFilePathForTesting(null);
            ListForgeIntegratedSettingsStore.SetConfigDirectoryForTesting(null);
            try { Directory.Delete(_directory, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        [Fact]
        public void Export_ReadsEverythingFromDisk_RoundTripsThroughValidateAndApply()
        {
            NestingProfileStore.Save(new[] { new NestingProfile { Name = "Dryfit", RollWidth = "175" } });
            var d = MoldSettings.Default;
            MoldSettingsStore.Save(new MoldSettings(d.Male, d.Female, d.Kids, d.GridBaseSize, d.LaserNames, "TAG-1", d.IdentifierName, d.Define, d.InnerOutline));
            TecidoRegistryStore.SaveAll(new[] { new TecidoSetting("Dryfit", true), new TecidoSetting("Oxford", false) });
            PxValidatorSettingsStore.Save(new PxValidatorOptions { CheckFont = false, ApprovedFontFamilies = new[] { "Arial" } });
            ImageExportPreferencesStore.SaveLast(new ImageExportPreferences { Dpi = 300, OutputFolder = @"C:\Pasta\Desta\Maquina" });
            ListForgeIntegratedSettingsStore.SavePanelFavorites(new[] { "grid.prepare" });
            ListForgeIntegratedSettingsStore.SavePanelFavoritesShowLabels(true);

            var document = PxSettingsPortability.Export();

            Assert.NotNull(document.NestingProfiles);
            Assert.NotNull(document.MoldSettings);
            Assert.Equal(2, document.Tecidos!.Count);
            Assert.NotNull(document.PxValidatorOptions);
            Assert.NotNull(document.ImageExportPreferences);
            Assert.DoesNotContain("outputFolder", document.ImageExportPreferences!.Properties().Select(p => p.Name));
            Assert.Equal(new[] { "grid.prepare" }, document.PanelFavoriteToolIds);
            Assert.True(document.PanelFavoritesShowLabels);

            var json = PxSettingsPortability.Serialize(document);
            Assert.DoesNotContain(@"C:\Pasta\Desta\Maquina", json);

            // Limpa tudo e reaplica a partir do JSON exportado — deve reproduzir o estado.
            NestingProfileStore.Save(Array.Empty<NestingProfile>());
            MoldSettingsStore.Save(MoldSettings.Default);
            TecidoRegistryStore.SaveAll(Array.Empty<TecidoSetting>());
            PxValidatorSettingsStore.Save(new PxValidatorOptions());
            ListForgeIntegratedSettingsStore.SavePanelFavorites(Array.Empty<string>());
            ListForgeIntegratedSettingsStore.SavePanelFavoritesShowLabels(false);

            var validation = PxSettingsPortability.Validate(json);
            Assert.True(validation.IsValid, validation.FailureReason);
            Assert.Empty(validation.IncompatibleFieldSummaries);

            var applied = PxSettingsPortability.Apply(validation.Document!);
            Assert.NotEmpty(applied.AppliedSummaries);

            Assert.Equal("Dryfit", Assert.Single(NestingProfileStore.Load().Profiles).Name);
            Assert.Equal("TAG-1", MoldSettingsStore.Load().Settings.TagName);
            Assert.True(TecidoRegistryStore.Accepts(TecidoRegistryStore.LoadAll(), "Dryfit"));
            Assert.False(PxValidatorSettingsStore.Load().CheckFont);
            Assert.Equal(new[] { "grid.prepare" }, ListForgeIntegratedSettingsStore.ReadStoredPanelFavoritesOrNull());
            Assert.True(ListForgeIntegratedSettingsStore.ReadStoredPanelFavoritesShowLabelsOrNull());

            // A pasta de saída NUNCA veio do arquivo — continua a que já estava configurada.
            Assert.Equal(@"C:\Pasta\Desta\Maquina", ImageExportPreferencesStore.LoadLast()!.OutputFolder);
            Assert.Equal(300, ImageExportPreferencesStore.LoadLast()!.Dpi);
        }

        [Fact]
        public void Apply_NeverTouchesAFieldMissingFromTheDocument()
        {
            NestingProfileStore.Save(new[] { new NestingProfile { Name = "Mantido" } });
            TecidoRegistryStore.SaveAll(new[] { new TecidoSetting("Mantido", true) });

            var validation = PxSettingsPortability.Validate(PxSettingsPortability.Serialize(new PxSettingsPortability.Document()));
            Assert.True(validation.IsValid, validation.FailureReason);

            PxSettingsPortability.Apply(validation.Document!);

            Assert.Equal("Mantido", Assert.Single(NestingProfileStore.Load().Profiles).Name);
            Assert.Equal("Mantido", Assert.Single(TecidoRegistryStore.LoadAll()).Name);
        }

        [Fact]
        public void Validate_UnknownFormatOrSchema_FailsWithoutThrowing()
        {
            Assert.False(PxSettingsPortability.Validate("{ nada").IsValid);
            Assert.False(PxSettingsPortability.Validate("{}").IsValid);
            Assert.False(PxSettingsPortability.Validate("{ \"formatId\": \"Outra coisa\", \"schemaVersion\": 1 }").IsValid);
            Assert.False(PxSettingsPortability.Validate($"{{ \"formatId\": \"{PxSettingsPortability.FormatId}\", \"schemaVersion\": 99 }}").IsValid);
        }

        [Fact]
        public void Validate_TecidoWithoutName_IsIgnored_ButOthersStillImport()
        {
            var json = $@"{{
                ""formatId"": ""{PxSettingsPortability.FormatId}"",
                ""schemaVersion"": {PxSettingsPortability.CurrentSchemaVersion},
                ""tecidos"": [ {{ ""name"": """", ""acceptsFillerPieces"": true }}, {{ ""name"": ""Oxford"", ""acceptsFillerPieces"": true }} ]
            }}";

            var validation = PxSettingsPortability.Validate(json);

            Assert.True(validation.IsValid);
            Assert.NotEmpty(validation.IncompatibleFieldSummaries);
            Assert.Equal("Oxford", Assert.Single(validation.Document!.Tecidos!).Value<string>("name"));
        }

        [Fact]
        public void Validate_UnknownFavoriteId_IsIgnored_KnownOnesStillImport()
        {
            var json = $@"{{
                ""formatId"": ""{PxSettingsPortability.FormatId}"",
                ""schemaVersion"": {PxSettingsPortability.CurrentSchemaVersion},
                ""panelFavoriteToolIds"": [ ""grid.prepare"", ""ferramenta.que.nao.existe"" ]
            }}";

            var validation = PxSettingsPortability.Validate(json);

            Assert.True(validation.IsValid);
            Assert.Contains(validation.IncompatibleFieldSummaries, s => s.Contains("ferramenta.que.nao.existe"));
            Assert.Equal(new List<string> { "grid.prepare" }, validation.Document!.PanelFavoriteToolIds);
        }
    }
}
#endif
