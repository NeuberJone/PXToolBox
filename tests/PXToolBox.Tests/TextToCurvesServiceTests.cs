using PXToolBox.Core.Result;
using PXToolBox.Outputs.Abstractions;
using PXToolBox.Outputs.Tools;
using PXToolBox.Tests.Fakes;
using Xunit;

namespace PXToolBox.Tests
{
    public class TextToCurvesServiceTests
    {
        private readonly TextToCurvesService _service = new TextToCurvesService();
        private readonly FakeLayer _layer = new FakeLayer { Name = "CAM1.Frente.MA" };

        private FakeShape Text(string name, string text = "NO") =>
            _layer.AddShape(new FakeShape { Name = name, Kind = ShapeKind.Text, IsArtisticText = true, Text = text });

        private static FakeSelection Select(params ICorelShape[] shapes)
        {
            var selection = new FakeSelection();
            selection.ShapesList.AddRange(shapes);
            return selection;
        }

        [Fact]
        public void SingleText_IsConvertedToCurve()
        {
            var text = Text("NO");
            text.SetProperty("KEEP_DESIGN_SIZE", 0, true);

            var result = _service.ConvertSelection(Select(text));

            Assert.True(result.IsSuccess, result.Message);
            Assert.Equal(ShapeKind.Curve, text.Kind);
            Assert.Equal("NO", text.Name);
            Assert.Equal(true, text.GetProperty("KEEP_DESIGN_SIZE", 0));
            Assert.Contains("1 texto(s) convertido(s)", result.Message);
        }

        [Fact]
        public void TextInsideGroup_IsConvertedInPlace_GroupUnchanged()
        {
            var group = _layer.AddShape(new FakeShape { Name = "-G", Kind = ShapeKind.Group });
            var text = new FakeShape { Name = "NO", Kind = ShapeKind.Text, IsArtisticText = true, ParentGroup = group, CurrentLayer = _layer };
            var curve = new FakeShape { Name = "Frente", Kind = ShapeKind.Curve, ParentGroup = group, CurrentLayer = _layer };
            group.ShapesList.Add(text);
            group.ShapesList.Add(curve);

            var result = _service.ConvertSelection(Select(group));

            Assert.True(result.IsSuccess, result.Message);
            Assert.Equal(ShapeKind.Curve, text.Kind);
            Assert.False(group.IsDeleted);
            Assert.Equal(new ICorelShape[] { text, curve }, group.ShapesList);
            Assert.Equal(new ICorelShape[] { group }, Select(group).Shapes); // seleção não precisa trocar
        }

        [Fact]
        public void TextInsidePowerClip_IsConvertedInPlace()
        {
            var container = _layer.AddShape(new FakeShape { Name = "Container", Kind = ShapeKind.Rectangle, HasPowerClipContents = true });
            var text = new FakeShape { Name = "NU", Kind = ShapeKind.Text, IsArtisticText = true };
            container.PowerClipShapesList.Add(text);

            var result = _service.ConvertSelection(Select(container));

            Assert.True(result.IsSuccess, result.Message);
            Assert.Equal(ShapeKind.Curve, text.Kind);
            Assert.Equal(ShapeKind.Rectangle, container.Kind); // o contêiner nunca é convertido
        }

        [Fact]
        public void TextInsideGroupInsidePowerClip_IsFound()
        {
            var container = _layer.AddShape(new FakeShape { Name = "Container", Kind = ShapeKind.Rectangle, HasPowerClipContents = true });
            var group = new FakeShape { Name = "-G", Kind = ShapeKind.Group };
            var text = new FakeShape { Name = "AP", Kind = ShapeKind.Text, IsArtisticText = true, ParentGroup = group };
            group.ShapesList.Add(text);
            container.PowerClipShapesList.Add(group);

            var result = _service.ConvertSelection(Select(container));

            Assert.True(result.IsSuccess, result.Message);
            Assert.Equal(ShapeKind.Curve, text.Kind);
        }

        [Fact]
        public void TextAsPowerClipContainerItself_IsAlsoConverted()
        {
            // Um texto pode ser usado como moldura de PowerClip (Shape.PowerClip != null num Shape de texto).
            var textContainer = _layer.AddShape(new FakeShape { Name = "TAG", Kind = ShapeKind.Text, IsArtisticText = true, HasPowerClipContents = true });
            var innerCurve = new FakeShape { Name = "Arte", Kind = ShapeKind.Curve };
            textContainer.PowerClipShapesList.Add(innerCurve);

            var result = _service.ConvertSelection(Select(textContainer));

            Assert.True(result.IsSuccess, result.Message);
            Assert.Equal(ShapeKind.Curve, textContainer.Kind);
            Assert.Equal(ShapeKind.Curve, innerCurve.Kind); // já era curva, não conta como convertido
            Assert.Contains("1 texto(s) convertido(s)", result.Message);
        }

        [Fact]
        public void NonTextShapes_AreIgnored_NeverCountedAsFailure()
        {
            var curve = Text("ignorada"); // substitui depois
            curve.Kind = ShapeKind.Curve;

            var result = _service.ConvertSelection(Select(curve));

            Assert.Equal(OperationStatus.InvalidSelection, result.Status);
            Assert.Contains("Nenhum texto encontrado", result.Message);
        }

        [Fact]
        public void MixedSelection_ConvertsOnlyTheText()
        {
            var text = Text("NO");
            var curve = new FakeShape { Name = "Molde", Kind = ShapeKind.Curve, CurrentLayer = _layer };
            _layer.ShapesList.Add(curve);

            var result = _service.ConvertSelection(Select(text, curve));

            Assert.True(result.IsSuccess, result.Message);
            Assert.Equal(ShapeKind.Curve, text.Kind);
            Assert.Equal(ShapeKind.Curve, curve.Kind);
            Assert.Contains("1 texto(s) convertido(s)", result.Message);
        }

        [Fact]
        public void ConvertToCurvesThatDoesNothing_IsReportedAsFailure_ObjectUntouched()
        {
            var text = Text("NO");
            text.ConvertToCurvesDoesNothing = true;

            var result = _service.ConvertSelection(Select(text));

            Assert.Equal(OperationStatus.ExecutionFailed, result.Status);
            Assert.Equal(ShapeKind.Text, text.Kind);
            Assert.Contains("não converteu", result.Message);
        }

        [Fact]
        public void ConvertToCurvesThatDropsProperties_RestoresThem()
        {
            var text = Text("NO");
            text.SetProperty("KEEP_DESIGN_SIZE", 0, true);
            text.ConvertToCurvesDropsProperties = true;

            var result = _service.ConvertSelection(Select(text));

            Assert.True(result.IsSuccess, result.Message);
            Assert.Equal(true, text.GetProperty("KEEP_DESIGN_SIZE", 0));
        }

        [Fact]
        public void EmptySelection_Fails()
        {
            Assert.Equal(OperationStatus.InvalidSelection, _service.ConvertSelection(new FakeSelection()).Status);
        }

        [Fact]
        public void PartialFailureAmongSeveralTexts_StillReportsTheSuccessfulOnes()
        {
            var ok = Text("NO");
            var broken = Text("NU");
            broken.ConvertToCurvesDoesNothing = true;

            var result = _service.ConvertSelection(Select(ok, broken));

            Assert.Equal(OperationStatus.ExecutionFailed, result.Status);
            Assert.Equal(ShapeKind.Curve, ok.Kind);
            Assert.Equal(ShapeKind.Text, broken.Kind);
            Assert.Contains("1 texto(s) convertido(s)", result.Message);
            Assert.Contains("1 falhou", result.Message);
        }
    }
}
