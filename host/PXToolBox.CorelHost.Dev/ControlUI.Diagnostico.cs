using System;
using System.Windows;

namespace PXToolBoxDev
{
    // Seção "Diagnóstico" do painel (ver ControlUI.xaml: DiagnosticsSection).
    public partial class ControlUI
    {
        private void OnOpenUserManual(object sender, RoutedEventArgs e) => Manual.UserManualWindow.ShowSingle();

        private void OnReleaseNotes(object sender, RoutedEventArgs e)
        {
            // O docker do Corel é nativo, não uma Window WPF (mesmo padrão de Personalizar painel).
            new ReleaseNotes.ReleaseNotesWindow(ResolveAppVersion()).ShowDialog();
        }

        // Inspecionar Shape.Properties — ferramenta de diagnóstico exclusiva da distribuição DEV
        // (ver docs/listforge-classic-parity.md não se aplica; ver docs/ARCHITECTURE.md). Não usa
        // RunWithWorkspace (que agrupa a operação como um passo de desfazer via
        // BeginCommandGroup/EndCommandGroup) — esta ferramenta é 100% somente leitura, não há
        // nada para desfazer, e BeginCommandGroup criaria um passo de undo vazio sem sentido.
        private void OnInspectShapeProperties(object sender, RoutedEventArgs e)
        {
            if (_app == null)
            {
                Connect();
            }

            // Sem Owner: ControlUI é hospedado como docker nativo pelo Corel, não dentro de uma
            // Window WPF própria — mesmo padrão já usado por OnOpenListForgeIntegrated (também
            // sem Owner).
            var window = new Diagnostics.ShapeInspectorWindow(_app);
            window.Show();
        }

        // Comparação antes/depois (Diagnostics/PageCapture*.cs) — como o inspetor, só leitura e
        // fora de RunWithWorkspace (nada para desfazer). A captura "antes" fica só em memória.
        private Diagnostics.PageCapture? _pageCaptureBefore;

        // Roteiro das capturas pendentes (Diagnostics/CaptureChecklist.cs) — só texto, uma janela.
        private void OnOpenCaptureChecklist(object sender, RoutedEventArgs e) => Diagnostics.CaptureChecklistWindow.ShowSingle();

        private void OnCapturePageBefore(object sender, RoutedEventArgs e)
        {
            if (_app == null) Connect();

            var capture = Diagnostics.PageCaptureService.Capture(_app, out var failure);
            if (capture == null)
            {
                SetStatus($"Capturar estado: {failure}");
                return;
            }

            _pageCaptureBefore = capture;
            ComparePageCaptureButton.IsEnabled = true;
            PageCaptureStatusText.Text = $"Antes: {capture.Shapes.Count} objeto(s), página {capture.PageIndex} de \"{capture.DocumentName}\" ({capture.CapturedAt.ToLocalTime():HH:mm:ss})."
                + (capture.Truncated ? " Página grande: só os primeiros objetos." : "");
            SetStatus("Estado capturado. Agora use a ferramenta que quer investigar e clique em \"Comparar com a captura (depois)\".");
        }

        private void OnComparePageCapture(object sender, RoutedEventArgs e)
        {
            if (_pageCaptureBefore == null)
            {
                SetStatus("Comparar: clique antes em \"Capturar estado (antes)\".");
                return;
            }

            if (_app == null) Connect();
            var after = Diagnostics.PageCaptureService.Capture(_app, out var failure);
            if (after == null)
            {
                SetStatus($"Comparar com a captura: {failure}");
                return;
            }

            // Sem Owner, como o inspetor: o painel é um docker nativo do Corel.
            new Diagnostics.PageCaptureReportWindow(_pageCaptureBefore, after).Show();
            SetStatus("Comparação aberta. A captura \"antes\" continua guardada — capture de novo antes de testar outra ferramenta.");
        }

