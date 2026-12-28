using System;
using System.Collections.Generic;
using System.Linq;
using PXToolBox.Core.Nesting;
using Xunit;

namespace PXToolBox.Tests
{
    public class FillerPieceFitTests
    {
        private static List<NestItem> Items(params (double W, double H)[] sizes) =>
            sizes.Select((s, i) => new NestItem(i, $"P{i + 1}", s.W, s.H)).ToList();

        private static List<FillerPieceCandidate> Candidates(params (string Name, double W, double H)[] sizes) =>
            sizes.Select(s => new FillerPieceCandidate(s.Name, s.W, s.H)).ToList();

        private static IReadOnlyList<IReadOnlyList<IReadOnlyList<NestPoint>>> RectangleContour(double w, double h) =>
            new IReadOnlyList<IReadOnlyList<NestPoint>>[]
            {
                new IReadOnlyList<NestPoint>[]
                {
                    new[] { new NestPoint(0, 0), new NestPoint(w, 0), new NestPoint(w, h), new NestPoint(0, h) },
                },
            };

        private static List<ContourPiece> Pieces(params (double W, double H)[] sizes) =>
            sizes.Select((s, i) => new ContourPiece(i, $"P{i + 1}", RectangleContour(s.W, s.H))).ToList();

        private static List<FillerPieceCandidate> ContourCandidates(params (string Name, double W, double H)[] sizes) =>
            sizes.Select(s => new FillerPieceCandidate(s.Name, s.W, s.H, RectangleContour(s.W, s.H))).ToList();

        [Fact]
        public void NoCandidates_WithFillersEqualsBaseline_NoneUsed()
        {
            var fit = FillerPieceFit.TryFit(Items((50, 50)), new List<FillerPieceCandidate>(), 100, 100, 0, 0, false);

            Assert.Same(fit.Baseline, fit.WithFillers);
            Assert.Empty(fit.UsedCandidateIndexes);
            Assert.False(fit.AnyUsed);
            Assert.Equal(fit.UtilizationBefore, fit.UtilizationAfter);
        }

        [Fact]
        public void CandidateThatFitsInTheLeftoverSpace_IsUsed_AndImprovesUtilization()
        {
            // Página 100x100: uma peça 60x100 ocupa a esquerda, sobra uma faixa de 40x100 — cabem 2
            // cópias da peça tampa-buraco 40x40 nessa sobra (multiplicada, pedido do usuário
            // 2026-11-30); a 90x90 não cabe em lugar nenhum.
            var fit = FillerPieceFit.TryFit(Items((60, 100)), Candidates(("Retalho pequeno", 40, 40), ("Retalho grande", 90, 90)),
                100, 100, 0, 0, false);

            Assert.True(fit.AnyUsed);
            Assert.Equal(new[] { 0, 0 }, fit.UsedCandidateIndexes);
            Assert.True(fit.UtilizationAfter > fit.UtilizationBefore);
            Assert.Equal(3, fit.WithFillers.Placements.Count); // peça real + 2 cópias da tampa-buraco pequena
            Assert.DoesNotContain(fit.WithFillers.Placements, p => p.Item.Name.StartsWith("Retalho grande"));
        }

        [Fact]
        public void SameCandidate_CanBeMultipliedToFillMoreThanOneGap()
        {
            // Só uma candidata, mas cabem 2 cópias dela na sobra — nunca é obrigatório ter uma
            // candidata distinta por buraco.
            var fit = FillerPieceFit.TryFit(Items((60, 100)), Candidates(("Retalho", 40, 40)), 100, 100, 0, 0, false);

            Assert.Equal(2, fit.UsedSlotIndexes.Count);
            Assert.All(fit.UsedSlotIndexes, slot => Assert.Equal(0, fit.SlotSources[slot]));
            Assert.Equal(new[] { 0, 0 }, fit.UsedCandidateIndexes);
        }

        [Fact]
        public void UsedSlotIndexes_AreAlwaysDistinct_EvenWhenTheSameCandidateIsMultiplied()
        {
            var fit = FillerPieceFit.TryFit(Items((60, 100)), Candidates(("Retalho", 40, 40)), 100, 100, 0, 0, false);

            Assert.Equal(fit.UsedSlotIndexes.Count, fit.UsedSlotIndexes.Distinct().Count());
        }

