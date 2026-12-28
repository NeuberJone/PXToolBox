using PXToolBox.Core.Naming;
using PXToolBox.Core.Result;
using PXToolBox.Outputs.Tools;
using PXToolBoxDev.Corel;
using PXToolBoxDev.Integrations;
using System;
using System.Linq;
using System.Windows;

namespace PXToolBoxDev
{
    // Seção "Cadastro de moldes" do painel (ver ControlUI.xaml: MoldsSection; MoldToolsService).
    public partial class ControlUI
    {
        private void OnMoldSettings(object sender, RoutedEventArgs e)
        {
            var window = new Molds.MoldSettingsWindow();
            SetStatus(window.ShowDialog() == true
                ? "Configurações de moldes salvas."
                : "Configurações de moldes: nada foi alterado.");
        }

        /// <summary>Tamanhos das configurações de moldes, mantendo o escolhido quando ele continua existindo.</summary>
        private void RefreshMoldSizes()
        {
            var current = MoldSizeCombo.SelectedItem as string;
            var sizes = MoldSettingsStore.Load().Settings.AllSizes;
            MoldSizeCombo.ItemsSource = sizes;
            var index = current == null ? -1 : sizes.ToList().FindIndex(s => string.Equals(s, current, StringComparison.OrdinalIgnoreCase));
            MoldSizeCombo.SelectedIndex = index >= 0 ? index : sizes.ToList().FindIndex(s => s == "G");

            var category = MoldCategoryCombo.SelectedIndex;
            var settings = MoldSettingsStore.Load().Settings;
            MoldCategoryCombo.ItemsSource = new[] { ("Masculino", settings.Male), ("Feminino", settings.Female), ("Infantil", settings.Kids) }
                .Select(c => $"{c.Item1} ({c.Item2.Code}): {string.Join(", ", c.Item2.Sizes)}").ToList();
            MoldCategoryCombo.SelectedIndex = category >= 0 ? category : 0;
        }

        private void OnMoldDefineBatch(object sender, RoutedEventArgs e)
        {
            var pieceName = MoldPieceNameTextBox.Text;
            var settings = MoldSettingsStore.Load().Settings;
            var category = settings.Categories[Math.Max(0, MoldCategoryCombo.SelectedIndex)].Code;
            RunWithWorkspace("Detectar objetos em lote", (ws, doc) => _moldDefine.DefineBatch(ws.ActiveSelection, doc.ActivePage, (CorelWorkspaceAdapter)ws, pieceName, category));
        }

        /// <summary>Distância digitada em mm, convertida para a unidade do documento.</summary>
        private void OnMoldDuplicate(object sender, RoutedEventArgs e)
        {
            const string command = "Duplicar peça";
            var text = MoldCopyGapTextBox.Text.Trim().Replace(',', '.');
            if (!double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var gapMm) || gapMm < 0)
            {
                SetStatus($"{command}: distância inválida — use um número em mm (0 = encostadas).");
                return;
            }

            var copyName = MoldCopyNameTextBox.Text;
            var direction = (MoldDuplicationService.CopyDirection)Math.Max(0, MoldCopyDirectionCombo.SelectedIndex);
            var mirror = MoldCopyMirrorCheckBox.IsChecked == true;
            RunWithWorkspace(command, (ws, doc) =>
            {
                var gap = _app!.FromMillimeters(gapMm);
                return _moldDuplication.Duplicate(ws.ActiveSelection, doc.ActivePage, (CorelWorkspaceAdapter)ws, copyName, direction, gap, mirror);
            });
        }

        private void OnMoldPropagateLogos(object sender, RoutedEventArgs e)
        {
            var reference = MoldSizeCombo.SelectedItem as string ?? string.Empty;
            RunWithWorkspace("Propagar logos", (ws, doc) => _moldLogos.Propagate(ws.ActiveSelection, (CorelWorkspaceAdapter)ws, reference));
        }

        private void OnMoldValidate(object sender, RoutedEventArgs e) => ValidateMold();

        /// <summary>Só leitura: o resumo vai para o status e o relatório para a janela (que chama de
        /// novo por "Validar de novo").</summary>
        private void ValidateMold()
        {
            MoldValidationService.Report? report = null;
            RunWithWorkspace("Validar molde", (_, doc) =>
            {
                report = _moldValidation.Validate(doc.ActivePage);
                return OperationResult.Success(report.Summary);
            });
            if (report != null) Molds.MoldValidationWindow.ShowReport(report, ValidateMold);
        }

        private void OnMoldDefine(object sender, RoutedEventArgs e)
        {
            var pieceName = MoldPieceNameTextBox.Text;
            var size = MoldSizeCombo.SelectedItem as string ?? string.Empty;
            RunWithWorkspace("Definir objetos", (ws, doc) => _moldDefine.Define(ws.ActiveSelection, doc.ActivePage, (CorelWorkspaceAdapter)ws, pieceName, size));
        }

