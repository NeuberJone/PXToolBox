using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using PXToolBox.Core.Nesting;
using PXToolBox.Outputs.Tools;

namespace PXToolBoxDev.Nesting
{
    /// <summary>"Tentar peças tampa-buraco" (pedido do usuário, 2026-11-26 — reduzir desperdício): só
    /// disponível no modo página/rolo — pela caixa (<see cref="_plainNestInputs"/>) ou pelo contorno
    /// real (<see cref="_contourNestInputs"/> — pedido do usuário, 2026-11-30) — ou no rolo em folhas
    /// do mesmo tecido, pela caixa (<see cref="_sheetsNestInputs"/>) ou pelo contorno (<see
    /// cref="_contourSheetsNestInputs"/> — pedido do usuário, 2026-11-30: cada folha tenta preencher
    /// as próprias sobras, independente das outras). Reusa o mesmo <see cref="FillerPieceFit"/>
    /// (COM-free, testado) para decidir se alguma peça candidata melhora o aproveitamento, pede
    /// confirmação (<see cref="FillerPiecesConfirmationWindow"/>) e, aceita, reaplica as peças reais
    /// na posição do encaixe combinado (reusa <see cref="INestingHost.Apply"/>/<see
    /// cref="INestingHost.ApplyContour"/>/<see cref="INestingHost.ApplyAreas"/>/<see
    /// cref="INestingHost.ApplyContourAreas"/>, já existentes) antes de importar as peças aceitas.</summary>
    public partial class NestingWindow
    {
        /// <summary>Ler a reserva ativa/abre o arquivo dela no Corel, que pode trazer a janela do
        /// Corel pra frente da desta (achado do usuário, 2026-11-30) — Activate() sozinho nem
        /// sempre basta nesta hospedagem (mesma causa de <c>FillerPiecesConfirmationWindow</c>).
        /// Chame logo depois de qualquer leitura de candidatas bem-sucedida.</summary>
        private void BringToFront()
        {
            _keyboardRouter.ReassertFocus();
            Activate();
            Topmost = true;
            Topmost = false;
            Activate();
        }

        private void OnTryFillerPieces(object sender, RoutedEventArgs e) => OnTryFillerPieces(advanced: false);

        /// <summary>"Tapa-buraco avançado…" (pedido do usuário, 2026-12-01: pegar a peça da reserva,
        /// uma de cada vez, e reencaixar tudo de novo incluindo ela só se couber): mesmos pontos de
        /// entrada de <see cref="OnTryFillerPieces"/>, só que pedindo o encaixe GULOSO (<see
        /// cref="FillerPieceFit.TryFitGreedy"/>/<see cref="FillerPieceFit.TryFitContourGreedy"/>) —
        /// ver o comentário desses métodos pro porquê de ser mais lento.</summary>
        private void OnTryAdvancedFillerPieces(object sender, RoutedEventArgs e) => OnTryFillerPieces(advanced: true);

        private void OnTryFillerPieces(bool advanced)
        {
            try
            {
                if (_host == null)
                {
                    MessageText.Text = "Peças tampa-buraco: calcule o encaixe primeiro.";
                    return;
                }

                if (_contourNestInputs != null) { TryFillerPiecesContour(_contourNestInputs.Value, advanced); return; }
                if (_plainNestInputs != null) { TryFillerPiecesBox(_plainNestInputs.Value, advanced); return; }
                if (_contourSheetsNestInputs != null) { TryFillerPiecesContourSheets(_contourSheetsNestInputs.Value, advanced); return; }
                if (_sheetsNestInputs != null) { TryFillerPiecesSheets(_sheetsNestInputs.Value, advanced); return; }

                MessageText.Text = "Peças tampa-buraco: calcule o encaixe primeiro.";
            }
            catch (Exception ex)
            {
                // Nunca deixa uma falha aqui fechar a janela sem explicação (pedido do usuário,
                // 2026-11-30, depois de ver isso acontecer) — mostra o motivo real no rodapé, como
                // todo outro botão deste painel (ver RunWithWorkspace). Grava tipo + pilha no log
                // (nunca a mensagem — ver PxLogger) pra dar pra diagnosticar de um print.
                PXToolBoxDev.Integrations.PxLogger.Error("TentarPecasTampaBuraco", "Falha inesperada ao tentar peças tampa-buraco.", ex);
                _host?.DiscardFillerCandidates();
                RedrawWithoutFillerPreview();
                MessageText.Text = $"Peças tampa-buraco: falha inesperada — {ex.Message}";
            }
        }