        [Fact]
        public void NoCandidateFits_WithFillersSameUtilizationAsBaseline_NoneUsed()
        {
            var fit = FillerPieceFit.TryFit(Items((100, 100)), Candidates(("Retalho", 50, 50)), 100, 100, 0, 0, false);

            Assert.False(fit.AnyUsed);
            Assert.Empty(fit.UsedCandidateIndexes);
            Assert.Equal(fit.UtilizationBefore, fit.UtilizationAfter, 6);
        }

        [Fact]
        public void UsedCandidateIndexes_ReferBackToTheOriginalCandidateList_RegardlessOfPackingOrder()
        {
            // "Retalho A" (90x90, não cabe) vem antes de "Retalho B" (40x40, cabe) na lista de
            // candidatas — o índice usado deve continuar apontando pra "Retalho B" (índice 1).
            var fit = FillerPieceFit.TryFit(Items((60, 100)), Candidates(("Retalho A", 90, 90), ("Retalho B", 40, 40)),
                100, 100, 0, 0, false);

            Assert.Equal(new[] { 1, 1 }, fit.UsedCandidateIndexes);
            Assert.All(fit.UsedCandidateIndexes, index => Assert.Equal("Retalho B", fit.Candidates[index].Name));
        }

        // ---- TryFitGreedy ("tapa-buraco avançado", pedido do usuário, 2026-12-01: pegar a peça da
        // reserva uma de cada vez e reencaixar tudo de novo incluindo ela, só se couber) ----

        [Fact]
        public void Greedy_NoCandidates_WithFillersEqualsBaseline_NoneUsed()
        {
            var fit = FillerPieceFit.TryFitGreedy(Items((50, 50)), new List<FillerPieceCandidate>(), 100, 100, 0, 0, false);

            Assert.Same(fit.Baseline, fit.WithFillers);
            Assert.False(fit.AnyUsed);
            Assert.Equal(fit.UtilizationBefore, fit.UtilizationAfter);
        }

        [Fact]
        public void Greedy_BaselineAlreadyHasUnplacedRealItems_NeverOffersAnyCandidate()
        {
            // Itens reais que já não cabem sozinhos (área pequena demais): oferecer candidatas não
            // faria sentido (não dá pra saber quais peças reais "sobraram" de propósito).
            var fit = FillerPieceFit.TryFitGreedy(Items((200, 200)), Candidates(("Retalho", 10, 10)), 100, 100, 0, 0, false);

            Assert.Same(fit.Baseline, fit.WithFillers);
            Assert.False(fit.AnyUsed);
        }

        [Fact]
        public void Greedy_CandidateThatFitsInTheLeftoverSpace_IsUsed_AndImprovesUtilization()
        {
            var fit = FillerPieceFit.TryFitGreedy(Items((60, 100)), Candidates(("Retalho pequeno", 40, 40), ("Retalho grande", 90, 90)),
                100, 100, 0, 0, false);

            Assert.True(fit.AnyUsed);
            Assert.Equal(new[] { 0, 0 }, fit.UsedCandidateIndexes); // só a pequena cabe, multiplicada
            Assert.True(fit.UtilizationAfter > fit.UtilizationBefore);
        }

        [Fact]
        public void Greedy_SameCandidate_CanBeMultipliedToFillMoreThanOneGap()
        {
            var fit = FillerPieceFit.TryFitGreedy(Items((60, 100)), Candidates(("Retalho", 40, 40)), 100, 100, 0, 0, false);

            Assert.Equal(2, fit.UsedSlotIndexes.Count);
            Assert.All(fit.UsedSlotIndexes, slot => Assert.Equal(0, fit.SlotSources[slot]));
        }

        [Fact]
        public void Greedy_NoCandidateFits_WithFillersSameUtilizationAsBaseline_NoneUsed()
        {
            var fit = FillerPieceFit.TryFitGreedy(Items((100, 100)), Candidates(("Retalho", 50, 50)), 100, 100, 0, 0, false);

            Assert.False(fit.AnyUsed);
            Assert.Equal(fit.UtilizationBefore, fit.UtilizationAfter, 6);
        }

        [Fact]
        public void Greedy_NeverLeavesARealItemUnplaced_EvenWhenACandidateWouldOtherwiseCompeteForItsSpace()
        {
            // Candidata do mesmo tamanho da peça real (mesma disputa que levaria TryFit a misturar as
            // duas na mesma ordenação) — gulosa só aceita a candidata se as reais continuarem TODAS
            // colocadas depois do reencaixe; nunca deixa a real de fora.
            var items = Items((60, 100), (40, 40));
            var fit = FillerPieceFit.TryFitGreedy(items, Candidates(("Igual à real", 40, 40)), 100, 100, 0, 0, false);

            Assert.Equal(items.Count, fit.WithFillers.Placements.Count(p => p.Item.Index < items.Count));
            Assert.DoesNotContain(fit.WithFillers.Unplaced, u => u.Index < items.Count);
        }

