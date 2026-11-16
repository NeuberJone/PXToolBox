using PXToolBox.Core.Nesting;
using PXToolBox.Core.Result;
using PXToolBox.Outputs.Abstractions;
using PXToolBox.Outputs.Tools;
using PXToolBoxDev.Corel;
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
                    _nesting.ReadLayers(selection));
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

        private void OnNestRotationInherit(object sender, RoutedEventArgs e) => SetNestRotation(null);
        private void OnNestRotationFixed(object sender, RoutedEventArgs e) => SetNestRotation(ContourNester.Rotations.None);
        private void OnNestRotationHalfTurn(object sender, RoutedEventArgs e) => SetNestRotation(ContourNester.Rotations.HalfTurn);
        private void OnNestRotationQuarterTurns(object sender, RoutedEventArgs e) => SetNestRotation(ContourNester.Rotations.QuarterTurns);

        private void SetNestRotation(ContourNester.Rotations? rotation) =>
            RunOnSelection("Giro no encaixe", ws => _nestRotation.Apply(ws.ActiveSelection, rotation));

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
