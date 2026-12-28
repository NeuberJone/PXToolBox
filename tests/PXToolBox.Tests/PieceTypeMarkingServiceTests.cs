using System.Collections.Generic;
using System.Linq;
using PXToolBox.Core.Naming;
using PXToolBox.Core.Nesting;
using PXToolBox.Outputs.Abstractions;
using PXToolBox.Outputs.Tools;
using PXToolBox.Tests.Fakes;
using Xunit;

namespace PXToolBox.Tests
{
    /// <summary>Marcação do tipo de peça por PROPRIEDADE, independente do nome (docs/ARCHITECTURE.md, 95) —
    /// mesmo molde de NestRotationService/NestRotationTests.</summary>
    public sealed class PieceTypeMarkingServiceTests
    {
        private static (FakeSelection Selection, List<FakeShape> Shapes) Selection(int count)
        {
            var selection = new FakeSelection();
            var shapes = Enumerable.Range(0, count)
                .Select(k => new FakeShape { Name = $"Qualquer.Nome.{k + 1}", Kind = ShapeKind.Group, Width = 40, Height = 20 }).ToList();
            selection.ShapesList.AddRange(shapes);
            return (selection, shapes);
        }

        [Fact]
        public void Read_IgnoresTheName_OnlyTheProperty()
        {
            var shape = new FakeShape { Name = "Sem.Nenhuma.Relacao.Com.O.Tipo" };
            var service = new PieceTypeMarkingService();
            Assert.Null(PieceTypeMarkingService.Read(shape));

            Assert.True(service.Apply(new FakeSelection { ShapesList = { shape } }, PieceTypeCode.Reg1).IsSuccess);

            Assert.Equal(PieceTypeCode.Reg1, PieceTypeMarkingService.Read(shape));
            Assert.Equal("Sem.Nenhuma.Relacao.Com.O.Tipo", shape.Name); // nunca toca no nome
        }

        [Fact]
        public void Apply_WritesThePxEntryOnly_AndNullRemovesIt()
        {
            var (selection, shapes) = Selection(2);
            shapes[0].SetProperty(StandardSizeService.PropertyName, StandardSizeService.EnabledId, true);
            var service = new PieceTypeMarkingService();

            Assert.True(service.Apply(selection, PieceTypeCode.Cam1).IsSuccess);
            Assert.All(shapes, s => Assert.Equal(PieceTypeCode.Cam1, PieceTypeMarkingService.Read(s)));
            Assert.True(shapes[0].HasProperty(StandardSizeService.PropertyName, StandardSizeService.EnabledId));

            var removed = service.Apply(selection, null);
            Assert.Equal("Tipo de peça: 2 peça(s) tiveram a marcação removida.", removed.Message);
            Assert.All(shapes, s => Assert.False(s.HasProperty(PieceTypeMarkingService.PropertyName, PieceTypeMarkingService.ModeId)));
            Assert.True(shapes[0].HasProperty(StandardSizeService.PropertyName, StandardSizeService.EnabledId));
        }

        [Fact]
        public void Toggle_AllMarkedWithThisType_RemovesTheMarking()
        {
            var (selection, shapes) = Selection(2);
            var service = new PieceTypeMarkingService();
            service.Apply(selection, PieceTypeCode.Sho1);

            var result = service.Toggle(selection, PieceTypeCode.Sho1);

            Assert.True(result.IsSuccess, result.Message);
            Assert.All(shapes, s => Assert.Null(PieceTypeMarkingService.Read(s)));
        }

        [Fact]
        public void Toggle_NotAllMarkedWithThisType_MarksEveryPieceWithIt()
        {
            var (selection, shapes) = Selection(2);
            var service = new PieceTypeMarkingService();
            service.Apply(selection, PieceTypeCode.Cal1); // um tipo diferente — não conta como "já tem este tipo"

            var result = service.Toggle(selection, PieceTypeCode.Sho1);

            Assert.True(result.IsSuccess, result.Message);
            Assert.All(shapes, s => Assert.Equal(PieceTypeCode.Sho1, PieceTypeMarkingService.Read(s)));
        }

