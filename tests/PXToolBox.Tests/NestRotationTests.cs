using System;
using System.Collections.Generic;
using System.Linq;
using PXToolBox.Core.Naming;
using PXToolBox.Core.Nesting;
using PXToolBox.Outputs.Abstractions;
using PXToolBox.Outputs.Tools;
using PXToolBox.Tests.Fakes;
using Xunit;
using R = PXToolBox.Core.Nesting.ContourNester.Rotations;

namespace PXToolBox.Tests
{
    /// <summary>Giro de cada peça no encaixe: precedência peça → tecido, máximo do tecido, mapa misto e a propriedade
    /// gravada na peça (docs/ARCHITECTURE.md, 88).</summary>
    public sealed class NestRotationTests
    {
        private static IReadOnlyList<IReadOnlyList<IReadOnlyList<NestPoint>>> Rect(double width, double height) =>
            new[] { new[] { new[] { new NestPoint(0, 0), new NestPoint(width, 0), new NestPoint(width, height), new NestPoint(0, height) } } };

        [Theory]
        // peça, padrão do tecido, máximo do tecido → giro usado
        [InlineData(null, R.HalfTurn, R.QuarterTurns, R.HalfTurn)]          // sem marcação: herda o padrão
        [InlineData(R.QuarterTurns, R.HalfTurn, R.QuarterTurns, R.QuarterTurns)] // manga marcada: gira 90°
        [InlineData(R.None, R.QuarterTurns, R.QuarterTurns, R.None)]          // faixa marcada: nunca gira
        [InlineData(R.QuarterTurns, R.HalfTurn, R.HalfTurn, R.HalfTurn)]      // o máximo do tecido corta a marcação
        [InlineData(null, R.QuarterTurns, R.None, R.None)]                    // e também o padrão
        [InlineData(R.FreeAngle, R.None, R.FreeAngle, R.FreeAngle)]           // ângulo livre marcado na peça, tecido sem restrição
        [InlineData(R.FreeAngle, R.None, R.QuarterTurns, R.QuarterTurns)]     // ângulo livre marcado, mas o tecido corta pra 90°
        [InlineData(null, R.FreeAngle, R.FreeAngle, R.FreeAngle)]             // sem marcação: herda o padrão (ângulo livre)
        public void Effective_PieceFirst_ThenFabric_NeverBeyondTheFabricLimit(R? piece, R fabricDefault, R fabricLimit, R expected) =>
            Assert.Equal(expected, NestRotations.Effective(piece, fabricDefault, fabricLimit));

        [Theory]
        // peça, tipo, padrão do tecido, máximo do tecido → giro usado
        [InlineData(null, R.QuarterTurns, R.None, R.QuarterTurns, R.QuarterTurns)]  // sem marcação própria: usa o tipo
        [InlineData(R.None, R.QuarterTurns, R.None, R.QuarterTurns, R.None)]        // marcação própria sempre vence o tipo
        [InlineData(null, null, R.HalfTurn, R.QuarterTurns, R.HalfTurn)]            // tipo desconhecido/sem giro: cai pro tecido
        [InlineData(null, R.FreeAngle, R.None, R.QuarterTurns, R.QuarterTurns)]     // giro do tipo também é cortado pelo máximo do tecido
        public void Effective_WithPieceType_FallsBetweenPieceAndFabric(R? piece, R? byType, R fabricDefault, R fabricLimit, R expected) =>
            Assert.Equal(expected, NestRotations.Effective(piece, byType, fabricDefault, fabricLimit));

