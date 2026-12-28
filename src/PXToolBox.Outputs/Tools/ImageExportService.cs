using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PXToolBox.Core.Result;
using PXToolBox.Outputs.Abstractions;

namespace PXToolBox.Outputs.Tools
{
    /// <summary>
    /// "Exportar imagem em alta resolução": cada objeto ou grupo (da seleção atual, ou de todos os
    /// selecionáveis da página ativa — <see cref="ImageExportSource"/>) vira um arquivo separado, no
    /// formato/DPI/modo de cor pedidos (pedido do usuário, 2026-11-24, inspirado no diálogo "Formato de
    /// Imagem" do SISBolt — prints em Referência/).
    ///
    /// O problema que motivou isto: o "Exportar" do próprio CorelDRAW reduz o tamanho da imagem em
    /// peças físicas muito grandes (ex.: 1,75 × 10 m). A largura/altura em pixels aqui são SEMPRE
    /// calculadas a partir do tamanho físico real em POLEGADAS (document.ConvertToInches sobre
    /// ICorelShape.Width/Height, nunca os dois direto — ver <see
    /// cref="ICorelDocument.ConvertToInches"/> e StandardSizeService pro histórico da correção de
    /// 2026-11-25: Width/Height vêm na unidade NATIVA do documento, não sempre em polegadas) × o
    /// DPI pedido — nunca deixadas para o Corel recalcular sozinho, que é exatamente onde a
    /// redução acontece no diálogo nativo (ver ICorelDocument.ExportSelectionAsImage).
    /// </summary>
    public static class ImageExportService
    {
        public static OperationResult ExportUnits(ICorelDocument document, IReadOnlyList<ICorelShape> units,
            ImageExportOptions options, string outputFolder)
        {
            if (units.Count == 0)
            {
                return OperationResult.Fail(OperationStatus.InvalidSelection,
                    "nada para exportar — confira a fonte escolhida (seleção atual ou página ativa).");
            }

            if (string.IsNullOrWhiteSpace(outputFolder))
            {
                return OperationResult.Fail(OperationStatus.ExecutionFailed, "informe a pasta de saída.");
            }

            try
            {
                Directory.CreateDirectory(outputFolder);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                return OperationResult.Fail(OperationStatus.ExecutionFailed,
                    $"não foi possível criar/usar a pasta de saída \"{outputFolder}\" — {ex.Message}");
            }

            var formatInfo = ImageExportFormatCatalog.Get(options.Format);
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var exportedFiles = new List<string>();
            var skipped = new List<string>();

            // Nome escolhido: todo arquivo usa o MESMO nome; com mais de uma unidade na fonte, cada um
            // recebe " (1)", " (2)"… (numerado só entre os de fato exportados — uma unidade ignorada por
            // falta de largura/altura nunca cria um buraco na numeração, ex. "(1)", "(3)").
            var customName = string.IsNullOrWhiteSpace(options.CustomFileName) ? null : SanitizeFileName(options.CustomFileName!);
            var numberCustomName = customName != null && units.Count > 1;
            var customFileIndex = 0;

            foreach (var shape in units)
            {
                var widthInches = document.ConvertToInches(shape.Width);
                var heightInches = document.ConvertToInches(shape.Height);
                if (!(widthInches > 0) || !(heightInches > 0))
                {
                    skipped.Add($"{DisplayName(shape)} (sem largura/altura)");
                    continue;
                }

                string baseName;
                if (options.ReplacementMode)
                {
                    // Modo Reposição: ignora o nome digitado — cada arquivo pega o tecido do
                    // próprio bloco (igual ao nome automático), só com o placeholder do
                    // operador/número no lugar de "Data".
                    baseName = SanitizeFileName($"{OutputPreparationService.ReplacementFileNamePlaceholder} - {BlockFabricName(shape)}");
                }
                else if (customName != null)
                {
                    customFileIndex++;
                    baseName = numberCustomName ? $"{customName} ({customFileIndex})" : customName;
                }
                else
                {
                    baseName = SanitizeFileName(BlankFileName(shape, document.FullFileName));
                }

                var fileName = UniqueFileName(baseName, formatInfo.FileExtension, usedNames);
                var fullPath = Path.Combine(outputFolder, fileName);

                var exportUnit = shape;
                ICorelShape? temporary = null;
                if (formatInfo.Family == ImageExportFormatFamily.Pdf && options.PdfConvertToBitmapBeforeExport)
                {
                    var duplicate = shape.Duplicate();
                    exportUnit = duplicate.ConvertToBitmapForExport(options.ColorMode == ImageExportColorMode.Cmyk,
                        options.PdfBitmapWithTransparency, options.Dpi);
                    temporary = exportUnit;
                }

                exportUnit.SelectAlone();
                var spec = new ImageExportSpec
                {
                    Format = options.Format,
                    ColorMode = options.ColorMode,
                    Dpi = options.Dpi,
                    WidthPixels = (int)Math.Round(widthInches * options.Dpi),
                    HeightPixels = (int)Math.Round(heightInches * options.Dpi),
                    PngTransparentBackground = options.PngTransparentBackground,
                };
                document.ExportSelectionAsImage(fullPath, spec);
                temporary?.Delete();

                exportedFiles.Add(fileName);
            }

            if (exportedFiles.Count == 0)
            {
                return OperationResult.Fail(OperationStatus.InvalidSelection,
                    $"nenhum arquivo exportado — {skipped.Count} objeto(s)/grupo(s) sem largura ou altura.");
            }

            var message = new StringBuilder();
            message.Append($"{exportedFiles.Count} arquivo(s) exportado(s) em \"{outputFolder}\": {string.Join(", ", exportedFiles)}.");
            if (skipped.Count > 0)
            {
                message.Append($" Ignorado(s): {string.Join(", ", skipped)}.");
            }

            return OperationResult.Success(message.ToString());
        }

