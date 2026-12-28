using System;
using System.Collections.Generic;
using System.Linq;

namespace PXToolBox.Core.Nesting
{
    /// <summary>Uma peça tampa-buraco candidata (da reserva — pedido do usuário, 2026-11-26): a caixa
    /// dela em mm, o nome (pra identificar qual peça real duplicar quando aceita) e, quando lido com
    /// sucesso pelo host, o contorno real (<see cref="ContourShapes"/> — pedido do usuário,
    /// 2026-11-30: encaixar tampa-buraco também pelo contorno, não só pela caixa). Sem Corel — quem
    /// lê a reserva de verdade é o host (<c>FillerPieceLibraryReader</c>).</summary>
    public sealed class FillerPieceCandidate
    {
        public FillerPieceCandidate(string name, double width, double height,
            IReadOnlyList<IReadOnlyList<IReadOnlyList<NestPoint>>>? contourShapes = null)
        {
            Name = name;
            Width = width;
            Height = height;
            ContourShapes = contourShapes;
        }

        public string Name { get; }
        public double Width { get; }
        public double Height { get; }

        /// <summary>Mesma estrutura de <see cref="ContourPiece.Shapes"/>, em mm — null = contorno não
        /// lido (biblioteca antiga, ou peça sem contorno legível): essa candidata fica disponível só
        /// pra <see cref="FillerPieceFit.TryFit"/> (pela caixa), nunca pra <see
        /// cref="FillerPieceFit.TryFitContour"/>.</summary>
        public IReadOnlyList<IReadOnlyList<IReadOnlyList<NestPoint>>>? ContourShapes { get; }
    }

    /// <summary>O que a janela de confirmação (<c>FillerPiecesConfirmationWindow</c>) precisa — igual
    /// pela caixa (<see cref="FillerFitResult"/>) e pelo contorno (<see cref="ContourFillerFitResult"/>):
    /// os dois motores de encaixe têm tipos de resultado/posição próprios demais pra valer a pena
    /// unificar além disso (ver <see cref="RectangleNester"/>/<see cref="ContourNester"/>).</summary>
    public interface IFillerFitSummary
    {
        IReadOnlyList<FillerPieceCandidate> Candidates { get; }
        IReadOnlyList<int> SlotSources { get; }
        IReadOnlyList<int> UsedSlotIndexes { get; }
        bool AnyUsed { get; }
        double UtilizationBefore { get; }
        double UtilizationAfter { get; }
    }

    /// <summary>Resultado de tentar encaixar peças tampa-buraco candidatas junto com as peças reais:
    /// o encaixe só com as reais (<see cref="Baseline"/>, igual ao de hoje) e o encaixe com as
    /// candidatas somadas (<see cref="WithFillers"/>) — mesmo cálculo (<see cref="RectangleNester"/>),
    /// sem nenhuma peça fixada: aceitar o resultado com tampa-buraco pode reposicionar as peças
    /// reais também (é um encaixe novo, não um "preenche só os buracos daquele" — o aproveitamento
    /// comparado é o que importa).</summary>
    public sealed class FillerFitResult : IFillerFitSummary
    {
        internal FillerFitResult(NestResult baseline, NestResult withFillers,
            IReadOnlyList<FillerPieceCandidate> candidates, IReadOnlyList<int> slotSources, IReadOnlyList<int> usedSlotIndexes)
        {
            Baseline = baseline;
            WithFillers = withFillers;
            Candidates = candidates;
            SlotSources = slotSources;
            UsedSlotIndexes = usedSlotIndexes;
        }

        public NestResult Baseline { get; }
        public NestResult WithFillers { get; }

        /// <summary>As mesmas candidatas recebidas, na mesma ordem (não só as usadas).</summary>
        public IReadOnlyList<FillerPieceCandidate> Candidates { get; }

        /// <summary>De qual <see cref="Candidates"/> cada "slot" oferecido ao encaixe veio — pedido do
        /// usuário (2026-11-30): cada candidata pode entrar mais de uma vez (<see
        /// cref="FillerPieceFit.MaxCopiesPerCandidate"/> cópias), pra preencher mais de um buraco com a
        /// mesma peça. <c>SlotSources[slot]</c> é o índice em <see cref="Candidates"/>; <see
        /// cref="UsedSlotIndexes"/> e as posições de <see cref="WithFillers"/> com
        /// <c>Item.Index &gt;= </c> contagem de peças reais usam esse índice de slot, nunca o de
        /// candidata direto (vários slots podem apontar pra mesma candidata).</summary>
        public IReadOnlyList<int> SlotSources { get; }

