using Corel.Interop.VGCore;
using PXToolBox.Core.Measurement;

namespace PXToolBoxDev.Corel
{
    /// <summary>Tradução de cdrUnit (VGCore) para DocumentUnit (PXToolBox.Core) — usada por
    /// Document.Unit (CorelDocumentAdapter), pra exibição/diagnóstico (o inspetor mostra a
    /// unidade configurada no arquivo) E, desde 2026-11-25, como a unidade de ORIGEM real de
    /// Shape.Width/Height pra conversão de Tamanho Padrão/Exportar imagem — ver
    /// <see cref="PXToolBox.Outputs.Abstractions.ICorelDocument.ConvertFromDocumentUnit"/>
    /// pro histórico completo da correção (cdrInch fixo era a suposição errada, não Document.
    /// Unit).</summary>
    internal static class CorelUnitMapping
    {
        public static DocumentUnit? Map(cdrUnit unit) => unit switch
        {
            cdrUnit.cdrMillimeter => DocumentUnit.Millimeter,
            cdrUnit.cdrCentimeter => DocumentUnit.Centimeter,
            cdrUnit.cdrMeter => DocumentUnit.Meter,
            cdrUnit.cdrInch => DocumentUnit.Inch,
            cdrUnit.cdrFoot => DocumentUnit.Foot,
            cdrUnit.cdrYard => DocumentUnit.Yard,
            _ => null
        };
    }
}
