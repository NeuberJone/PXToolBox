using System.Windows;

namespace PXToolBoxDev
{
    // Seção "Grid" do painel (ver ControlUI.xaml: GridSection).
    public partial class ControlUI
    {
        private void OnPrepareGrid(object sender, RoutedEventArgs e) => RunOnDocument("Preparar Grid", doc => _grid.PrepareGrid(doc));
        // Shape.Width/Height vêm na unidade NATIVA do documento (Document.Unit), não sempre em
        // polegadas — corrigido em 2026-11-25 por evidência real direta (ver
        // ICorelDocument.ConvertFromDocumentUnit para o histórico completo). doc.
        // ConvertFromDocumentUnit converte dessa unidade pra régua (Document.Rulers.HUnits) —
        // deixa o próprio Corel decidir ambas as unidades, em vez de PX fixar nenhuma das duas.
        private void OnToggleStandardSize(object sender, RoutedEventArgs e) =>
            RunWithWorkspace("Alternar Tamanho Padrão", (ws, doc) => _standardSize.Toggle(ws.ActiveSelection, doc.ConvertFromDocumentUnit));
        private void OnUpdateStandardSize(object sender, RoutedEventArgs e) =>
            RunWithWorkspace("Atualizar Tamanho Padrão", (ws, doc) => _standardSize.UpdateSelection(ws.ActiveSelection, doc.ConvertFromDocumentUnit));
        private void OnApplyGridOutline(object sender, RoutedEventArgs e) => RunOnDocument("Aplicar contorno do Grid", doc => _grid.ApplyGridOutline(doc));
    }
}