        /// <summary>Slots (índices em <see cref="SlotSources"/>, não em <see cref="Candidates"/>) que
        /// couberam no encaixe combinado — as outras cópias oferecidas foram pra "Unplaced" de <see
        /// cref="WithFillers"/> junto com peças reais que eventualmente não couberam.</summary>
        public IReadOnlyList<int> UsedSlotIndexes { get; }

        /// <summary>Índices em <see cref="Candidates"/> das peças tampa-buraco usadas — repete o índice
        /// quando a mesma candidata foi multiplicada (uma entrada por cópia usada, não por candidata
        /// distinta).</summary>
        public IReadOnlyList<int> UsedCandidateIndexes => UsedSlotIndexes.Select(slot => SlotSources[slot]).ToList();

        public bool AnyUsed => UsedSlotIndexes.Count > 0;

        public double UtilizationBefore => Baseline.Utilization;

        public double UtilizationAfter => WithFillers.Utilization;
    }

    /// <summary>Tenta melhorar o aproveitamento de um encaixe retangular já calculado, somando peças
    /// tampa-buraco candidatas (mesmo tecido da montagem — quem filtra isso é o chamador) — reusa
    /// <see cref="RectangleNester.Nest"/> sem mudar nada nele: cada candidata entra como vários
    /// <see cref="NestItem"/> iguais (cópias — pedido do usuário, 2026-11-30: a mesma peça pode ser
    /// usada mais de uma vez pra preencher mais de um buraco, nunca é obrigatório usar todas as
    /// candidatas distintas), com Index continuando depois do último item real; no resultado qualquer
    /// posição cujo Item.Index cair nessa faixa é de uma peça tampa-buraco (ver <see
    /// cref="FillerFitResult.SlotSources"/> pra saber de qual candidata).</summary>
    public static class FillerPieceFit
    {
        /// <summary>Quantas cópias de CADA candidata são oferecidas ao encaixe — um teto, não uma meta:
        /// o encaixe só usa as cópias que realmente couberem (ver <see
        /// cref="FillerFitResult.UsedSlotIndexes"/>). Alto bastante pra preencher várias sobras com a
        /// mesma peça, baixo bastante pra não pesar o encaixe com itens que nunca vão caber.</summary>
        public const int MaxCopiesPerCandidate = 20;

        public static FillerFitResult TryFit(IReadOnlyList<NestItem> items, IReadOnlyList<FillerPieceCandidate> candidates,
            double areaWidth, double? areaHeight, double margin, double spacing, bool allowRotation,
            NestOrder order = NestOrder.LongestSide, NestOrigin origin = NestOrigin.TopLeft)
        {
            var baseline = RectangleNester.Nest(items, areaWidth, areaHeight, margin, spacing, allowRotation, order, origin);
            if (candidates.Count == 0)
                return new FillerFitResult(baseline, baseline, candidates, Array.Empty<int>(), Array.Empty<int>());

            var slotSources = new List<int>();
            foreach (var candidateIndex in Enumerable.Range(0, candidates.Count))
                slotSources.AddRange(Enumerable.Repeat(candidateIndex, MaxCopiesPerCandidate));

            var combinedItems = items
                .Concat(slotSources.Select((candidateIndex, slot) =>
                {
                    var candidate = candidates[candidateIndex];
                    var copy = slotSources.Take(slot + 1).Count(c => c == candidateIndex);
                    var name = copy == 1 ? candidate.Name : $"{candidate.Name} ({copy})";
                    return new NestItem(items.Count + slot, name, candidate.Width, candidate.Height);
                }))
                .ToList();
            var withFillers = RectangleNester.Nest(combinedItems, areaWidth, areaHeight, margin, spacing, allowRotation, order, origin);

            var usedSlots = withFillers.Placements
                .Where(p => p.Item.Index >= items.Count)
                .Select(p => p.Item.Index - items.Count)
                .OrderBy(slot => slot)
                .ToList();

            return new FillerFitResult(baseline, withFillers, candidates, slotSources, usedSlots);
        }