        [Fact]
        public void Resolve_WithPieceTypeLookup_OnlyAppliesToPiecesWithoutTheirOwnMarking()
        {
            var items = new[]
            {
                new NestItem(0, "CAM1.Manga", 20, 30),               // sem marcação própria: usa o tipo (CAM1)
                new NestItem(1, "REG1.Faixa", 90, 5, R.None),         // marcação própria: tipo nunca é consultado
                new NestItem(2, "Sem.Tipo.Conhecido", 10, 10),        // tipo não reconhecido: cai pro tecido
            };
            var profile = new PieceTypeRotationProfile();
            profile.Set(PieceTypeCode.Cam1, R.QuarterTurns);
            var typeLookupCalls = new List<string>();
            Func<string, R?> byPieceType = name => { typeLookupCalls.Add(name); return profile.ForName(name); };

            var (resolved, limited) = NestRotations.Resolve(items, R.HalfTurn, R.QuarterTurns, byPieceType);

            Assert.Equal(new R?[] { R.QuarterTurns, R.None, R.HalfTurn }, resolved.Select(i => i.Rotation));
            Assert.Empty(limited); // nenhuma marcação PRÓPRIA foi cortada — giro por tipo nunca entra nessa lista
            Assert.Equal(new[] { "CAM1.Manga", "Sem.Tipo.Conhecido" }, typeLookupCalls); // nunca chamado pra "REG1.Faixa" (já tem marcação própria)
        }

        [Fact]
        public void PieceTypeRotationProfile_ForName_UsesTheSameNamingConventionAsPieceTypeRenameService()
        {
            var profile = new PieceTypeRotationProfile();
            profile.Set(PieceTypeCode.Sho1, R.HalfTurn);

            Assert.Equal(R.HalfTurn, profile.ForName("SHO1.Frente.X.MA"));
            Assert.Null(profile.ForName("SHO1")); // só 1 segmento: convenção exige tipo + resto (igual PieceTypeRenameService)
            Assert.Null(profile.ForName("Desconhecido.Resto"));
            Assert.Null(profile.ForName(null));
        }

        [Fact]
        public void PieceTypeRotationProfile_ClearRemovesTheEntry()
        {
            var profile = new PieceTypeRotationProfile();
            profile.Set(PieceTypeCode.Cal1, R.QuarterTurns);
            Assert.Equal(R.QuarterTurns, profile.For(PieceTypeCode.Cal1));

            profile.Clear(PieceTypeCode.Cal1);

            Assert.Null(profile.For(PieceTypeCode.Cal1));
            Assert.Null(profile.For(null));
        }

        [Fact]
        public void Angles_FreeAngle_Is24StepsOf15Degrees_AndIsTheMostPermissive()
        {
            Assert.Equal(Enumerable.Range(0, 24).Select(i => i * 15), NestRotations.Angles(R.FreeAngle));
            Assert.True(R.FreeAngle > R.QuarterTurns);
            Assert.Equal("ângulo livre", NestRotations.Name(R.FreeAngle));
        }

        [Fact]
        public void Resolve_FillsEveryPiece_AndNamesTheLimitedOnes()
        {
            var items = new[]
            {
                new NestItem(0, "Frente", 50, 70), new NestItem(1, "Manga", 20, 30, R.QuarterTurns), new NestItem(2, "Faixa", 90, 5, R.None),
            };

            var (resolved, limited) = NestRotations.Resolve(items, R.HalfTurn, R.HalfTurn);

            Assert.Equal(new R?[] { R.HalfTurn, R.HalfTurn, R.None }, resolved.Select(i => i.Rotation));
            Assert.Equal(new[] { "Manga" }, limited);
            Assert.Equal(items.Select(i => (i.Index, i.Name, i.Width, i.Height)), resolved.Select(i => (i.Index, i.Name, i.Width, i.Height)));
        }

        [Fact]
        public void ByBox_EachPieceUsesItsOwnRotation_InTheSameRun()
        {
            // Rolo de 100: uma peça de 120 × 20 só cabe deitada (girada 90°).
            var items = new[]
            {
                new NestItem(0, "Manga", 120, 20, R.QuarterTurns),
                new NestItem(1, "Faixa", 120, 20, R.None),
                new NestItem(2, "Gola", 120, 20),
            };

            var noTurns = RectangleNester.Nest(items, 100, null, 0, 0, allowRotation: false);
            Assert.Equal(new[] { "Manga" }, noTurns.Placements.Select(p => p.Item.Name));
            Assert.True(noTurns.Placements.Single().Rotated);
            Assert.Equal(new[] { "Faixa", "Gola" }, noTurns.Unplaced.Select(i => i.Name));

            var turns = RectangleNester.Nest(items, 100, null, 0, 0, allowRotation: true);
            Assert.Equal(new[] { "Gola", "Manga" }, turns.Placements.Select(p => p.Item.Name).OrderBy(n => n));
            Assert.Equal(new[] { "Faixa" }, turns.Unplaced.Select(i => i.Name));
        }

