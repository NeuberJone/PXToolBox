using System;
using System.Collections.Generic;
using PXToolBox.Outputs.Abstractions;
using PXToolBox.Outputs.Tools;
using PXToolBox.Tests.Fakes;
using Xunit;

namespace PXToolBox.Tests
{
    public class PxValidatorServiceTests
    {
        private readonly FakePage _page = new FakePage { Width = 1000, Height = 1000 };
        private readonly FakeLayer _layer = new FakeLayer { Name = "Oxford" };

        public PxValidatorServiceTests()
        {
            _page.LayersList.Add(_layer);
        }

        private static FakeShape Piece(string name, double x, double y, double w, double h) =>
            new FakeShape { Name = name, Kind = ShapeKind.Group, CenterX = x, CenterY = y, Width = w, Height = h };

        /// <summary>Opções com "Oxford" (o nome da camada de teste) já cadastrado como tecido conhecido
        /// — assim cada teste foca só na categoria que está testando, sem o achado de "tecido não
        /// cadastrado" aparecendo em todo teste. <paramref name="configure"/> ajusta o resto.</summary>
        private PxValidatorReport Validate(Action<PxValidatorOptions>? configure = null)
        {
            var options = new PxValidatorOptions { KnownTecidoNames = new[] { "Oxford" } };
            configure?.Invoke(options);
            return new PxValidatorService().Validate(_page, options);
        }

        [Fact]
        public void EmptyPage_HasNoFindings_AndSummarySaysSo()
        {
            var report = Validate();

            Assert.Empty(report.Findings);
            Assert.Equal("Nenhum objeto na página ativa.", report.Summary);
        }

        [Fact]
        public void CleanDocument_InsideThePage_HasNoFindings()
        {
            _layer.AddShape(Piece("Frente", 500, 500, 100, 100));

            var report = Validate();

            Assert.Empty(report.Findings);
            Assert.Equal(1, report.ShapeCount);
        }

        // ---- Peças/tamanhos ausentes e quantidade divergente ----

        [Fact]
        public void ExpectedPieceType_NeverFound_IsBlocking()
        {
            var report = Validate(o => o.ExpectedQuantitiesByPieceType = new Dictionary<string, int> { ["CAM1"] = 2 });

            var finding = Assert.Single(report.Findings);
            Assert.Equal(FindingSeverity.Blocking, finding.Severity);
            Assert.Equal(PxValidatorCategory.MissingPiece, finding.Category);
        }

        [Fact]
        public void ExpectedPieceType_FoundFewerThanExpected_IsWarning_NotBlocking()
        {
            var piece = Piece("Frente", 500, 500, 100, 100);
            piece.SetProperty(PieceTypeMarkingService.PropertyName, PieceTypeMarkingService.ModeId, "CAM1");
            _layer.AddShape(piece);

            var report = Validate(o => o.ExpectedQuantitiesByPieceType = new Dictionary<string, int> { ["CAM1"] = 2 });

            var finding = Assert.Single(report.Findings);
            Assert.Equal(FindingSeverity.Warning, finding.Severity);
            Assert.Equal(PxValidatorCategory.Quantity, finding.Category);
        }

        [Fact]
        public void ExpectedPieceType_FoundExactly_HasNoFinding()
        {
            for (var i = 0; i < 2; i++)
            {
                var piece = Piece($"Frente {i}", 100 + i * 200, 500, 100, 100);
                piece.SetProperty(PieceTypeMarkingService.PropertyName, PieceTypeMarkingService.ModeId, "CAM1");
                _layer.AddShape(piece);
            }

            var report = Validate(o => o.ExpectedQuantitiesByPieceType = new Dictionary<string, int> { ["CAM1"] = 2 });

            Assert.Empty(report.Findings);
        }

        [Fact]
        public void MissingPieceCheckDisabled_DemotesToQuantityWarning_WhenQuantityCheckStillOn()
        {
            var report = Validate(o =>
            {
                o.CheckMissingPiece = false;
                o.ExpectedQuantitiesByPieceType = new Dictionary<string, int> { ["CAM1"] = 2 };
            });

            var finding = Assert.Single(report.Findings);
            Assert.Equal(FindingSeverity.Warning, finding.Severity);
            Assert.Equal(PxValidatorCategory.Quantity, finding.Category);
        }

