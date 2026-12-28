using System.Collections.Generic;

namespace PXToolBoxDev.Tecidos
{
    /// <summary>O que a janela de Tecidos pede ao painel (ControlUI) — só leitura, nunca muda o
    /// documento. Pedido do usuário (2026-11-26): "puxar os tecidos" em vez de digitar o nome à
    /// mão (risco de não bater com o nome exato da camada, que é a chave usada por
    /// TecidoRegistryStore.Accepts).</summary>
    public interface ITecidosHost
    {
        /// <summary>Nomes das camadas do documento ativo (sem as especiais do Corel, sem repetir),
        /// em ordem alfabética. Null (com a mensagem) sem documento aberto ou se a leitura falhar —
        /// nunca é erro, a janela só avisa.</summary>
        IReadOnlyList<string>? ReadDocumentLayerNames(out string message);
    }
}