        /// <summary>Quanto tempo <see cref="TryFitGreedy"/>/<see cref="TryFitContourGreedy"/> podem
        /// gastar reencaixando com TODAS as ordens de <paramref name="exploreOrders"/> numa única
        /// tentativa (cópia), quando nenhum limite é passado explicitamente.</summary>
        public static readonly TimeSpan DefaultExploreLimit = TimeSpan.FromSeconds(3);

        /// <summary>Como <see cref="TryFit"/>, mas GULOSO — "tapa-buraco avançado" (pedido do
        /// usuário, 2026-12-01: pegar a peça da reserva, uma de cada vez, e reencaixar tudo de novo
        /// incluindo ela, só se couber). Testa candidata por candidata, cópia por cópia: pega 1 cópia,
        /// soma às peças reais + candidatas já aceitas nesta chamada, e reencaixa TUDO do zero (mesmo
        /// <see cref="RectangleNester.Nest"/>); só aceita essa cópia se NADA ficar de fora — senão
        /// descarta e passa pra próxima candidata (nunca tenta mais cópias da mesma: teriam o mesmo
        /// tamanho e falhariam do mesmo jeito). Mais lento que <see cref="TryFit"/> (um encaixe
        /// completo por cópia testada, contra um encaixe só com todas de uma vez), mas garante por
        /// construção que nenhuma peça real fica sem lugar nesse processo.
        ///
        /// <paramref name="exploreOrders"/> (pedido do usuário, 2026-12-02: "quero um reencaixe de
        /// verdade mais exploratório" — com uma ordem só, <see cref="order"/>, o reencaixe completo
        /// não muda a posição relativa das peças reais entre si, nem onde a tampa-buraco cai, em
        /// relação a <see cref="TryFit"/>: qualquer empacotamento guloso-por-tamanho determinístico
        /// reproduz o mesmo mapa, só preenchendo as mesmas sobras — "recalcular tudo" sozinho não
        /// muda isso matematicamente). Com mais de uma ordem (ex.: <see cref="NestOrders.All"/>), CADA
        /// tentativa reencaixa com TODAS elas (<see cref="NestSearch.Best"/>, até <paramref
        /// name="exploreLimit"/>/<see cref="DefaultExploreLimit"/>) e fica com a que cabe tudo E
        /// aproveita mais compacto (<see cref="NestScore"/>: menos comprimento usado) — ESSA pode
        /// achar um mapa genuinamente diferente (ordem melhor pra aquele conjunto específico de peças
        /// reais + tampa-buraco aceitas até ali), mais lento ainda (até <see cref="NestOrders.All"/>
        /// encaixes completos por cópia testada, em vez de 1) e sem garantia de melhorar o resultado.
        /// Null/1 ordem só (padrão) = comportamento de antes, sem custo extra.</summary>
        public static FillerFitResult TryFitGreedy(IReadOnlyList<NestItem> items, IReadOnlyList<FillerPieceCandidate> candidates,
            double areaWidth, double? areaHeight, double margin, double spacing, bool allowRotation,
            NestOrder order = NestOrder.LongestSide, NestOrigin origin = NestOrigin.TopLeft,
            IReadOnlyList<NestOrder>? exploreOrders = null, TimeSpan? exploreLimit = null)
        {
            var orders = exploreOrders != null && exploreOrders.Count > 0 ? exploreOrders : new[] { order };
            var limit = exploreLimit ?? DefaultExploreLimit;

            var baseline = RectangleNester.Nest(items, areaWidth, areaHeight, margin, spacing, allowRotation, order, origin);
            if (candidates.Count == 0 || baseline.Unplaced.Count > 0)
                return new FillerFitResult(baseline, baseline, candidates, Array.Empty<int>(), Array.Empty<int>());

            var currentItems = items.ToList();
            var current = baseline;
            var slotSources = new List<int>();
            var nextIndex = items.Count;

            for (var candidateIndex = 0; candidateIndex < candidates.Count; candidateIndex++)
            {
                var candidate = candidates[candidateIndex];
                for (var copy = 1; copy <= MaxCopiesPerCandidate; copy++)
                {
                    var name = copy == 1 ? candidate.Name : $"{candidate.Name} ({copy})";
                    var trialItems = new List<NestItem>(currentItems) { new NestItem(nextIndex, name, candidate.Width, candidate.Height) };
                    var trial = orders.Count == 1
                        ? RectangleNester.Nest(trialItems, areaWidth, areaHeight, margin, spacing, allowRotation, orders[0], origin)
                        : NestSearch.Best(orders, (ord, _) => RectangleNester.Nest(trialItems, areaWidth, areaHeight, margin, spacing, allowRotation, ord, origin),
                            NestScore.Of, limit).Result;
                    if (trial.Unplaced.Count > 0) break;
                    currentItems = trialItems;
                    current = trial;
                    slotSources.Add(candidateIndex);
                    nextIndex++;
                }
            }

            var usedSlots = Enumerable.Range(0, slotSources.Count).ToList();
            return new FillerFitResult(baseline, current, candidates, slotSources, usedSlots);
        }