        [Fact]
        public void MissingPieceAndQuantityChecksBothDisabled_NeverFlags_EvenWithNoneFound()
        {
            var report = Validate(o =>
            {
                o.CheckMissingPiece = false;
                o.CheckQuantity = false;
                o.ExpectedQuantitiesByPieceType = new Dictionary<string, int> { ["CAM1"] = 2 };
            });

            Assert.Empty(report.Findings);
        }

        // ---- Nomes/números fora da área ----

        [Fact]
        public void TextOutsideItsParentGroup_IsBlocking()
        {
            var piece = Piece("Frente", 500, 500, 100, 100);
            var name = new FakeShape { Name = "NO1", Kind = ShapeKind.Text, IsArtisticText = true, CenterX = 900, CenterY = 900, Width = 10, Height = 10, ParentGroup = piece };
            piece.ShapesList.Add(name);
            _layer.AddShape(piece);

            var report = Validate();

            var finding = Assert.Single(report.Findings);
            Assert.Equal(FindingSeverity.Blocking, finding.Severity);
            Assert.Equal(PxValidatorCategory.NameOutsideArea, finding.Category);
            Assert.Same(name, finding.Shape);
        }

        [Fact]
        public void TextInsideItsParentGroup_HasNoFinding()
        {
            var piece = Piece("Frente", 500, 500, 100, 100);
            var name = new FakeShape { Name = "NO1", Kind = ShapeKind.Text, IsArtisticText = true, CenterX = 505, CenterY = 505, Width = 10, Height = 10, ParentGroup = piece };
            piece.ShapesList.Add(name);
            _layer.AddShape(piece);

            var report = Validate();

            Assert.Empty(report.Findings);
        }

        // ---- Fontes ----

        [Fact]
        public void FontNotInApprovedList_IsWarning()
        {
            var text = new FakeShape { Name = "NO1", Kind = ShapeKind.Text, IsArtisticText = true, Text = "ACME", FontFamily = "Comic Sans MS", Width = 10, Height = 10 };
            _layer.AddShape(text);

            var report = Validate(o => o.ApprovedFontFamilies = new[] { "Arial" });

            var finding = Assert.Single(report.Findings);
            Assert.Equal(FindingSeverity.Warning, finding.Severity);
            Assert.Equal(PxValidatorCategory.Font, finding.Category);
        }

        [Fact]
        public void FontInApprovedList_HasNoFinding()
        {
            var text = new FakeShape { Name = "NO1", Kind = ShapeKind.Text, IsArtisticText = true, Text = "ACME", FontFamily = "Arial", Width = 10, Height = 10 };
            _layer.AddShape(text);

            var report = Validate(o => o.ApprovedFontFamilies = new[] { "arial" }); // sem diferenciar maiúsculas/minúsculas.

            Assert.Empty(report.Findings);
        }

        [Fact]
        public void NoApprovedFontsConfigured_NeverFlagsAnyFont()
        {
            var text = new FakeShape { Name = "NO1", Kind = ShapeKind.Text, IsArtisticText = true, Text = "ACME", FontFamily = "Comic Sans MS", Width = 10, Height = 10 };
            _layer.AddShape(text);

            var report = Validate(); // ApprovedFontFamilies vazia por padrão.

            Assert.Empty(report.Findings);
        }

        // ---- PowerClips vazios ----

        [Fact]
        public void EmptyPowerClip_IsBlocking()
        {
            var container = new FakeShape { Name = "Janela", Kind = ShapeKind.PowerClip, Width = 100, Height = 100, HasPowerClipContents = true };
            _layer.AddShape(container);

            var report = Validate();

            var finding = Assert.Single(report.Findings);
            Assert.Equal(FindingSeverity.Blocking, finding.Severity);
            Assert.Equal(PxValidatorCategory.EmptyPowerClip, finding.Category);
        }