        /// <summary>"Nomear ribana" (pedido do usuário, 2026-11-27; seleção simplificada para só a
        /// peça, 2026-12-15): duplica a peça selecionada, centraliza um texto branco com contorno
        /// preto com o nome da pasta do documento (1 cm menor que a peça) e agrupa os dois, com esse
        /// mesmo nome — ver RibanaNamingService. Falha (ex.: documento não salvo) mostra um alerta —
        /// a mensagem de status sozinha passou despercebida (pedido do usuário, 2026-12-28).</summary>
        private void OnNameRibana(object sender, RoutedEventArgs e)
        {
            var result = RunWithWorkspace("Nomear ribana", (ws, doc) => _ribanaNaming.NameRibana(ws.ActiveSelection, (CorelWorkspaceAdapter)ws, doc.FullFileName));
            if (result != null && !result.IsSuccess)
                MessageBox.Show(result.Message, "Nomear ribana", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private void OnMoldCreateLayers(object sender, RoutedEventArgs e)
        {
            var pieceType = PieceTypeCode.All[Math.Max(0, MoldPieceTypeCombo.SelectedIndex)];
            RunWithWorkspace("Criar camadas para a seleção", (ws, doc) => _moldTools.CreateLayersForSelection(ws.ActiveSelection, doc.ActivePage, pieceType));
        }

        private void OnMoldUppercase(object sender, RoutedEventArgs e) =>
            RunOnSelection("Converter peça e camada para maiúsculas", ws => _moldTools.UppercasePieceNames(ws.ActiveSelection));

        private void OnMoldDeleteEmptyLayers(object sender, RoutedEventArgs e) =>
            RunOnActivePage("Excluir camadas vazias", page => _moldTools.DeleteEmptyLayers(page));

        /// <summary>Distanciamento digitado em mm, convertido para a unidade do documento (a das
        /// medidas de Shape) — nunca comparado direto em mm.</summary>
        private void OnMoldDistribute(object sender, RoutedEventArgs e)
        {
            const string command = "Distribuir";
            var text = MoldGapTextBox.Text.Trim().Replace(',', '.');
            double? gapMm = null;
            if (text.Length > 0)
            {
                if (!double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed) || parsed < 0)
                {
                    SetStatus($"{command}: distanciamento inválido — use um número em mm, ou deixe em branco.");
                    return;
                }

                gapMm = parsed;
            }

            var order = MoldSortCombo.SelectedIndex == 1 ? MoldToolsService.SortOrder.SmallestFirst : MoldToolsService.SortOrder.LargestFirst;
            var vertical = MoldDirectionCombo.SelectedIndex != 1;
            RunWithWorkspace(command, (ws, _) =>
            {
                double? gap = gapMm.HasValue
                    ? _app!.FromMillimeters(gapMm.Value)
                    : (double?)null;
                return _moldTools.Distribute(ws.ActiveSelection, order, vertical, gap);
            });
        }

        private void OnMoldSelectRect(object sender, RoutedEventArgs e) =>
            RunWithWorkspace("Selecionar RECT", (ws, doc) => _moldTools.SelectRectangles(doc.ActivePage, (CorelWorkspaceAdapter)ws));

        /// <summary>Pergunta onde salvar (sugestão: nome do documento + "_GRID") e abre o Grid salvo
        /// só depois de terminar tudo no documento de moldes.</summary>
        private void OnMoldCreateGrid(object sender, RoutedEventArgs e)
        {
            const string command = "Criar Grid";
            if (_app == null) Connect();
            var document = _app?.ActiveDocument;
            if (document == null)
            {
                SetStatus($"{command}: {(_app == null ? "não conectado ao CorelDRAW" : "nenhum documento aberto")}.");
                return;
            }

            var baseName = System.IO.Path.GetFileNameWithoutExtension(document.FullFileName ?? string.Empty);
            if (string.IsNullOrEmpty(baseName)) baseName = System.IO.Path.GetFileNameWithoutExtension(document.Name ?? string.Empty);
            var suggestion = baseName.EndsWith("_GRID", StringComparison.OrdinalIgnoreCase) ? baseName : baseName + "_GRID";
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Salvar o Grid",
                Filter = "CorelDRAW (*.cdr)|*.cdr",
                FileName = suggestion + ".cdr",
                InitialDirectory = string.IsNullOrEmpty(document.FullFileName) ? string.Empty : System.IO.Path.GetDirectoryName(document.FullFileName),
            };
            if (dialog.ShowDialog() != true)
            {
                SetStatus($"{command}: cancelado — nada foi feito.");
                return;
            }

            string? saved = null;
            RunWithWorkspace(command, (ws, doc) => _moldTools.CreateGrid(doc, (CorelWorkspaceAdapter)ws, dialog.FileName, out saved));
            if (saved == null) return;
            try
            {
                _app!.OpenDocument(saved, 0);
            }
            catch (Exception ex)
            {
                SetStatus($"{command}: Grid salvo em {saved}, mas não foi possível abri-lo — {ex.Message}");
            }
        }

        /// <summary>Nome digitado → arquivo .cdr sugerido; o usuário confirma onde e o documento inteiro é
        /// salvo lá (SaveAs: o documento aberto passa a ser esse arquivo).</summary>
        private void OnMoldSave(object sender, RoutedEventArgs e)
        {
            const string command = "Salvar molde";
            if (!MoldSaveService.TryCreateFileName(MoldSaveNameTextBox.Text, out var fileName, out var error))
            {
                SetStatus($"{command}: {error}");
                return;
            }

            if (_app == null) Connect();
            var document = _app?.ActiveDocument;
            if (document == null)
            {
                SetStatus($"{command}: {(_app == null ? "não conectado ao CorelDRAW" : "nenhum documento aberto")}.");
                return;
            }

            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Salvar o molde",
                Filter = "CorelDRAW (*.cdr)|*.cdr",
                DefaultExt = ".cdr",
                AddExtension = true,
                FileName = fileName,
                InitialDirectory = MoldSaveService.InitialFolder(document.FullFileName, System.IO.Directory.Exists),
            };
            if (dialog.ShowDialog() != true)
            {
                SetStatus($"{command}: cancelado — nada foi salvo.");
                return;
            }

            var path = dialog.FileName;
            RunWithWorkspace(command, (ws, doc) => _moldSave.Save(doc, path));
        }
    }
}
