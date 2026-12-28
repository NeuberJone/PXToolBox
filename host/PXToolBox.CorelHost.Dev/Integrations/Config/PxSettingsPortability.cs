using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using PXToolBox.Outputs.Tools;
using PXToolBoxDev.Nesting;
using MoldSettingsModel = PXToolBox.Core.Molds.MoldSettings;

namespace PXToolBoxDev.Integrations
{
    /// <summary>
    /// "Configurações" (pedido do usuário, 2026-11-30): exporta/importa TODAS as configurações das
    /// ferramentas do PX Tool Box DEV — perfis de "Encaixar peças", moldes, tecidos (peças
    /// tampa-buraco), PX Validator, opções de "Exportar imagem" (sem a pasta de saída, que é só
    /// desta máquina) — e TAMBÉM favoritos/layout/personalização do painel (pedido explícito do
    /// usuário: "incluindo personalização de painel, favoritos e etc"). Botão fica numa seção nova
    /// do painel ("Configurações", acima de "Diagnóstico"), sem precisar abrir o ListForge
    /// Integrado — mas usa os MESMOS armazenamentos narrow (<see
    /// cref="ListForgeIntegratedSettingsStore.SavePanelFavorites"/> etc.) que o painel já usa pra
    /// favoritos/layout/personalização, pra nunca tocar em nenhum outro campo do ListForge
    /// Integrado (tamanho de fonte do editor, modo Clássico/PX por perfil, perfis de trabalho) —
    /// essa parte continua exclusiva de "ListForge Integrado › Configurações…" (<see
    /// cref="PortablePreferencesService"/>), que é mais estreita de propósito.
    ///
    /// NÃO exportados, nunca: caminho do arquivo de reserva de peças tampa-buraco, pasta de saída
    /// de "Exportar imagem", pasta de exportação do ListForge — todos específicos desta máquina
    /// (mesmo princípio de <see cref="PortablePreferencesService"/>).
    /// </summary>
    public static class PxSettingsPortability
    {
        public const string FormatId = "PxToolBoxDevSettings";
        public const int CurrentSchemaVersion = 1;

        public sealed class Document
        {
            public string FormatId { get; set; } = PxSettingsPortability.FormatId;
            public int SchemaVersion { get; set; } = CurrentSchemaVersion;
            public DateTimeOffset ExportedAtUtc { get; set; } = DateTimeOffset.UtcNow;

            /// <summary>null = perfis não lidos (arquivo ilegível) — importar não altera os atuais.</summary>
            public JArray? NestingProfiles { get; set; }

            public JObject? MoldSettings { get; set; }

            /// <summary>Cada item: {"name", "acceptsFillerPieces"}.</summary>
            public JArray? Tecidos { get; set; }

            public JObject? PxValidatorOptions { get; set; }

            /// <summary>null = "Exportar imagem" nunca usada nesta máquina; nunca inclui a pasta de saída.</summary>
            public JObject? ImageExportPreferences { get; set; }

            /// <summary>null = arquivo sem favoritos (não altera os atuais ao importar).</summary>
            public List<string>? PanelFavoriteToolIds { get; set; }

            /// <summary>null = arquivo sem layout (não altera o atual ao importar).</summary>
            public List<PanelLayout.PanelSectionLayoutEntry>? PanelSectionLayout { get; set; }

            /// <summary>null = arquivo sem a chave (não altera o modo atual ao importar).</summary>
            public bool? PanelFavoritesShowLabels { get; set; }

            /// <summary>null = arquivo sem a chave (não altera a personalização atual ao importar);
            /// vazia = painel sem personalização (importar desfaz a atual).</summary>
            public PanelLayout.PanelCustomization? PanelCustomization { get; set; }
        }

        public sealed class ValidationResult
        {
            public bool IsValid { get; }
            public string? FailureReason { get; }
            public Document? Document { get; }
            public IReadOnlyList<string> RecognizedFieldSummaries { get; }
            public IReadOnlyList<string> IncompatibleFieldSummaries { get; }

            private ValidationResult(bool isValid, string? failureReason, Document? document, IReadOnlyList<string> recognized, IReadOnlyList<string> incompatible)
            {
                IsValid = isValid;
                FailureReason = failureReason;
                Document = document;
                RecognizedFieldSummaries = recognized;
                IncompatibleFieldSummaries = incompatible;
            }

