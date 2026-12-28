using System;
using System.Linq;
using PXToolBox.Core.Naming;
using PXToolBox.Core.Result;
using PXToolBox.Outputs.Abstractions;

namespace PXToolBox.Outputs.Tools
{
    /// <summary>
    /// Marca o TIPO DE PEÇA (<see cref="PieceTypeCode"/>) de cada objeto por PROPRIEDADE —
    /// nunca pelo nome. Decisão do usuário (2026-11-17): resolve a pendência "sem depender do
    /// nome" de <see cref="PXToolBox.Core.Nesting.PieceTypeRotationProfile"/> (docs/ARCHITECTURE.md,
    /// 95) com uma marcação nova e independente, no mesmo molde de <see cref="NestRotationService"/>.
    /// Convive sem conflito com "Alterar Tipo de Peça" (<see cref="PieceTypeRenameService"/>, que
    /// continua só renomeando): uma peça pode ter qualquer nome e, ainda assim, um tipo marcado aqui.
    /// <para><b>Contrato:</b> nome <see cref="PropertyName"/>, ID <see cref="ModeId"/>, string com
    /// <see cref="PieceTypeCode.Code"/> (ex.: "CAM1"). Sem a entrada, ou valor não reconhecido
    /// (versão futura, edição manual) = sem tipo marcado — nunca inventa um tipo.</para>
    /// </summary>
    public sealed class PieceTypeMarkingService
    {
        public const string PropertyName = "PXTOOLBOX_PIECE_TYPE";
        public const int ModeId = 0;

        /// <summary>Tipo marcado na peça; null = sem marcação (sem entrada, valor desconhecido ou leitura que falhou).</summary>
        public static PieceTypeCode? Read(ICorelShape shape)
        {
            try
            {
                if (!shape.HasProperty(PropertyName, ModeId)) return null;
                var value = shape.GetProperty(PropertyName, ModeId) as string;
                return value != null && PieceTypeCode.TryParse(value, out var code) ? code : null;
            }
            catch (Exception)
            {
                // Como NestRotationService.Read: uma leitura que falha não pode travar nada — a peça fica sem tipo.
                return null;
            }
        }

        /// <summary>Marca o tipo em cada objeto selecionado; null = remove a marcação.</summary>
        public OperationResult Apply(ICorelSelection selection, PieceTypeCode? type)
        {
            if (selection.Count == 0) return OperationResult.Fail(OperationStatus.InvalidSelection, "Selecione uma ou mais peças.");
            foreach (var shape in selection.Shapes)
            {
                if (type == null) shape.DeleteProperties(PropertyName);
                else shape.SetProperty(PropertyName, ModeId, type.Code);
            }

            return OperationResult.Success(type == null
                ? $"Tipo de peça: {selection.Count} peça(s) tiveram a marcação removida."
                : $"Tipo de peça: {selection.Count} peça(s) marcada(s) como “{type.DisplayName}”.");
        }

        /// <summary>Alternar, igual a NestRotationService.Toggle: se TODA a seleção já tem este
        /// tipo marcado, o clique desliga (remove a marcação); senão, marca todas com este tipo.</summary>
        public OperationResult Toggle(ICorelSelection selection, PieceTypeCode type)
        {
            if (selection.Count == 0) return OperationResult.Fail(OperationStatus.InvalidSelection, "Selecione uma ou mais peças.");
            var allMarked = selection.Shapes.All(shape => Read(shape) == type);
            return Apply(selection, allMarked ? null : type);
        }

        /// <summary>Para o botão de cada tipo: todas as peças com este tipo, algumas, nenhuma.</summary>
        public StandardSizeSelectionState InspectSelection(ICorelSelection? selection, PieceTypeCode? type)
        {
            if (selection == null || selection.Count == 0) return StandardSizeSelectionState.Unavailable;
            var matching = selection.Shapes.Count(shape => Read(shape) == type);
            return matching == 0 ? StandardSizeSelectionState.NoneMarked
                : matching == selection.Count ? StandardSizeSelectionState.AllMarked
                : StandardSizeSelectionState.Mixed;
        }
    }
}
