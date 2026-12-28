using Corel.Interop.VGCore;

namespace PXToolBoxDev.Corel
{
    /// <summary>Conversões entre milímetros/centímetros e a unidade de trabalho do documento
    /// (Document.Unit — a unidade das coordenadas e medidas que o Corel devolve para as formas),
    /// num lugar só. Antes eram ~20 chamadas <c>ConvertUnits(…, cdrUnit.cdrMillimeter, …)</c> repetidas
    /// no ControlUI (docs/architecture-audit.md, A3; ARCHITECTURE.md, 90). Só repassa para
    /// Application.ConvertUnits — mesma chamada, mesmos argumentos de antes.
    ///
    /// Não confundir com <see cref="CorelDocumentAdapter.ConvertFromDocumentUnit"/>, que converte
    /// DESTA MESMA unidade de origem para Rulers.HUnits (a unidade que a régua mostra) — é o que
    /// o Tamanho Padrão/Exportar imagem precisam.</summary>
    internal static class CorelUnits
    {
        /// <summary>Quanto vale 1 mm na unidade de trabalho de <paramref name="document"/>.</summary>
        public static double Millimeter(this Application app, Document document) =>
            app.ConvertUnits(1, cdrUnit.cdrMillimeter, document.Unit);

        /// <summary>Quanto vale 1 mm na unidade de trabalho do documento ativo.</summary>
        public static double Millimeter(this Application app) => app.Millimeter(app.ActiveDocument);

        /// <summary>Milímetros → unidade de trabalho do documento ativo.</summary>
        public static double FromMillimeters(this Application app, double millimeters) =>
            app.ConvertUnits(millimeters, cdrUnit.cdrMillimeter, app.ActiveDocument.Unit);

        /// <summary>Centímetros → unidade de trabalho do documento ativo.</summary>
        public static double FromCentimeters(this Application app, double centimeters) =>
            app.ConvertUnits(centimeters, cdrUnit.cdrCentimeter, app.ActiveDocument.Unit);

        /// <summary>Unidade de trabalho de <paramref name="document"/> → milímetros.</summary>
        public static double ToMillimeters(this Application app, double value, Document document) =>
            app.ConvertUnits(value, document.Unit, cdrUnit.cdrMillimeter);
    }
}
