using System.Collections.Generic;
using PXToolBox.Core.Naming;
using PXToolBox.Core.Nesting;
using PXToolBox.Core.Result;
using PXToolBox.Outputs.Tools;

namespace PXToolBoxDev.Nesting
{
    /// <summary>Peças da seleção e tamanho da página ativa, em mm.</summary>
    public sealed class NestingSelection
    {
        public NestingSelection(IReadOnlyList<NestItem> items, double pageWidth, double pageHeight,
            IReadOnlyList<NestPoint>? origins = null, IReadOnlyList<string>? layers = null,
            IReadOnlyDictionary<string, PieceTypeCode?>? pieceTypes = null, double outwardMarginMm = 0)
        {
            Items = items;
            PageWidth = pageWidth;
            PageHeight = pageHeight;
            Origins = origins;
            Layers = layers;
            PieceTypes = pieceTypes;
            OutwardMarginMm = outwardMarginMm;
        }

        /// <summary>Camada de cada peça, para "Separar por camada". Null = não lida (tudo num grupo só).</summary>
        public IReadOnlyList<string>? Layers { get; }

        /// <summary>Tipo de peça marcado por propriedade em cada objeto da seleção (<see cref="NestingService.ReadPieceTypes"/>),
        /// por NOME. Null = não lido (giro por tipo de peça — docs/ARCHITECTURE.md, 96 — fica indisponível).</summary>
        public IReadOnlyDictionary<string, PieceTypeCode?>? PieceTypes { get; }

        public IReadOnlyList<NestItem> Items { get; }
        public double PageWidth { get; }
        public double PageHeight { get; }

        /// <summary>Ver <see cref="NestingService.ReadOutwardMarginMm"/> — usado pela caixa (pelo contorno
        /// real, o mesmo valor vem em <see cref="ContourReading.OutwardMarginMm"/>).</summary>
        public double OutwardMarginMm { get; }

        /// <summary>Onde cada peça está agora (canto superior esquerdo da caixa, mm a partir do canto superior
        /// esquerdo da página), para "Comparar com o original". Null = não lido.</summary>
        public IReadOnlyList<NestPoint>? Origins { get; }

        /// <summary>Contornos das mesmas peças, lidos só quando o encaixe pelo contorno é pedido.</summary>
        public ContourReading? Contours { get; set; }
    }

    /// <summary>O que a janela do encaixe pede ao painel (ControlUI): ler a seleção e aplicar o
    /// resultado. A janela fica sem referências ao documento ou aos objetos.</summary>
    public interface INestingHost
    {
        /// <summary>Null (com a mensagem) sem documento ou seleção.</summary>
        NestingSelection? ReadSelection(out string message);

        /// <summary>Move/gira as peças, num passo de desfazer. Null = não rodou (o painel mostrou o motivo).</summary>
        /// <param name="items">As peças da seleção (uma por objeto), para conferir que ela não mudou.</param>
        /// <param name="sources">De qual objeto vem cada item do resultado (quantidades).</param>
        OperationResult? Apply(IReadOnlyList<NestItem> items, IReadOnlyList<int> sources, NestResult result, bool resizePage);

        /// <summary>Contornos da seleção atual. Null (com a mensagem) sem documento ou seleção.</summary>
        ContourReading? ReadContours(out string message);

        /// <summary>Aplica o encaixe pelo contorno, num passo de desfazer (confere de novo antes).</summary>
        OperationResult? ApplyContour(ContourReading reading, IReadOnlyList<int> sources, ContourNestResult result,
            double marginMm, double spacingMm, bool resizePage);

        /// <summary>Várias áreas pela caixa, num passo de desfazer.</summary>
        /// <param name="resizePage">Página = todas as áreas lado a lado.</param>
        /// <param name="drawAreas">Desenha um retângulo por área.</param>
        /// <param name="groupBlocks">Agrupa as peças de cada área (com o retângulo dela).</param>
        /// <param name="legends">Com <paramref name="groupBlocks"/>: uma legenda (nome, medidas, peças) acima de cada bloco.</param>
        OperationResult? ApplyAreas(IReadOnlyList<NestItem> items, IReadOnlyList<int> sources,
            AreaNestResult<NestResult, NestItem> result, bool resizePage, bool drawAreas, bool groupBlocks, bool legends);

        /// <summary>Várias áreas pelo contorno, num passo de desfazer (confere cada área antes).</summary>
        OperationResult? ApplyContourAreas(ContourReading reading, IReadOnlyList<int> sources,
            AreaNestResult<ContourNestResult, ContourPiece> result, double marginMm, double spacingMm, bool resizePage, bool drawAreas,
            bool groupBlocks, bool legends);

