using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PXToolBox.Outputs.Abstractions;
using PXToolBox.Outputs.Tools;
using PXToolBoxDev.Integrations;
using PXToolBoxDev.ListForgeIntegrated;

namespace PXToolBoxDev.ImageExport
{
    /// <summary>"Exportar imagem em alta resolução" — formato/modo de cor/DPI/pasta e a fonte (seleção
    /// atual ou página ativa), cada objeto/grupo virando um arquivo (ver IImageExportHost,
    /// ImageExportService). Não modal, como as outras janelas do PX; reaberta pelo painel reusa a
    /// mesma instância. Assistente em 3 etapas — ver EnterFromPanel e ImageExportWindow.xaml.</summary>
    public partial class ImageExportWindow : Window
    {
        private sealed class ColorModeOption
        {
            public ColorModeOption(string label, ImageExportColorMode value)
            {
                Label = label;
                Value = value;
            }

            public string Label { get; }
            public ImageExportColorMode Value { get; }
        }


        private static readonly int[] DpiPresets = { 72, 96, 100, 150, 200, 300, 400, 600 };
        private readonly ThreadKeyboardRouter _keyboardRouter;
        private readonly IImageExportHost _host;
        private bool _loaded;
        private int _step = 1;
        private int _maxStepReached = 1;

        public ImageExportWindow(IImageExportHost host)
        {
            InitializeComponent();
            _host = host;
            _keyboardRouter = new ThreadKeyboardRouter(this);

            FormatCombo.ItemsSource = ImageExportFormatCatalog.All;
            FormatCombo.SelectedIndex = 0;

            ColorModeCombo.ItemsSource = new[]
            {
                new ColorModeOption("CMYK", ImageExportColorMode.Cmyk),
                new ColorModeOption("RGB", ImageExportColorMode.Rgb),
            };
            ColorModeCombo.SelectedIndex = 0;

            DpiCombo.ItemsSource = DpiPresets;
            DpiCombo.Text = "150";

            _loaded = true;
            UpdateFormatDependentState();
            UpdateUnitsPreview();
            UpdateDefaultFolderPreview();
            ShowStep(1);
        }

        /// <summary>Chamado pelo painel a cada clique em "Exportar" (<paramref name="quick"/> false,
        /// sempre etapa 1) ou "Exportar rápido" (<paramref name="quick"/> true: etapa 3 direto, com a
        /// configuração da última exportação — mas só quando ela existe; a primeira exportação, de
        /// qualquer um dos dois botões, sempre passa pela etapa 1).</summary>
        public void EnterFromPanel(bool quick)
        {
            var last = ImageExportPreferencesStore.LoadLast();
            var folder = ResolveOutputFolder(last);
            var hasFullConfig = last != null && folder != null;

            CustomFileNameBox.Text = "";
            ReplacementModeCheck.IsChecked = false;
            if (hasFullConfig)
            {
                ApplyPreferences(last!, folder!);
            }
            else if (folder != null)
            {
                OutputFolderBox.Text = folder;
            }

            _maxStepReached = quick && hasFullConfig ? 3 : 1;
            ShowStep(quick && hasFullConfig ? 3 : 1);
        }

        private static string? ResolveOutputFolder(ImageExportPreferences? last)
        {
            var sticky = ImageExportFolderConfigStore.ReadConfiguredPath();
            if (!string.IsNullOrWhiteSpace(sticky)) return sticky;
            return string.IsNullOrWhiteSpace(last?.OutputFolder) ? null : last!.OutputFolder;
        }

        private void ApplyPreferences(ImageExportPreferences preferences, string folder)
        {
            SourceSelectionRadio.IsChecked = preferences.Source == ImageExportSource.Selection;
            SourcePageRadio.IsChecked = preferences.Source == ImageExportSource.ActivePage;

            var formatIndex = ImageExportFormatCatalog.All.ToList().FindIndex(f => f.Format == preferences.Format);
            if (formatIndex >= 0) FormatCombo.SelectedIndex = formatIndex;

            ColorModeCombo.SelectedIndex = preferences.ColorMode == ImageExportColorMode.Rgb ? 1 : 0;
            DpiCombo.Text = preferences.Dpi.ToString(CultureInfo.InvariantCulture);
            PngTransparentCheck.IsChecked = preferences.PngTransparentBackground;
            PdfConvertToBitmapCheck.IsChecked = preferences.PdfConvertToBitmapBeforeExport;
            PdfBitmapTransparencyCheck.IsChecked = preferences.PdfBitmapWithTransparency;
            OutputFolderBox.Text = folder;
            OpenFolderAfterCheck.IsChecked = preferences.OpenFolderAfterExport;
            CloseWindowAfterCheck.IsChecked = preferences.CloseWindowAfterExport;

            UpdateFormatDependentState();
            UpdateUnitsPreview();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _keyboardRouter.Install();
        }

