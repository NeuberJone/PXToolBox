using PXToolBox.Core.Result;
using System.Windows;

namespace PXToolBoxDev
{
    // Seção "Objetos" do painel (ver ControlUI.xaml: ObjectsSection).
    public partial class ControlUI
    {
        /// <summary>Outras ferramentas — Objetos → "Usar contexto de produção": mesmo
        /// preenchimento, no campo de Renomear Objetos (não renomeia nada sozinho).</summary>
        private void OnUseOrderContextRename(object sender, RoutedEventArgs e) =>
            FillFromOrderContext(RenameTextBox, "Novo nome dos objetos");

        private void OnRenameSelected(object sender, RoutedEventArgs e)
        {
            var newName = RenameTextBox.Text;
            RunOnSelection("Renomear Objetos Selecionados", ws => _renameSelected.Rename(ws.ActiveSelection, newName));
        }

        private void OnGroupIntersection(object sender, RoutedEventArgs e) => RunOnDocument("Agrupar Interseção", doc =>
        {
            var result = _intersectGroup.GroupOverlapping(doc.ActivePage, doc.Unit);
            return result.IsSuccess
                ? OperationResult.Success(result.Message)
                : OperationResult.Fail(result.Status, result.Message);
        });
    }
}
