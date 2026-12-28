using System;
using System.Linq;
using PXToolBox.Core.Nesting;
using PXToolBox.Core.Result;
using PXToolBox.Outputs.Abstractions;

namespace PXToolBox.Outputs.Tools
{
    /// <summary>
    /// "Giro no encaixe" de cada peça, guardado em Shape.Properties com nome próprio do PX — nunca no nome do
    /// objeto, e sem tocar nas entradas do SISBolt (Tamanho Padrão, Mão Livre…) nem em outras.
    /// <para><b>Contrato:</b> nome <see cref="PropertyName"/>, ID <see cref="ModeId"/>, inteiro com o valor de
    /// <see cref="ContourNester.Rotations"/> (0 = não girar, 1 = 0° e 180°, 2 = 90° em 90°). Sem a entrada = herda o
    /// giro do tecido. Valor desconhecido (versão futura, edição manual) = herda, nunca um giro inventado.</para>
    /// <para>Conferido no CorelDRAW 2026 (v27), documento de teste: a entrada sobrevive a Duplicate e a salvar e
    /// reabrir, ao lado de KEEP_DESIGN_SIZE (docs/ARCHITECTURE.md, 88). Como o Tamanho Padrão, vale para o objeto
    /// selecionado (grupo = uma peça), nunca para os filhos.</para>
    /// </summary>
    public sealed class NestRotationService
    {
        public const string PropertyName = "PXTOOLBOX_NEST_ROTATION";
        public const int ModeId = 0;

        /// <summary>Giro próprio da peça; null = herda (sem entrada, valor desconhecido ou leitura que falhou).</summary>
        public static ContourNester.Rotations? Read(ICorelShape shape)
        {
            try
            {
                if (!shape.HasProperty(PropertyName, ModeId)) return null;
                var value = shape.GetProperty(PropertyName, ModeId);
                if (value == null) return null;
                var number = Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture);
                return number == Math.Floor(number) && Enum.IsDefined(typeof(ContourNester.Rotations), (int)number)
                    ? (ContourNester.Rotations)(int)number
                    : (ContourNester.Rotations?)null;
            }
            catch (Exception)
            {
                // Como StandardSizeService.Inspect: uma leitura que falha não pode impedir o encaixe — a peça herda.
                return null;
            }
        }

        /// <summary>Marca o giro em cada objeto selecionado; null = tira a marcação (volta a herdar do tecido).</summary>
        public OperationResult Apply(ICorelSelection selection, ContourNester.Rotations? rotation)
        {
            if (selection.Count == 0) return OperationResult.Fail(OperationStatus.InvalidSelection, "Selecione uma ou mais peças.");
            foreach (var shape in selection.Shapes)
            {
                if (rotation == null) shape.DeleteProperties(PropertyName);
                else shape.SetProperty(PropertyName, ModeId, (int)rotation.Value);
            }

            return OperationResult.Success(rotation == null
                ? $"Giro no encaixe: {selection.Count} peça(s) voltaram a herdar do tecido."
                : $"Giro no encaixe: {selection.Count} peça(s) marcada(s) com “{NestRotations.Name(rotation.Value)}”.");
        }

        /// <summary>Alternar, igual a StandardSizeService.Toggle: se TODA a seleção já tem esta
        /// opção, o clique desliga (volta a herdar do tecido); senão, marca todos com esta opção
        /// — nunca fica "só ligar", sem jeito de desmarcar pelo botão.</summary>
        public OperationResult Toggle(ICorelSelection selection, ContourNester.Rotations rotation)
        {
            if (selection.Count == 0) return OperationResult.Fail(OperationStatus.InvalidSelection, "Selecione uma ou mais peças.");
            var allMarked = selection.Shapes.All(shape => Read(shape) == rotation);
            return Apply(selection, allMarked ? (ContourNester.Rotations?)null : rotation);
        }

        /// <summary>Para o botão de cada opção: todas as peças com esta opção (null = herdar), algumas, nenhuma.</summary>
        public StandardSizeSelectionState InspectSelection(ICorelSelection? selection, ContourNester.Rotations? rotation)
        {
            if (selection == null || selection.Count == 0) return StandardSizeSelectionState.Unavailable;
            var matching = selection.Shapes.Count(shape => Read(shape) == rotation);
            return matching == 0 ? StandardSizeSelectionState.NoneMarked
                : matching == selection.Count ? StandardSizeSelectionState.AllMarked
                : StandardSizeSelectionState.Mixed;
        }
    }
}