        private static string DisplayName(ICorelShape shape) =>
            string.IsNullOrWhiteSpace(shape.Name) ? "objeto" : shape.Name.Trim();

        /// <summary>Nome do arquivo quando "Nome do arquivo" fica em branco (pedido do usuário,
        /// 2026-11-26, corrigido 2026-11-27): "Data - &lt;tecido do bloco&gt; - &lt;nome da pasta do
        /// arquivo .cdr&gt;" — "Data" é a palavra "Data" mesmo, nunca a data do dia. A pasta aqui é a
        /// pasta ONDE O DOCUMENTO ESTÁ SALVO, nunca a pasta de saída da exportação (essa só abre
        /// depois de exportar, com "Abrir a pasta de exportação ao terminar" — são pastas
        /// independentes, podem até ser a mesma por coincidência, mas uma nunca deriva da outra).</summary>
        private static string BlankFileName(ICorelShape shape, string documentFullFileName) =>
            $"Data - {BlockFabricName(shape)} - {DocumentFolderLeafName(documentFullFileName)}";

        private const string BlockNamePrefix = "bloco_";

        /// <summary>Tecido do bloco: sem prefixo "bloco_" (encaixe por camada, <see
        /// cref="NestingService.BlockName"/>) e sem o sufixo de folha/rolo (" — Folha 1", " — Rolo"…).
        /// Sem esse padrão (objeto fora de um bloco), usa o nome do objeto como está. Objeto sem
        /// nome: "Tecido" (pedido do usuário, 2026-11-30) — aqui esse nome preenche o lugar do
        /// tecido no arquivo gerado, "objeto" (<see cref="DisplayName"/>, usado na lista de
        /// ignorados) confundiria.</summary>
        private static string BlockFabricName(ICorelShape shape)
        {
            if (string.IsNullOrWhiteSpace(shape.Name)) return "Tecido";

            var name = shape.Name.Trim();
            if (!name.StartsWith(BlockNamePrefix, StringComparison.OrdinalIgnoreCase)) return name;

            var fabric = name.Substring(BlockNamePrefix.Length);
            var sheetSeparator = fabric.IndexOf(" — ", StringComparison.Ordinal);
            return (sheetSeparator >= 0 ? fabric.Substring(0, sheetSeparator) : fabric).Trim();
        }

        /// <summary>Último nome da pasta que contém o arquivo .cdr (ex.:
        /// "C:\Pedidos\Camisas\arte.cdr" → "Camisas"); documento ainda não salvo (<paramref
        /// name="documentFullFileName"/> em branco) → "Documento não salvo". Raiz de unidade (ex.:
        /// "E:\arte.cdr" → "E:\"), o caminho como está.</summary>
        private static string DocumentFolderLeafName(string documentFullFileName)
        {
            if (string.IsNullOrWhiteSpace(documentFullFileName)) return "Documento não salvo";
            var folder = Path.GetDirectoryName(documentFullFileName);
            if (string.IsNullOrWhiteSpace(folder)) return "Documento não salvo";
            var trimmed = folder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var leaf = Path.GetFileName(trimmed);
            return string.IsNullOrWhiteSpace(leaf) ? trimmed : leaf;
        }

        private static readonly char[] InvalidFileNameChars = Path.GetInvalidFileNameChars();

        internal static string SanitizeFileName(string name)
        {
            var builder = new StringBuilder(name.Length);
            foreach (var ch in name)
            {
                builder.Append(InvalidFileNameChars.Contains(ch) ? '_' : ch);
            }

            var sanitized = builder.ToString().Trim();
            return sanitized.Length == 0 ? "objeto" : sanitized;
        }

        /// <summary>"peça", "peça (2)", "peça (3)"… — nomes repetidos (ex.: dois grupos chamados "Frente")
        /// nunca sobrescrevem o arquivo um do outro.</summary>
        internal static string UniqueFileName(string baseName, string extension, HashSet<string> used)
        {
            var candidate = baseName + extension;
            var attempt = 1;
            while (!used.Add(candidate))
            {
                attempt++;
                candidate = $"{baseName} ({attempt}){extension}";
            }

            return candidate;
        }
    }
}