        private void TryFillerPiecesBox((IReadOnlyList<NestItem> Items, double Width, double? Height, double Margin, double Spacing,
            bool Turns, NestOrder Order, NestOrigin Origin) inputs, bool advanced)
        {
            var prefix = advanced ? "Tapa-buraco avançado" : "Peças tampa-buraco";
            var read = _host!.ReadFillerCandidates(CurrentTecidoName, out var readMessage);
            if (read == null)
            {
                MessageText.Text = $"{prefix}: {readMessage}";
                return;
            }

            BringToFront();

            var fit = advanced
                ? FillerPieceFit.TryFitGreedy(inputs.Items, read.Candidates, inputs.Width, inputs.Height,
                    inputs.Margin, inputs.Spacing, inputs.Turns, inputs.Order, inputs.Origin, exploreOrders: NestOrders.All)
                : FillerPieceFit.TryFit(inputs.Items, read.Candidates, inputs.Width, inputs.Height,
                    inputs.Margin, inputs.Spacing, inputs.Turns, inputs.Order, inputs.Origin);

            if (!fit.AnyUsed)
            {
                _host.DiscardFillerCandidates();
                MessageText.Text = $"{prefix}: nenhuma das {read.Candidates.Count} peça(s) do tecido “{read.TecidoName}” coube nas sobras deste encaixe.";
                return;
            }

            // Pedido do usuário, 2026-12-01: mostra onde cada candidata ficaria ANTES de confirmar —
            // verde tracejado, por cima da prévia já desenhada (peças reais ficam como estavam).
            if (_lastScale != null) DrawFillerBoxes(fit.WithFillers, inputs.Items.Count, 0, _lastScale);

            var confirmation = new FillerPiecesConfirmationWindow(fit) { Owner = this };
            // Pedido do usuário, 2026-12-01: ao marcar/desmarcar uma peça na confirmação, a prévia
            // atualiza na hora (verde = vai entrar, vermelho desbotado = excluída) — nunca espera
            // "Aplicar" pra mostrar a diferença.
            confirmation.SelectionChanged += accepted =>
            {
                if (_lastScale == null) return;
                RedrawWithoutFillerPreview();
                var excludedSlots = new HashSet<int>(fit.UsedSlotIndexes.Except(accepted.Select(a => a.SlotIndex)));
                DrawFillerBoxes(fit.WithFillers, inputs.Items.Count, 0, _lastScale, 0, excludedSlots);
            };
            if (confirmation.ShowDialog() != true || confirmation.AcceptedSheetSlotIndexes.Count == 0)
            {
                RedrawWithoutFillerPreview();
                _host.DiscardFillerCandidates();
                MessageText.Text = $"{prefix}: nada foi importado.";
                return;
            }

            // Aceitar reposiciona as peças reais também — não é "preenche só os buracos", é o
            // encaixe combinado por completo (ver FillerPieceFit). Reusa o Apply já existente.
            // RealPlacementsOnly: Apply não entende índice de peça tampa-buraco (não está em
            // "sources") — passar fit.WithFillers direto dava IndexOutOfRangeException.
            // resizePage: mesma escolha do botão "Encaixar no Corel" (OnApply) — achado do
            // usuário, 2026-12-01: "peças tapa-buraco estão ficando fora da montagem". No modo
            // Rolo, a área do encaixe (RollWidth) é independente do tamanho atual da página do
            // Corel; se o usuário nunca clicou "Encaixar no Corel" antes de "Tentar peças
            // tampa-buraco" (o botão não exige isso), a página continuava no tamanho antigo e
            // tanto as peças reais quanto as tampa-buraco eram posicionadas a partir dela —
            // longe da área de 175 cm (ou outra) usada pelo encaixe. Fixo (sempre false) estava
            // certo só no modo "Página atual", onde a largura já bate com a página.
            var resizePage = ResizePage.IsEnabled && ResizePage.IsChecked == true;
            var applied = _host.Apply(inputs.Items, _sources, FillerPieceFit.RealPlacementsOnly(fit.WithFillers, inputs.Items.Count), resizePage);
            if (applied?.IsSuccess != true)
            {
                RedrawWithoutFillerPreview();
                _host.DiscardFillerCandidates();
                MessageText.Text = $"{prefix}: não foi possível reposicionar as peças — {applied?.Message ?? "painel não respondeu"}.";
                return;
            }

            // Índice de slot, não de candidata: a mesma candidata pode ter sido multiplicada, e cada
            // cópia (slot) foi aceita/rejeitada de forma independente na confirmação. Janela simples:
            // 1 encaixe só, sempre SheetIndex 0.
            var accepted = new HashSet<int>(confirmation.AcceptedSheetSlotIndexes.Select(x => x.SlotIndex));
            var placements = fit.WithFillers.Placements
                .Where(p => p.Item.Index >= inputs.Items.Count && accepted.Contains(p.Item.Index - inputs.Items.Count))
                .Select(p =>
                {
                    var slot = p.Item.Index - inputs.Items.Count;
                    return new FillerPiecePlacement(fit.SlotSources[slot], p.X, p.Y, p.Width, p.Height, p.Rotated ? 90 : 0);
                })
                .ToList();

            var imported = _host.ImportAcceptedFillerPieces(placements);
            MessageText.Text = $"{applied.Message} {imported?.Message ?? "não foi possível importar as peças tampa-buraco."}";
            // Mostra só as aceitas (nunca as rejeitadas) por cima da prévia, pra ela bater com o que
            // foi pro Corel de verdade.
            RedrawWithoutFillerPreview();
            if (_lastScale != null) DrawAcceptedFillers(placements, read.Candidates, _lastScale);
            ApplyButton.IsEnabled = false;
            FillerPiecesButton.IsEnabled = false;
            AdvancedFillerPiecesButton.IsEnabled = false;
        }