        /// <summary>Peças tampa-buraco candidatas (pedido do usuário, 2026-11-26 — reduzir desperdício),
        /// lidas do arquivo de reserva configurado em "Tecidos" — só quando o tecido está marcado como
        /// aceitando. O tecido é <paramref name="tecidoNameOverride"/> (nome do perfil carregado na
        /// janela — pedido do usuário, 2026-11-27) quando não em branco; em branco, cai pra camada do
        /// 1º objeto da seleção atual (comportamento original) — só pra essa verificação de aceite e
        /// pras mensagens; TODAS as camadas do arquivo de reserva entram como candidatas (pedido do
        /// usuário, 2026-11-30: a reserva é genérica, sem organização por tecido). Null com qualquer
        /// motivo de não aplicar aqui (tecido não aceita, sem arquivo configurado, arquivo sem
        /// nenhuma peça com caixa válida) — a mensagem explica qual; nunca é erro. Mantém a
        /// biblioteca aberta internamente até <see cref="ImportAcceptedFillerPieces"/> ou <see
        /// cref="DiscardFillerCandidates"/>.</summary>
        FillerPieceLibraryReadResult? ReadFillerCandidates(string? tecidoNameOverride, out string message);

        /// <summary>Fecha a biblioteca de peças tampa-buraco aberta por <see cref="ReadFillerCandidates"/>
        /// sem importar nada (usuário cancelou a confirmação) — sempre seguro chamar, mesmo sem nada aberto.</summary>
        void DiscardFillerCandidates();

        /// <summary>Duplica as peças tampa-buraco aceitas pra dentro do documento ativo, na mesma
        /// camada da seleção original, posicionadas conforme <paramref name="placements"/> (mesmas
        /// coordenadas de <see cref="NestPlacement"/>: mm, canto superior esquerdo da área) — e fecha
        /// a biblioteca ao final. Um só passo de desfazer. Null = não rodou (painel mostrou o motivo).</summary>
        OperationResult? ImportAcceptedFillerPieces(IReadOnlyList<FillerPiecePlacement> placements);
    }

    /// <summary>Uma peça tampa-buraco aceita e onde ela entra no encaixe combinado — mesmas
    /// coordenadas de <see cref="NestPlacement"/> (mm, canto superior esquerdo da área).</summary>
    public readonly struct FillerPiecePlacement
    {
        public FillerPiecePlacement(int candidateIndex, double xMm, double yMm, double widthMm, double heightMm, double rotationDegrees,
            string? groupName = null)
        {
            CandidateIndex = candidateIndex;
            XMm = xMm;
            YMm = yMm;
            WidthMm = widthMm;
            HeightMm = heightMm;
            RotationDegrees = rotationDegrees;
            GroupName = groupName;
        }

        /// <summary>Índice em <see cref="FillerPieceLibraryReadResult.Candidates"/>.</summary>
        public int CandidateIndex { get; }
        public double XMm { get; }
        public double YMm { get; }
        public double WidthMm { get; }
        public double HeightMm { get; }

        /// <summary>Graus a girar a peça colada (<see cref="PXToolBox.Outputs.Abstractions.ICorelShape.Rotate"/>,
        /// anti-horário) antes de reposicionar pelo centro — 0 ou 90 pela caixa; 0/90/180/270 (ou
        /// ângulo livre) pelo contorno real, pedido do usuário 2026-11-30.</summary>
        public double RotationDegrees { get; }

        /// <summary>Nome do grupo "bloco_…" (<see cref="PXToolBox.Outputs.Tools.NestingService.BlockName"/>)
        /// da folha onde esta peça entra — pedido do usuário, 2026-12-02: as peças tampa-buraco
        /// aceitas não podiam ficar soltas ao lado do bloco das peças reais daquela folha; "só um
        /// grupo com esse nome". Null = sem agrupamento por bloco neste encaixe (modo página/rolo
        /// sem várias áreas, onde as peças reais também não são agrupadas).</summary>
        public string? GroupName { get; }
    }

    /// <summary>Resultado de <see cref="INestingHost.ReadFillerCandidates"/> — só os dados (nome e caixa em
    /// mm) que <see cref="PXToolBox.Core.Nesting.FillerPieceFit"/> precisa; a forma Corel de cada candidata
    /// fica só no host, indexada na mesma ordem.</summary>
    public sealed class FillerPieceLibraryReadResult
    {
        public FillerPieceLibraryReadResult(string tecidoName, IReadOnlyList<PXToolBox.Core.Nesting.FillerPieceCandidate> candidates)
        {
            TecidoName = tecidoName;
            Candidates = candidates;
        }

        public string TecidoName { get; }

        public IReadOnlyList<PXToolBox.Core.Nesting.FillerPieceCandidate> Candidates { get; }
    }
}
