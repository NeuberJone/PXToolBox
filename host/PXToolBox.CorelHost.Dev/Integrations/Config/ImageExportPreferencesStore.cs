using System;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PXToolBox.Outputs.Abstractions;
using PXToolBox.Outputs.Tools;

namespace PXToolBoxDev.Integrations
{
    /// <summary>Formato/modo de cor/DPI/opções/pasta/"abrir pasta"/"fechar janela" da ÚLTIMA
    /// exportação feita com sucesso em "Exportar imagem em alta resolução"
    /// ("image-export-last.json" — mesmo padrão de <see cref="NestingProfileStore"/>.LoadLast/
    /// SaveLast). É o que permite "Exportar" e "Exportar rápido" pularem direto pra última etapa:
    /// sem este arquivo (nenhuma exportação ainda), os dois abrem na primeira etapa. Só o nome do
    /// arquivo nunca entra aqui, por ser específico de cada exportação (em branco a cada
    /// abertura).</summary>
    public static class ImageExportPreferencesStore
    {
        private const int Schema = 1;
        private static string? _filePathOverride;

        private static string DefaultFilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PXToolBox", "Dev", "config", "image-export-last.json");

        public static string FilePath => _filePathOverride ?? DefaultFilePath;

        /// <summary>Só para testes — nunca o arquivo real do usuário.</summary>
        public static void SetFilePathForTesting(string? path) => _filePathOverride = path;

        /// <summary>Null sem arquivo, com arquivo ilegível/inválido, ou de uma versão desconhecida —
        /// a janela cai para a primeira etapa, nunca falha por isso.</summary>
        public static ImageExportPreferences? LoadLast()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                var root = JsonConvert.DeserializeObject<JObject>(File.ReadAllText(FilePath));
                if (root?.Value<int?>("schema") != Schema || root["last"] is not JObject last) return null;

                var fallback = new ImageExportPreferences();
                return new ImageExportPreferences
                {
                    Source = Choice(last, "source", fallback.Source),
                    Format = Choice(last, "format", fallback.Format),
                    ColorMode = Choice(last, "colorMode", fallback.ColorMode),
                    Dpi = last.Value<int?>("dpi") ?? fallback.Dpi,
                    PngTransparentBackground = last.Value<bool?>("pngTransparentBackground") ?? fallback.PngTransparentBackground,
                    PdfConvertToBitmapBeforeExport = last.Value<bool?>("pdfConvertToBitmapBeforeExport") ?? fallback.PdfConvertToBitmapBeforeExport,
                    PdfBitmapWithTransparency = last.Value<bool?>("pdfBitmapWithTransparency") ?? fallback.PdfBitmapWithTransparency,
                    OutputFolder = last.Value<string>("outputFolder") ?? fallback.OutputFolder,
                    OpenFolderAfterExport = last.Value<bool?>("openFolderAfterExport") ?? fallback.OpenFolderAfterExport,
                    CloseWindowAfterExport = last.Value<bool?>("closeWindowAfterExport") ?? fallback.CloseWindowAfterExport,
                };
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidCastException)
            {
                return null;
            }
        }

        public static void SaveLast(ImageExportPreferences preferences)
        {
            var last = new JObject
            {
                ["source"] = preferences.Source.ToString(),
                ["format"] = preferences.Format.ToString(),
                ["colorMode"] = preferences.ColorMode.ToString(),
                ["dpi"] = preferences.Dpi,
                ["pngTransparentBackground"] = preferences.PngTransparentBackground,
                ["pdfConvertToBitmapBeforeExport"] = preferences.PdfConvertToBitmapBeforeExport,
                ["pdfBitmapWithTransparency"] = preferences.PdfBitmapWithTransparency,
                ["outputFolder"] = preferences.OutputFolder,
                ["openFolderAfterExport"] = preferences.OpenFolderAfterExport,
                ["closeWindowAfterExport"] = preferences.CloseWindowAfterExport,
            };
            var root = new JObject { ["schema"] = Schema, ["last"] = last };
            AtomicFileWriter.WriteTextSafely(FilePath, root.ToString(Formatting.Indented));
        }

        /// <summary>Nome desconhecido (ou número) vale o inicial.</summary>
        private static T Choice<T>(JObject json, string key, T fallback) where T : struct, Enum =>
            json[key]?.Type == JTokenType.String && Enum.TryParse<T>((string)json[key]!, true, out var value)
                && Enum.IsDefined(typeof(T), value)
                ? value
                : fallback;
    }

    /// <summary>Dados persistidos por <see cref="ImageExportPreferencesStore"/> — ver a classe pelo
    /// que fica de fora (nome do arquivo).</summary>
    public sealed class ImageExportPreferences
    {
        public ImageExportSource Source { get; set; } = ImageExportSource.Selection;
        public ImageExportFormat Format { get; set; } = ImageExportFormat.Png;
        public ImageExportColorMode ColorMode { get; set; } = ImageExportColorMode.Cmyk;
        public int Dpi { get; set; } = 150;
        public bool PngTransparentBackground { get; set; }
        public bool PdfConvertToBitmapBeforeExport { get; set; }
        public bool PdfBitmapWithTransparency { get; set; }
        public string OutputFolder { get; set; } = "";
        public bool OpenFolderAfterExport { get; set; }
        public bool CloseWindowAfterExport { get; set; }
    }
}