        [Fact]
        public void Greedy_RealPlacementsOnly_NeverDropsARealItem()
        {
            var items = Items((60, 100), (40, 40));
            var fit = FillerPieceFit.TryFitGreedy(items, Candidates(("Retalho", 20, 20)), 100, 100, 0, 0, false);

            var realOnly = FillerPieceFit.RealPlacementsOnly(fit.WithFillers, items.Count);

            Assert.Equal(items.Count, realOnly.Placements.Count);
            Assert.Empty(realOnly.Unplaced);
        }

        [Fact]
        public void Greedy_Contour_CandidateWithoutContourShapes_IsNeverOffered()
        {
            var fit = FillerPieceFit.TryFitContourGreedy(Pieces((60, 100)), Candidates(("Sem contorno", 40, 40)),
                100, 100, 0, 0, ContourNester.Rotations.None, 5);

            Assert.False(fit.AnyUsed);
            Assert.Same(fit.Baseline, fit.WithFillers);
        }

        [Fact]
        public void Greedy_Contour_CandidateThatFitsInTheLeftoverSpace_IsUsed_AndImprovesUtilization()
        {
            var fit = FillerPieceFit.TryFitContourGreedy(Pieces((60, 100)), ContourCandidates(("Retalho pequeno", 40, 40), ("Retalho grande", 150, 150)),
                100, 100, 0, 0, ContourNester.Rotations.None, 5);

            Assert.True(fit.AnyUsed);
            Assert.All(fit.UsedCandidateIndexes, index => Assert.Equal(0, index));
            Assert.True(fit.UtilizationAfter > fit.UtilizationBefore);
        }

        [Fact]
        public void Greedy_Contour_SameCandidate_CanBeMultipliedToFillMoreThanOneGap()
        {
            var fit = FillerPieceFit.TryFitContourGreedy(Pieces((60, 100)), ContourCandidates(("Retalho", 40, 40)),
                100, 100, 0, 0, ContourNester.Rotations.None, 5);

            Assert.True(fit.UsedSlotIndexes.Count > 1);
            Assert.All(fit.UsedSlotIndexes, slot => Assert.Equal(0, fit.SlotSources[slot]));
        }

        [Fact]
        public void Greedy_Contour_NeverExceedsContourNesterMaximumItems_RegardlessOfCandidateCount()
        {
            var realPieces = Pieces(System.Linq.Enumerable.Repeat((1.0, 1.0), ContourNester.MaximumItems - 2).ToArray());
            var candidates = ContourCandidates(("A", 1, 1), ("B", 1, 1), ("C", 1, 1));

            var fit = FillerPieceFit.TryFitContourGreedy(realPieces, candidates, 1000, 1000, 0, 0, ContourNester.Rotations.None, 5);

            Assert.True(fit.SlotSources.Count <= ContourNester.MaximumItems - realPieces.Count);
        }

        [Fact]
        public void Greedy_Contour_RealPlacementsOnly_NeverDropsARealPiece()
        {
            var pieces = Pieces((60, 100));
            var fit = FillerPieceFit.TryFitContourGreedy(pieces, ContourCandidates(("Retalho", 20, 20)),
                100, 100, 0, 0, ContourNester.Rotations.None, 5);

            var realOnly = FillerPieceFit.RealPlacementsOnly(fit.WithFillers, pieces.Count);

            Assert.Equal(pieces.Count, realOnly.Placements.Count);
            Assert.Empty(realOnly.Unplaced);
        }

        // ---- TryFitGreedy com exploreOrders ("reencaixe de verdade mais exploratório", pedido do
        // usuário, 2026-12-02: "o tapa buraco avançado deveria recalcular todo o mapa" — com uma
        // ordem só, o reencaixe completo é determinístico e reproduz o mesmo mapa de TryFit; testando
        // várias ordens por tentativa (NestSearch) e ficando com a mais compacta, o resultado PODE
        // genuinamente mudar. Achado por busca aleatória (200 mil casos) — ver histórico desta classe.)

