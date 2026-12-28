namespace PXToolBox.Outputs.Abstractions
{
    /// <summary>Fonte de um texto artístico (Shape.Text.Story.Font/Size/Text), lida só pra conferência
    /// — ver <see cref="ICorelShape.ReadTextFont"/>. O Corel substitui uma fonte ausente em silêncio,
    /// então isto nunca prova "fonte faltando"; só diz qual fonte está REALMENTE aplicada agora.</summary>
    public readonly struct TextFontInfo
    {
        public TextFontInfo(string fontFamily, double sizePoints, string text)
        {
            FontFamily = fontFamily;
            SizePoints = sizePoints;
            Text = text;
        }

        public string FontFamily { get; }

        public double SizePoints { get; }

        /// <summary>Até 120 caracteres (mesmo limite de PageCaptureService, pra relatório — nunca o texto inteiro).</summary>
        public string Text { get; }
    }
}