        [Fact]
        public void PowerClipWithContents_HasNoFinding()
        {
            var container = new FakeShape { Name = "Janela", Kind = ShapeKind.PowerClip, Width = 100, Height = 100, HasPowerClipContents = true };
            container.PowerClipShapesList.Add(new FakeShape { Name = "Arte", Kind = ShapeKind.Bitmap, Width = 100, Height = 100 });
            _layer.AddShape(container);

            var report = Validate();

            Assert.Empty(report.Findings);
        }

        // ---- Elementos fora do mapa ----

        [Fact]
        public void ShapeEntirelyOutsidePage_IsWarning()
        {
            _layer.AddShape(Piece("Sobra", 5000, 5000, 100, 100));

            var report = Validate();

            var finding = Assert.Single(report.Findings);
            Assert.Equal(FindingSeverity.Warning, finding.Severity);
            Assert.Equal(PxValidatorCategory.OutsideMap, finding.Category);
        }

        [Fact]
        public void ShapePartiallyOverlappingPage_HasNoFinding()
        {
            _layer.AddShape(Piece("Borda", 990, 500, 100, 100)); // ultrapassa a borda direita, mas ainda sobrepõe.

            var report = Validate();

            Assert.Empty(report.Findings);
        }

        // ---- Duplicatas ----

        [Fact]
        public void TwoPiecesSameTypeSimilarSizeAndOverlapping_IsWarning()
        {
            var a = Piece("Frente", 500, 500, 100, 100);
            var b = Piece("Frente", 505, 500, 100, 100); // praticamente no mesmo lugar — cópia colada por engano.
            a.SetProperty(PieceTypeMarkingService.PropertyName, PieceTypeMarkingService.ModeId, "CAM1");
            b.SetProperty(PieceTypeMarkingService.PropertyName, PieceTypeMarkingService.ModeId, "CAM1");
            _layer.AddShape(a);
            _layer.AddShape(b);

            var report = Validate();

            var finding = Assert.Single(report.Findings);
            Assert.Equal(FindingSeverity.Warning, finding.Severity);
            Assert.Equal(PxValidatorCategory.Duplicate, finding.Category);
        }

        [Fact]
        public void TwoPiecesSameTypeAndSize_FarApart_HasNoDuplicateFinding()
        {
            // Encaixe normal: várias cópias legítimas da mesma peça, espalhadas pela camada —
            // nunca deve ser tratado como duplicata só por serem do mesmo tipo/tamanho.
            var a = Piece("Frente", 100, 500, 100, 100);
            var b = Piece("Frente", 700, 500, 100, 100);
            a.SetProperty(PieceTypeMarkingService.PropertyName, PieceTypeMarkingService.ModeId, "CAM1");
            b.SetProperty(PieceTypeMarkingService.PropertyName, PieceTypeMarkingService.ModeId, "CAM1");
            _layer.AddShape(a);
            _layer.AddShape(b);

            var report = Validate();

            Assert.Empty(report.Findings);
        }

        [Fact]
        public void TwoPiecesDifferentSize_SameType_SameSpot_HasNoDuplicateFinding()
        {
            var a = Piece("Frente G", 500, 500, 100, 100);
            var b = Piece("Frente P", 500, 500, 60, 60);
            a.SetProperty(PieceTypeMarkingService.PropertyName, PieceTypeMarkingService.ModeId, "CAM1");
            b.SetProperty(PieceTypeMarkingService.PropertyName, PieceTypeMarkingService.ModeId, "CAM1");
            _layer.AddShape(a);
            _layer.AddShape(b);

            var report = Validate();

            Assert.Empty(report.Findings);
        }

        [Fact]
        public void TwoOverlappingPieces_DifferentLayers_HasNoDuplicateFinding()
        {
            var otherLayer = new FakeLayer { Name = "Dry fit" };
            _page.LayersList.Add(otherLayer);

            var a = Piece("Frente", 500, 500, 100, 100);
            var b = Piece("Frente", 500, 500, 100, 100);
            a.SetProperty(PieceTypeMarkingService.PropertyName, PieceTypeMarkingService.ModeId, "CAM1");
            b.SetProperty(PieceTypeMarkingService.PropertyName, PieceTypeMarkingService.ModeId, "CAM1");
            _layer.AddShape(a);
            otherLayer.AddShape(b);

            var report = Validate(o => o.KnownTecidoNames = new[] { "Oxford", "Dry fit" });

            Assert.Empty(report.Findings);
        }

