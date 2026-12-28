using System.Linq;
using PXToolBox.Outputs.Abstractions;
using PXToolBox.Outputs.Tools;
using PXToolBox.Tests.Fakes;
using Xunit;

namespace PXToolBox.Tests
{
    public class RibanaNamingServiceTests
    {
        private readonly FakeLayer _layer = new FakeLayer { Name = "Camada 1" };

        private FakeShape Piece(double width, double height)
        {
            var piece = new FakeShape { Name = "Peça", Kind = ShapeKind.Rectangle, Width = width, Height = height, CenterX = 100, CenterY = 200, CurrentLayer = _layer };
            _layer.ShapesList.Add(piece);
            return piece;
        }

        private static FakeSelection Select(params ICorelShape[] shapes)
        {
            var selection = new FakeSelection();
            foreach (var shape in shapes) selection.ShapesList.Add(shape);
            return selection;
        }

        [Fact]
        public void NameRibana_DuplicatesPiece_CentersScaledTextWithFolderName_GroupsAndNames()
        {
            // Texto fake: Width = texto.Length * pt * 0,6; Height = pt (FakeLayer.CreateArtisticText).
            // "Camisas" (7 letras) a 100pt: 420 × 100 — a peça (50 × 30, margem 1) limita pela
            // largura: escala = 49/420 ≈ 0,11667 (bem menor que 29/100 = 0,29).
            var original = Piece(50, 30);
            var arrangement = new FakeArrangement();
            var service = new RibanaNamingService();

            var result = service.NameRibana(Select(original), arrangement, @"C:\Pedidos\Camisas\arte.cdr");

            Assert.True(result.IsSuccess, result.Message);
            Assert.False(original.IsDeleted);
            Assert.Null(original.ParentGroup); // original nunca entra no grupo.

            var group = (FakeShape)Assert.Single(arrangement.Selected);
            Assert.Equal("Camisas", group.Name);
            Assert.Equal(2, group.ShapesList.Count);

            var duplicatedPiece = group.ShapesList.OfType<FakeShape>().Single(s => s.Kind == ShapeKind.Rectangle);
            var label = group.ShapesList.OfType<FakeShape>().Single(s => s.Kind == ShapeKind.Text);
            Assert.Equal("Camisas", label.Text);
            Assert.Equal(50, duplicatedPiece.Width);
            Assert.Equal(30, duplicatedPiece.Height);

            var scale = 49.0 / 420.0;
            Assert.Equal(420 * scale, label.Width, 6);
            Assert.Equal(100 * scale, label.Height, 6);
            Assert.Equal((duplicatedPiece.CenterX, duplicatedPiece.CenterY), (label.CenterX, label.CenterY));
        }

        [Fact]
        public void NameRibana_LabelIsWhiteWithABlackOutline()
        {
            var original = Piece(50, 30);
            var arrangement = new FakeArrangement();
            var service = new RibanaNamingService();

            var result = service.NameRibana(Select(original), arrangement, @"C:\Pedidos\Camisas\arte.cdr");

            Assert.True(result.IsSuccess, result.Message);
            var group = (FakeShape)Assert.Single(arrangement.Selected);
            var label = group.ShapesList.OfType<FakeShape>().Single(s => s.Kind == ShapeKind.Text);
            Assert.Equal((255, 255, 255), label.Fill);
            Assert.NotNull(label.Outline);
            Assert.Equal((0, 0, 0), (label.Outline!.Red, label.Outline.Green, label.Outline.Blue));
        }

        [Fact]
        public void NameRibana_RefusesWithoutExactlyOnePieceSelected()
        {
            var service = new RibanaNamingService();

            Assert.False(service.NameRibana(Select(), new FakeArrangement(), @"C:\Pedidos\Camisas\arte.cdr").IsSuccess);
            Assert.False(service.NameRibana(Select(Piece(50, 30), Piece(20, 20)), new FakeArrangement(), @"C:\Pedidos\Camisas\arte.cdr").IsSuccess);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void NameRibana_RefusesWithoutASavedDocument_ChangingNothing(string? fullFileName)
        {
            var original = Piece(50, 30);
            var service = new RibanaNamingService();

            var result = service.NameRibana(Select(original), new FakeArrangement(), fullFileName);

            Assert.False(result.IsSuccess);
            Assert.Single(_layer.ShapesList); // nada duplicado (só a peça original).
        }

        [Fact]
        public void NameRibana_RefusesWhenPieceIsTooSmallForTheOneCentimeterMargin_DeletingTheDuplicate()
        {
            var original = Piece(0.5, 0.5); // menor que a margem de 1 cm nos dois lados.
            var service = new RibanaNamingService();

            var result = service.NameRibana(Select(original), new FakeArrangement(), @"C:\Pedidos\Camisas\arte.cdr");

            Assert.False(result.IsSuccess);
            Assert.Single(_layer.ShapesList); // a duplicata criada e descartada não fica no documento.
        }

        [Fact]
        public void NameRibana_ScalesOneCentimeterMarginByTheGivenConversion()
        {
            // 1 cm = 10 "unidades do documento" aqui — a peça de 100×100 fica com margem de 10.
            var original = Piece(100, 100);
            var arrangement = new FakeArrangement();
            var service = new RibanaNamingService(cm => cm * 10);

            var result = service.NameRibana(Select(original), arrangement, @"C:\Pedidos\Camisas\arte.cdr");

            Assert.True(result.IsSuccess, result.Message);
            var group = (FakeShape)Assert.Single(arrangement.Selected);
            var label = group.ShapesList.OfType<FakeShape>().Single(s => s.Kind == ShapeKind.Text);
            var scale = System.Math.Min(90.0 / 420.0, 90.0 / 100.0);
            Assert.Equal(420 * scale, label.Width, 6);
            Assert.Equal(100 * scale, label.Height, 6);
        }

        [Fact]
        public void NameRibana_UsesTheFolderNameOfTheCdrFile_NotTheFullPath()
        {
            var arrangement = new FakeArrangement();
            var service = new RibanaNamingService();

            var result = service.NameRibana(Select(Piece(50, 30)), arrangement, @"C:\Pedidos\Linha Verão 2027\arte-final.cdr");

            Assert.True(result.IsSuccess, result.Message);
            Assert.Equal("Linha Verão 2027", ((FakeShape)arrangement.Selected.Single()).Name);
        }
    }
}
