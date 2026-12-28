using System;
using System.Collections.Generic;
using PXToolBox.Core.Naming;

namespace PXToolBox.Core.Nesting
{
    /// <summary>
    /// Perfil opcional: giro padrão de giro no encaixe por TIPO DE PEÇA (<see cref="PieceTypeCode"/>) — a 3ª
    /// camada da precedência, entre a marcação própria da peça e o padrão do tecido (ver
    /// <see cref="NestRotations.Effective(ContourNester.Rotations?,ContourNester.Rotations?,ContourNester.Rotations,ContourNester.Rotations)"/>
    /// e docs/ARCHITECTURE.md, 95). Só entra em jogo quando a peça não tem marcação própria.
    ///
    /// <para>Nunca inventa um tipo: só reconhece os <see cref="PieceTypeCode"/> já existentes nesta base (Cam1,
    /// Cam2, Reg1, Col1, Cal1, Sho1) — os mesmos 6 tipos que <c>PieceTypeRenameService</c> já usa. Tipo sem giro
    /// configurado neste perfil (ou peça de tipo desconhecido) simplesmente não participa: cai pro padrão do
    /// tecido, como hoje.</para>
    ///
    /// <para><b>Este motor nunca decide COMO descobrir o tipo de uma peça</b> — só traduz um tipo já resolvido pelo
    /// chamador num giro (ver <see cref="For"/>). Hoje, a única fonte de tipo nesta base é o primeiro segmento
    /// pontuado do nome (a mesma convenção de <c>PieceTypeRenameService</c>/<c>LayerName</c>) — decisão do HOST, não
    /// deste motor; se um dia existir uma marcação de tipo independente do nome (ex.: uma propriedade gravada na
    /// peça), só o HOST muda, este perfil e <see cref="NestRotations"/> continuam iguais.</para>
    /// </summary>
    public sealed class PieceTypeRotationProfile
    {
        private readonly Dictionary<string, ContourNester.Rotations> _byCode = new Dictionary<string, ContourNester.Rotations>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Só pra inspeção/serialização — usar <see cref="Set"/>/<see cref="Clear"/> para alterar.</summary>
        public IReadOnlyDictionary<string, ContourNester.Rotations> ByCode => _byCode;

        public void Set(PieceTypeCode type, ContourNester.Rotations rotation) => _byCode[type.Code] = rotation;

        /// <summary>Volta ao padrão do tecido pra este tipo (remove a entrada).</summary>
        public void Clear(PieceTypeCode type) => _byCode.Remove(type.Code);

        /// <summary>O giro configurado para este tipo, ou null (tipo desconhecido ou sem giro configurado).</summary>
        public ContourNester.Rotations? For(PieceTypeCode? type) =>
            type != null && _byCode.TryGetValue(type.Code, out var rotation) ? rotation : (ContourNester.Rotations?)null;

        /// <summary>Atalho pra uso direto com <see cref="NestRotations.Resolve(IReadOnlyList{NestItem},ContourNester.Rotations,ContourNester.Rotations,Func{string,ContourNester.Rotations?})"/>:
        /// resolve o tipo pelo nome usando a convenção já estabelecida nesta base (ver <c>PieceTypeRenameService</c>)
        /// e devolve o giro configurado pra ele.</summary>
        public ContourNester.Rotations? ForName(string? name)
        {
            var layerName = new LayerName(name ?? string.Empty);
            return layerName.HasAtLeastSegments(2) && PieceTypeCode.TryParse(layerName.FirstSegment ?? string.Empty, out var type)
                ? For(type)
                : null;
        }
    }
}
