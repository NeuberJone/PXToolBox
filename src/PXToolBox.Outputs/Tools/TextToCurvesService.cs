using System.Collections.Generic;
using PXToolBox.Core.Result;
using PXToolBox.Outputs.Abstractions;

namespace PXToolBox.Outputs.Tools
{
    /// <summary>
    /// Converte todo texto da seleção em curvas — descendo em grupos e PowerClips (mesma
    /// descida recursiva de <see cref="CodeToggleService.ExpandNoAndNuCodesRecursively"/>; um
    /// shape pode ser grupo e contêiner de PowerClip ao mesmo tempo, as duas coleções são
    /// verificadas sempre, nunca mutuamente exclusivas). Pedido do usuário (2026-12-07): preparar
    /// a arte para saída (laser, impressão) sem depender da fonte instalada na máquina de destino.
    ///
    /// Shape.ConvertToCurves muda o MESMO objeto no lugar (nunca cria substituto, nunca move na
    /// pilha nem tira do grupo/PowerClip) — por isso, ao contrário de
    /// <see cref="RotationResetService"/>, não precisa de cópia de segurança nem reconstrução de
    /// grupo: se a conversão falhar ou não fizer nada, o texto original simplesmente continua
    /// como estava.
    ///
    /// Objetos que não são texto na seleção são ignorados silenciosamente (o botão opera sobre
    /// "o que estiver selecionado", convertendo só o texto que achar dentro).
    /// </summary>
    public sealed class TextToCurvesService
    {
        public OperationResult ConvertSelection(ICorelSelection selection)
        {
            if (selection.Count == 0)
            {
                return OperationResult.Fail(OperationStatus.InvalidSelection, "Selecione um ou mais objetos.");
            }

            var tally = new Tally();
            Walk(selection.Shapes, tally);

            if (tally.Changed == 0 && tally.Failed == 0)
            {
                return OperationResult.Fail(OperationStatus.InvalidSelection,
                    "Nenhum texto encontrado na seleção (incluindo dentro de grupos e PowerClips).");
            }

            var message = Describe(tally);
            return tally.Failed > 0
                ? OperationResult.Fail(OperationStatus.ExecutionFailed, message)
                : OperationResult.Success(message);
        }

        private static string Describe(Tally tally)
        {
            var parts = new List<string>();
            if (tally.Changed > 0) parts.Add($"{tally.Changed} texto(s) convertido(s) em curva");
            if (tally.Failed > 0) parts.Add($"{tally.Failed} falhou(aram): {string.Join("; ", tally.Failures)}");
            return string.Join("; ", parts) + ".";
        }

        private static void Walk(IReadOnlyList<ICorelShape> shapes, Tally tally)
        {
            foreach (var shape in shapes)
            {
                if (shape.Kind == ShapeKind.Group)
                {
                    Walk(shape.Shapes, tally);
                }

                if (shape.HasPowerClipContents)
                {
                    Walk(shape.PowerClipShapes, tally);
                }

                if (shape.Kind == ShapeKind.Text)
                {
                    ConvertOne(shape, tally);
                }
            }
        }

        /// <summary>Preserva nome e Properties do texto original (Corel pode descartá-las ao
        /// converter — mesmo relato já tratado em <see cref="RotationResetService"/> para
        /// retângulo/elipse). Nunca sobrescreve o que a conversão já tiver preenchido.</summary>
        private static void ConvertOne(ICorelShape shape, Tally tally)
        {
            var name = shape.Name;
            var properties = shape.ReadAllProperties();

            try
            {
                shape.ConvertToCurves();
            }
            catch (System.Exception ex)
            {
                tally.Failures.Add($"\"{name}\": falha ao converter em curva ({ex.Message})");
                tally.Failed++;
                return;
            }

            if (shape.Kind != ShapeKind.Curve)
            {
                // ConvertToCurves pode não fazer nada sem lançar — nunca confiar só na chamada
                // (mesmo relato de campo já tratado em RotationResetService.ConvertAndReset).
                tally.Failures.Add($"\"{name}\": o Corel não converteu o texto em curva");
                tally.Failed++;
                return;
            }

            if (name.Length > 0 && shape.Name != name) shape.Name = name;
            foreach (var entry in properties)
            {
                if (entry.Value != null && !shape.HasProperty(entry.Name, entry.Id))
                {
                    shape.SetProperty(entry.Name, entry.Id, entry.Value);
                }
            }

            tally.Changed++;
        }

        private sealed class Tally
        {
            public int Changed;
            public int Failed;
            public List<string> Failures { get; } = new List<string>();
        }
    }
}