        private void TryFillerPiecesContour((IReadOnlyList<ContourPiece> Pieces, double Width, double? Height, double Margin, double Spacing,
            ContourNester.Rotations Rotations, double Cell, NestOrder Order, NestOrigin Origin) inputs, bool advanced)
        {
            var prefix = advanced ? "Tapa-buraco avançado" : "Peças tampa-buraco";
            var read = _host!.ReadFillerCandidates(CurrentTecidoName, out var readMessage);
            if (read == null)
            {
                MessageText.Text = $"{prefix}: {readMessage}";
                return;
            }

            BringToFront();

            var fit = advanced
                ? FillerPieceFit.TryFitContourGreedy(inputs.Pieces, read.Candidates, inputs.Width, inputs.Height,
                    inputs.Margin, inputs.Spacing, inputs.Rotations, inputs.Cell, inputs.Order, inputs.Origin, exploreOrders: NestOrders.All)
                : FillerPieceFit.TryFitContour(inputs.Pieces, read.Candidates, inputs.Width, inputs.Height,
                    inputs.Margin, inputs.Spacing, inputs.Rotations, inputs.Cell, inputs.Order, inputs.Origin);

            if (!fit.AnyUsed)
            {
                _host.DiscardFillerCandidates();
                MessageText.Text = $"{prefix}: nenhuma das {read.Candidates.Count} peça(s) do tecido “{read.TecidoName}” coube nas sobras deste encaixe (pelo contorno).";
                return;
            }

            if (_lastScale != null) DrawFillerContours(fit.WithFillers, inputs.Pieces.Count, 0, _lastScale);

            var confirmation = new FillerPiecesConfirmationWindow(fit) { Owner = this };
            confirmation.SelectionChanged += accepted =>
            {
                if (_lastScale == null) return;
                RedrawWithoutFillerPreview();
                var excludedSlots = new HashSet<int>(fit.UsedSlotIndexes.Except(accepted.Select(a => a.SlotIndex)));
                DrawFillerContours(fit.WithFillers, inputs.Pieces.Count, 0, _lastScale, 0, excludedSlots);
            };
            if (confirmation.ShowDialog() != true || confirmation.AcceptedSheetSlotIndexes.Count == 0)
            {
                RedrawWithoutFillerPreview();
                _host.DiscardFillerCandidates();
                MessageText.Text = $"{prefix}: nada foi importado.";
                return;
            }

            // Mesma ideia da caixa: aceitar reaplica o encaixe pelo contorno inteiro (reusa
            // ApplyContour já existente) — _selection.Contours é a leitura original da seleção,
            // exigida por ApplyContour pra conferir que ela não mudou. RealPlacementsOnly: ver
            // TryFillerPiecesBox. resizePage: mesma escolha do checkbox do painel — ver TryFillerPiecesBox.
            var resizePage = ResizePage.IsEnabled && ResizePage.IsChecked == true;
            var applied = _host.ApplyContour(_selection!.Contours!, _sources,
                FillerPieceFit.RealPlacementsOnly(fit.WithFillers, inputs.Pieces.Count), _contourMargin, _contourSpacing, resizePage);
            if (applied?.IsSuccess != true)
            {
                RedrawWithoutFillerPreview();
                _host.DiscardFillerCandidates();
                MessageText.Text = $"{prefix}: não foi possível reposicionar as peças — {applied?.Message ?? "painel não respondeu"}.";
                return;
            }

            var accepted = new HashSet<int>(confirmation.AcceptedSheetSlotIndexes.Select(x => x.SlotIndex));
            var placements = fit.WithFillers.Placements
                .Where(p => p.Piece.Index >= inputs.Pieces.Count && accepted.Contains(p.Piece.Index - inputs.Pieces.Count))
                .Select(p =>
                {
                    var slot = p.Piece.Index - inputs.Pieces.Count;
                    return new FillerPiecePlacement(fit.SlotSources[slot], p.X, p.Y, p.Width, p.Height, p.Rotation);
                })
                .ToList();

            var imported = _host.ImportAcceptedFillerPieces(placements);
            MessageText.Text = $"{applied.Message} {imported?.Message ?? "não foi possível importar as peças tampa-buraco."}";
            RedrawWithoutFillerPreview();
            if (_lastScale != null) DrawAcceptedFillers(placements, read.Candidates, _lastScale);
            ApplyButton.IsEnabled = false;
            FillerPiecesButton.IsEnabled = false;
            AdvancedFillerPiecesButton.IsEnabled = false;
        }