        [Theory]
        [InlineData(NestOrigin.TopLeft)]
        [InlineData(NestOrigin.TopRight)] // o canto espelha as peças: o giro próprio vai junto
        public void ByContour_MixedRotations_InOneMap(NestOrigin origin)
        {
            var pieces = new[]
            {
                new ContourPiece(0, "Manga", Rect(120, 20), R.QuarterTurns),
                new ContourPiece(1, "Faixa", Rect(120, 20), R.None),
                new ContourPiece(2, "Frente", Rect(40, 60), R.HalfTurn),
            };

            // Distância de 1 mm: com 0, a conferência acusa peças que só encostam (ver docs/ARCHITECTURE.md, 88).
            var result = ContourNester.Nest(pieces, 100, null, 0, 1, R.None, 5, origin: origin);

            var manga = result.Placements.Single(p => p.Piece.Name == "Manga");
            Assert.Contains(manga.Rotation, new[] { 90, 270 });
            Assert.Contains(result.Placements.Single(p => p.Piece.Name == "Frente").Rotation, new[] { 0, 180 });
            Assert.Equal(new[] { "Faixa" }, result.Unplaced.Select(p => p.Name));
            Assert.Equal(new string[0], ContourNester.Verify(result, 0, 1));
        }

        [Fact]
        public void Toggle_AllMarkedWithThisOption_TurnsOffBackToInherit()
        {
            var (selection, shapes) = Selection(2);
            var service = new NestRotationService();
            service.Apply(selection, R.QuarterTurns);

            var result = service.Toggle(selection, R.QuarterTurns);

            Assert.True(result.IsSuccess, result.Message);
            Assert.All(shapes, s => Assert.Null(NestRotationService.Read(s)));
        }

        [Fact]
        public void Toggle_NotAllMarkedWithThisOption_MarksEveryPieceWithIt()
        {
            var (selection, shapes) = Selection(2);
            var service = new NestRotationService();
            service.Apply(selection, R.HalfTurn); // uma marcação diferente — não conta como "já tem esta opção"

            var result = service.Toggle(selection, R.QuarterTurns);

            Assert.True(result.IsSuccess, result.Message);
            Assert.All(shapes, s => Assert.Equal(R.QuarterTurns, NestRotationService.Read(s)));
        }

        [Fact]
        public void Toggle_MixedSelection_MarksEveryPieceWithTheOption_RatherThanTurningOff()
        {
            var (selection, shapes) = Selection(2);
            var service = new NestRotationService();
            service.Apply(new FakeSelection { ShapesList = { shapes[0] } }, R.QuarterTurns); // só um dos dois

            var result = service.Toggle(selection, R.QuarterTurns);

            Assert.True(result.IsSuccess, result.Message);
            Assert.All(shapes, s => Assert.Equal(R.QuarterTurns, NestRotationService.Read(s)));
        }

        [Fact]
        public void Toggle_EmptySelection_ReturnsRequiredMessage() =>
            Assert.Equal(PXToolBox.Core.Result.OperationStatus.InvalidSelection, new NestRotationService().Toggle(new FakeSelection(), R.None).Status);

        [Fact]
        public void Quantities_CopyTheRotation()
        {
            var (items, _) = NestQuantities.Expand(new[] { new NestItem(0, "Manga", 20, 30, R.QuarterTurns) }, new[] { 2 });
            Assert.All(items, i => Assert.Equal(R.QuarterTurns, i.Rotation));
            var (pieces, _) = NestQuantities.Expand(new[] { new ContourPiece(0, "Manga", Rect(20, 30), R.HalfTurn) }, new[] { 2 });
            Assert.All(pieces, p => Assert.Equal(R.HalfTurn, p.Rotation));
        }