        // Investigação do sintoma "painel para de redesenhar" (ver AGENTS.md/ROADMAP.md,
        // branch fix/corel-panel-rendering, e o comentário completo em
        // Diagnostics/PanelRenderDiagnostics.cs) — somente leitura, nunca altera nada do host.
        // Não força nenhuma reconexão: se _app já estiver null, o relatório já diz isso na
        // própria linha de Optimization, sem precisar reconectar aqui (reconectar mudaria o
        // estado observado, o que não é o objetivo de um diagnóstico).
        private void OnRenderDiagnostics(object sender, RoutedEventArgs e)
        {
            RenderDiagnosticsText.Text = Diagnostics.PanelRenderDiagnostics.Describe(_app, this);
        }

        private void OnCopyRenderDiagnostics(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(RenderDiagnosticsText.Text))
            {
                OnRenderDiagnostics(sender, e);
            }

            try
            {
                System.Windows.Clipboard.SetText(RenderDiagnosticsText.Text);
            }
            catch (Exception)
            {
                // Falha ao usar a área de transferência (ex.: outro processo com lock) nunca
                // pode travar o host — o texto já está visível na tela para cópia manual.
            }
        }

        // Diagnóstico de identidade de sessão (ver Diagnostics/LayerIdentityDiagnostics.cs): só
        // roda depois de o usuário confirmar o aviso com o efeito exato. Sem RunWithWorkspace —
        // não age no documento ativo do usuário, só num temporário criado pelo próprio diagnóstico.
        private void OnLayerIdentityDiagnostics(object sender, RoutedEventArgs e)
        {
            if (_app == null)
            {
                Connect();
            }

            if (_app == null)
            {
                ShowLayerIdentityResult("Não conectado ao CorelDRAW — diagnóstico não executado.", "");
                return;
            }

            var answer = MessageBox.Show(
                Diagnostics.LayerIdentityDiagnostics.Explanation,
                "Diagnóstico de identidade de camadas",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information,
                MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes)
            {
                ShowLayerIdentityResult("Diagnóstico cancelado — nada foi feito.", "");
                return;
            }

            try
            {
                var report = Diagnostics.LayerIdentityDiagnostics.Run(_app, ResolveAppVersion());
                ShowLayerIdentityResult(Diagnostics.LayerIdentityReportSummary.Summarize(report), report);
            }
            catch (Exception ex)
            {
                ShowLayerIdentityResult($"Diagnóstico interrompido antes de começar: {ex.GetType().Name}: {ex.Message}", "");
            }
            finally
            {
                UpdateRestoreHiddenLayersButtonState();
            }
        }

        // Resumo sempre visível; relatório completo guardado no TextBlock da área recolhível
        // (que começa fechada a cada execução — nunca despejado expandido no docker).
        private void ShowLayerIdentityResult(string summary, string report)
        {
            LayerIdentitySummaryText.Text = summary;
            LayerIdentityDiagnosticsText.Text = report;
            var hasReport = !string.IsNullOrEmpty(report);
            LayerIdentityReportToggleButton.IsEnabled = hasReport;
            LayerIdentityCopyButton.IsEnabled = hasReport;
            SetLayerIdentityReportVisible(false);
        }

        private void OnToggleLayerIdentityReport(object sender, RoutedEventArgs e) =>
            SetLayerIdentityReportVisible(LayerIdentityReportPanel.Visibility != Visibility.Visible);

        private void SetLayerIdentityReportVisible(bool visible)
        {
            LayerIdentityReportPanel.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            LayerIdentityReportToggleLabel.Text = visible ? "Ocultar relatório" : "Ver relatório";
        }

        private void OnCopyLayerIdentityDiagnostics(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(LayerIdentityDiagnosticsText.Text))
            {
                return;
            }

            try
            {
                System.Windows.Clipboard.SetText(LayerIdentityDiagnosticsText.Text);
            }
            catch (Exception)
            {
                // Mesmo motivo de OnCopyRenderDiagnostics — o texto continua visível.
            }
        }
    }
}