        [Fact]
        public void GreedyExplore_DefaultHasNoExploreOrders_SameResultAsBeforeTheFeatureExisted()
        {
            var items = Items((50, 50), (50, 50));
            var candidates = Candidates(("Retalho", 40, 40));

            var withoutExplore = FillerPieceFit.TryFitGreedy(items, candidates, 100, 100, 0, 0, false);
            var withEmptyExplore = FillerPieceFit.TryFitGreedy(items, candidates, 100, 100, 0, 0, false, exploreOrders: Array.Empty<NestOrder>());

            Assert.Equal(withoutExplore.UsedSlotIndexes.Count, withEmptyExplore.UsedSlotIndexes.Count);
        }

        [Fact]
        public void GreedyExplore_WithAllOrders_CanFitMoreCandidatesThanTheSingleDefaultOrder()
        {
            // Caso achado por busca aleatória: com "maior lado primeiro" (padrão), só 1 cópia da
            // candidata cabe; testando as 5 ordens a cada tentativa, 2 cabem — prova que "recalcular
            // tudo com várias ordens" pode mesmo achar um mapa diferente (não é só física impossível).
            var items = new List<NestItem>
            {
                new NestItem(0, "R0", 14, 27), new NestItem(1, "R1", 39, 29), new NestItem(2, "R2", 33, 15),
                new NestItem(3, "R3", 20, 37), new NestItem(4, "R4", 38, 11),
            };
            var candidates = Candidates(("Retalho", 20, 22));

            var single = FillerPieceFit.TryFitGreedy(items, candidates, 37, 129, 0, 0, true);
            var explore = FillerPieceFit.TryFitGreedy(items, candidates, 37, 129, 0, 0, true, exploreOrders: NestOrders.All);

            Assert.Single(single.UsedSlotIndexes);
            Assert.Equal(2, explore.UsedSlotIndexes.Count);
            Assert.Empty(FillerPieceFit.RealPlacementsOnly(explore.WithFillers, items.Count).Unplaced);
        }

        [Fact]
        public void GreedyExplore_NeverDoesWorseThanTheSingleDefaultOrder()
        {
            // Mesma ideia de Greedy_NeverLeavesARealItemUnplaced: garantia por construção, não por
            // sorte — NestSearch.Best só troca de ordem quando o NestScore da alternativa é melhor.
            var items = Items((60, 100));
            var candidates = Candidates(("Retalho pequeno", 40, 40), ("Retalho grande", 90, 90));

            var single = FillerPieceFit.TryFitGreedy(items, candidates, 100, 100, 0, 0, false);
            var explore = FillerPieceFit.TryFitGreedy(items, candidates, 100, 100, 0, 0, false, exploreOrders: NestOrders.All);

            Assert.True(explore.UsedSlotIndexes.Count >= single.UsedSlotIndexes.Count);
        }

        [Fact]
        public void GreedyExplore_Contour_WithAllOrders_NeverDoesWorseThanTheSingleDefaultOrder()
        {
            var pieces = Pieces((60, 100));
            var candidates = ContourCandidates(("Retalho pequeno", 40, 40), ("Retalho grande", 150, 150));

            var single = FillerPieceFit.TryFitContourGreedy(pieces, candidates, 100, 100, 0, 0, ContourNester.Rotations.None, 5);
            var explore = FillerPieceFit.TryFitContourGreedy(pieces, candidates, 100, 100, 0, 0, ContourNester.Rotations.None, 5,
                exploreOrders: NestOrders.All);

            Assert.True(explore.UsedSlotIndexes.Count >= single.UsedSlotIndexes.Count);
        }

        // ---- Pelo contorno real (pedido do usuário, 2026-11-30) ----

        [Fact]
        public void Contour_NoCandidates_WithFillersEqualsBaseline_NoneUsed()
        {
            var fit = FillerPieceFit.TryFitContour(Pieces((50, 50)), new List<FillerPieceCandidate>(),
                100, 100, 0, 0, ContourNester.Rotations.None, 5);

            Assert.Same(fit.Baseline, fit.WithFillers);
            Assert.False(fit.AnyUsed);
            Assert.Empty(fit.UsedSlotIndexes);
        }

        [Fact]
        public void Contour_CandidateWithoutContourShapes_IsNeverOffered()
        {
            // Candidata lida só pela caixa (ContourShapes null) — biblioteca antiga, ou contorno
            // ilegível: nunca entra no encaixe pelo contorno (fica só pra TryFit, pela caixa).
            var fit = FillerPieceFit.TryFitContour(Pieces((60, 100)), Candidates(("Sem contorno", 40, 40)),
                100, 100, 0, 0, ContourNester.Rotations.None, 5);

            Assert.False(fit.AnyUsed);
            Assert.Same(fit.Baseline, fit.WithFillers);
        }