        /// <summary>Rolo em folhas do mesmo tecido, pela caixa — cada folha de <see
        /// cref="_areasResult"/> tenta preencher as PRÓPRIAS sobras (<see cref="FillerPieceFit.TryFit"/>
        /// ou, no modo avançado, <see cref="FillerPieceFit.TryFitGreedy"/>, de novo por folha, com os
        /// itens reais que já estão nela); folhas sem nenhuma candidata que coube ficam de fora da
        /// confirmação, sem impedir as outras.</summary>
        private void TryFillerPiecesSheets((double Margin, double Spacing, bool Turns, NestOrder Order, NestOrigin Origin) inputs, bool advanced)
        {
            if (_areasResult == null)
            {
                MessageText.Text = "Peças tampa-buraco: calcule o encaixe primeiro.";
                return;
            }

            var prefix = advanced ? "Tapa-buraco avançado" : "Peças tampa-buraco";
            var read = _host!.ReadFillerCandidates(CurrentTecidoName, out var readMessage);
            if (read == null)
            {
                MessageText.Text = $"{prefix}: {readMessage}";
                return;
            }

            BringToFront();

            // Altura sob medida, não a nominal da folha (pedido do usuário, 2026-11-30): uma folha
            // de 10 m com as peças reais usando só 5 m não pode esticar até os 10 m só pra caber
            // tampa-buraco — só até o que as peças reais já usam + o que a maior candidata
            // precisar. NUNCA null (altura livre): "canto de início" embaixo (comum neste modo)
            // não existe sem uma altura definida — achado do usuário, 2026-11-30, depois de ver o
            // erro "escolha um canto de cima" mesmo com o canto já sendo de cima numa folha.
            var maxCandidateSpan = read.Candidates.Count == 0 ? 0 : read.Candidates.Max(c => Math.Max(c.Width, c.Height));
            // sheetItems[k]: peças reais desta folha, com o Index da SELEÇÃO INTEIRA (não 0..N-1 desta
            // folha) — TryFit exige índice contíguo pra separar real de tampa-buraco (tudo índice >=
            // contagem de reais vira tampa-buraco). Sem reindexar, uma peça real com índice alto (ex.:
            // a folha 2 começa depois de todas as peças já postas na folha 1) caía na faixa reservada
            // às candidatas — achado do usuário, 2026-12-01: "está marcando uma manga longa como tapa
            // buraco" (e ela sumia do encaixe de verdade, filtrada por engano em RealPlacementsOnly) e
            // "aparecendo na prévia fora da área da montagem" (desenhada como se fosse tampa-buraco,
            // na posição calculada pro índice errado). Ver FillerPieceFit.Reindex.
            var sheetItems = _areasResult.Fills.Select(fill => fill.Result.Placements.Select(p => p.Item).ToList()).ToList();
            var localSheetItems = sheetItems.Select(FillerPieceFit.Reindex).ToList();
            var fits = new List<FillerFitResult>();
            for (var k = 0; k < localSheetItems.Count; k++)
            {
                var area = _areasResult.Fills[k].Area;
                var realUsedLength = _areasResult.Fills[k].Result.UsedLength;
                var tightHeight = Math.Min(area.Height, realUsedLength + maxCandidateSpan);
                var fit = advanced
                    ? FillerPieceFit.TryFitGreedy(localSheetItems[k], read.Candidates, area.Width, tightHeight,
                        inputs.Margin, inputs.Spacing, inputs.Turns, inputs.Order, inputs.Origin, exploreOrders: NestOrders.All)
                    : FillerPieceFit.TryFit(localSheetItems[k], read.Candidates, area.Width, tightHeight,
                        inputs.Margin, inputs.Spacing, inputs.Turns, inputs.Order, inputs.Origin);
                // Nunca pode derrubar uma peça real que já estava encaixada (achado do usuário,
                // 2026-11-30: o reencaixe junto com candidatas às vezes não repete o empacotamento
                // original com a mesma altura apertada). NUNCA cair pra altura nominal como
                // "conserto" — isso reabre o bug da quinta correção (esticar até o nominal só pra
                // caber tampa-buraco, visto de novo como "importou e duplicou o arquivo inteiro 20
                // vezes" quando a altura nominal sobra demais). Em vez disso, sem tampa-buraco
                // NESTA folha (as peças reais mantêm o encaixe original, intocado).
                if (fit.WithFillers.Unplaced.Any(u => u.Index < localSheetItems[k].Count))
                    fit = FillerPieceFit.TryFit(localSheetItems[k], Array.Empty<FillerPieceCandidate>(), area.Width, tightHeight,
                        inputs.Margin, inputs.Spacing, inputs.Turns, inputs.Order, inputs.Origin);
                fits.Add(fit);
            }

            if (fits.All(f => !f.AnyUsed))
            {
                _host.DiscardFillerCandidates();
                MessageText.Text = $"{prefix}: nenhuma das {read.Candidates.Count} peça(s) do tecido “{read.TecidoName}” coube nas sobras de nenhuma folha.";
                return;
            }

            // Pedido do usuário, 2026-12-01: mostra onde cada candidata ficaria em cada folha, ANTES
            // de confirmar — mesma posição (Left/Top) de cada folha já desenhada pela prévia atual.
            if (_lastScale != null)
                for (var k = 0; k < fits.Count; k++)
                    DrawFillerBoxes(fits[k].WithFillers, sheetItems[k].Count, _areasResult.Fills[k].Left, _lastScale, _areasResult.Fills[k].Top);

            var sheets = _areasResult.Fills.Select((fill, k) => new FillerFitSheet(fill.Area.Name, (IFillerFitSummary)fits[k])).ToList();
            var confirmation = new FillerPiecesConfirmationWindow(sheets) { Owner = this };
            confirmation.SelectionChanged += accepted =>
            {
                if (_lastScale == null) return;
                RedrawWithoutFillerPreview();
                var acceptedBySheet = accepted.ToLookup(a => a.SheetIndex, a => a.SlotIndex);
                for (var k = 0; k < fits.Count; k++)
                {
                    var excludedSlots = new HashSet<int>(fits[k].UsedSlotIndexes.Except(acceptedBySheet[k]));
                    DrawFillerBoxes(fits[k].WithFillers, sheetItems[k].Count, _areasResult.Fills[k].Left, _lastScale, _areasResult.Fills[k].Top, excludedSlots);
                }
            };
            if (confirmation.ShowDialog() != true || confirmation.AcceptedSheetSlotIndexes.Count == 0)
            {
                RedrawWithoutFillerPreview();
                _host.DiscardFillerCandidates();
                MessageText.Text = $"{prefix}: nada foi importado.";
                return;
            }

            // RealPlacementsOnly: ApplyAreas não entende índice de peça tampa-buraco — ver TryFillerPiecesBox.
            // RestoreOriginalItems: os placements reais aqui ainda têm o índice LOCAL (0..N-1 desta
            // folha, de localSheetItems) — ApplyAreas/_sources só entendem o índice da seleção inteira.
            var mergedFills = _areasResult.Fills.Select((fill, k) => new AreaFill<NestResult>(fill.Area, fill.Left,
                FillerPieceFit.RestoreOriginalItems(FillerPieceFit.RealPlacementsOnly(fits[k].WithFillers, sheetItems[k].Count), sheetItems[k]), fill.Top)).ToList();
            var merged = new AreaNestResult<NestResult, NestItem>(_areasResult.Areas, _areasResult.Lefts, mergedFills, _areasResult.Unplaced, _areasResult.Tops);
            var laidMerged = Laid(merged);

            var draw = DrawAreas.IsChecked == true;
            var group = GroupBlocks.IsChecked == true;
            var legends = group && Legends.IsChecked == true;
            var applied = _host.ApplyAreas(_selection!.Items, _sources, laidMerged, resizePage: false, draw, group, legends);
            if (applied?.IsSuccess != true)
            {
                RedrawWithoutFillerPreview();
                _host.DiscardFillerCandidates();
                MessageText.Text = $"{prefix}: não foi possível reposicionar as peças — {applied?.Message ?? "painel não respondeu"}.";
                return;
            }

            var acceptedBySheet = confirmation.AcceptedSheetSlotIndexes.ToLookup(x => x.SheetIndex, x => x.SlotIndex);
            var placements = new List<FillerPiecePlacement>();
            for (var sheetIndex = 0; sheetIndex < fits.Count; sheetIndex++)
            {
                var fit = fits[sheetIndex];
                var realCount = sheetItems[sheetIndex].Count;
                var fillOffset = laidMerged.Fills[sheetIndex];
                var acceptedSlots = new HashSet<int>(acceptedBySheet[sheetIndex]);
                var groupName = group ? NestingService.BlockName(_areasResult.Fills[sheetIndex].Area) : null;
                placements.AddRange(fit.WithFillers.Placements
                    .Where(p => p.Item.Index >= realCount && acceptedSlots.Contains(p.Item.Index - realCount))
                    .Select(p =>
                    {
                        var slot = p.Item.Index - realCount;
                        return new FillerPiecePlacement(fit.SlotSources[slot], fillOffset.Left + p.X, fillOffset.Top + p.Y, p.Width, p.Height, p.Rotated ? 90 : 0, groupName);
                    }));
            }

            var imported = _host.ImportAcceptedFillerPieces(placements);
            MessageText.Text = $"{applied.Message} {imported?.Message ?? "não foi possível importar as peças tampa-buraco."}";
            RedrawWithoutFillerPreview();
            if (_lastScale != null) DrawAcceptedFillers(placements, read.Candidates, _lastScale);
            ApplyButton.IsEnabled = false;
            FillerPiecesButton.IsEnabled = false;
            AdvancedFillerPiecesButton.IsEnabled = false;
        }

