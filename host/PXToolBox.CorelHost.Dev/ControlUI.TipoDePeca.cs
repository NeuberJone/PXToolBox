using PXToolBox.Core.Naming;
using PXToolBox.Core.Result;
using System.Windows;

namespace PXToolBoxDev
{
    // Seção "Tipo de peça" do painel (ver ControlUI.xaml: PieceTypeSection).
    public partial class ControlUI
    {
        private void OnChangeSelectedObjectsType(object sender, RoutedEventArgs e)
        {
            if (!TryGetToCode(out var to))
            {
                return;
            }

            RunOnSelection("Alterar tipo dos objetos selecionados", ws => _pieceTypeRename.RenameSelectedObjects(ws.ActiveSelection, to));
        }

        private void OnChangeActiveLayerType(object sender, RoutedEventArgs e)
        {
            if (!TryGetToCode(out var to))
            {
                return;
            }

            RunOnDocument("Alterar tipo da camada ativa", doc => _pieceTypeRename.RenameActiveLayer(doc.ActiveLayer, to));
        }

        // Função original (Correcoes.RenomeiaTipoDePeca) restaurada: antes da versão atual só
        // ter "objetos selecionados"/"camada ativa", existia também a opção de buscar o
        // documento inteiro (todas as páginas/camadas) pelo tipo de origem, como "CAM1 → CAM2".
        // O serviço (PieceTypeRenameService.Rename) nunca foi removido, só não estava ligado a
        // nenhum botão — ver docs/migrated-tools.md.
        private const string AnyTypeLabel = "Tudo";

        private void OnChangeDocumentType(object sender, RoutedEventArgs e)
        {
            if (!TryGetToCode(out var to))
            {
                return;
            }

            var fromLabel = FromTypeCombo.SelectedItem as string;
            PieceTypeCode? from = null;
            if (fromLabel != null && fromLabel != AnyTypeLabel)
            {
                if (!PieceTypeCode.TryParse(fromLabel, out var parsedFrom) || parsedFrom == null)
                {
                    SetStatus("Selecione o tipo de origem.");
                    return;
                }
                from = parsedFrom;
            }

            RunOnDocument("Alterar tipo no documento inteiro", doc =>
            {
                var result = _pieceTypeRename.Rename(doc, from, to);
                return result.IsSuccess
                    ? OperationResult.Success(result.Message)
                    : OperationResult.Fail(result.Status, result.Message);
            });
        }

        // Marcação por propriedade (PieceTypeMarkingService), independente do nome — nunca usa
        // ToTypeCombo/FromTypeCombo (que são da renomeação). Ver docs/ARCHITECTURE.md, 95.
        private void OnMarkPieceTypeCam1(object sender, RoutedEventArgs e) => SetPieceTypeMark(PieceTypeCode.Cam1);
        private void OnMarkPieceTypeCam2(object sender, RoutedEventArgs e) => SetPieceTypeMark(PieceTypeCode.Cam2);
        private void OnMarkPieceTypeReg1(object sender, RoutedEventArgs e) => SetPieceTypeMark(PieceTypeCode.Reg1);
        private void OnMarkPieceTypeCol1(object sender, RoutedEventArgs e) => SetPieceTypeMark(PieceTypeCode.Col1);
        private void OnMarkPieceTypeCal1(object sender, RoutedEventArgs e) => SetPieceTypeMark(PieceTypeCode.Cal1);
        private void OnMarkPieceTypeSho1(object sender, RoutedEventArgs e) => SetPieceTypeMark(PieceTypeCode.Sho1);

        private void SetPieceTypeMark(PieceTypeCode type) =>
            RunOnSelection("Marcar tipo de peça", ws => _pieceTypeMarking.Toggle(ws.ActiveSelection, type));

        private bool TryGetToCode(out PieceTypeCode to)
        {
            var toCode = ToTypeCombo.SelectedItem as string;
            if (toCode == null || !PieceTypeCode.TryParse(toCode, out var parsed) || parsed == null)
            {
                SetStatus("Selecione o novo tipo de peça.");
                to = null!;
                return false;
            }

            to = parsed;
            return true;
        }
    }
}