        /// <summary>Igual <see cref="TryFitGreedy"/>, mas pelo contorno real (<see
        /// cref="ContourNester"/>) — só usa candidatas com <see
        /// cref="FillerPieceCandidate.ContourShapes"/> lido (igual <see cref="TryFitContour"/>) e
        /// nunca deixa o total de peças passar de <see cref="ContourNester.MaximumItems"/> (para de
        /// testar candidatas, sem lançar, se o limite for alcançado). <paramref name="exploreOrders"/>/
        /// <paramref name="exploreLimit"/>: ver <see cref="TryFitGreedy"/>.</summary>
        public static ContourFillerFitResult TryFitContourGreedy(IReadOnlyList<ContourPiece> pieces, IReadOnlyList<FillerPieceCandidate> candidates,
            double areaWidth, double? areaHeight, double margin, double spacing, ContourNester.Rotations rotations, double cell,
            NestOrder order = NestOrder.Area, NestOrigin origin = NestOrigin.TopLeft,
            IReadOnlyList<NestOrder>? exploreOrders = null, TimeSpan? exploreLimit = null)
        {
            var orders = exploreOrders != null && exploreOrders.Count > 0 ? exploreOrders : new[] { order };
            var limit = exploreLimit ?? DefaultExploreLimit;

            var baseline = ContourNester.Nest(pieces, areaWidth, areaHeight, margin, spacing, rotations, cell, order, origin: origin);
            var usableCandidateIndexes = Enumerable.Range(0, candidates.Count).Where(i => candidates[i].ContourShapes != null).ToList();
            if (usableCandidateIndexes.Count == 0 || baseline.Unplaced.Count > 0)
                return new ContourFillerFitResult(baseline, baseline, candidates, Array.Empty<int>(), Array.Empty<int>());

            var currentPieces = pieces.ToList();
            var current = baseline;
            var slotSources = new List<int>();
            var nextIndex = pieces.Count;
            var stop = false;

            foreach (var candidateIndex in usableCandidateIndexes)
            {
                if (stop) break;
                var candidate = candidates[candidateIndex];
                for (var copy = 1; copy <= MaxCopiesPerCandidate; copy++)
                {
                    if (currentPieces.Count >= ContourNester.MaximumItems) { stop = true; break; }
                    var name = copy == 1 ? candidate.Name : $"{candidate.Name} ({copy})";
                    var trialPieces = new List<ContourPiece>(currentPieces) { new ContourPiece(nextIndex, name, candidate.ContourShapes!) };
                    var trial = orders.Count == 1
                        ? ContourNester.Nest(trialPieces, areaWidth, areaHeight, margin, spacing, rotations, cell, orders[0], origin: origin)
                        : NestSearch.Best(orders, (ord, _) => ContourNester.Nest(trialPieces, areaWidth, areaHeight, margin, spacing, rotations, cell, ord, origin: origin),
                            NestScore.Of, limit).Result;
                    if (trial.Unplaced.Count > 0) break;
                    currentPieces = trialPieces;
                    current = trial;
                    slotSources.Add(candidateIndex);
                    nextIndex++;
                }
            }

            var usedSlots = Enumerable.Range(0, slotSources.Count).ToList();
            return new ContourFillerFitResult(baseline, current, candidates, slotSources, usedSlots);
        }