        [Fact]
        public void Contour_CandidateThatFitsInTheLeftoverSpace_IsUsed_AndImprovesUtilization()
        {
            // "Retalho grande" (150x150) nunca cabe na página 100x100 inteira, não importa a ordem
            // de encaixe — diferente de "não cabe na sobra específica da peça real" (que dependeria
            // da ordem escolhida pelo motor pelo contorno, NestOrder.Area por padrão).
            var fit = FillerPieceFit.TryFitContour(Pieces((60, 100)), ContourCandidates(("Retalho pequeno", 40, 40), ("Retalho grande", 150, 150)),
                100, 100, 0, 0, ContourNester.Rotations.None, 5);

            Assert.True(fit.AnyUsed);
            Assert.All(fit.UsedCandidateIndexes, index => Assert.Equal(0, index)); // só a pequena cabe
            Assert.True(fit.UtilizationAfter > fit.UtilizationBefore);
        }

        [Fact]
        public void Contour_SameCandidate_CanBeMultipliedToFillMoreThanOneGap()
        {
            var fit = FillerPieceFit.TryFitContour(Pieces((60, 100)), ContourCandidates(("Retalho", 40, 40)),
                100, 100, 0, 0, ContourNester.Rotations.None, 5);

            Assert.True(fit.UsedSlotIndexes.Count > 1);
            Assert.All(fit.UsedSlotIndexes, slot => Assert.Equal(0, fit.SlotSources[slot]));
            Assert.Equal(fit.UsedSlotIndexes.Count, fit.UsedSlotIndexes.Distinct().Count());
        }

        [Fact]
        public void Contour_NeverExceedsContourNesterMaximumItems_RegardlessOfCandidateCount()
        {
            // Página minúscula com quase todo o orçamento de ContourNester.MaximumItems já usado por
            // peças reais — nunca pode estourar o limite do motor por causa das cópias oferecidas.
            var realPieces = Pieces(System.Linq.Enumerable.Repeat((1.0, 1.0), ContourNester.MaximumItems - 2).ToArray());
            var candidates = ContourCandidates(("A", 1, 1), ("B", 1, 1), ("C", 1, 1));

            var fit = FillerPieceFit.TryFitContour(realPieces, candidates, 1000, 1000, 0, 0, ContourNester.Rotations.None, 5);

            Assert.True(fit.SlotSources.Count <= ContourNester.MaximumItems - realPieces.Count);
        }

        // ---- RealPlacementsOnly (achado 2026-11-30: Apply/ApplyAreas não entendem índice de peça
        // tampa-buraco — IndexOutOfRangeException sem mensagem, fechando a janela de "Encaixar peças") ----

        [Fact]
        public void RealPlacementsOnly_Box_DropsFillerPlacements_AndFillerOnlyUnplaced()
        {
            var fit = FillerPieceFit.TryFit(Items((60, 100)), Candidates(("Retalho", 40, 40)), 100, 100, 0, 0, false);
            Assert.True(fit.AnyUsed); // pré-condição: há pelo menos 1 peça tampa-buraco encaixada

            var realOnly = FillerPieceFit.RealPlacementsOnly(fit.WithFillers, realCount: 1);

            Assert.All(realOnly.Placements, p => Assert.True(p.Item.Index < 1));
            Assert.Single(realOnly.Placements);
            Assert.All(realOnly.Unplaced, i => Assert.True(i.Index < 1));
            Assert.Equal(fit.WithFillers.AreaWidth, realOnly.AreaWidth);
            Assert.Equal(fit.WithFillers.AreaHeight, realOnly.AreaHeight);
            Assert.Equal(fit.WithFillers.UsedLength, realOnly.UsedLength);
        }

        [Fact]
        public void RealPlacementsOnly_Contour_DropsFillerPlacements_AndFillerOnlyUnplaced()
        {
            var fit = FillerPieceFit.TryFitContour(Pieces((60, 100)), ContourCandidates(("Retalho", 40, 40)),
                100, 100, 0, 0, ContourNester.Rotations.None, 5);
            Assert.True(fit.AnyUsed);

            var realOnly = FillerPieceFit.RealPlacementsOnly(fit.WithFillers, realCount: 1);

            Assert.All(realOnly.Placements, p => Assert.True(p.Piece.Index < 1));
            Assert.Single(realOnly.Placements);
            Assert.All(realOnly.Unplaced, i => Assert.True(i.Index < 1));
            Assert.Equal(fit.WithFillers.Cell, realOnly.Cell);
        }

