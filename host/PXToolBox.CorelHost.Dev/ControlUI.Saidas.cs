using PXToolBox.Core.Result;
using PXToolBox.Outputs.Abstractions;
using PXToolBox.Outputs.Tools;
using PXToolBoxDev.Corel;
using PXToolBoxDev.ImageExport;
using PXToolBoxDev.Integrations;
using System;
using System.Collections.Generic;
using System.Windows;

namespace PXToolBoxDev
{
    // Seção "Preparação e saída" do painel (ver ControlUI.xaml: OutputSection).
    public partial class ControlUI
    {
        private void OnPrepareNewGrid(object sender, RoutedEventArgs e) => RunOnDocument("Preparar Grid Novo", doc => _grid.PrepareNewGrid(doc));
        private void OnPrepareNewMold(object sender, RoutedEventArgs e) => RunOnActivePage("Preparar Molde Novo", page => _mold.PrepareNewMold(page));
        private void OnPrepareNewGridNewStandard(object sender, RoutedEventArgs e) =>
            RunOnDocument("Preparar Grid Novo (padrão novo)", doc => _grid.PrepareNewGrid(doc, LayerStandardService.Standard.New));
        private void OnPrepareNewMoldNewStandard(object sender, RoutedEventArgs e) =>
            RunOnActivePage("Preparar Molde Novo (padrão novo)", page => _mold.PrepareNewMold(page, LayerStandardService.Standard.New));
        private void OnConvertLayerStandard(object sender, RoutedEventArgs e) =>
            RunOnDocument("Converter documento", doc => _layerStandard.ConvertDocument(doc));

        // Pasta padrão desta máquina (OutputFolderConfigStore) — vale quando o campo "Pasta de
        // saída" fica vazio. Sem Owner: o painel é um docker nativo, não uma Window WPF.
        private void OnSetDefaultOutputFolder(object sender, RoutedEventArgs e)
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Pasta padrão de saída nesta máquina (Escudo, Bandeira, Faixa de Capitão)",
                SelectedPath = OutputPreparationService.ResolveOutputFolder(null, OutputFolderConfigStore.ReadConfiguredPath()),
            };
            if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
            {
                SetStatus("Pasta padrão de saída: seleção cancelada — nada foi alterado.");
                return;
            }

            try
            {
                OutputFolderConfigStore.SaveConfiguredPath(dialog.SelectedPath);
                SetStatus($"Pasta padrão de saída nesta máquina: {dialog.SelectedPath}");
            }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
            {
                SetStatus($"Pasta padrão de saída: não foi possível salvar — {ex.Message}");
            }

