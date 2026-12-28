using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace PXToolBoxDev.Integrations
{
    /// <summary>Tecidos conhecidos nesta máquina e se cada um aceita peça tampa-buraco (pedido do
    /// usuário, 2026-11-26 — reduzir desperdício: "Encaixar peças" tenta preencher sobras com peças
    /// da reserva de <see cref="FillerPieceLibraryConfigStore"/>, mas só nos tecidos marcados aqui, e
    /// só com peças tampa-buraco do MESMO tecido — nome comparado sem diferenciar maiúsculas/minúsculas
    /// ou espaços nas pontas, igual ao nome da camada usado em "Separar por camada" do encaixe).
    /// "tecidos.json" — mesmo padrão de <see cref="NestingProfileStore"/> (schema + lista).</summary>
    public static class TecidoRegistryStore
    {
        private const int Schema = 1;
        private static string? _filePathOverride;

        private static string DefaultFilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PXToolBox", "Dev", "config", "tecidos.json");

        private static string FilePath => _filePathOverride ?? DefaultFilePath;

        /// <summary>Só para testes — nunca o arquivo real do usuário.</summary>
        public static void SetFilePathForTesting(string? path) => _filePathOverride = path;

        /// <summary>Lista vazia sem arquivo, com arquivo ilegível/inválido, ou de uma versão
        /// desconhecida — nunca falha por isso.</summary>
        public static IReadOnlyList<TecidoSetting> LoadAll()
        {
            try
            {
                if (!File.Exists(FilePath)) return Array.Empty<TecidoSetting>();
                var root = JsonConvert.DeserializeObject<JObject>(File.ReadAllText(FilePath));
                if (root?.Value<int?>("schema") != Schema || root["tecidos"] is not JArray tecidos) return Array.Empty<TecidoSetting>();

                return tecidos.OfType<JObject>()
                    .Select(item => new TecidoSetting(
                        item.Value<string>("name") ?? "",
                        item.Value<bool?>("acceptsFillerPieces") ?? false))
                    .Where(t => t.Name.Trim().Length > 0)
                    .ToList();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidCastException)
            {
                return Array.Empty<TecidoSetting>();
            }
        }

        public static void SaveAll(IReadOnlyList<TecidoSetting> tecidos)
        {
            var array = new JArray(tecidos.Select(t => new JObject
            {
                ["name"] = t.Name.Trim(),
                ["acceptsFillerPieces"] = t.AcceptsFillerPieces,
            }));
            var root = new JObject { ["schema"] = Schema, ["tecidos"] = array };
            AtomicFileWriter.WriteTextSafely(FilePath, root.ToString(Formatting.Indented));
        }

        /// <summary>true só quando o tecido está cadastrado E marcado como aceitando peça
        /// tampa-buraco; tecido desconhecido nunca aceita (precisa ser cadastrado primeiro).</summary>
        public static bool Accepts(IReadOnlyList<TecidoSetting> tecidos, string? tecidoName)
        {
            if (string.IsNullOrWhiteSpace(tecidoName)) return false;
            var trimmed = tecidoName!.Trim();
            return tecidos.Any(t => t.AcceptsFillerPieces && string.Equals(t.Name.Trim(), trimmed, StringComparison.OrdinalIgnoreCase));
        }
    }

    public sealed class TecidoSetting
    {
        public TecidoSetting(string name, bool acceptsFillerPieces)
        {
            Name = name;
            AcceptsFillerPieces = acceptsFillerPieces;
        }

        public string Name { get; }
        public bool AcceptsFillerPieces { get; }
    }
}