            public static ValidationResult Fail(string reason) =>
                new(false, reason, null, Array.Empty<string>(), Array.Empty<string>());

            public static ValidationResult Ok(Document document, IReadOnlyList<string> recognized, IReadOnlyList<string> incompatible) =>
                new(true, null, document, recognized, incompatible);
        }

        public sealed class ApplyResult
        {
            public IReadOnlyList<string> AppliedSummaries { get; }
            public IReadOnlyList<string> SkippedSummaries { get; }

            public ApplyResult(IReadOnlyList<string> applied, IReadOnlyList<string> skipped)
            {
                AppliedSummaries = applied;
                SkippedSummaries = skipped;
            }
        }

        /// <summary>Lê TUDO direto dos arquivos desta máquina — nunca precisa do ListForge Integrado
        /// aberto (os 4 campos de painel usam os mesmos getters narrow que o painel principal usa).</summary>
        public static Document Export()
        {
            var (profiles, profilesReadable, _) = NestingProfileStore.Load();
            var (moldSettings, _) = MoldSettingsStore.Load();
            var tecidos = TecidoRegistryStore.LoadAll();
            var pxValidator = PxValidatorSettingsStore.Load();
            var imageExport = ImageExportPreferencesStore.LoadLast();

            var customization = (ListForgeIntegratedSettingsStore.ReadStoredPanelCustomizationOrNull()?.Clone() ?? PanelLayout.PanelCustomization.Default()).Normalize();
            customization.ToolPlacements.RemoveAll(p => Favorites.PanelToolCatalog.Find(p.ToolId) == null);
            var storedLayout = ListForgeIntegratedSettingsStore.ReadStoredPanelSectionLayoutOrNull();

            return new Document
            {
                NestingProfiles = profilesReadable ? new JArray(profiles.Select(NestingProfileStore.ToJson)) : null,
                MoldSettings = MoldSettingsStore.ToJson(moldSettings),
                Tecidos = new JArray(tecidos.Select(TecidoToJson)),
                PxValidatorOptions = PxValidatorOptionsToJson(pxValidator),
                ImageExportPreferences = imageExport == null ? null : ImageExportPreferencesToJson(imageExport),
                PanelFavoriteToolIds = ListForgeIntegratedSettingsStore.ReadStoredPanelFavoritesOrNull()?.ToList(),
                PanelSectionLayout = storedLayout == null
                    ? null
                    : new PanelLayout.PanelSectionLayout(storedLayout, customization.CustomSections.Select(s => s.Id)).Sections.ToList(),
                PanelFavoritesShowLabels = ListForgeIntegratedSettingsStore.ReadStoredPanelFavoritesShowLabelsOrNull(),
                PanelCustomization = customization,
            };
        }

        public static IReadOnlyList<string> BuildExportSummary(Document document)
        {
            var lines = new List<string>();

            lines.Add(document.NestingProfiles == null
                ? "Perfis do encaixe: não foi possível ler (arquivo ilegível) — não incluídos."
                : DescribeNestingProfiles(ReadNestingProfiles(document)!));

            if (document.MoldSettings != null) lines.Add(DescribeMolds(MoldSettingsStore.FromJson(document.MoldSettings)));

            lines.Add(document.Tecidos == null || document.Tecidos.Count == 0
                ? "Tecidos (peças tampa-buraco): nenhum cadastrado."
                : $"Tecidos (peças tampa-buraco) ({document.Tecidos.Count}): {string.Join(", ", document.Tecidos.OfType<JObject>().Select(t => t.Value<string>("name")))}");

            if (document.PxValidatorOptions != null) lines.Add("PX Validator: configurações incluídas.");

            lines.Add(document.ImageExportPreferences == null
                ? "Exportar imagem: nunca usada nesta máquina — não incluído."
                : "Exportar imagem: formato/DPI/opções incluídos (nunca a pasta de saída).");

            lines.Add(document.PanelFavoriteToolIds == null
                ? "Favoritos do painel: nenhum definido ainda."
                : DescribeFavorites(document.PanelFavoriteToolIds));

            lines.Add(document.PanelSectionLayout == null
                ? "Layout do painel: padrão (nunca personalizado)."
                : DescribeSectionLayout(document.PanelSectionLayout, document.PanelCustomization));

            if (document.PanelFavoritesShowLabels != null) lines.Add(DescribeShowLabels(document.PanelFavoritesShowLabels.Value));
            if (document.PanelCustomization != null) lines.Add(DescribeCustomization(document.PanelCustomization));

            return lines;
        }

