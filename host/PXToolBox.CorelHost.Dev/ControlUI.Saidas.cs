using PXToolBox.Core.Result;
using PXToolBox.Outputs.Tools;
using PXToolBoxDev.Integrations;
using System;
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

                var saveResult = _output.SaveOutput(doc, outputName, layoutName, outputFolder);
                if (!saveResult.IsSuccess || context == null)
                {
                    return saveResult;
                }

                // Registrado para "Exportar resultado para o Nexor…" — só em memória; nada é
                // enviado ao Nexor aqui.
                _executionResult.Record(new Integrations.ExecutionResultService.OutputRecord(
                    Integrations.ExecutionResultService.KindFor(outputName), outputName, layoutName,
                    _output.BuildOutputFilePath(outputFolder, outputName, layoutName), DateTimeOffset.UtcNow));
                UpdateOrderContextSummary();
                var note = Production.OrderContextSummary.OutputNote(context);
                Integrations.PxLogger.Info("OutputSave", $"{outputName}: {saveResult.Message} {note}.");
                return OperationResult.Success($"{saveResult.Message} {note}.");
            });
        }

        /// <summary>Produção → "Preparação e saída": preenche "Nome do layout" com a sugestão do
        /// contexto carregado (OrderContextSummary.SuggestLayoutName). O valor anterior aparece
        /// no status, para poder ser redigitado.</summary>
        private void OnUseOrderContextLayoutName(object sender, RoutedEventArgs e) =>
            FillFromOrderContext(LayoutNameTextBox, "Nome do layout");
    }
}