        // ---- Reindex/RestoreOriginalItems (achado do usuário, 2026-12-01: "rolo em folhas" passa pra
        // TryFit só as peças de UMA folha, mas cada NestItem/ContourPiece mantém o índice da SELEÇÃO
        // INTEIRA — não 0..N-1 desta folha. TryFit/TryFitContour exigem índice contíguo pra separar
        // real de tampa-buraco (tudo índice >= contagem de reais vira tampa-buraco); sem reindexar, uma
        // peça real de índice alto (ex.: a folha 2 começa depois de todas as peças já postas na folha
        // 1) caía na faixa das candidatas — "está marcando uma manga longa como tapa buraco" e ela
        // sumia do encaixe de verdade, filtrada por engano em RealPlacementsOnly) ----

        [Fact]
        public void WithoutReindexing_AHighOriginalIndexRealItem_IsWronglyDroppedByRealPlacementsOnly()
        {
            // Documenta o precondition violado: NestItem.Index=55 (índice da seleção inteira), mas só
            // 1 peça real sendo passada pra TryFit (como numa folha específica do rolo em folhas).
            var highIndexItems = new List<NestItem> { new NestItem(55, "Manga longa", 60, 100) };

            var fit = FillerPieceFit.TryFit(highIndexItems, Candidates(("Capuz", 40, 40)), 100, 100, 0, 0, false);
            var realOnly = FillerPieceFit.RealPlacementsOnly(fit.WithFillers, realCount: highIndexItems.Count);

            Assert.Empty(realOnly.Placements); // a peça real sumiu — bug reproduzido
        }

        [Fact]
        public void Reindex_AndRestoreOriginalItems_KeepsTheRealItem_AndRestoresItsOriginalIndex()
        {
            var highIndexItems = new List<NestItem> { new NestItem(55, "Manga longa", 60, 100) };

            var local = FillerPieceFit.Reindex(highIndexItems);
            var fit = FillerPieceFit.TryFit(local, Candidates(("Capuz", 40, 40)), 100, 100, 0, 0, false);
            var realOnly = FillerPieceFit.RealPlacementsOnly(fit.WithFillers, realCount: local.Count);
            var restored = FillerPieceFit.RestoreOriginalItems(realOnly, highIndexItems);

            Assert.Single(restored.Placements);
            Assert.Equal("Manga longa", restored.Placements[0].Item.Name);
            Assert.Equal(55, restored.Placements[0].Item.Index); // ApplyAreas/_sources precisam do índice original
        }

        [Fact]
        public void Contour_WithoutReindexing_AHighOriginalIndexRealPiece_IsWronglyDroppedByRealPlacementsOnly()
        {
            var highIndexPieces = new List<ContourPiece> { new ContourPiece(55, "Manga longa", RectangleContour(60, 100)) };

            var fit = FillerPieceFit.TryFitContour(highIndexPieces, ContourCandidates(("Capuz", 40, 40)),
                100, 100, 0, 0, ContourNester.Rotations.None, 5);
            var realOnly = FillerPieceFit.RealPlacementsOnly(fit.WithFillers, realCount: highIndexPieces.Count);

            Assert.Empty(realOnly.Placements);
        }

        [Fact]
        public void Contour_ReindexContour_AndRestoreOriginalPieces_KeepsTheRealPiece_AndRestoresItsOriginalIndex()
        {
            var highIndexPieces = new List<ContourPiece> { new ContourPiece(55, "Manga longa", RectangleContour(60, 100)) };

            var local = FillerPieceFit.ReindexContour(highIndexPieces);
            var fit = FillerPieceFit.TryFitContour(local, ContourCandidates(("Capuz", 40, 40)),
                100, 100, 0, 0, ContourNester.Rotations.None, 5);
            var realOnly = FillerPieceFit.RealPlacementsOnly(fit.WithFillers, realCount: local.Count);
            var restored = FillerPieceFit.RestoreOriginalPieces(realOnly, highIndexPieces);

            Assert.Single(restored.Placements);
            Assert.Equal("Manga longa", restored.Placements[0].Piece.Name);
            Assert.Equal(55, restored.Placements[0].Piece.Index);
        }
    }
}
