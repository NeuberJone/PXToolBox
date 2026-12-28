namespace PXToolBox.Outputs.Abstractions
{
    /// <summary>Severidade de um achado do PX Validator — não é <see
    /// cref="PXToolBox.Core.Result.OperationStatus"/> (que é sucesso/motivo de falha de UMA
    /// operação, não a triagem de VÁRIOS achados) nem o <c>Severity</c> de "Validar molde"
    /// (2 níveis, escopado só a logos de molde) — este é o do documento inteiro, 3 níveis.</summary>
    public enum FindingSeverity
    {
        /// <summary>Impede montagem/exportação segura (ex.: peça ausente, PowerClip vazio).</summary>
        Blocking,

        /// <summary>Não impede, mas merece revisão do operador.</summary>
        Warning,

        /// <summary>Só informativo.</summary>
        Info,
    }
}