        private void Window_Activated(object sender, EventArgs e)
        {
            _keyboardRouter.ReassertFocus();
            UpdateUnitsPreview();
        }

        private void Window_Closed(object? sender, EventArgs e) => _keyboardRouter.Uninstall();

        private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

        private void OnSourceChanged(object sender, RoutedEventArgs e) => UpdateUnitsPreview();

        private void OnFormatChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e) => UpdateFormatDependentState();

        private void OnPdfConvertChanged(object sender, RoutedEventArgs e) =>
            PdfBitmapTransparencyCheck.IsEnabled = PdfConvertToBitmapCheck.IsChecked == true;

        // Modo Reposição ignora "Nome do arquivo" — desabilitado (não apagado: o texto digitado
        // continua lá se o usuário desmarcar de novo) enquanto marcado.
        private void OnReplacementModeChanged(object sender, RoutedEventArgs e)
        {
            CustomFileNameBox.IsEnabled = ReplacementModeCheck.IsChecked != true;
            if (_step == 3) UpdateSummary();
        }

        private ImageExportSource SelectedSource => SourcePageRadio.IsChecked == true ? ImageExportSource.ActivePage : ImageExportSource.Selection;

        private ImageExportFormatInfo SelectedFormat => (ImageExportFormatInfo)FormatCombo.SelectedItem;

        private void UpdateUnitsPreview()
        {
            if (!_loaded) return;
            var (count, message) = _host.CountUnits(SelectedSource);
            UnitsText.Text = message;
            ExportButton.IsEnabled = count > 0;
        }

        private void UpdateFormatDependentState()
        {
            if (!_loaded) return;
            var format = SelectedFormat;
            PngTransparentCheck.IsEnabled = format.SupportsTransparentBackground;
            var isPdf = format.Family == ImageExportFormatFamily.Pdf;
            PdfConvertToBitmapCheck.IsEnabled = isPdf;
            PdfBitmapTransparencyCheck.IsEnabled = isPdf && PdfConvertToBitmapCheck.IsChecked == true;

            ColorModeCombo.IsEnabled = !format.ColorModeIsFixedCmyk;
            ColorModeFixedText.Text = format.ColorModeIsFixedCmyk
                ? "Este perfil PDF/X exige CMYK — \"Modo de cor\" é ignorado."
                : string.Empty;
        }

