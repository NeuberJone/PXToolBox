using PXToolBox.Outputs.Tools;

namespace PXToolBoxDev.Validation
{
    /// <summary>O que a janela do PX Validator pede ao painel (ControlUI) — só leitura, nunca muda
    /// o documento (mesmo contrato de ITecidosHost).</summary>
    public interface IPxValidatorHost
    {
        /// <summary>Roda o PX Validator na página ativa do documento aberto no Corel. Null (com a
        /// mensagem) sem documento aberto ou se a leitura falhar — nunca é erro, a janela só avisa.</summary>
        PxValidatorReport? Validate(PxValidatorOptions options, out string message);

        /// <summary>Nomes de tecido já cadastrados (TecidoRegistryStore.LoadAll) — pra montar o
        /// achado "camada não cadastrada" e, no futuro, uma lista de sugestões na janela.</summary>
        System.Collections.Generic.IReadOnlyList<string> ReadKnownTecidoNames();
    }
}
