using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PXToolBox.Outputs.Abstractions;
using PXToolBox.Outputs.Tools;
using PXToolBoxDev.Integrations;
using PXToolBoxDev.ListForgeIntegrated;

namespace PXToolBoxDev.Validation
{
    /// <summary>"PX Validator" — ver comentário no XAML. Não precisa saber nada de COM: só fala
    /// com <see cref="IPxValidatorHost"/>.</summary>
    public partial class PxValidatorWindow : Window
    {
        private readonly IPxValidatorHost _host;
        private readonly ThreadKeyboardRouter _keyboardRouter;
        private PxValidatorReport? _lastReport;
        private List<FilterOption> _filters = new();
        private List<FindingRow> _filteredRows = new();

        private sealed class FilterOption
        {
            public FilterOption(FindingSeverity? severity, string label, int count)
            {
                Severity = severity;
                Label = label;
                Count = count;
            }

            public FindingSeverity? Severity { get; }
            public string Label { get; }
            public int Count { get; }
            public string DisplayName => $"{Label} ({Count})";
            public override string ToString() => DisplayName;
        }

        /// <summary>Uma linha da grade — nomes em português do achado, mais o achado original (pra
        /// selecionar o objeto no Corel ao clicar na linha).</summary>
        private sealed class FindingRow
        {
            public FindingRow(Finding finding)
            {
                Finding = finding;
                SeverityLabel = finding.Severity switch
                {
                    FindingSeverity.Blocking => "Bloqueante",
                    FindingSeverity.Warning => "Aviso",
                    _ => "Informativo",
                };
                CategoryLabel = finding.Category switch
                {
                    PxValidatorCategory.MissingPiece => "Peça ausente",
                    PxValidatorCategory.Quantity => "Quantidade divergente",
                    PxValidatorCategory.NameOutsideArea => "Nome fora da área",
                    PxValidatorCategory.Font => "Fonte",
                    PxValidatorCategory.EmptyPowerClip => "PowerClip vazio",
                    PxValidatorCategory.OutsideMap => "Fora do mapa",
                    PxValidatorCategory.Duplicate => "Duplicata",
                    PxValidatorCategory.Fabric => "Tecido",
                    _ => finding.Category.ToString(),
                };
            }

            public Finding Finding { get; }
            public string SeverityLabel { get; }
            public string CategoryLabel { get; }
            public string Path => Finding.Path;
            public string Message => Finding.Message;
            public string Suggestion => Finding.Suggestion;
        }

        public PxValidatorWindow(IPxValidatorHost host)
        {
            InitializeComponent();
            _host = host;
            _keyboardRouter = new ThreadKeyboardRouter(this);

            var saved = PxValidatorSettingsStore.Load();
            CheckMissingPieceBox.IsChecked = saved.CheckMissingPiece;
            CheckQuantityBox.IsChecked = saved.CheckQuantity;
            CheckNameOutsideAreaBox.IsChecked = saved.CheckNameOutsideArea;
            CheckFontBox.IsChecked = saved.CheckFont;
            CheckEmptyPowerClipBox.IsChecked = saved.CheckEmptyPowerClip;
            CheckOutsideMapBox.IsChecked = saved.CheckOutsideMap;
            CheckDuplicateBox.IsChecked = saved.CheckDuplicate;
            CheckFabricBox.IsChecked = saved.CheckFabric;
            ApprovedFontsBox.Text = string.Join(", ", saved.ApprovedFontFamilies);
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _keyboardRouter.Install();
            RunValidation();
        }

        private void Window_Activated(object sender, EventArgs e) => _keyboardRouter.ReassertFocus();

        private void Window_Closed(object? sender, EventArgs e) => _keyboardRouter.Uninstall();

        private void OnValidateClick(object sender, RoutedEventArgs e) => RunValidation();

        private void RunValidation()
        {
            var options = ReadOptionsFromControls();
            PxValidatorSettingsStore.Save(options); // só os 8 toggles e as fontes — quantidade esperada nunca é salva.

            var report = _host.Validate(options, out var message);
            if (report == null)
            {
                SummaryText.Text = message;
                FooterText.Text = "";
                _lastReport = null;
                BuildFilters(Array.Empty<Finding>());
                ApplyFilter();
                return;
            }

            _lastReport = report;
            SummaryText.Text = report.Summary;
            FooterText.Text = report.Truncated
                ? $"Atenção: a página tem mais de {PxValidatorService.MaxShapes} objetos — a varredura foi cortada."
                : "";
            BuildFilters(report.Findings);
            ApplyFilter();
        }