        /// <summary>Igual <see cref="TryFit"/>, mas pelo contorno real (<see cref="ContourNester"/>) —
        /// pedido do usuário, 2026-11-30: "preciso que isso funcione com o encaixe pelo contorno
        /// real". Só usa candidatas com <see cref="FillerPieceCandidate.ContourShapes"/> lido; as
        /// demais nunca são oferecidas aqui (não é erro — ficam só pra <see cref="TryFit"/>). O número
        /// de cópias por candidata é reduzido, se preciso, pra nunca estourar <see
        /// cref="ContourNester.MaximumItems"/> (nunca lança por causa disso).</summary>
        public static ContourFillerFitResult TryFitContour(IReadOnlyList<ContourPiece> pieces, IReadOnlyList<FillerPieceCandidate> candidates,
            double areaWidth, double? areaHeight, double margin, double spacing, ContourNester.Rotations rotations, double cell,
            NestOrder order = NestOrder.Area, NestOrigin origin = NestOrigin.TopLeft)
        {
            var baseline = ContourNester.Nest(pieces, areaWidth, areaHeight, margin, spacing, rotations, cell, order, origin: origin);

            var usableCandidateIndexes = Enumerable.Range(0, candidates.Count).Where(i => candidates[i].ContourShapes != null).ToList();
            var budget = ContourNester.MaximumItems - pieces.Count;
            var copiesPerCandidate = usableCandidateIndexes.Count == 0 || budget <= 0
                ? 0
                : Math.Min(MaxCopiesPerCandidate, budget / usableCandidateIndexes.Count);
            if (copiesPerCandidate == 0)
                return new ContourFillerFitResult(baseline, baseline, candidates, Array.Empty<int>(), Array.Empty<int>());

            var slotSources = new List<int>();
            foreach (var candidateIndex in usableCandidateIndexes)
                slotSources.AddRange(Enumerable.Repeat(candidateIndex, copiesPerCandidate));

            var combinedPieces = pieces
                .Concat(slotSources.Select((candidateIndex, slot) =>
                {
                    var candidate = candidates[candidateIndex];
                    var copy = slotSources.Take(slot + 1).Count(c => c == candidateIndex);
                    var name = copy == 1 ? candidate.Name : $"{candidate.Name} ({copy})";
                    return new ContourPiece(pieces.Count + slot, name, candidate.ContourShapes!);
                }))
                .ToList();
            var withFillers = ContourNester.Nest(combinedPieces, areaWidth, areaHeight, margin, spacing, rotations, cell, order, origin: origin);

            var usedSlots = withFillers.Placements
                .Where(p => p.Piece.Index >= pieces.Count)
                .Select(p => p.Piece.Index - pieces.Count)
                .OrderBy(slot => slot)
                .ToList();

            return new ContourFillerFitResult(baseline, withFillers, candidates, slotSources, usedSlots);
        }

        /// <summary>Só as posições REAIS de <paramref name="result"/> (<c>Item.Index &lt;</c>
        /// <paramref name="realCount"/>) — achado 2026-11-30: peças tampa-buraco NUNCA podem ir pra
        /// Apply/ApplyAreas (os índices delas não existem na lista "sources" de peças reais daquele
        /// encaixe — dava <c>IndexOutOfRangeException</c>, sem nenhuma mensagem, fechando a janela).
        /// Use isto pra reposicionar as peças reais; as tampa-buraco entram à parte, por <see
        /// cref="System.object"/> — ver <c>INestingHost.ImportAcceptedFillerPieces</c> no host.</summary>
        public static NestResult RealPlacementsOnly(NestResult result, int realCount) =>
            new NestResult(result.AreaWidth, result.AreaHeight, result.UsedLength,
                result.Placements.Where(p => p.Item.Index < realCount).ToList(),
                result.Unplaced.Where(i => i.Index < realCount).ToList());

        /// <summary>Igual <see cref="RealPlacementsOnly(NestResult, int)"/>, pelo contorno real.</summary>
        public static ContourNestResult RealPlacementsOnly(ContourNestResult result, int realCount) =>
            new ContourNestResult(result.AreaWidth, result.AreaHeight, result.UsedLength, result.Cell,
                result.Placements.Where(p => p.Piece.Index < realCount).ToList(),
                result.Unplaced.Where(i => i.Index < realCount).ToList(), result.OccupiedArea);