        public static IReadOnlyList<NestingProfile>? ReadNestingProfiles(Document document) =>
            document.NestingProfiles?.Select(token => NestingProfileStore.FromJson((JObject)token)).ToList();

        private static string DescribeNestingProfiles(IReadOnlyList<NestingProfile> profiles) =>
            profiles.Count == 0
                ? "Perfis do encaixe: nenhum (lista vazia)."
                : $"Perfis do encaixe ({profiles.Count}): {string.Join(", ", profiles.Select(p => p.Name))}";

        private static string DescribeMolds(MoldSettingsModel settings) =>
            $"Configurações de moldes: {string.Join(", ", settings.Categories.Select(c => $"{c.Code} ({c.Sizes.Count} tamanhos)"))}; " +
            $"laser \"{settings.LaserNames.FirstOrDefault()}\", TAG \"{settings.TagName}\".";

        private static string DescribeShowLabels(bool showLabels) =>
            showLabels ? "Favoritos: mostrar nomes (botão inteiro)." : "Favoritos: só ícones.";

        private static string DescribeCustomization(PanelLayout.PanelCustomization customization)
        {
            if (customization.IsDefault) return "Personalização do painel: nenhuma (nomes originais, cada ferramenta na sua seção).";

            var parts = new List<string>();
            if (customization.SectionTitles.Count > 0) parts.Add($"{customization.SectionTitles.Count} seção(ões) renomeada(s)");
            if (customization.CustomSections.Count > 0) parts.Add($"seções criadas: {string.Join(", ", customization.CustomSections.Select(s => $"\"{s.Title}\""))}");
            if (customization.ToolPlacements.Count > 0) parts.Add($"{customization.ToolPlacements.Count} ferramenta(s) em outra seção");
            return $"Personalização do painel: {string.Join("; ", parts)}.";
        }

        private static string DescribeSectionLayout(IReadOnlyList<PanelLayout.PanelSectionLayoutEntry> entries, PanelLayout.PanelCustomization? customization = null)
        {
            var hidden = entries.Where(e => !e.Visible).Select(e => customization?.TitleOf(e.Id) ?? PanelLayout.PanelSectionCatalog.Find(e.Id)?.Title ?? e.Id).ToList();
            return hidden.Count == 0
                ? $"Layout do painel: {entries.Count} seções, todas visíveis."
                : $"Layout do painel: {entries.Count} seções, ocultas: {string.Join(", ", hidden)}.";
        }

        private static string DescribeFavorites(IReadOnlyList<string> ids) =>
            ids.Count == 0
                ? "Favoritos do painel: nenhum (lista vazia)."
                : $"Favoritos do painel ({ids.Count}): {string.Join(", ", ids.Select(id => Favorites.PanelToolCatalog.Find(id)?.Label ?? id))}";

        private static JObject TecidoToJson(TecidoSetting t) => new JObject
        {
            ["name"] = t.Name.Trim(),
            ["acceptsFillerPieces"] = t.AcceptsFillerPieces,
        };

        private static JObject PxValidatorOptionsToJson(PxValidatorOptions options) => new JObject
        {
            ["checkMissingPiece"] = options.CheckMissingPiece,
            ["checkQuantity"] = options.CheckQuantity,
            ["checkNameOutsideArea"] = options.CheckNameOutsideArea,
            ["checkFont"] = options.CheckFont,
            ["checkEmptyPowerClip"] = options.CheckEmptyPowerClip,
            ["checkOutsideMap"] = options.CheckOutsideMap,
            ["checkDuplicate"] = options.CheckDuplicate,
            ["checkFabric"] = options.CheckFabric,
            ["approvedFontFamilies"] = new JArray(options.ApprovedFontFamilies),
        };

        private static PxValidatorOptions PxValidatorOptionsFromJson(JObject json)
        {
            var fallback = new PxValidatorOptions();
            return new PxValidatorOptions
            {
                CheckMissingPiece = json.Value<bool?>("checkMissingPiece") ?? fallback.CheckMissingPiece,
                CheckQuantity = json.Value<bool?>("checkQuantity") ?? fallback.CheckQuantity,
                CheckNameOutsideArea = json.Value<bool?>("checkNameOutsideArea") ?? fallback.CheckNameOutsideArea,
                CheckFont = json.Value<bool?>("checkFont") ?? fallback.CheckFont,
                CheckEmptyPowerClip = json.Value<bool?>("checkEmptyPowerClip") ?? fallback.CheckEmptyPowerClip,
                CheckOutsideMap = json.Value<bool?>("checkOutsideMap") ?? fallback.CheckOutsideMap,
                CheckDuplicate = json.Value<bool?>("checkDuplicate") ?? fallback.CheckDuplicate,
                CheckFabric = json.Value<bool?>("checkFabric") ?? fallback.CheckFabric,
                ApprovedFontFamilies = (json["approvedFontFamilies"] as JArray)?.Select(t => (string)t!).Where(s => s.Length > 0).ToList()
                    ?? fallback.ApprovedFontFamilies,
            };
        }

        // Nunca a pasta de saída (OutputFolder) — essa é específica desta máquina.
        private static JObject ImageExportPreferencesToJson(ImageExportPreferences preferences) => new JObject
        {
            ["source"] = preferences.Source.ToString(),
            ["format"] = preferences.Format.ToString(),
            ["colorMode"] = preferences.ColorMode.ToString(),
            ["dpi"] = preferences.Dpi,
            ["pngTransparentBackground"] = preferences.PngTransparentBackground,
            ["pdfConvertToBitmapBeforeExport"] = preferences.PdfConvertToBitmapBeforeExport,
            ["pdfBitmapWithTransparency"] = preferences.PdfBitmapWithTransparency,
            ["openFolderAfterExport"] = preferences.OpenFolderAfterExport,
            ["closeWindowAfterExport"] = preferences.CloseWindowAfterExport,
        };

        /// <summary>Nunca lança: todo problema (JSON inválido, formato/esquema desconhecido, campo
        /// fora do tipo/intervalo esperado) resulta num <see cref="ValidationResult"/> com <see
        /// cref="ValidationResult.IsValid"/> falso ou com o campo específico listado em <see
        /// cref="ValidationResult.IncompatibleFieldSummaries"/> — nunca interrompe a validação dos
        /// demais campos por causa de um só estar errado.</summary>
        public static ValidationResult Validate(string json)
        {
            JObject root;
            try
            {
                root = JObject.Parse(json);
            }
            catch (JsonException)
            {
                return ValidationResult.Fail("O arquivo não é um JSON válido.");
            }

            var formatId = root.Value<string>("formatId");
            if (!string.Equals(formatId, FormatId, StringComparison.Ordinal))
            {
                return ValidationResult.Fail(
                    string.IsNullOrWhiteSpace(formatId)
                        ? "Arquivo sem identificador de formato — não é um arquivo de configurações do PX Tool Box DEV."
                        : $"Identificador de formato desconhecido (\"{formatId}\") — não é um arquivo de configurações do PX Tool Box DEV.");
            }

            var schemaVersion = root.Value<int?>("schemaVersion") ?? 0;
            if (schemaVersion != CurrentSchemaVersion)
            {
                return ValidationResult.Fail(
                    $"Versão do esquema não suportada ({schemaVersion}) — esta instalação entende só a versão {CurrentSchemaVersion}.");
            }

            var document = new Document { FormatId = FormatId, SchemaVersion = schemaVersion };
            var recognized = new List<string>();
            var incompatible = new List<string>();

            var nestingToken = root["nestingProfiles"];
            if (nestingToken is JArray nestingArray)
            {
                document.NestingProfiles = ValidateNestingProfiles(nestingArray, incompatible);
                recognized.Add(DescribeNestingProfiles(ReadNestingProfiles(document)!));
            }
            else if (nestingToken != null && nestingToken.Type != JTokenType.Null)
            {
                incompatible.Add("Perfis do encaixe com tipo inesperado — ignorados, mantidos os atuais.");
            }

            var moldsToken = root["moldSettings"];
            if (moldsToken is JObject moldsObject)
            {
                string? problem;
                try
                {
                    var problems = MoldSettingsStore.FromJson(moldsObject).Validate();
                    problem = problems.Count == 0 ? null : problems[0];
                }
                catch (Exception ex) when (ex is FormatException || ex is InvalidCastException || ex is JsonException || ex is ArgumentException)
                {
                    problem = ex.Message;
                }

                if (problem == null)
                {
                    document.MoldSettings = moldsObject;
                    recognized.Add(DescribeMolds(MoldSettingsStore.FromJson(moldsObject)));
                }
                else
                {
                    incompatible.Add($"Configurações de moldes inválidas ({problem}) — ignoradas, mantidas as atuais.");
                }
            }
            else if (moldsToken != null && moldsToken.Type != JTokenType.Null)
            {
                incompatible.Add("Configurações de moldes com tipo inesperado — ignoradas, mantidas as atuais.");
            }

            var tecidosToken = root["tecidos"];
            if (tecidosToken is JArray tecidosArray)
            {
                var tecidos = new List<JObject>();
                foreach (var item in tecidosArray)
                {
                    var name = (item as JObject)?.Value<string>("name")?.Trim();
                    if (string.IsNullOrEmpty(name))
                    {
                        incompatible.Add($"Tecido inválido ({item.ToString(Formatting.None)}) — ignorado.");
                        continue;
                    }

                    if (tecidos.Any(t => string.Equals(t.Value<string>("name"), name, StringComparison.OrdinalIgnoreCase))) continue;
                    tecidos.Add(new JObject { ["name"] = name, ["acceptsFillerPieces"] = (item as JObject)?.Value<bool?>("acceptsFillerPieces") ?? false });
                }

                document.Tecidos = new JArray(tecidos);
                recognized.Add(document.Tecidos.Count == 0 ? "Tecidos (peças tampa-buraco): nenhum." : $"Tecidos (peças tampa-buraco): {document.Tecidos.Count}.");
            }
            else if (tecidosToken != null && tecidosToken.Type != JTokenType.Null)
            {
                incompatible.Add("Tecidos (peças tampa-buraco) com tipo inesperado — ignorados, mantidos os atuais.");
            }

            var pxValidatorToken = root["pxValidatorOptions"];
            if (pxValidatorToken is JObject pxValidatorObject)
            {
                document.PxValidatorOptions = pxValidatorObject;
                recognized.Add("PX Validator: configurações reconhecidas.");
            }
            else if (pxValidatorToken != null && pxValidatorToken.Type != JTokenType.Null)
            {
                incompatible.Add("Configurações do PX Validator com tipo inesperado — ignoradas, mantidas as atuais.");
            }

            var imageExportToken = root["imageExportPreferences"];
            if (imageExportToken is JObject imageExportObject)
            {
                document.ImageExportPreferences = imageExportObject;
                recognized.Add("Exportar imagem: opções reconhecidas (nunca a pasta de saída).");
            }
            else if (imageExportToken != null && imageExportToken.Type != JTokenType.Null)
            {
                incompatible.Add("Opções de \"Exportar imagem\" com tipo inesperado — ignoradas, mantidas as atuais.");
            }

            var favoritesToken = root["panelFavoriteToolIds"];
            if (favoritesToken is JArray favoritesArray)
            {
                var favorites = new List<string>();
                foreach (var item in favoritesArray)
                {
                    var id = item.Type == JTokenType.String ? item.Value<string>() : null;
                    if (id != null && Favorites.PanelToolCatalog.Find(id) != null)
                    {
                        if (!favorites.Contains(id)) favorites.Add(id);
                    }
                    else
                    {
                        incompatible.Add($"Favorito desconhecido nesta versão (\"{id ?? item.ToString()}\") — ignorado.");
                    }
                }

                document.PanelFavoriteToolIds = favorites;
                recognized.Add(DescribeFavorites(favorites));
            }
            else if (favoritesToken != null && favoritesToken.Type != JTokenType.Null)
            {
                incompatible.Add("Favoritos do painel com tipo inesperado — ignorados, mantidos os atuais.");
            }

            var showLabelsToken = root["panelFavoritesShowLabels"];
            if (showLabelsToken != null && showLabelsToken.Type == JTokenType.Boolean)
            {
                document.PanelFavoritesShowLabels = showLabelsToken.Value<bool>();
                recognized.Add(DescribeShowLabels(document.PanelFavoritesShowLabels.Value));
            }
            else if (showLabelsToken != null && showLabelsToken.Type != JTokenType.Null)
            {
                incompatible.Add("\"Mostrar nomes\" dos Favoritos com tipo inesperado — ignorado, mantido o atual.");
            }

            var customizationToken = root["panelCustomization"];
            if (customizationToken is JObject customizationObject)
            {
                document.PanelCustomization = ValidateCustomization(customizationObject, incompatible);
                recognized.Add(DescribeCustomization(document.PanelCustomization));
            }
            else if (customizationToken != null && customizationToken.Type != JTokenType.Null)
            {
                incompatible.Add("Personalização do painel com tipo inesperado — ignorada, mantida a atual.");
            }

            var customIds = document.PanelCustomization?.CustomSections.Select(s => s.Id).ToList() ?? new List<string>();
            var layoutToken = root["panelSectionLayout"];
            if (layoutToken is JArray layoutArray)
            {
                var entries = new List<PanelLayout.PanelSectionLayoutEntry>();
                foreach (var item in layoutArray)
                {
                    var id = (item as JObject)?["id"];
                    var visible = (item as JObject)?["visible"];
                    var idText = id?.Type == JTokenType.String ? id.Value<string>() : null;
                    if (idText == null || (PanelLayout.PanelSectionCatalog.Find(idText) == null && !customIds.Contains(idText))
                        || (visible != null && visible.Type != JTokenType.Boolean))
                    {
                        incompatible.Add($"Seção do painel desconhecida nesta versão ou inválida ({(idText != null ? $"\"{idText}\"" : item.ToString(Formatting.None))}) — ignorada.");
                        continue;
                    }

                    if (entries.Any(e => e.Id == idText)) continue;
                    entries.Add(new PanelLayout.PanelSectionLayoutEntry(idText, visible?.Value<bool>() ?? true));
                }

                document.PanelSectionLayout = entries;
                recognized.Add(DescribeSectionLayout(new PanelLayout.PanelSectionLayout(entries, customIds).Sections, document.PanelCustomization));
            }
            else if (layoutToken != null && layoutToken.Type != JTokenType.Null)
            {
                incompatible.Add("Layout do painel com tipo inesperado — ignorado, mantido o atual.");
            }

            return ValidationResult.Ok(document, recognized, incompatible);
        }

        // Perfil a perfil: um inválido, repetido ou além do limite é relatado e ignorado sozinho.
        private static JArray ValidateNestingProfiles(JArray profiles, List<string> incompatible)
        {
            var accepted = new List<NestingProfile>();
            foreach (var item in profiles)
            {
                NestingProfile profile;
                try
                {
                    profile = NestingProfileStore.FromJson(item as JObject ?? throw new FormatException("não é um perfil"));
                }
                catch (Exception ex) when (ex is FormatException || ex is InvalidCastException || ex is JsonException || ex is ArgumentException)
                {
                    incompatible.Add($"Perfil do encaixe inválido ({ex.Message}) — ignorado.");
                    continue;
                }

                var problems = NestingProfile.Validate(accepted.Concat(new[] { profile }).ToList());
                if (problems.Count > 0)
                {
                    incompatible.Add($"Perfil do encaixe “{profile.Name}”: {problems[0]} — ignorado.");
                    continue;
                }

                accepted.Add(profile);
            }

            return new JArray(accepted.Select(NestingProfileStore.ToJson));
        }

        // Campo a campo, como o resto de Validate: uma entrada ruim é relatada e ignorada, nunca
        // derruba a personalização inteira. Idêntico a PortablePreferencesService.ValidateCustomization
        // (mesmo esquema de campo) — duplicado aqui de propósito: são dois arquivos/formatos
        // independentes (formatId diferente), nunca compatíveis entre si por acidente.
        private static PanelLayout.PanelCustomization ValidateCustomization(JObject token, List<string> incompatible)
        {
            var customization = PanelLayout.PanelCustomization.Default();
            string? Text(JToken? value) => value?.Type == JTokenType.String ? value.Value<string>() : null;

            if (token["customSections"] is JArray sections)
            {
                foreach (var item in sections)
                {
                    var id = Text((item as JObject)?["id"]);
                    var title = Text((item as JObject)?["title"])?.Trim();
                    if (id == null || !id.StartsWith(PanelLayout.PanelCustomization.CustomSectionPrefix, StringComparison.Ordinal)
                        || string.IsNullOrEmpty(title) || customization.IsCustomSection(id))
                    {
                        incompatible.Add($"Seção criada inválida ({item.ToString(Formatting.None)}) — ignorada.");
                        continue;
                    }

                    customization.CustomSections.Add(new PanelLayout.CustomSectionEntry(id, title!));
                }
            }

            if (token["sectionTitles"] is JObject titles)
            {
                foreach (var property in titles.Properties())
                {
                    var title = Text(property.Value)?.Trim();
                    if (PanelLayout.PanelSectionCatalog.Find(property.Name) == null || string.IsNullOrEmpty(title))
                    {
                        incompatible.Add($"Nome de seção desconhecida nesta versão ou vazio (\"{property.Name}\") — ignorado.");
                        continue;
                    }

                    customization.SectionTitles[property.Name] = title!;
                }
            }

            if (token["toolPlacements"] is JArray placements)
            {
                foreach (var item in placements)
                {
                    var toolId = Text((item as JObject)?["toolId"]);
                    var sectionId = Text((item as JObject)?["sectionId"]);
                    if (toolId == null || Favorites.PanelToolCatalog.Find(toolId) == null)
                    {
                        incompatible.Add($"Ferramenta desconhecida nesta versão (\"{toolId ?? item.ToString(Formatting.None)}\") — mantida na seção de origem.");
                        continue;
                    }

                    if (!customization.SectionExists(sectionId))
                    {
                        incompatible.Add($"Ferramenta \"{Favorites.PanelToolCatalog.Find(toolId)!.Label}\": seção desconhecida (\"{sectionId}\") — mantida na seção de origem.");
                        continue;
                    }

                    if (customization.SectionOf(toolId) == PanelLayout.PanelCustomization.HomeSectionOf(toolId))
                        customization.Place(toolId, sectionId!);
                }
            }

            return customization.Normalize();
        }

        /// <summary>Aplica e GRAVA cada campo presente no arquivo, direto nos armazenamentos reais
        /// desta máquina (nunca precisa do ListForge Integrado aberto) — campo ausente (null) nunca
        /// altera o que já está salvo.</summary>
        public static ApplyResult Apply(Document document)
        {
            var applied = new List<string>();
            var skipped = new List<string>();

            if (document.NestingProfiles != null)
            {
                var profiles = ReadNestingProfiles(document)!;
                NestingProfileStore.Save(profiles);
                applied.Add(DescribeNestingProfiles(profiles));
            }

            if (document.MoldSettings != null)
            {
                var settings = MoldSettingsStore.FromJson(document.MoldSettings);
                MoldSettingsStore.Save(settings);
                applied.Add(DescribeMolds(settings));
            }

            if (document.Tecidos != null)
            {
                var tecidos = document.Tecidos.OfType<JObject>()
                    .Select(t => new TecidoSetting(t.Value<string>("name") ?? "", t.Value<bool?>("acceptsFillerPieces") ?? false))
                    .Where(t => t.Name.Trim().Length > 0)
                    .ToList();
                TecidoRegistryStore.SaveAll(tecidos);
                applied.Add(tecidos.Count == 0 ? "Tecidos (peças tampa-buraco): nenhum." : $"Tecidos (peças tampa-buraco): {tecidos.Count}.");
            }

            if (document.PxValidatorOptions != null)
            {
                PxValidatorSettingsStore.Save(PxValidatorOptionsFromJson(document.PxValidatorOptions));
                applied.Add("PX Validator: configurações aplicadas.");
            }

            if (document.ImageExportPreferences != null)
            {
                var json = document.ImageExportPreferences;
                var fallback = new ImageExportPreferences();
                ImageExportPreferencesStore.SaveLast(new ImageExportPreferences
                {
                    Source = Choice(json, "source", fallback.Source),
                    Format = Choice(json, "format", fallback.Format),
                    ColorMode = Choice(json, "colorMode", fallback.ColorMode),
                    Dpi = json.Value<int?>("dpi") ?? fallback.Dpi,
                    PngTransparentBackground = json.Value<bool?>("pngTransparentBackground") ?? fallback.PngTransparentBackground,
                    PdfConvertToBitmapBeforeExport = json.Value<bool?>("pdfConvertToBitmapBeforeExport") ?? fallback.PdfConvertToBitmapBeforeExport,
                    PdfBitmapWithTransparency = json.Value<bool?>("pdfBitmapWithTransparency") ?? fallback.PdfBitmapWithTransparency,
                    // Pasta de saída NUNCA vem do arquivo — fica a que já estiver configurada nesta máquina.
                    OutputFolder = ImageExportPreferencesStore.LoadLast()?.OutputFolder ?? fallback.OutputFolder,
                    OpenFolderAfterExport = json.Value<bool?>("openFolderAfterExport") ?? fallback.OpenFolderAfterExport,
                    CloseWindowAfterExport = json.Value<bool?>("closeWindowAfterExport") ?? fallback.CloseWindowAfterExport,
                });
                applied.Add("Exportar imagem: opções aplicadas (pasta de saída desta máquina preservada).");
            }

            if (document.PanelFavoriteToolIds != null)
            {
                ListForgeIntegratedSettingsStore.SavePanelFavorites(document.PanelFavoriteToolIds);
                applied.Add(DescribeFavorites(document.PanelFavoriteToolIds));
            }

            if (document.PanelFavoritesShowLabels != null)
            {
                ListForgeIntegratedSettingsStore.SavePanelFavoritesShowLabels(document.PanelFavoritesShowLabels.Value);
                applied.Add(DescribeShowLabels(document.PanelFavoritesShowLabels.Value));
            }

            // Personalização e layout sempre juntos (mesma regra de PortablePreferencesService.Apply):
            // seções criadas que o arquivo não traz ficam de fora; seções do layout atual que o
            // arquivo não cita (desconhecidas aqui, ex. versão mais nova) continuam no fim, visíveis.
            if (document.PanelCustomization != null || document.PanelSectionLayout != null)
            {
                var customization = document.PanelCustomization?.Clone().Normalize()
                    ?? ListForgeIntegratedSettingsStore.ReadStoredPanelCustomizationOrNull() ?? PanelLayout.PanelCustomization.Default();
                var customIds = customization.CustomSections.Select(s => s.Id).ToList();
                var currentLayout = ListForgeIntegratedSettingsStore.ReadStoredPanelSectionLayoutOrNull() ?? new List<PanelLayout.PanelSectionLayoutEntry>();

                var merged = document.PanelSectionLayout != null
                    ? new PanelLayout.PanelSectionLayout(
                        document.PanelSectionLayout.Concat(new PanelLayout.PanelSectionLayout(currentLayout, customIds).UnknownEntries), customIds)
                    : new PanelLayout.PanelSectionLayout(currentLayout, customIds);

                ListForgeIntegratedSettingsStore.SavePanelCustomization(customization, merged.ToPersist());
                if (document.PanelCustomization != null) applied.Add(DescribeCustomization(customization));
                if (document.PanelSectionLayout != null) applied.Add(DescribeSectionLayout(merged.Sections, customization));
            }

            return new ApplyResult(applied, skipped);
        }

        private static T Choice<T>(JObject json, string field, T fallback) where T : struct, Enum =>
            json[field]?.Type == JTokenType.String && Enum.TryParse<T>((string)json[field]!, true, out var value)
                && Enum.IsDefined(typeof(T), value)
                ? value
                : fallback;

        private static readonly JsonSerializerSettings SerializerSettings = new JsonSerializerSettings
        {
            Formatting = Formatting.Indented,
            ContractResolver = new DefaultContractResolver
            {
                NamingStrategy = new CamelCaseNamingStrategy(processDictionaryKeys: false, overrideSpecifiedNames: true),
            },
        };

        public static string Serialize(Document document) => JsonConvert.SerializeObject(document, SerializerSettings);
    }
}