        private PxValidatorOptions ReadOptionsFromControls() => new PxValidatorOptions
        {
            CheckMissingPiece = CheckMissingPieceBox.IsChecked == true,
            CheckQuantity = CheckQuantityBox.IsChecked == true,
            CheckNameOutsideArea = CheckNameOutsideAreaBox.IsChecked == true,
            CheckFont = CheckFontBox.IsChecked == true,
            CheckEmptyPowerClip = CheckEmptyPowerClipBox.IsChecked == true,
            CheckOutsideMap = CheckOutsideMapBox.IsChecked == true,
            CheckDuplicate = CheckDuplicateBox.IsChecked == true,
            CheckFabric = CheckFabricBox.IsChecked == true,
            ApprovedFontFamilies = SplitNonEmpty(ApprovedFontsBox.Text, ','),
            ExpectedQuantitiesByPieceType = ParseExpectedQuantities(ExpectedQuantitiesBox.Text),
            KnownTecidoNames = _host.ReadKnownTecidoNames(),
        };

        private static List<string> SplitNonEmpty(string text, char separator) =>
            text.Split(separator).Select(s => s.Trim()).Where(s => s.Length > 0).ToList();

        /// <summary>Uma linha "CÓDIGO=QUANTIDADE" por tipo de peça; linha sem "=" ou com quantidade
        /// inválida é ignorada (nunca trava a validação por um erro de digitação).</summary>
        private static Dictionary<string, int> ParseExpectedQuantities(string text)
        {
            var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in text.Split('\n', '\r', ';'))
            {
                var parts = line.Split('=');
                if (parts.Length != 2) continue;
                var code = parts[0].Trim();
                if (code.Length == 0 || !int.TryParse(parts[1].Trim(), out var quantity)) continue;
                result[code] = quantity;
            }

            return result;
        }

        private void BuildFilters(IReadOnlyList<Finding> findings)
        {
            _filters = new List<FilterOption> { new(null, "Todos", findings.Count) };
            AddFilter(findings, FindingSeverity.Blocking, "Bloqueantes");
            AddFilter(findings, FindingSeverity.Warning, "Avisos");
            AddFilter(findings, FindingSeverity.Info, "Informativos");
            FilterCombo.ItemsSource = _filters;
            FilterCombo.SelectedIndex = 0;
        }

        private void AddFilter(IReadOnlyList<Finding> findings, FindingSeverity severity, string label) =>
            _filters.Add(new FilterOption(severity, label, findings.Count(f => f.Severity == severity)));

        private void OnFilterChanged(object sender, SelectionChangedEventArgs e) => ApplyFilter();

        private void ApplyFilter()
        {
            var findings = _lastReport?.Findings ?? Array.Empty<Finding>();
            var selected = FilterCombo.SelectedItem as FilterOption;
            var filtered = selected?.Severity == null ? findings : findings.Where(f => f.Severity == selected.Severity).ToList();

            _filteredRows = filtered.Select(f => new FindingRow(f)).ToList();
            ItemsGrid.ItemsSource = _filteredRows;
            ItemsGrid.SelectedItem = _filteredRows.FirstOrDefault();
        }

        private void OnItemSelected(object sender, SelectionChangedEventArgs e)
        {
            var row = ItemsGrid.SelectedItem as FindingRow;
            row?.Finding.Shape?.SelectAlone();
        }

        private void OnNextFinding(object sender, RoutedEventArgs e) => NavigateFinding(1);

        private void OnPreviousFinding(object sender, RoutedEventArgs e) => NavigateFinding(-1);

        /// <summary>Cicla só Bloqueantes e Avisos (Informativo nunca precisa de atenção) — muda o
        /// filtro pra "Todos" se o destino não estiver na lista filtrada atual.</summary>
        private void NavigateFinding(int direction)
        {
            var needsAttention = (_lastReport?.Findings ?? Array.Empty<Finding>())
                .Where(f => f.Severity != FindingSeverity.Info).ToList();
            if (needsAttention.Count == 0) return;

            var current = (ItemsGrid.SelectedItem as FindingRow)?.Finding;
            var currentIndex = current == null ? -1 : needsAttention.IndexOf(current);
            var nextIndex = currentIndex < 0
                ? (direction > 0 ? 0 : needsAttention.Count - 1)
                : (currentIndex + direction + needsAttention.Count) % needsAttention.Count;
            var target = needsAttention[nextIndex];

            if (!_filteredRows.Any(r => r.Finding == target)) FilterCombo.SelectedIndex = 0;

            var targetRow = _filteredRows.FirstOrDefault(r => r.Finding == target);
            if (targetRow == null) return;
            ItemsGrid.SelectedItem = targetRow;
            ItemsGrid.ScrollIntoView(targetRow);
        }

        private void OnCopyReport(object sender, RoutedEventArgs e) => Clipboard.SetText(BuildClipboardReport());

        private string BuildClipboardReport()
        {
            var lines = new List<string> { "PX Validator", "" };
            if (_lastReport == null)
            {
                lines.Add(SummaryText.Text);
            }
            else
            {
                lines.Add(_lastReport.Summary);
                lines.Add("");
                foreach (var finding in _lastReport.Findings)
                {
                    lines.Add($"- [{finding.Severity}] {finding.Category} | {finding.Path} | {finding.Message} | {finding.Suggestion}");
                }
            }

            return string.Join(Environment.NewLine, lines);
        }

        private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
    }
}