        /// <summary>Pré-requisito de <see cref="TryFit"/>/<see cref="TryFitContour"/>, nunca documentado
        /// antes: <paramref name="items"/> precisa ter <see cref="NestItem.Index"/> contíguo 0..N-1,
        /// porque tudo que entra como tampa-buraco ganha <c>Index</c> a partir de <c>items.Count</c> —
        /// uma peça real com índice JÁ maior que isso (ex.: as peças de uma folha específica do "rolo
        /// em folhas", que guardam o índice da SELEÇÃO INTEIRA, não da folha) cai sem querer na faixa
        /// reservada às candidatas. Achado do usuário, 2026-12-01: "está marcando uma manga longa como
        /// tapa buraco" (e ela some de <see cref="RealPlacementsOnly(NestResult, int)"/>, porque o
        /// filtro a classificava como tampa-buraco) — use <see cref="Reindex"/> ANTES de <see
        /// cref="TryFit"/>/<see cref="TryFitContour"/> sempre que <paramref name="items"/> for um
        /// SUBCONJUNTO de uma lista maior, e <see cref="RestoreOriginalItems"/> depois de <see
        /// cref="RealPlacementsOnly(NestResult, int)"/> pra devolver o índice original (o único que
        /// <c>NestingService.ApplyAreas</c>/<c>_sources</c> entendem).</summary>
        public static IReadOnlyList<NestItem> Reindex(IReadOnlyList<NestItem> items) =>
            items.Select((it, i) => new NestItem(i, it.Name, it.Width, it.Height, it.Rotation)).ToList();

        /// <summary>Troca o <see cref="NestItem"/> local (índice 0..N-1, de <see cref="Reindex"/>) de
        /// cada posição/peça não colocada por <paramref name="originalItems"/>[índice] — sempre depois
        /// de <see cref="RealPlacementsOnly(NestResult, int)"/>, nunca antes (teria índice de
        /// tampa-buraco fora do tamanho de <paramref name="originalItems"/>). Ver <see cref="Reindex"/>
        /// pro porquê.</summary>
        public static NestResult RestoreOriginalItems(NestResult result, IReadOnlyList<NestItem> originalItems) =>
            new NestResult(result.AreaWidth, result.AreaHeight, result.UsedLength,
                result.Placements.Select(p => new NestPlacement(originalItems[p.Item.Index], p.X, p.Y, p.Rotated)).ToList(),
                result.Unplaced.Select(i => originalItems[i.Index]).ToList());

        /// <summary>Igual <see cref="Reindex"/>, pelo contorno real.</summary>
        public static IReadOnlyList<ContourPiece> ReindexContour(IReadOnlyList<ContourPiece> pieces) =>
            pieces.Select((p, i) => new ContourPiece(i, p.Name, p.Shapes, p.Rotation)).ToList();

        /// <summary>Igual <see cref="RestoreOriginalItems"/>, pelo contorno real.</summary>
        public static ContourNestResult RestoreOriginalPieces(ContourNestResult result, IReadOnlyList<ContourPiece> originalPieces) =>
            new ContourNestResult(result.AreaWidth, result.AreaHeight, result.UsedLength, result.Cell,
                result.Placements.Select(p => new ContourPlacement(originalPieces[p.Piece.Index], p.Rotation, p.X, p.Y, p.Width, p.Height, p.Shapes)).ToList(),
                result.Unplaced.Select(i => originalPieces[i.Index]).ToList(), result.OccupiedArea);
    }

    /// <summary>Resultado de <see cref="FillerPieceFit.TryFitContour"/> — mesma forma de <see
    /// cref="FillerFitResult"/>, só que sobre <see cref="ContourNestResult"/> (ver <see
    /// cref="IFillerFitSummary"/> pro porquê de não unificar os dois num tipo genérico só).</summary>
    public sealed class ContourFillerFitResult : IFillerFitSummary
    {
        internal ContourFillerFitResult(ContourNestResult baseline, ContourNestResult withFillers,
            IReadOnlyList<FillerPieceCandidate> candidates, IReadOnlyList<int> slotSources, IReadOnlyList<int> usedSlotIndexes)
        {
            Baseline = baseline;
            WithFillers = withFillers;
            Candidates = candidates;
            SlotSources = slotSources;
            UsedSlotIndexes = usedSlotIndexes;
        }

        public ContourNestResult Baseline { get; }
        public ContourNestResult WithFillers { get; }
        public IReadOnlyList<FillerPieceCandidate> Candidates { get; }
        public IReadOnlyList<int> SlotSources { get; }
        public IReadOnlyList<int> UsedSlotIndexes { get; }
        public IReadOnlyList<int> UsedCandidateIndexes => UsedSlotIndexes.Select(slot => SlotSources[slot]).ToList();
        public bool AnyUsed => UsedSlotIndexes.Count > 0;
        public double UtilizationBefore => Baseline.Utilization;
        public double UtilizationAfter => WithFillers.Utilization;
    }
}