        [Fact]
        public void Toggle_MixedSelection_MarksEveryPieceWithTheType_RatherThanRemoving()
        {
            var (selection, shapes) = Selection(2);
            var service = new PieceTypeMarkingService();
            service.Apply(new FakeSelection { ShapesList = { shapes[0] } }, PieceTypeCode.Col1); // só um dos dois

            var result = service.Toggle(selection, PieceTypeCode.Col1);

            Assert.True(result.IsSuccess, result.Message);
            Assert.All(shapes, s => Assert.Equal(PieceTypeCode.Col1, PieceTypeMarkingService.Read(s)));
        }

        [Fact]
        public void Toggle_EmptySelection_ReturnsRequiredMessage() =>
            Assert.Equal(PXToolBox.Core.Result.OperationStatus.InvalidSelection,
                new PieceTypeMarkingService().Toggle(new FakeSelection(), PieceTypeCode.Cam2).Status);

        [Fact]
        public void InspectSelection_ShowsEachTypeState()
        {
            var (selection, shapes) = Selection(2);
            var service = new PieceTypeMarkingService();
            Assert.Equal(StandardSizeSelectionState.NoneMarked, service.InspectSelection(selection, PieceTypeCode.Cam1));

            shapes[0].SetProperty(PieceTypeMarkingService.PropertyName, PieceTypeMarkingService.ModeId, PieceTypeCode.Cam1.Code);
            Assert.Equal(StandardSizeSelectionState.Mixed, service.InspectSelection(selection, PieceTypeCode.Cam1));

            shapes[1].SetProperty(PieceTypeMarkingService.PropertyName, PieceTypeMarkingService.ModeId, PieceTypeCode.Cam1.Code);
            Assert.Equal(StandardSizeSelectionState.AllMarked, service.InspectSelection(selection, PieceTypeCode.Cam1));

            Assert.Equal(StandardSizeSelectionState.Unavailable, service.InspectSelection(new FakeSelection(), PieceTypeCode.Cam1));
        }

        [Theory]
        [InlineData("cam1")] // minúsculo: PieceTypeCode.TryParse já ignora maiúsculas/minúsculas
        [InlineData("CAM1")]
        public void Read_IsCaseInsensitive(string stored)
        {
            var shape = new FakeShape();
            shape.SetProperty(PieceTypeMarkingService.PropertyName, PieceTypeMarkingService.ModeId, stored);
            Assert.Equal(PieceTypeCode.Cam1, PieceTypeMarkingService.Read(shape));
        }

        [Theory]
        [InlineData("ZZZ9")] // código desconhecido (versão futura, edição manual)
        [InlineData(7)]      // tipo errado de valor
        public void Read_UnknownValue_HasNoType(object value)
        {
            var shape = new FakeShape();
            shape.SetProperty(PieceTypeMarkingService.PropertyName, PieceTypeMarkingService.ModeId, value);
            Assert.Null(PieceTypeMarkingService.Read(shape));
        }

        [Fact]
        public void Read_FailingProperties_HasNoType() =>
            Assert.Null(PieceTypeMarkingService.Read(new FakeShape { ThrowOnPropertyAccess = true }));

        [Fact]
        public void ResolvesThroughPieceTypeRotationProfile_WithoutEverLookingAtTheName()
        {
            // Ponta a ponta com a 3ª camada de NestRotations (docs/ARCHITECTURE.md, 95): a peça tem
            // um nome qualquer, não reconhecível por PieceTypeCode — só a propriedade conta.
            var shape = new FakeShape { Name = "xyz-123 sem convenção nenhuma" };
            new PieceTypeMarkingService().Apply(new FakeSelection { ShapesList = { shape } }, PieceTypeCode.Cam2);

            var profile = new PieceTypeRotationProfile();
            profile.Set(PieceTypeCode.Cam2, ContourNester.Rotations.QuarterTurns);

            var byType = profile.For(PieceTypeMarkingService.Read(shape));

            Assert.Equal(ContourNester.Rotations.QuarterTurns, byType);
        }
    }
}
