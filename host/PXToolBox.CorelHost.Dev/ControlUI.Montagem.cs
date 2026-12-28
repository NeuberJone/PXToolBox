using PXToolBox.Core.Nesting;
using PXToolBox.Core.Result;
using PXToolBox.Outputs.Abstractions;
using PXToolBox.Outputs.Tools;
using PXToolBoxDev.Corel;
using PXToolBoxDev.Integrations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace PXToolBoxDev
{
    // Seção "Montagem" do painel (ver ControlUI.xaml: AssemblySection — Slice, Encaixe e
    // ferramentas do SISBolt, ver docs/sisbolt-tools-investigation.md).
    public partial class ControlUI
    {
        private const string SliceCommand = "Dividir em partes (Slice)";

        private void OnSlicePreview(object sender, RoutedEventArgs e)
        {
            var size = MeasureSelectionForSlice(out var message);
            if (size == null)
            {
                SetStatus($"{SliceCommand}: {message}");
                return;
            }

            Slicing.SlicePreviewWindow.ShowFor(size.Value.Width, size.Value.Height, new SliceHost(this));
        }

        /// <summary>Caixa da seleção em mm (lida na unidade do documento, como em PageCaptureService):
        /// a janela só recebe os números.</summary>
        private (double Width, double Height)? MeasureSelectionForSlice(out string message)
        {
            message = string.Empty;
            try
            {
                if (_app == null) Connect();
                var document = _app?.ActiveDocument;
                if (_app == null || document == null)
                {
                    message = "abra um documento e selecione a arte.";
                    return null;
                }

                var shapes = new CorelWorkspaceAdapter(_app).ActiveSelection.Shapes;
                if (shapes.Count == 0)
                {
                    message = "selecione os objetos que formam a área da arte.";
                    return null;
                }

                var left = shapes.Min(s => s.CenterX - s.Width / 2);
                var right = shapes.Max(s => s.CenterX + s.Width / 2);
                var bottom = shapes.Min(s => s.CenterY - s.Height / 2);
                var top = shapes.Max(s => s.CenterY + s.Height / 2);
                return (_app.ToMillimeters(right - left, document), _app.ToMillimeters(top - bottom, document));
            }
            catch (Exception ex)
            {
                message = $"não foi possível ler a seleção — {ex.Message}";
                return null;
            }
        }

        private const string NestingCommand = "Encaixar peças";

        private void OnNesting(object sender, RoutedEventArgs e)
        {
            var selection = ReadNestingSelection(out var message);
            if (selection == null)
            {
                SetStatus($"{NestingCommand}: {message}");
                return;
            }

            Nesting.NestingWindow.ShowFor(selection, new NestingHost(this));
        }

        private Tecidos.TecidosWindow? _tecidosWindow;

        private void OnOpenTecidos(object sender, RoutedEventArgs e)
        {
            if (_tecidosWindow == null)
            {
                _tecidosWindow = new Tecidos.TecidosWindow(new TecidosHost(this));
                _tecidosWindow.Closed += (_, _) => _tecidosWindow = null;
                _tecidosWindow.Show();
            }

            _tecidosWindow.Activate();
        }

        private sealed class TecidosHost : Tecidos.ITecidosHost
        {
            private readonly ControlUI _panel;

            public TecidosHost(ControlUI panel) => _panel = panel;

            public IReadOnlyList<string>? ReadDocumentLayerNames(out string message)
            {
                message = "";
                try
                {
                    if (_panel._app == null) _panel.Connect();
                    var document = _panel._app?.ActiveDocument;
                    if (_panel._app == null || document == null)
                    {
                        message = "abra o documento de trabalho no Corel.";
                        return null;
                    }

                    return new CorelDocumentAdapter(document).AllLayers
                        .Where(layer => !layer.IsSpecialLayer)
                        .Select(layer => layer.Name.Trim())
                        .Where(name => name.Length > 0)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }
                catch (Exception ex)
                {
                    message = $"não foi possível ler as camadas do documento — {ex.Message}";
                    return null;
                }
            }
        }

        private Nesting.NestingSelection? ReadNestingSelection(out string message)
        {
            message = string.Empty;
            try
            {
                if (_app == null) Connect();
                var document = _app?.ActiveDocument;
                if (_app == null || document == null)
                {
                    message = "abra um documento e selecione as peças.";
                    return null;
                }

                var selection = new CorelWorkspaceAdapter(_app).ActiveSelection;
                if (selection.Count == 0)
                {
                    message = "selecione as peças que vão ser encaixadas (cada objeto ou grupo é uma peça).";
                    return null;
                }

                var millimeter = _app.Millimeter(document);
                var page = document.ActivePage;
                return new Nesting.NestingSelection(_nesting.ReadItems(selection, millimeter),
                    page.SizeWidth / millimeter, page.SizeHeight / millimeter,
                    _nesting.ReadOrigins(selection, new CorelPageAdapter(page, document), millimeter),
                    _nesting.ReadLayers(selection), _nesting.ReadPieceTypes(selection), _nesting.ReadOutwardMarginMm(selection));
            }
            catch (Exception ex)
            {
                message = $"não foi possível ler a seleção — {ex.Message}";
                return null;
            }
        }

        private sealed class NestingHost : Nesting.INestingHost
        {
            private readonly ControlUI _panel;

            public NestingHost(ControlUI panel) => _panel = panel;

            public Nesting.NestingSelection? ReadSelection(out string message) => _panel.ReadNestingSelection(out message);

            public OperationResult? Apply(IReadOnlyList<PXToolBox.Core.Nesting.NestItem> items, IReadOnlyList<int> sources,
                PXToolBox.Core.Nesting.NestResult result, bool resizePage) =>
                _panel.RunWithWorkspace(NestingCommand, (ws, doc) =>
                {
                    var millimeter = _panel._app!.Millimeter();
                    return _panel._nesting.Apply(ws.ActiveSelection, doc.ActivePage, millimeter, items, result, resizePage, sources);
                });

            // Só leitura (sem grupo de desfazer), como medir a seleção.
            public ContourReading? ReadContours(out string message)
            {
                message = string.Empty;
                try
                {
                    if (_panel._app == null) _panel.Connect();
                    var document = _panel._app?.ActiveDocument;
                    if (_panel._app == null || document == null)
                    {
                        message = "Abra um documento e selecione as peças.";
                        return null;
                    }

                    var selection = new CorelWorkspaceAdapter(_panel._app).ActiveSelection;
                    if (selection.Count == 0)
                    {
                        message = "Selecione as peças que vão ser encaixadas.";
                        return null;
                    }

                    var millimeter = _panel._app.Millimeter(document);
                    return _panel._nesting.ReadContours(selection, millimeter);
                }
                catch (Exception ex)
                {
                    message = $"Não foi possível ler os contornos — {ex.Message}";
                    return null;
                }
            }

            public OperationResult? ApplyContour(ContourReading reading, IReadOnlyList<int> sources, PXToolBox.Core.Nesting.ContourNestResult result,
                double marginMm, double spacingMm, bool resizePage) =>
                _panel.RunWithWorkspace(NestingCommand, (ws, doc) =>
                {
                    var millimeter = _panel._app!.Millimeter();
                    return _panel._nesting.ApplyContour(ws.ActiveSelection, doc.ActivePage, millimeter, reading, result, marginMm, spacingMm, resizePage, sources);
                });

            public OperationResult? ApplyAreas(IReadOnlyList<PXToolBox.Core.Nesting.NestItem> items, IReadOnlyList<int> sources,
                PXToolBox.Core.Nesting.AreaNestResult<PXToolBox.Core.Nesting.NestResult, PXToolBox.Core.Nesting.NestItem> result,
                bool resizePage, bool drawAreas, bool groupBlocks, bool legends) =>
                _panel.RunWithWorkspace(NestingCommand, (ws, doc) =>
                {
                    var millimeter = _panel._app!.Millimeter();
                    return _panel._nesting.ApplyAreas(ws.ActiveSelection, doc.ActivePage, millimeter, items, result, resizePage, drawAreas, sources, groupBlocks, legends);
                });

            public OperationResult? ApplyContourAreas(ContourReading reading, IReadOnlyList<int> sources,
                PXToolBox.Core.Nesting.AreaNestResult<PXToolBox.Core.Nesting.ContourNestResult, PXToolBox.Core.Nesting.ContourPiece> result,
                double marginMm, double spacingMm, bool resizePage, bool drawAreas, bool groupBlocks, bool legends) =>
                _panel.RunWithWorkspace(NestingCommand, (ws, doc) =>
                {
                    var millimeter = _panel._app!.Millimeter();
                    return _panel._nesting.ApplyContourAreas(ws.ActiveSelection, doc.ActivePage, millimeter, reading, result,
                        marginMm, spacingMm, resizePage, drawAreas, sources, groupBlocks, legends);
                });

            // Uma instância por janela de "Encaixar peças" aberta (um NestingHost por ShowFor) —
            // guarda a biblioteca de peças tampa-buraco aberta entre ReadFillerCandidates e
            // Import/DiscardFillerCandidates.
            private Nesting.FillerPieceLibraryService? _fillerLibrary;

            public Nesting.FillerPieceLibraryReadResult? ReadFillerCandidates(string? tecidoNameOverride, out string message)
            {
                message = "";
                try
                {
                    if (_panel._app == null) _panel.Connect();
                    var document = _panel._app?.ActiveDocument;
                    if (_panel._app == null || document == null)
                    {
                        message = "abra um documento e selecione as peças.";
                        return null;
                    }

                    var selection = new CorelWorkspaceAdapter(_panel._app).ActiveSelection;
                    if (selection.Count == 0)
                    {
                        message = "selecione as peças da montagem.";
                        return null;
                    }

                    // Nome do perfil carregado na janela (pedido do usuário, 2026-11-27) manda;
                    // em branco, cai pra camada da seleção (comportamento original).
                    var tecidoName = string.IsNullOrWhiteSpace(tecidoNameOverride) ? selection.Shapes[0].Layer?.Name : tecidoNameOverride;
                    if (string.IsNullOrWhiteSpace(tecidoName))
                    {
                        message = "não foi possível descobrir o tecido (nem pelo perfil carregado, nem pela camada da seleção).";
                        return null;
                    }

                    if (!TecidoRegistryStore.Accepts(TecidoRegistryStore.LoadAll(), tecidoName))
                    {
                        message = $"o tecido \"{tecidoName}\" não está marcado como aceitando peça tampa-buraco (painel › Tecidos (peças tampa-buraco)).";
                        return null;
                    }

                    _fillerLibrary ??= new Nesting.FillerPieceLibraryService(_panel._app);
                    return _fillerLibrary.ReadCandidates(tecidoName!, out message);
                }
                catch (Exception ex)
                {
                    PxLogger.Error("ReadFillerCandidates", "Falha inesperada ao ler peças tampa-buraco.", ex);
                    message = $"não foi possível ler as peças tampa-buraco — {ex.Message}";
                    return null;
                }
            }

            public void DiscardFillerCandidates() => _fillerLibrary?.Discard();

            public OperationResult? ImportAcceptedFillerPieces(IReadOnlyList<Nesting.FillerPiecePlacement> placements) =>
                _panel.RunWithWorkspace(NestingCommand, (ws, doc) =>
                {
                    if (_fillerLibrary == null)
                        return OperationResult.Fail(OperationStatus.ExecutionFailed, "nenhuma peça tampa-buraco lida — calcule de novo.");

                    var layer = ws.ActiveSelection.Count > 0 ? ws.ActiveSelection.Shapes[0].Layer : null;
                    if (layer == null)
                        return OperationResult.Fail(OperationStatus.ExecutionFailed, "não foi possível descobrir a camada da seleção.");

                    var millimeter = _panel._app!.Millimeter();
                    var page = doc.ActivePage;
                    var left = page.CenterX - page.Width / 2;
                    var top = page.CenterY + page.Height / 2;
                    var mapped = placements.Select(p => (
                        p.CandidateIndex,
                        CenterX: left + (p.XMm + p.WidthMm / 2) * millimeter,
                        CenterY: top - (p.YMm + p.HeightMm / 2) * millimeter,
                        p.RotationDegrees,
                        p.GroupName)).ToList();

                    return _fillerLibrary.Import(mapped, ((CorelLayerAdapter)layer).Native);
                });
        }

        /// <summary>Ponte da janela do Slice com o painel: medir e dividir passam pelo mesmo caminho dos
        /// botões (RunWithWorkspace: um passo de desfazer e o status do painel).</summary>
        private sealed class SliceHost : Slicing.ISliceHost
        {
            private readonly ControlUI _panel;

            public SliceHost(ControlUI panel) => _panel = panel;

            public (double Width, double Height)? MeasureSelection(out string message) =>
                _panel.MeasureSelectionForSlice(out message);

            public OperationResult? Apply(PXToolBox.Core.Slicing.SlicePlan plan, double separationMm, bool deleteOriginal) =>
                _panel.RunWithWorkspace(SliceCommand, (ws, doc) =>
                {
                    var millimeter = _panel._app!.Millimeter();
                    return _panel._sliceCut.Apply(ws.ActiveSelection, doc.ActivePage, millimeter, plan, separationMm, deleteOriginal);
                });

            public OperationResult? ApplyRegions(PXToolBox.Core.Slicing.SliceRegionPlan plan, double separationMm, bool deleteOriginal) =>
                _panel.RunWithWorkspace(SliceCommand, (ws, doc) =>
                {
                    var millimeter = _panel._app!.Millimeter();
                    return _panel._sliceCut.ApplyRegions(ws.ActiveSelection, doc.ActivePage, millimeter, plan, separationMm, deleteOriginal);
                });

            // Só leitura (sem grupo de desfazer), como medir a seleção.
            public SliceGuideCuts? ReadGuides(out string message)
            {
                message = string.Empty;
                try
                {
                    if (_panel._app == null) _panel.Connect();
                    var document = _panel._app?.ActiveDocument;
                    if (_panel._app == null || document == null)
                    {
                        message = "Abra um documento e selecione a arte.";
                        return null;
                    }

                    var millimeter = _panel._app.Millimeter(document);
                    var result = _panel._sliceGuides.ReadCuts(new CorelWorkspaceAdapter(_panel._app).ActiveSelection,
                        new CorelDocumentAdapter(document).ActivePage, millimeter);
                    message = result.Message;
                    return result.IsSuccess ? result.Value : null;
                }
                catch (Exception ex)
                {
                    message = $"Não foi possível ler as guias — {ex.Message}";
                    return null;
                }
            }

            public OperationResult? CreateGuides(IReadOnlyList<double> columns, IReadOnlyList<double> rows) =>
                _panel.RunWithWorkspace(SliceCommand, (ws, doc) =>
                {
                    var millimeter = _panel._app!.Millimeter();
                    return _panel._sliceGuides.CreateGuides(ws.ActiveSelection, doc.ActivePage, millimeter, columns, rows);
                });

            public OperationResult? RemoveGuides() =>
                _panel.RunWithWorkspace(SliceCommand, (_, doc) => _panel._sliceGuides.RemoveGuides(doc.ActivePage));

            // Só leitura (sem grupo de desfazer), como medir a seleção.
            public SliceArtOutline? ReadArtOutline(out string message)
            {
                message = string.Empty;
                try
                {
                    if (_panel._app == null) _panel.Connect();
                    var document = _panel._app?.ActiveDocument;
                    if (_panel._app == null || document == null)
                    {
                        message = "Abra um documento e selecione a arte.";
                        return null;
                    }

                    var millimeter = _panel._app.Millimeter(document);
                    var result = new SliceOutlineService(_panel._nesting).Read(new CorelWorkspaceAdapter(_panel._app).ActiveSelection, millimeter);
                    message = result.Message;
                    return result.IsSuccess ? result.Value : null;
                }
                catch (Exception ex)
                {
                    message = $"Não foi possível ler o contorno da arte — {ex.Message}";
                    return null;
                }
            }

            // Só leitura (sem grupo de desfazer), como ler as guias.
            public SliceDrawnCuts? ReadDrawnCuts(out string message)
            {
                message = string.Empty;
                try
                {
                    if (_panel._app == null) _panel.Connect();
                    var document = _panel._app?.ActiveDocument;
                    if (_panel._app == null || document == null)
                    {
                        message = "Abra um documento e selecione a arte.";
                        return null;
                    }

                    var millimeter = _panel._app.Millimeter(document);
                    var result = new SliceDrawnCutService().ReadCuts(new CorelWorkspaceAdapter(_panel._app).ActiveSelection,
                        new CorelDocumentAdapter(document).ActivePage, millimeter);
                    message = result.Message;
                    return result.IsSuccess ? result.Value : null;
                }
                catch (Exception ex)
                {
                    message = $"Não foi possível ler as linhas de corte — {ex.Message}";
                    return null;
                }
            }

            public OperationResult? CreateCutLayer() =>
                _panel.RunWithWorkspace(SliceCommand, (_, doc) => new SliceDrawnCutService().CreateLayer(doc.ActivePage));

            // Só leitura (sem grupo de desfazer): o PNG vai para a pasta temporária e é apagado logo depois.
            public SliceThumbnail? ReadArtThumbnail(out string message)
            {
                message = string.Empty;
                try
                {
                    if (_panel._app == null) _panel.Connect();
                    var document = _panel._app?.ActiveDocument;
                    if (_panel._app == null || document == null)
                    {
                        message = "Abra um documento e selecione a arte.";
                        return null;
                    }

                    var millimeter = _panel._app.Millimeter(document);
                    var result = new SliceThumbnailService().Read(new CorelDocumentAdapter(document),
                        new CorelWorkspaceAdapter(_panel._app).ActiveSelection, millimeter,
                        System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PXToolBox-Dev"));
                    message = result.Message;
                    return result.IsSuccess ? result.Value : null;
                }
                catch (Exception ex)
                {
                    message = $"Não foi possível gerar a miniatura da arte — {ex.Message}";
                    return null;
                }
            }
        }

        private void OnToggleStretchToMold(object sender, RoutedEventArgs e) =>
            RunOnSelection("Alternar Esticar no Tamanho do Molde", ws => _sisboltMarking.Toggle(ws.ActiveSelection, SisboltMarking.StretchToMold));

        private void OnToggleIgnoreVariableMetrics(object sender, RoutedEventArgs e) =>
            RunOnSelection("Alternar Ignorar métricas da variável", ws => _sisboltMarking.Toggle(ws.ActiveSelection, SisboltMarking.IgnoreVariableMetrics));

        private void OnToggleFreeHand(object sender, RoutedEventArgs e) =>
            RunOnSelection("Alternar Mão Livre", ws => _sisboltMarking.Toggle(ws.ActiveSelection, SisboltMarking.FreeHand));

        private void OnNestRotationFixed(object sender, RoutedEventArgs e) => SetNestRotation(ContourNester.Rotations.None);
        private void OnNestRotationHalfTurn(object sender, RoutedEventArgs e) => SetNestRotation(ContourNester.Rotations.HalfTurn);
        private void OnNestRotationQuarterTurns(object sender, RoutedEventArgs e) => SetNestRotation(ContourNester.Rotations.QuarterTurns);
        private void OnNestRotationFree(object sender, RoutedEventArgs e) => SetNestRotation(ContourNester.Rotations.FreeAngle);

        private void SetNestRotation(ContourNester.Rotations rotation) =>
            RunOnSelection("Giro no encaixe", ws => _nestRotation.Toggle(ws.ActiveSelection, rotation));

        /// <summary>Tolerância da conferência convertida para a unidade do documento (como o
        /// MoldMotor: nunca comparar coordenadas de página contra um valor em mm).</summary>
        private void OnResetRotation(object sender, RoutedEventArgs e) =>
            RunWithWorkspace("Resetar ângulo", (ws, _) =>
            {
                var tolerance = _app!.FromMillimeters(RotationResetService.ToleranceMillimeters);
                return _rotationReset.Reset(ws.ActiveSelection, (CorelWorkspaceAdapter)ws, tolerance);
            });

        private void OnCreateSingleItemGroup(object sender, RoutedEventArgs e) =>
            RunOnSelection("Criar grupo com item único", ws => _singleItemGroup.CreateGroup(ws.ActiveSelection));

        private void OnConvertTextToCurves(object sender, RoutedEventArgs e) =>
            RunOnSelection("Converter texto em curvas", ws => _textToCurves.ConvertSelection(ws.ActiveSelection));

        /// <summary>Lê a seleção (dois objetos) e abre a janela de confirmação; só o Salvar dela
        /// altera o documento, num único Ctrl+Z (as duas escritas no mesmo grupo de comando).</summary>
        private void OnAutomaticHorizontalAlignment(object sender, RoutedEventArgs e)
        {
            const string command = "Alinhamento horizontal automático";
            if (_app == null) Connect();
            if (_app?.ActiveDocument == null)
            {
                SetStatus($"{command}: {(_app == null ? "não conectado ao CorelDRAW" : "nenhum documento aberto")}.");
                return;
            }

            var selection = _horizontalAlignmentLink.ValidateSelection(new CorelWorkspaceAdapter(_app).ActiveSelection);
            if (!selection.IsSuccess)
            {
                SetStatus($"{command}: {selection.Message}");
                return;
            }

            var window = new SisboltTools.HorizontalAlignmentLinkWindow(
                selection.Value.Target, selection.Value.Reference, _horizontalAlignmentLink,
                ZoomToShape,
                (target, reference) => RunWithWorkspace(command, (_, _) => _horizontalAlignmentLink.SaveLink(target, reference, Guid.NewGuid)));
            if (window.ShowDialog() != true)
            {
                SetStatus($"{command}: cancelado — nada foi gravado.");
            }
        }

        // Só a vista: ActiveWindow.ActiveView.ToFitShape não altera o documento nem a seleção.
        private void ZoomToShape(ICorelShape shape)
        {
            try
            {
                if (shape is Corel.CorelShapeAdapter adapter)
                {
                    _app?.ActiveWindow?.ActiveView?.ToFitShape(adapter.Native);
                }
            }
            catch (Exception ex)
            {
                SetStatus($"Zoom na referência: {ex.Message}");
            }
        }
    }
}