        // ---- Tecido incompatível ----

        [Fact]
        public void LayerNotInKnownTecidoNames_IsWarning()
        {
            _layer.AddShape(Piece("Frente", 500, 500, 100, 100));

            var report = Validate(o => o.KnownTecidoNames = Array.Empty<string>());

            var finding = Assert.Single(report.Findings);
            Assert.Equal(FindingSeverity.Warning, finding.Severity);
            Assert.Equal(PxValidatorCategory.Fabric, finding.Category);
            Assert.Null(finding.Shape);
        }

        [Fact]
        public void LayerInKnownTecidoNames_HasNoFinding()
        {
            _layer.AddShape(Piece("Frente", 500, 500, 100, 100));

            var report = Validate(o => o.KnownTecidoNames = new[] { "oxford" }); // sem diferenciar maiúsculas/minúsculas.

            Assert.Empty(report.Findings);
        }

        [Fact]
        public void FabricCheckDisabled_NeverFlagsUnknownLayer()
        {
            _layer.AddShape(Piece("Frente", 500, 500, 100, 100));

            var report = Validate(o =>
            {
                o.CheckFabric = false;
                o.KnownTecidoNames = Array.Empty<string>();
            });

            Assert.Empty(report.Findings);
        }

        // ---- Resiliência e ordenação ----

        [Fact]
        public void ShapeThatThrowsOnPropertyAccess_IsStillWalked_SinceOnlyNameAndChildrenAreRead()
        {
            var broken = new FakeShape { Name = "Quebrada", ThrowOnPropertyAccess = true };
            _layer.AddShape(broken);
            _layer.AddShape(Piece("Frente", 500, 500, 100, 100));

            var report = Validate();

            // O percurso só lê Name/Shapes/PowerClipShapes (nunca Properties) — "Quebrada" não lança
            // aqui, então entra normalmente, e "Frente" continua sendo lido do mesmo jeito.
            Assert.Equal(2, report.ShapeCount);
        }

        [Fact]
        public void BlockingFindings_AreOrderedBeforeWarnings()
        {
            _layer.AddShape(Piece("Frente", 500, 500, 100, 100)); // "Oxford" cadastrado -> sem achado de tecido.

            var report = Validate(o =>
            {
                o.ExpectedQuantitiesByPieceType = new Dictionary<string, int> { ["CAM1"] = 1 }; // ninguém marcado -> Bloqueante.
                o.KnownTecidoNames = Array.Empty<string>(); // força também um Aviso de tecido, pra conferir a ordem.
            });

            Assert.Equal(2, report.Findings.Count);
            Assert.Equal(FindingSeverity.Blocking, report.Findings[0].Severity);
            Assert.Equal(FindingSeverity.Warning, report.Findings[1].Severity);
        }

        [Fact]
        public void Shapes_AndPowerClipShapes_AreNeverConflated()
        {
            var container = new FakeShape { Name = "Janela", Kind = ShapeKind.PowerClip, Width = 100, Height = 100, HasPowerClipContents = true };
            var child = new FakeShape { Name = "Filho normal", Kind = ShapeKind.Curve, Width = 10, Height = 10 };
            container.ShapesList.Add(child); // filho de GRUPO, não conteúdo de PowerClip.
            _layer.AddShape(container);

            var report = Validate();

            // HasPowerClipContents=true mas PowerClipShapes vazio -> ainda conta como PowerClip vazio,
            // mesmo tendo um filho em Shapes (coleção diferente de PowerClipShapes).
            var finding = Assert.Single(report.Findings);
            Assert.Equal(PxValidatorCategory.EmptyPowerClip, finding.Category);
            Assert.Equal(2, report.ShapeCount); // container + child, ambos percorridos.
        }
    }
}