        private void OnChooseFolder(object sender, RoutedEventArgs e)
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Pasta de saída das imagens exportadas",
                SelectedPath = string.IsNullOrWhiteSpace(OutputFolderBox.Text) ? "" : OutputFolderBox.Text,
            };
            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                OutputFolderBox.Text = dialog.SelectedPath;
            }
        }

        private void OnSetDefaultFolder(object sender, RoutedEventArgs e)
        {
            var folder = OutputFolderBox.Text.Trim();
            if (folder.Length == 0)
            {
                MessageText.Text = "Informe (ou escolha) uma pasta antes de definir como padrão.";
                return;
            }

            try
            {
                ImageExportFolderConfigStore.SaveConfiguredPath(folder);
                MessageText.Text = $"Pasta padrão desta máquina definida: {folder}";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageText.Text = $"Não foi possível salvar a pasta padrão — {ex.Message}";
            }

            UpdateDefaultFolderPreview();
        }

        private void OnClearDefaultFolder(object sender, RoutedEventArgs e)
        {
            try
            {
                ImageExportFolderConfigStore.ClearConfiguredPath();
                MessageText.Text = "Pasta padrão desta máquina removida — a próxima vez que abrir, o campo começa vazio.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageText.Text = $"Não foi possível apagar a pasta padrão — {ex.Message}";
            }

            UpdateDefaultFolderPreview();
        }

        private void UpdateDefaultFolderPreview()
        {
            var configured = ImageExportFolderConfigStore.ReadConfiguredPath();
            DefaultFolderText.Text = configured == null
                ? "Sem pasta padrão nesta máquina — a janela sempre abre com o campo vazio."
                : $"Pasta padrão nesta máquina: {configured}";
        }

        private void ShowStep(int step)
        {
            _step = step;
            _maxStepReached = Math.Max(_maxStepReached, step);
            Step1Panel.Visibility = step == 1 ? Visibility.Visible : Visibility.Collapsed;
            Step2Panel.Visibility = step == 2 ? Visibility.Visible : Visibility.Collapsed;
            Step3Panel.Visibility = step == 3 ? Visibility.Visible : Visibility.Collapsed;
            BackButton.Visibility = step > 1 ? Visibility.Visible : Visibility.Collapsed;
            NextButton.Visibility = step < 3 ? Visibility.Visible : Visibility.Collapsed;
            ExportButton.Visibility = step == 3 ? Visibility.Visible : Visibility.Collapsed;
            StepHeaderText.Text = step switch
            {
                1 => "Etapa 1 de 3 — Fonte, formato e pasta de saída",
                2 => "Etapa 2 de 3 — Nome do arquivo e opções",
                _ => "Etapa 3 de 3 — Revisão e exportação",
            };
            MessageText.Text = "";
            UpdateStepIndicator();
            if (step == 3) UpdateSummary();
        }

        /// <summary>Bolinhas do indicador de etapa: clicável para qualquer etapa já alcançada
        /// (_maxStepReached) — ir além disso continua exigindo "Avançar", que valida a etapa atual
        /// antes de liberar a próxima.</summary>
        private void OnStepDotClick(object sender, RoutedEventArgs e)
        {
            if (sender is not Button dot || dot.Tag is not string tagText) return;
            if (!int.TryParse(tagText, NumberStyles.None, CultureInfo.InvariantCulture, out var step)) return;
            if (step == _step || step > _maxStepReached) return;
            ShowStep(step);
        }

        private void UpdateStepIndicator()
        {
            SetStepDot(StepDot1, 1);
            SetStepDot(StepDot2, 2);
            SetStepDot(StepDot3, 3);
        }

        private void SetStepDot(Button dot, int step)
        {
            dot.IsEnabled = step <= _maxStepReached;
            dot.Background = step == _step
                ? new SolidColorBrush(Color.FromRgb(0x4D, 0xA3, 0xFF))
                : step <= _maxStepReached
                    ? new SolidColorBrush(Color.FromRgb(0x5A, 0x6B, 0x7A))
                    : new SolidColorBrush(Color.FromRgb(0x3C, 0x3C, 0x40));
        }

        private void OnNext(object sender, RoutedEventArgs e)
        {
            if (_step == 1)
            {
                if (OutputFolderBox.Text.Trim().Length == 0)
                {
                    MessageText.Text = "Informe a pasta de saída antes de avançar.";
                    return;
                }
                ShowStep(2);
            }
            else if (_step == 2)
            {
                if (!int.TryParse(DpiCombo.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var dpi) || dpi <= 0)
                {
                    MessageText.Text = "DPI precisa ser um número inteiro maior que zero.";
                    return;
                }
                ShowStep(3);
            }
        }

        private void OnBack(object sender, RoutedEventArgs e) => ShowStep(_step - 1);

        /// <summary>Só pra prévia da revisão — a pasta ONDE O DOCUMENTO ESTÁ SALVO (nunca a pasta de
        /// saída da exportação, que é independente — ver ImageExportService.DocumentFolderLeafName,
        /// mesma regra, duplicada aqui porque é privada naquele assembly, COM-free, sem referência a
        /// este host).</summary>
        private string DocumentFolderNamePreview() => _host.DocumentFolderName() ?? "Documento não salvo";

        private void UpdateSummary()
        {
            var format = SelectedFormat;
            var colorMode = format.ColorModeIsFixedCmyk
                ? "CMYK (fixo pelo perfil PDF escolhido)"
                : ((ColorModeOption)ColorModeCombo.SelectedItem).Label;
            var fileName = ReplacementModeCheck.IsChecked == true
                ? $"{OutputPreparationService.ReplacementFileNamePlaceholder} - <tecido do bloco>"
                : string.IsNullOrWhiteSpace(CustomFileNameBox.Text)
                    ? $"gerado automaticamente — “Data - <tecido do bloco> - {DocumentFolderNamePreview()}”"
                    : CustomFileNameBox.Text.Trim();

            var options = new List<string>();
            if (format.SupportsTransparentBackground && PngTransparentCheck.IsChecked == true) options.Add("fundo transparente");
            if (PdfConvertToBitmapCheck.IsEnabled && PdfConvertToBitmapCheck.IsChecked == true)
                options.Add("convertido em bitmap" + (PdfBitmapTransparencyCheck.IsChecked == true ? " (com transparência)" : ""));

            SummaryText.Text =
                $"Fonte: {(SourcePageRadio.IsChecked == true ? "página ativa" : "seleção atual")}\n" +
                $"Formato: {format.DisplayLabel}\n" +
                $"Modo de cor: {colorMode}\n" +
                $"DPI: {DpiCombo.Text.Trim()}\n" +
                $"Nome do arquivo: {fileName}\n" +
                $"Pasta de saída: {OutputFolderBox.Text.Trim()}" +
                (options.Count > 0 ? $"\nOpções: {string.Join(", ", options)}" : "");
        }

        private void OnExport(object sender, RoutedEventArgs e)
        {
            var outputFolder = OutputFolderBox.Text.Trim();
            if (outputFolder.Length == 0)
            {
                MessageText.Text = "Informe a pasta de saída.";
                return;
            }

            if (!int.TryParse(DpiCombo.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var dpi) || dpi <= 0)
            {
                MessageText.Text = "DPI precisa ser um número inteiro maior que zero.";
                return;
            }

            var options = new ImageExportOptions
            {
                Format = SelectedFormat.Format,
                ColorMode = ((ColorModeOption)ColorModeCombo.SelectedItem).Value,
                Dpi = dpi,
                PngTransparentBackground = PngTransparentCheck.IsEnabled && PngTransparentCheck.IsChecked == true,
                PdfConvertToBitmapBeforeExport = PdfConvertToBitmapCheck.IsEnabled && PdfConvertToBitmapCheck.IsChecked == true,
                PdfBitmapWithTransparency = PdfBitmapTransparencyCheck.IsEnabled && PdfBitmapTransparencyCheck.IsChecked == true,
                CustomFileName = string.IsNullOrWhiteSpace(CustomFileNameBox.Text) ? null : CustomFileNameBox.Text.Trim(),
                ReplacementMode = ReplacementModeCheck.IsChecked == true,
            };

            var result = _host.Export(SelectedSource, options, outputFolder);
            MessageText.Text = result?.Message ?? "Não foi possível exportar: confira o status do painel.";
            UpdateUnitsPreview();

            if (result?.IsSuccess == true)
            {
                SaveLastPreferences(dpi, outputFolder);
                if (OpenFolderAfterCheck.IsChecked == true) OpenFolder(outputFolder);
                if (CloseWindowAfterCheck.IsChecked == true) Close();
            }
        }

        private void SaveLastPreferences(int dpi, string outputFolder)
        {
            try
            {
                ImageExportPreferencesStore.SaveLast(new ImageExportPreferences
                {
                    Source = SelectedSource,
                    Format = SelectedFormat.Format,
                    ColorMode = ((ColorModeOption)ColorModeCombo.SelectedItem).Value,
                    Dpi = dpi,
                    PngTransparentBackground = PngTransparentCheck.IsEnabled && PngTransparentCheck.IsChecked == true,
                    PdfConvertToBitmapBeforeExport = PdfConvertToBitmapCheck.IsEnabled && PdfConvertToBitmapCheck.IsChecked == true,
                    PdfBitmapWithTransparency = PdfBitmapTransparencyCheck.IsEnabled && PdfBitmapTransparencyCheck.IsChecked == true,
                    OutputFolder = outputFolder,
                    OpenFolderAfterExport = OpenFolderAfterCheck.IsChecked == true,
                    CloseWindowAfterExport = CloseWindowAfterCheck.IsChecked == true,
                });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // não falha a exportação (que já terminou) por não conseguir lembrar as opções.
            }
        }

        private static void OpenFolder(string folder)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder) { UseShellExecute = true });
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or FileNotFoundException)
            {
                // pasta pode ter sido removida/renomeada entre a exportação e este clique — a
                // exportação em si já terminou, então não é motivo para marcar erro na mensagem.
            }
        }
    }
}
