using System.Windows;

namespace PXToolBoxDev
{
    // Seção "Grid" do painel (ver ControlUI.xaml: GridSection).
    public partial class ControlUI
    {
        private void OnPrepareGrid(object sender, RoutedEventArgs e) => RunOnDocument("Preparar Grid", doc => _grid.PrepareGrid(doc));
        // Shape.Width/Height retornam sempre em polegadas (ver StandardSizeService) — gravar
        // sem converter era o primeiro bug confirmado por evidência real. Duas tentativas de
        // escolher UMA propriedade de unidade pra converter (Document.Unit, depois
        // Application.Unit) foram cada uma refutada por um teste real do usuário. Corrigido
        // usando doc.ConvertFromInches (Document.ToUnits nativo do Corel) — deixa o próprio
        // Corel decidir a unidade "atual", em vez de PX adivinhar qual propriedade ler.
        private void OnToggleStandardSize(object sender, RoutedEventArgs e) =>
            RunWithWorkspace("Alternar Tamanho Padrão", (ws, doc) => _standardSize.Toggle(ws.ActiveSelection, doc.ConvertFromInches));
        private void OnUpdateStandardSize(object sender, RoutedEventArgs e) =>
            RunWithWorkspace("Atualizar Tamanho Padrão", (ws, doc) => _standardSize.UpdateSelection(ws.ActiveSelection, doc.ConvertFromInches));
        private void OnApplyGridOutline(object sender, RoutedEventArgs e) => RunOnDocument("Aplicar contorno do Grid", doc => _grid.ApplyGridOutline(doc));
    }
}