        /// <summary>Igual <see cref="TryFillerPiecesSheets"/>, mas pelo contorno real (<see
        /// cref="_contourAreasResult"/>).</summary>
        private void TryFillerPiecesContourSheets((double Margin, double Spacing, ContourNester.Rotations Rotations, double Cell,
            NestOrder Order, NestOrigin Origin) inputs, bool advanced)
        {
            if (_contourAreasResult == null)
            {
                MessageText.Text = "Peças tampa-buraco: calcule o encaixe primeiro.";
                return;
            }

            var prefix = advanced ? "Tapa-buraco avançado" : "Peças tampa-buraco";
            var read = _host!.ReadFillerCandidates(CurrentTecidoName, out var readMessage);
            if (read == null)
            {
                MessageText.Text = $"{prefix}: {readMessage}";
                return;
            }

            BringToFront();

            // Altura sob medida, não a nominal da folha — ver TryFillerPiecesSheets (nunca null:
            // "canto de início" embaixo não existe sem altura definida).
            var maxCandidateSpan = read.Candidates.Count == 0 ? 0 : read.Candidates.Max(c => Math.Max(c.Width, c.Height));
            // sheetPieces[k] mantém o índice da SELEÇÃO INTEIRA — ver o mesmo achado em TryFillerPiecesSheets.
            var sheetPieces = _contourAreasResult.Fills.Select(fill => fill.Result.Placements.Select(p => p.Piece).ToList()).ToList();
            var localSheetPieces = sheetPieces.Select(FillerPieceFit.ReindexContour).ToList();
            var fits = new List<ContourFillerFitResult>();
            for (var k = 0; k < localSheetPieces.Count; k++)
            {
                var area = _contourAreasResult.Fills[k].Area;
                var realUsedLength = _contourAreasResult.Fills[k].Result.UsedLength;
                var tightHeight = Math.Min(area.Height, realUsedLength + maxCandidateSpan);
                var fit = advanced
                    ? FillerPieceFit.TryFitContourGreedy(localSheetPieces[k], read.Candidates, area.Width, tightHeight,
                        inputs.Margin, inputs.Spacing, inputs.Rotations, inputs.Cell, inputs.Order, inputs.Origin, exploreOrders: NestOrders.All)
                    : FillerPieceFit.TryFitContour(localSheetPieces[k], read.Candidates, area.Width, tightHeight,
                        inputs.Margin, inputs.Spacing, inputs.Rotations, inputs.Cell, inputs.Order, inputs.Origin);
                // Nunca pode derrubar uma peça real que já estava encaixada, e NUNCA cair pra altura
                // nominal como "conserto" — ver TryFillerPiecesSheets (reabre o bug de esticar até o
                // nominal). Sem tampa-buraco nesta folha em vez disso.
                if (fit.WithFillers.Unplaced.Any(u => u.Index < localSheetPieces[k].Count))
                    fit = FillerPieceFit.TryFitContour(localSheetPieces[k], Array.Empty<FillerPieceCandidate>(), area.Width, tightHeight,
                        inputs.Margin, inputs.Spacing, inputs.Rotations, inputs.Cell, inputs.Order, inputs.Origin);
                fits.Add(fit);
            }

            if (fits.All(f => !f.AnyUsed))
            {
                _host.DiscardFillerCandidates();
                MessageText.Text = $"{prefix}: nenhuma das {read.Candidates.Count} peça(s) do tecido “{read.TecidoName}” coube nas sobras de nenhuma folha (pelo contorno).";
                return;
            }

            if (_lastScale != null)
                for (var k = 0; k < fits.Count; k++)
                    DrawFillerContours(fits[k].WithFillers, sheetPieces[k].Count, _contourAreasResult.Fills[k].Left, _lastScale, _contourAreasResult.Fills[k].Top);

            var sheets = _contourAreasResult.Fills.Select((fill, k) => new FillerFitSheet(fill.Area.Name, (IFillerFitSummary)fits[k])).ToList();
            var confirmation = new FillerPiecesConfirmationWindow(sheets) { Owner = this };
            confirmation.SelectionChanged += accepted =>
            {
                if (_lastScale == null) return;
                RedrawWithoutFillerPreview();
                var acceptedBySheet = accepted.ToLookup(a => a.SheetIndex, a => a.SlotIndex);
                for (var k = 0; k < fits.Count; k++)
                {
                    var excludedSlots = new HashSet<int>(fits[k].UsedSlotIndexes.Except(acceptedBySheet[k]));
                    DrawFillerContours(fits[k].WithFillers, sheetPieces[k].Count, _contourAreasResult.Fills[k].Left, _lastScale, _contourAreasResult.Fills[k].Top, excludedSlots);
                }
            };
            if (confirmation.ShowDialog() != true || confirmation.AcceptedSheetSlotIndexes.Count == 0)
            {
                RedrawWithoutFillerPreview();
                _host.DiscardFillerCandidates();
                MessageText.Text = $"{prefix}: nada foi importado.";
                return;
            }

            // RealPlacementsOnly: ApplyContourAreas não entende índice de peça tampa-buraco — ver
            // TryFillerPiecesBox. RestoreOriginalPieces: ver TryFillerPiecesSheets.
            var mergedFills = _contourAreasResult.Fills.Select((fill, k) => new AreaFill<ContourNestResult>(fill.Area, fill.Left,
                FillerPieceFit.RestoreOriginalPieces(FillerPieceFit.RealPlacementsOnly(fits[k].WithFillers, sheetPieces[k].Count), sheetPieces[k]), fill.Top)).ToList();
            var merged = new AreaNestResult<ContourNestResult, ContourPiece>(_contourAreasResult.Areas, _contourAreasResult.Lefts, mergedFills, _contourAreasResult.Unplaced, _contourAreasResult.Tops);
            var laidMerged = Laid(merged);

            var draw = DrawAreas.IsChecked == true;
            var group = GroupBlocks.IsChecked == true;
            var legends = group && Legends.IsChecked == true;
            var applied = _host.ApplyContourAreas(_selection!.Contours!, _sources, laidMerged, inputs.Margin, inputs.Spacing, resizePage: false, draw, group, legends);
            if (applied?.IsSuccess != true)
            {
                RedrawWithoutFillerPreview();
                _host.DiscardFillerCandidates();
                MessageText.Text = $"{prefix}: não foi possível reposicionar as peças — {applied?.Message ?? "painel não respondeu"}.";
                return;
            }

            var acceptedBySheet = confirmation.AcceptedSheetSlotIndexes.ToLookup(x => x.SheetIndex, x => x.SlotIndex);
            var placements = new List<FillerPiecePlacement>();
            for (var sheetIndex = 0; sheetIndex < fits.Count; sheetIndex++)
            {
                var fit = fits[sheetIndex];
                var realCount = sheetPieces[sheetIndex].Count;
                var fillOffset = laidMerged.Fills[sheetIndex];
                var acceptedSlots = new HashSet<int>(acceptedBySheet[sheetIndex]);
                var groupName = group ? NestingService.BlockName(_contourAreasResult.Fills[sheetIndex].Area) : null;
                placements.AddRange(fit.WithFillers.Placements
                    .Where(p => p.Piece.Index >= realCount && acceptedSlots.Contains(p.Piece.Index - realCount))
                    .Select(p =>
                    {
                        var slot = p.Piece.Index - realCount;
                        return new FillerPiecePlacement(fit.SlotSources[slot], fillOffset.Left + p.X, fillOffset.Top + p.Y, p.Width, p.Height, p.Rotation, groupName);
                    }));
            }

            var imported = _host.ImportAcceptedFillerPieces(placements);
            MessageText.Text = $"{applied.Message} {imported?.Message ?? "não foi possível importar as peças tampa-buraco."}";
            RedrawWithoutFillerPreview();
            if (_lastScale != null) DrawAcceptedFillers(placements, read.Candidates, _lastScale);
            ApplyButton.IsEnabled = false;
            FillerPiecesButton.IsEnabled = false;
            AdvancedFillerPiecesButton.IsEnabled = false;
        }
    }
}
