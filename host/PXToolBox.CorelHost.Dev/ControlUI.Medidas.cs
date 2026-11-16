using PXToolBox.Core.Measurement;
using PXToolBox.Core.Result;
using PXToolBox.Outputs.Tools;
using PXToolBoxDev.Corel;
using System.Linq;
using System.Windows;

namespace PXToolBoxDev
{
    // Seção "Medidas" do painel (ver ControlUI.xaml: MeasuresSection).
    public partial class ControlUI
    {
        private void OnSumHeight(object sender, RoutedEventArgs e) => RunSum("Somar Altura", (sizes, unit) => _measurementSum.SumSelected(sizes, unit, MeasurementSumMode.Height));
        private void OnSumWidth(object sender, RoutedEventArgs e) => RunSum("Somar Largura", (sizes, unit) => _measurementSum.SumSelected(sizes, unit, MeasurementSumMode.Width));
        private void OnSumBoth(object sender, RoutedEventArgs e) => RunSum("Somar Altura e Largura", (sizes, unit) => _measurementSum.SumSelected(sizes, unit, MeasurementSumMode.Both));

        private void OnRulerWidth(object sender, RoutedEventArgs e) => CreateRuler("Régua da largura", TapeMeasureService.Axis.Width);

        private void OnRulerHeight(object sender, RoutedEventArgs e) => CreateRuler("Régua da altura", TapeMeasureService.Axis.Height);

        private void OnRulerBoth(object sender, RoutedEventArgs e) => CreateRuler("Régua da largura e da altura", TapeMeasureService.Axis.Both);

        /// <summary>Distância digitada em mm; o serviço trabalha em mm e recebe quanto vale 1 mm na
        /// unidade do documento.</summary>
        private void CreateRuler(string command, TapeMeasureService.Axis axis)
        {
            var text = RulerGapTextBox.Text.Trim().Replace(',', '.');
            if (!double.TryParse(text, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var gapMm) || gapMm < 0)
            {
                SetStatus($"{command}: distância inválida — use um número em mm (0 = encostada).");
                return;
            }

            RunWithWorkspace(command, (ws, doc) =>
            {
                var millimeter = _app!.Millimeter();
                return _tapeMeasure.Create(ws.ActiveSelection, doc.ActivePage, millimeter, axis, gapMm);
            });
        }

        private void RunSum(string commandName, System.Func<System.Collections.Generic.IReadOnlyList<ShapeSize>, DocumentUnit?, OperationResult<MeasurementSummary>> operation)
        {
            RunWithWorkspace(commandName, (ws, doc) =>
            {
                var sizes = ws.ActiveSelection.Shapes.Select(s => new ShapeSize(s.Width, s.Height)).ToList();
                var result = operation(sizes, doc.Unit);
                if (!result.IsSuccess)
                {
                    // Seleção vazia ou unidade não reconhecida: nenhuma janela de sucesso, nada
                    // copiado — o Status mostra o motivo da falha, sem apresentar um resultado
                    // zerado ou incompleto como se fosse sucesso.
                    return OperationResult.Fail(result.Status, result.Message);
                }

                var summary = result.Value!;
                bool copied;
                try
                {
                    ws.CopyToClipboard(summary.ClipboardText);
                    copied = true;
                }
                catch (System.Exception ex)
                {
                    copied = false;
                    System.Diagnostics.Debug.WriteLine($"Falha ao copiar para a área de transferência: {ex.Message}");
                }

                var copyLine = copied
                    ? "Resultado copiado para a área de transferência."
                    : "Não foi possível copiar o resultado para a área de transferência.";

                MessageBox.Show(
                    $"{commandName}\n\n{summary.DisplayText}\n\n{copyLine}",
                    commandName,
                    MessageBoxButton.OK,
                    copied ? MessageBoxImage.Information : MessageBoxImage.Warning);

                return OperationResult.Success($"{summary.DisplayText} {copyLine}");
            });
        }
    }
}
