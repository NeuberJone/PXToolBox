namespace PXToolBox.Outputs.Tools
{
    /// <summary>De onde vêm as unidades exportáveis — cada uma vira um arquivo (ImageExportService).</summary>
    public enum ImageExportSource
    {
        /// <summary>Cada objeto/grupo atualmente selecionado.</summary>
        Selection,

        /// <summary>Cada objeto/grupo selecionável da página ativa (ICorelPage.GetSelectableShapes),
        /// sem depender da seleção atual.</summary>
        ActivePage,
    }
}
