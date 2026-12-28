using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PXToolBox.Outputs.Tools;

namespace PXToolBoxDev.Integrations
{
    /// <summary>Perfil ÚNICO do PX Validator, por máquina (pedido do usuário, 2026-11-29): um
    /// toggle por categoria + a lista de fontes aprovadas. Nunca uma lista de perfis nomeados —
    /// sem pedido concreto por isso ainda (ver NestingProfileStore se algum dia aparecer). A
    /// quantidade esperada por tipo de peça NUNCA entra aqui — é digitada a cada execução, na
    /// própria janela (ver PxValidatorOptions). "px-validator.json" — mesmo padrão de
    /// <see cref="TecidoRegistryStore"/>.</summary>
    public static class PxValidatorSettingsStore
    {
        private const int Schema = 1;
        private static string? _filePathOverride;

        private static string DefaultFilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PXToolBox", "Dev", "config", "px-validator.json");

        private static string FilePath => _filePathOverride ?? DefaultFilePath;

        /// <summary>Só para testes — nunca o arquivo real do usuário.</summary>
        public static void SetFilePathForTesting(string? path) => _filePathOverride = path;

        /// <summary>Opções padrão (tudo ligado, sem fontes aprovadas) sem arquivo, com arquivo
        /// ilegível/inválido, ou de uma versão desconhecida — nunca falha por isso.</summary>
        public static PxValidatorOptions Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new PxValidatorOptions();
                var root = JsonConvert.DeserializeObject<JObject>(File.ReadAllText(FilePath));
                if (root?.Value<int?>("schema") != Schema || root["options"] is not JObject options) return new PxValidatorOptions();

                var fallback = new PxValidatorOptions();
                return new PxValidatorOptions
                {
                    CheckMissingPiece = options.Value<bool?>("checkMissingPiece") ?? fallback.CheckMissingPiece,
                    CheckQuantity = options.Value<bool?>("checkQuantity") ?? fallback.CheckQuantity,
                    CheckNameOutsideArea = options.Value<bool?>("checkNameOutsideArea") ?? fallback.CheckNameOutsideArea,
                    CheckFont = options.Value<bool?>("checkFont") ?? fallback.CheckFont,
                    CheckEmptyPowerClip = options.Value<bool?>("checkEmptyPowerClip") ?? fallback.CheckEmptyPowerClip,
                    CheckOutsideMap = options.Value<bool?>("checkOutsideMap") ?? fallback.CheckOutsideMap,
                    CheckDuplicate = options.Value<bool?>("checkDuplicate") ?? fallback.CheckDuplicate,
                    CheckFabric = options.Value<bool?>("checkFabric") ?? fallback.CheckFabric,
                    ApprovedFontFamilies = (options["approvedFontFamilies"] as JArray)?.Select(t => (string)t!).Where(s => s.Length > 0).ToList()
                        ?? fallback.ApprovedFontFamilies,
                };
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidCastException)
            {
                return new PxValidatorOptions();
            }
        }

        /// <summary>Só os 8 toggles e as fontes aprovadas — a quantidade esperada nunca é salva.</summary>
        public static void Save(PxValidatorOptions options)
        {
            var saved = new JObject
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
            var root = new JObject { ["schema"] = Schema, ["options"] = saved };
            AtomicFileWriter.WriteTextSafely(FilePath, root.ToString(Formatting.Indented));
        }
    }
}
