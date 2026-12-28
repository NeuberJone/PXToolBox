using System;
using System.Collections.Generic;
using System.Linq;

namespace PXToolBox.Core.Nesting
{
    /// <summary>
    /// Giro de cada peça no encaixe. 0° = a peça como está desenhada; 180° = de cabeça para baixo. Os giros vão do
    /// mais restrito ao mais livre e cada um contém o anterior (só 0° ⊂ 0° e 180° ⊂ 90° em 90°), então o resultado
    /// nunca fica vazio: 0° está em todos.
    /// <list type="bullet">
    /// <item>Peça: o giro marcado nela pelo painel (<see cref="NestItem.Rotation"/>, <see cref="ContourPiece.Rotation"/>);
    /// sem marcação, cai pro próximo nível.</item>
    /// <item>Tipo de peça (opcional — <see cref="PieceTypeRotationProfile"/>): giro padrão de um TIPO conhecido
    /// (ex.: toda manga gira 90°), só usado quando a peça não tem marcação própria. Este motor nunca decide COMO
    /// descobrir o tipo de uma peça (nome, propriedade futura…) — só traduz um tipo já resolvido pelo chamador num
    /// giro; ver <see cref="Resolve(System.Collections.Generic.IReadOnlyList{NestItem},ContourNester.Rotations,ContourNester.Rotations,System.Func{string,ContourNester.Rotations?})"/>.</item>
    /// <item>Tecido (o perfil do encaixe — os campos da janela): o giro padrão e o máximo que ele aceita. O máximo
    /// é restrição obrigatória: vale também para as peças marcadas (por peça ou por tipo).</item>
    /// </list>
    /// Ver docs/ARCHITECTURE.md, 88 e 95.
    /// </summary>
    public static class NestRotations
    {
        public static ContourNester.Rotations Effective(ContourNester.Rotations? piece, ContourNester.Rotations fabricDefault,
            ContourNester.Rotations fabricLimit) => Effective(piece, null, fabricDefault, fabricLimit);

        /// <summary><paramref name="byType"/> é o giro padrão do TIPO da peça (ver <see cref="PieceTypeRotationProfile"/>),
        /// null quando o tipo não é conhecido ou não tem giro configurado — só entra em jogo quando
        /// <paramref name="piece"/> também é null.</summary>
        public static ContourNester.Rotations Effective(ContourNester.Rotations? piece, ContourNester.Rotations? byType,
            ContourNester.Rotations fabricDefault, ContourNester.Rotations fabricLimit) =>
            Min(piece ?? byType ?? fabricDefault, fabricLimit);

        public static ContourNester.Rotations Min(ContourNester.Rotations a, ContourNester.Rotations b) => a <= b ? a : b;

        /// <summary>Passo de busca do giro livre (<see cref="ContourNester.Rotations.FreeAngle"/>): o motor não
        /// testa ângulo contínuo de verdade, só uma grade fina — 24 ângulos, de 15° em 15°.</summary>
        public const int FreeAngleStepDegrees = 15;

        public static int[] Angles(ContourNester.Rotations rotations) => rotations switch
        {
            ContourNester.Rotations.FreeAngle => Enumerable.Range(0, 360 / FreeAngleStepDegrees).Select(i => i * FreeAngleStepDegrees).ToArray(),
            ContourNester.Rotations.QuarterTurns => new[] { 0, 90, 180, 270 },
            ContourNester.Rotations.HalfTurn => new[] { 0, 180 },
            _ => new[] { 0 },
        };

        public static string Name(ContourNester.Rotations rotations) => rotations switch
        {
            ContourNester.Rotations.FreeAngle => "ângulo livre",
            ContourNester.Rotations.QuarterTurns => "90° em 90°",
            ContourNester.Rotations.HalfTurn => "0° e 180°",
            _ => "não girar",
        };

        /// <summary>As peças com o giro já resolvido (<see cref="NestItem.Rotation"/> sempre preenchido) e os nomes das
        /// peças marcadas que o máximo do tecido cortou (só a marcação própria — giro por tipo nunca é "a peça foi
        /// limitada", porque não foi uma escolha consciente de quem marcou). <paramref name="byPieceType"/> (opcional):
        /// pelo nome da peça, devolve o giro do tipo dela, ou null — nunca chamado quando a peça já tem marcação
        /// própria.</summary>
        public static (IReadOnlyList<NestItem> Items, IReadOnlyList<string> Limited) Resolve(IReadOnlyList<NestItem> items,
            ContourNester.Rotations fabricDefault, ContourNester.Rotations fabricLimit, Func<string, ContourNester.Rotations?>? byPieceType = null) =>
            (items.Select(i => new NestItem(i.Index, i.Name, i.Width, i.Height,
                    Effective(i.Rotation, i.Rotation == null ? byPieceType?.Invoke(i.Name) : null, fabricDefault, fabricLimit))).ToList(),
                Limited(items.Select(i => (i.Name, i.Rotation)), fabricLimit));

        public static (IReadOnlyList<ContourPiece> Pieces, IReadOnlyList<string> Limited) Resolve(IReadOnlyList<ContourPiece> pieces,
            ContourNester.Rotations fabricDefault, ContourNester.Rotations fabricLimit, Func<string, ContourNester.Rotations?>? byPieceType = null) =>
            (pieces.Select(p => new ContourPiece(p.Index, p.Name, p.Shapes,
                    Effective(p.Rotation, p.Rotation == null ? byPieceType?.Invoke(p.Name) : null, fabricDefault, fabricLimit))).ToList(),
                Limited(pieces.Select(p => (p.Name, p.Rotation)), fabricLimit));

        private static IReadOnlyList<string> Limited(IEnumerable<(string Name, ContourNester.Rotations? Rotation)> pieces,
            ContourNester.Rotations fabricLimit) =>
            pieces.Where(p => p.Rotation > fabricLimit).Select(p => p.Name).ToList();
    }
}