        // ---- A propriedade na peça ----

        private static (FakeSelection Selection, List<FakeShape> Shapes) Selection(int count)
        {
            var selection = new FakeSelection();
            var shapes = Enumerable.Range(0, count)
                .Select(k => new FakeShape { Name = $"P{k + 1}", Kind = ShapeKind.Group, Width = 40, Height = 20 }).ToList();
            selection.ShapesList.AddRange(shapes);
            return (selection, shapes);
        }

        [Fact]
        public void Apply_WritesThePxEntryOnly_AndInheritRemovesIt()
        {
            var (selection, shapes) = Selection(2);
            shapes[0].SetProperty(StandardSizeService.PropertyName, StandardSizeService.EnabledId, true);
            var name = shapes[0].Name;
            var service = new NestRotationService();

            Assert.True(service.Apply(selection, R.QuarterTurns).IsSuccess);
            Assert.All(shapes, s => Assert.Equal(2, s.GetProperty(NestRotationService.PropertyName, NestRotationService.ModeId)));
            Assert.Equal(R.QuarterTurns, NestRotationService.Read(shapes[1]));
            Assert.Equal(name, shapes[0].Name);
            Assert.True(shapes[0].HasProperty(StandardSizeService.PropertyName, StandardSizeService.EnabledId));

            var inherit = service.Apply(selection, null);
            Assert.Equal("Giro no encaixe: 2 peça(s) voltaram a herdar do tecido.", inherit.Message);
            Assert.All(shapes, s => Assert.False(s.HasProperty(NestRotationService.PropertyName, NestRotationService.ModeId)));
            Assert.True(shapes[0].HasProperty(StandardSizeService.PropertyName, StandardSizeService.EnabledId));
        }

        [Fact]
        public void InspectSelection_ShowsEachOptionsState()
        {
            var (selection, shapes) = Selection(2);
            var service = new NestRotationService();
            Assert.Equal(StandardSizeSelectionState.AllMarked, service.InspectSelection(selection, null));
            Assert.Equal(StandardSizeSelectionState.NoneMarked, service.InspectSelection(selection, R.HalfTurn));

            shapes[0].SetProperty(NestRotationService.PropertyName, NestRotationService.ModeId, 1);
            Assert.Equal(StandardSizeSelectionState.Mixed, service.InspectSelection(selection, R.HalfTurn));
            Assert.Equal(StandardSizeSelectionState.Mixed, service.InspectSelection(selection, null));
            Assert.Equal(StandardSizeSelectionState.Unavailable, service.InspectSelection(new FakeSelection(), null));
            Assert.Equal(PXToolBox.Core.Result.OperationStatus.InvalidSelection, service.Apply(new FakeSelection(), R.None).Status);
        }

        [Theory]
        [InlineData(7)]       // versão futura / editado à mão
        [InlineData(1.5)]
        [InlineData("90")]
        public void Read_UnknownValue_Inherits(object value)
        {
            var shape = new FakeShape();
            shape.SetProperty(NestRotationService.PropertyName, NestRotationService.ModeId, value);
            Assert.Null(NestRotationService.Read(shape));
        }

        [Fact]
        public void Read_FailingProperties_Inherits() =>
            Assert.Null(NestRotationService.Read(new FakeShape { ThrowOnPropertyAccess = true }));

        [Fact]
        public void Nesting_ReadsTheRotationOfEachPiece_BoxAndContour()
        {
            var (selection, shapes) = Selection(2);
            shapes[1].SetProperty(NestRotationService.PropertyName, NestRotationService.ModeId, (short)2); // o COM pode devolver outro inteiro
            var service = new NestingService();

            Assert.Equal(new R?[] { null, R.QuarterTurns }, service.ReadItems(selection, 1).Select(i => i.Rotation));
            Assert.Equal(new R?[] { null, R.QuarterTurns }, service.ReadContours(selection, 1).Pieces.Select(p => p.Rotation));
        }
    }
}
