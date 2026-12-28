using PXToolBox.Core.Result;
using PXToolBox.Outputs.Tools;

namespace PXToolBoxDev.ImageExport
{
    /// <summary>O que a janela de "Exportar imagem em alta resolução" pede ao painel (ControlUI): contar
    /// as unidades exportáveis (para a prévia) e exportar de fato. A janela nunca referencia o documento
    /// ou os objetos do Corel diretamente — mesmo padrão de ISliceHost/INestingHost.</summary>
    public interface IImageExportHost
    {
        /// <summary>Quantas unidades (objetos/grupos) a fonte escolhida tem agora, e a mensagem para a
        /// janela mostrar — "0 e uma mensagem" quando não há documento/seleção/objetos.</summary>
        (int Count, string Message) CountUnits(ImageExportSource source);

        /// <summary>Exporta cada unidade da fonte escolhida num arquivo, num único passo de desfazer.
        /// Null = não rodou (sem Corel/documento; o painel já mostrou o motivo no status).</summary>
        OperationResult? Export(ImageExportSource source, ImageExportOptions options, string outputFolder);

        /// <summary>Nome da pasta onde o documento ativo está salvo (só para a prévia da etapa de
        /// revisão — pedido do usuário, 2026-11-27: o nome do arquivo em branco usa essa pasta, nunca
        /// a pasta de saída da exportação). Null sem Corel/documento ou documento ainda não salvo.</summary>
        string? DocumentFolderName();
    }
}
