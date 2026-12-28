using System.Collections.Generic;

namespace PXToolBox.Outputs.Tools
{
    /// <summary>O "perfil" (único, por máquina — ver PxValidatorSettingsStore no host) do PX
    /// Validator: um toggle por categoria, mais os dois dados que não têm de onde vir sozinhos
    /// hoje (nenhuma lista de fontes aprovadas ou de quantidades esperadas existe em PX Tool Box
    /// — pedido do usuário, 2026-11-29, decisão: digitados na própria janela, nunca persistidos,
    /// nunca inventando um cadastro novo pra isso).</summary>
    public sealed class PxValidatorOptions
    {
        public bool CheckMissingPiece { get; set; } = true;
        public bool CheckQuantity { get; set; } = true;
        public bool CheckNameOutsideArea { get; set; } = true;
        public bool CheckFont { get; set; } = true;
        public bool CheckEmptyPowerClip { get; set; } = true;
        public bool CheckOutsideMap { get; set; } = true;
        public bool CheckDuplicate { get; set; } = true;
        public bool CheckFabric { get; set; } = true;

        /// <summary>Famílias de fonte aprovadas (comparação sem diferenciar maiúsculas/minúsculas).
        /// Vazia = o check de fonte não reprova nada (sem lista, não há o que comparar).</summary>
        public IReadOnlyList<string> ApprovedFontFamilies { get; set; } = System.Array.Empty<string>();

        /// <summary>Quantidade esperada por <see cref="PXToolBox.Core.Naming.PieceTypeCode.Code"/>
        /// (ex.: "CAM1" → 12). Tipo sem entrada aqui nunca gera achado de quantidade/ausência —
        /// só os que o operador de fato digitou.</summary>
        public IReadOnlyDictionary<string, int> ExpectedQuantitiesByPieceType { get; set; } =
            new System.Collections.Generic.Dictionary<string, int>();

        /// <summary>Nomes de tecido já cadastrados (TecidoRegistryStore.LoadAll, via
        /// IPxValidatorHost.ReadKnownTecidoNames no host) — lista vazia = toda camada conta como
        /// "não cadastrada" (honesto: sem cadastro, não há como afirmar o contrário).</summary>
        public IReadOnlyList<string> KnownTecidoNames { get; set; } = System.Array.Empty<string>();
    }
}
