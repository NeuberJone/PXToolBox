using PXToolBox.Core.Naming;
using PXToolBox.Core.Result;
using System.Windows;

namespace PXToolBoxDev
{
    // Seção "Camadas" do painel (ver ControlUI.xaml: LayersSection).
    public partial class ControlUI
    {
        private void OnToggleMa(object sender, RoutedEventArgs e) => RunOnActivePage("Visibilidade MA", page => Describe(_layerVisibility.Toggle(page, LayerCategory.MA)));
        private void OnToggleFe(object sender, RoutedEventArgs e) => RunOnActivePage("Visibilidade FE", page => Describe(_layerVisibility.Toggle(page, LayerCategory.FE)));
        private void OnToggleC(object sender, RoutedEventArgs e) => RunOnActivePage("Visibilidade C", page => Describe(_layerVisibility.Toggle(page, LayerCategory.C)));
        private void OnHideSelectedObjectsLayers(object sender, RoutedEventArgs e) =>
            RunWithWorkspace("Ocultar camadas dos selecionados", (ws, doc) => _layerVisibility.HideLayersOfSelection(doc, ws.ActiveSelection, ws.OpenDocuments));

        // Exige o documento de origem ativo (ver LayerVisibilityService.RestoreLastHiddenLayers),
        // então o passo de desfazer de RunWithWorkspace fica no documento certo.
        private void OnRestoreLastHiddenLayers(object sender, RoutedEventArgs e) =>
            RunWithWorkspace("Mostrar últimas camadas ocultadas", (ws, doc) => _layerVisibility.RestoreLastHiddenLayers(doc, ws.OpenDocuments));

        private static OperationResult Describe(OperationResult<(bool NewVisibility, int AffectedCount)> result) =>
            result.IsSuccess
                ? OperationResult.Success($"{result.Value.AffectedCount} camada(s) agora {(result.Value.NewVisibility ? "visível(is)" : "oculta(s)")}.")
                : OperationResult.Fail(result.Status, result.Message);
    }
}
