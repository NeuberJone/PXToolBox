using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using PXToolBox.Core.Nesting;

namespace PXToolBoxDev.Nesting
{
    /// <summary>Um "encaixe" dentro da confirmação — a janela simples (1 área) passa 1 só, sem nome;
    /// o rolo em folhas (pedido do usuário, 2026-11-30) passa 1 por folha, com o nome dela, pra
    /// aceitar/rejeitar cada cópia de cada folha de forma independente.</summary>
    public sealed class FillerFitSheet
    {
        public FillerFitSheet(string? label, IFillerFitSummary fit)
        {
            Label = label;
            Fit = fit;
        }

        public string? Label { get; }
        public IFillerFitSummary Fit { get; }
    }

    /// <summary>Confirmação antes de aplicar peças tampa-buraco — ver o .xaml. Devolve, via <see
    /// cref="AcceptedSheetSlotIndexes"/>, só os (folha, slot) marcados quando <see
    /// cref="Window.ShowDialog"/> volta true. Pela caixa (<see cref="FillerFitResult"/>) ou pelo
    /// contorno (<see cref="ContourFillerFitResult"/>) — só usa <see cref="IFillerFitSummary"/>.</summary>
    public partial class FillerPiecesConfirmationWindow : Window
    {
        private static readonly CultureInfo DisplayCulture = CultureInfo.GetCultureInfo("pt-BR");
        private readonly List<(int SheetIndex, int SlotIndex, CheckBox Check)> _rows = new List<(int, int, CheckBox)>();

        /// <summary>Pedido do usuário, 2026-12-01: ao marcar/desmarcar qualquer linha, avisa quem
        /// abriu esta janela com o conjunto atual de (folha, slot) marcados — pra atualizar a prévia
        /// verde (<c>NestingWindow</c>) em tempo real, sem esperar "Aplicar". Dispara já com o estado
        /// inicial (tudo marcado) assim que as linhas são montadas.</summary>
        public event Action<IReadOnlyList<(int SheetIndex, int SlotIndex)>>? SelectionChanged;

        /// <summary>Encaixe único, sem nome de folha — janela simples (1 área só).</summary>
        public FillerPiecesConfirmationWindow(IFillerFitSummary fit) : this(new[] { new FillerFitSheet(null, fit) })
        {
        }

        /// <summary>Um ou mais encaixes — mais de um só acontece com o rolo em folhas (cada folha é um
        /// encaixe independente; a mesma candidata pode ser multiplicada dentro de cada folha e entre
        /// folhas diferentes, sem relação de estoque entre elas — a reserva nunca é consumida).</summary>
        public FillerPiecesConfirmationWindow(IReadOnlyList<FillerFitSheet> sheets)
        {
            InitializeComponent();

            var summaryLines = new List<string>();
            for (var sheetIndex = 0; sheetIndex < sheets.Count; sheetIndex++)
            {
                var sheet = sheets[sheetIndex];
                var fit = sheet.Fit;
                var prefix = sheet.Label == null ? "" : $"{sheet.Label}: ";
                summaryLines.Add(
                    $"{prefix}Aproveitamento: {fit.UtilizationBefore.ToString("P0", DisplayCulture)} → {fit.UtilizationAfter.ToString("P0", DisplayCulture)} " +
                    $"com {fit.UsedSlotIndexes.Count} peça(s) tampa-buraco.");

                if (fit.UsedSlotIndexes.Count == 0) continue;

                if (sheet.Label != null)
                {
                    CandidatesPanel.Children.Add(new TextBlock
                    {
                        Text = sheet.Label,
                        Foreground = new SolidColorBrush(Color.FromRgb(0x8F, 0xC7, 0xFF)),
                        FontWeight = FontWeights.SemiBold,
                        Margin = new Thickness(0, sheetIndex == 0 ? 0 : 10, 0, 2),
                    });
                }

                // Mesma candidata pode ter sido usada mais de uma vez (multiplicada) dentro desta
                // folha — numera "cópia N" só quando isso aconteceu, pra cada linha poder ser aceita/
                // rejeitada independente.
                var usedPerCandidate = new Dictionary<int, int>();
                foreach (var slot in fit.UsedSlotIndexes)
                {
                    var candidateIndex = fit.SlotSources[slot];
                    usedPerCandidate[candidateIndex] = usedPerCandidate.TryGetValue(candidateIndex, out var n) ? n + 1 : 1;
                }

                var seenPerCandidate = new Dictionary<int, int>();
                foreach (var slot in fit.UsedSlotIndexes)
                {
                    var candidateIndex = fit.SlotSources[slot];
                    var candidate = fit.Candidates[candidateIndex];
                    var copy = seenPerCandidate.TryGetValue(candidateIndex, out var n) ? n + 1 : 1;
                    seenPerCandidate[candidateIndex] = copy;
                    var total = usedPerCandidate[candidateIndex];
                    var label = total > 1
                        ? $"{candidate.Name} ({Cm(candidate.Width)} × {Cm(candidate.Height)} cm) — cópia {copy}/{total}"
                        : $"{candidate.Name} ({Cm(candidate.Width)} × {Cm(candidate.Height)} cm)";

                    var check = new CheckBox { IsChecked = true, Content = label };
                    check.Checked += OnRowToggled;
                    check.Unchecked += OnRowToggled;
                    _rows.Add((sheetIndex, slot, check));
                    CandidatesPanel.Children.Add(check);
                }
            }

            SummaryText.Text = string.Join("\n", summaryLines);
            ApplyButton.IsEnabled = _rows.Count > 0;
        }

        private void OnRowToggled(object sender, RoutedEventArgs e) =>
            SelectionChanged?.Invoke(CurrentlyAccepted());

        private IReadOnlyList<(int SheetIndex, int SlotIndex)> CurrentlyAccepted() =>
            _rows.Where(r => r.Check.IsChecked == true).Select(r => (r.SheetIndex, r.SlotIndex)).ToList();

        private static string Cm(double mm) => (mm / 10).ToString("0.#", DisplayCulture);

        /// <summary>Preenchido só depois de "Aplicar" — pares (índice da folha na lista recebida no
        /// construtor, slot dentro dela) que ficaram marcados. Nunca índices de candidata direto: a
        /// mesma candidata pode ter várias linhas (cópias, inclusive entre folhas) marcadas de forma
        /// independente.</summary>
        public IReadOnlyList<(int SheetIndex, int SlotIndex)> AcceptedSheetSlotIndexes { get; private set; } = Array.Empty<(int, int)>();

        private void OnApply(object sender, RoutedEventArgs e)
        {
            AcceptedSheetSlotIndexes = CurrentlyAccepted();
            DialogResult = true;
        }

        private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;

        // Pedido do usuário (2026-11-30): esta confirmação abria ATRÁS da janela do Corel —
        // Activate() sozinho não basta nesta hospedagem (COM/VSTA, sem Application.Run própria;
        // mesma causa raiz documentada em ThreadKeyboardRouter, aqui sem o hook de teclado, só
        // "trazer pra frente" mesmo). Alternar Topmost força o Windows a recolocar a janela no
        // topo da pilha de verdade; sem isso, ShowDialog() nem sempre ganha o foco nativo.
        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            Activate();
            Topmost = true;
            Topmost = false;
            Activate();
        }
    }
}
