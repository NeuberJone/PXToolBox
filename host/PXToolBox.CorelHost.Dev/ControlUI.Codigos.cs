using PXToolBox.Core.Naming;
using System.Windows;

namespace PXToolBoxDev
{
    // Seção "Códigos" do painel (ver ControlUI.xaml: CodesSection).
    public partial class ControlUI
    {
        private void OnToggleNo(object sender, RoutedEventArgs e) => RunOnSelection("Alternar NO", ws => _codeToggle.Toggle(ws.ActiveSelection, ObjectCode.No));
        private void OnToggleNu(object sender, RoutedEventArgs e) => RunOnSelection("Alternar NU", ws => _codeToggle.Toggle(ws.ActiveSelection, ObjectCode.Nu));
        private void OnToggleAp(object sender, RoutedEventArgs e) => RunOnSelection("Alternar AP", ws => _codeToggle.Toggle(ws.ActiveSelection, ObjectCode.Ap));
        private void OnToggleTs(object sender, RoutedEventArgs e) => RunOnSelection("Alternar TS", ws => _codeToggle.Toggle(ws.ActiveSelection, ObjectCode.Ts));
        private void OnExpandNoNu(object sender, RoutedEventArgs e) => RunOnActivePage("Remover NO/NU da página", page => _codeToggle.ExpandNoAndNuCodesRecursively(page));
        private void OnRemoveNoFromPage(object sender, RoutedEventArgs e) => RunOnActivePage("Remover NO da página", page => _codeToggle.RemoveCodesRecursively(page, ObjectCode.No));
        private void OnRemoveNuFromPage(object sender, RoutedEventArgs e) => RunOnActivePage("Remover NU da página", page => _codeToggle.RemoveCodesRecursively(page, ObjectCode.Nu));
        private void OnRemoveApFromPage(object sender, RoutedEventArgs e) => RunOnActivePage("Remover AP da página", page => _codeToggle.RemoveCodesRecursively(page, ObjectCode.Ap));
        private void OnRemoveTsFromPage(object sender, RoutedEventArgs e) => RunOnActivePage("Remover TS da página", page => _codeToggle.RemoveCodesRecursively(page, ObjectCode.Ts));
        private void OnRemoveAllCodesFromPage(object sender, RoutedEventArgs e) =>
            RunOnActivePage("Remover todos os códigos da página", page => _codeToggle.RemoveCodesRecursively(page, ObjectCode.No, ObjectCode.Nu, ObjectCode.Ap, ObjectCode.Ts));
    }
}