            UpdateOutputFolderPreview();
        }

        private void OnResetDefaultOutputFolder(object sender, RoutedEventArgs e)
        {
            try
            {
                OutputFolderConfigStore.ClearConfiguredPath();
                SetStatus($"Pasta padrão de saída: voltou ao padrão original ({OutputPreparationService.DefaultOutputFolder}).");
            }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
            {
                SetStatus($"Pasta padrão de saída: não foi possível apagar a configuração — {ex.Message}");
            }

            UpdateOutputFolderPreview();
        }

        private void OnPrepareShield(object sender, RoutedEventArgs e) => PrepareAndSaveOutput(OutputPreparationService.ShieldName);
        private void OnPrepareFlag(object sender, RoutedEventArgs e) => PrepareAndSaveOutput(OutputPreparationService.FlagName);
        private void OnPrepareCaptainSash(object sender, RoutedEventArgs e) => PrepareAndSaveOutput(OutputPreparationService.CaptainSashName);

        private void PrepareAndSaveOutput(string outputName)
        {
            var layoutName = string.IsNullOrWhiteSpace(LayoutNameTextBox.Text) ? null : LayoutNameTextBox.Text;
            var outputFolder = EffectiveOutputFolder();
            var context = _loadedOrderContext;
            var usesRollSubfolder = RollSubfolder() != null;
            var isReplacementMode = ReplacementModeCheckBox.IsChecked == true;

            RunOnDocument(outputName, doc =>
            {
                var prepareResult = _output.PrepareForOutput(doc, outputName);
                if (!prepareResult.IsSuccess)
                {
                    return prepareResult;
                }

                // A subpasta do rolo é nova a cada rolo: criada aqui, antes de salvar. A pasta de
                // saída em si continua como antes (não é criada pelo PX).
                if (usesRollSubfolder)
                {
                    try
                    {
                        System.IO.Directory.CreateDirectory(outputFolder);
                    }
                    catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
                    {
                        return OperationResult.Fail(OperationStatus.ExecutionFailed,
                            $"não foi possível criar a subpasta do rolo \"{outputFolder}\" — {ex.Message} Documento preparado, mas não salvo.");
                    }
                }

                // Pedido (padrão): "<saída>.cdr" ou "<saída> - <layout>.cdr", como sempre. Reposição:
                // "Operador e Número da Reposição - <Tecido>.cdr" — mesmo nome para os três botões (pedido
                // do usuário; ele troca o operador/número reais ao renomear o arquivo depois).
                var filePath = isReplacementMode
                    ? _output.BuildReplacementFilePath(outputFolder, context?.Fabric)
                    : _output.BuildOutputFilePath(outputFolder, outputName, layoutName);
                var saveResult = _output.SaveOutput(doc, filePath);
                if (!saveResult.IsSuccess || context == null)
                {
                    return saveResult;
                }

                // Registrado para "Exportar resultado para o Nexor…" — só em memória; nada é
                // enviado ao Nexor aqui.
                _executionResult.Record(new Integrations.ExecutionResultService.OutputRecord(
                    Integrations.ExecutionResultService.KindFor(outputName), outputName, layoutName,
                    filePath, DateTimeOffset.UtcNow));
                UpdateOrderContextSummary();
                var note = Production.OrderContextSummary.OutputNote(context);
                Integrations.PxLogger.Info("OutputSave", $"{outputName}: {saveResult.Message} {note}.");
                return OperationResult.Success($"{saveResult.Message} {note}.");
            });
        }

        private void OnReplacementModeChanged(object sender, RoutedEventArgs e) => UpdateReplacementModePreview();

        /// <summary>Prévia do nome de arquivo no modo atual (Pedido/Reposição) — mesmo padrão da
        /// prévia "Destino" (UpdateOutputFolderPreview), só texto informativo, nada persistido.</summary>
        private void UpdateReplacementModePreview()
        {
            ReplacementModePreviewText.Text = ReplacementModeCheckBox.IsChecked == true
                ? $"Modo Reposição: \"{OutputPreparationService.ReplacementFileNamePlaceholder} - {ReplacementFabricPreview()}.cdr\" — troque \"{OutputPreparationService.ReplacementFileNamePlaceholder}\" pelo operador e número ao renomear o arquivo."
                : "Modo Pedido: nome do arquivo igual ao atual (\"<saída>.cdr\" ou \"<saída> - <layout>.cdr\").";
        }

        private string ReplacementFabricPreview() =>
            string.IsNullOrWhiteSpace(_loadedOrderContext?.Fabric) ? "Tecido" : _loadedOrderContext!.Fabric!.Trim();

        /// <summary>Produção → "Preparação e saída": preenche "Nome do layout" com a sugestão do
        /// contexto carregado (OrderContextSummary.SuggestLayoutName). O valor anterior aparece
        /// no status, para poder ser redigitado.</summary>
        private void OnUseOrderContextLayoutName(object sender, RoutedEventArgs e) =>
            FillFromOrderContext(LayoutNameTextBox, "Nome do layout");

        // ---- Exportar imagem em alta resolução (dev, 2026-11-24) ----
        // Pedido do usuário: peças de formato grande (ex.: 1,75 × 10 m) saem menores do que o
        // tamanho real pelo "Exportar" nativo do Corel. ImageExportService calcula largura/altura em
        // pixels a partir do tamanho físico real × DPI, em vez de deixar o Corel recalcular sozinho.
        private ImageExportWindow? _imageExportWindow;

        private void OnExportImage(object sender, RoutedEventArgs e) => ShowImageExportWindow(quick: false);

        // "Exportar rápido": mesma janela, mas tenta abrir direto na etapa 3 (revisão) com a
        // configuração da última exportação — ver ImageExportWindow.EnterFromPanel.
        private void OnExportImageQuick(object sender, RoutedEventArgs e) => ShowImageExportWindow(quick: true);

        private void ShowImageExportWindow(bool quick)
        {
            if (_imageExportWindow == null)
            {
                _imageExportWindow = new ImageExportWindow(new ImageExportHost(this));
                _imageExportWindow.Closed += (_, _) => _imageExportWindow = null;
                _imageExportWindow.Show();
            }

            _imageExportWindow.EnterFromPanel(quick);
            _imageExportWindow.Activate();
        }

        /// <summary>Unidades exportáveis da fonte pedida — cada uma vira um arquivo. "Seleção atual":
        /// ws.ActiveSelection.Shapes. "Página ativa": ICorelPage.GetSelectableShapes (não depende da
        /// seleção).</summary>
        private static IReadOnlyList<ICorelShape> ReadImageExportUnits(ICorelWorkspace workspace, ICorelDocument document, ImageExportSource source) =>
            source == ImageExportSource.Selection ? workspace.ActiveSelection.Shapes : document.ActivePage.GetSelectableShapes();

        private static string NoUnitsMessage(ImageExportSource source) => source == ImageExportSource.Selection
            ? "selecione os objetos/grupos a exportar (cada um vira um arquivo)."
            : "a página ativa não tem objetos selecionáveis.";

        private sealed class ImageExportHost : IImageExportHost
        {
            private readonly ControlUI _panel;

            public ImageExportHost(ControlUI panel) => _panel = panel;

            // Só leitura (sem grupo de desfazer), como medir a seleção nas outras janelas do PX.
            public (int Count, string Message) CountUnits(ImageExportSource source)
            {
                if (_panel._app == null) _panel.Connect();
                var document = _panel._app?.ActiveDocument;
                if (_panel._app == null || document == null) return (0, "abra um documento.");

                var workspace = new CorelWorkspaceAdapter(_panel._app);
                var documentAdapter = new CorelDocumentAdapter(document);
                var units = ReadImageExportUnits(workspace, documentAdapter, source);
                return units.Count == 0
                    ? (0, NoUnitsMessage(source))
                    : (units.Count, $"{units.Count} objeto(s)/grupo(s) — um arquivo cada.");
            }

            public OperationResult? Export(ImageExportSource source, ImageExportOptions options, string outputFolder) =>
                _panel.RunWithWorkspace("Exportar imagem", (ws, doc) =>
                {
                    var units = ReadImageExportUnits(ws, doc, source);
                    return units.Count == 0
                        ? OperationResult.Fail(OperationStatus.InvalidSelection, NoUnitsMessage(source))
                        : ImageExportService.ExportUnits(doc, units, options, outputFolder);
                });

            // Só leitura (sem grupo de desfazer) — mesmo padrão de CountUnits.
            public string? DocumentFolderName()
            {
                if (_panel._app == null) _panel.Connect();
                var document = _panel._app?.ActiveDocument;
                if (document == null) return null;

                var fullFileName = document.FullFileName;
                if (string.IsNullOrWhiteSpace(fullFileName)) return null;
                var folder = System.IO.Path.GetDirectoryName(fullFileName);
                if (string.IsNullOrWhiteSpace(folder)) return null;
                var trimmed = folder.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
                var leaf = System.IO.Path.GetFileName(trimmed);
                return string.IsNullOrWhiteSpace(leaf) ? trimmed : leaf;
            }
        }
    }
}
