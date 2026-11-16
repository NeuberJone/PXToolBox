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
    /// sem marcação, herda o padrão do tecido.</item>
    /// <item>Tecido (o perfil do encaixe — os campos da janela): o giro padrão e o máximo que ele aceita. O máximo
    /// é restrição obrigatória: vale também para as peças marcadas.</item>
    /// </list>
    /// Ver docs/ARCHITECTURE.md, 88.
    /// </summary>
    public static class NestRotations
    {
        public static ContourNester.Rotations Effective(ContourNester.Rotations? piece, ContourNester.Rotations fabricDefault,
            ContourNester.Rotations fabricLimit) => Min(piece ?? fabricDefault, fabricLimit);

        public static ContourNester.Rotations Min(ContourNester.Rotations a, ContourNester.Rotations b) => a <= b ? a : b;

        public static int[] Angles(ContourNester.Rotations rotations) => rotations switch
        {
            ContourNester.Rotations.QuarterTurns => new[] { 0, 90, 180, 270 },
            ContourNester.Rotations.HalfTurn => new[] { 0, 180 },
            _ => new[] { 0 },
        };

        public static string Name(ContourNester.Rotations rotations) => rotations switch
        {
            ContourNester.Rotations.QuarterTurns => "90° em 90°",
            ContourNester.Rotations.HalfTurn => "0° e 180°",
            _ => "não girar",
        };

        /// <summary>As peças com o giro já resolvido (<see cref="NestItem.Rotation"/> sempre preenchido) e os nomes das
        /// peças marcadas que o máximo do tecido cortou.</summary>
        public static (IReadOnlyList<NestItem> Items, IReadOnlyList<string> Limited) Resolve(IReadOnlyList<NestItem> items,
            ContourNester.Rotations fabricDefault, ContourNester.Rotations fabricLimit) =>
            (items.Select(i => new NestItem(i.Index, i.Name, i.Width, i.Height, Effective(i.Rotation, fabricDefault, fabricLimit))).ToList(),
                Limited(items.Select(i => (i.Name, i.Rotation)), fabricLimit));

        public static (IReadOnlyList<ContourPiece> Pieces, IReadOnlyList<string> Limited) Resolve(IReadOnlyList<ContourPiece> pieces,
            ContourNester.Rotations fabricDefault, ContourNester.Rotations fabricLimit) =>
            (pieces.Select(p => new ContourPiece(p.Index, p.Name, p.Shapes, Effective(p.Rotation, fabricDefault, fabricLimit))).ToList(),
                Limited(pieces.Select(p => (p.Name, p.Rotation)), fabricLimit));

        private static IReadOnlyList<string> Limited(IEnumerable<(string Name, ContourNester.Rotations? Rotation)> pieces,
            ContourNester.Rotations fabricLimit) =>
            pieces.Where(p => p.Rotation > fabricLimit).Select(p => p.Name).ToList();
    }
}
