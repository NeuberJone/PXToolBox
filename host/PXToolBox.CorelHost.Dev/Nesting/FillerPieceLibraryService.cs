using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Corel.Interop.VGCore;
using PXToolBox.Core.Nesting;
using PXToolBox.Core.Result;
using PXToolBox.Outputs.Abstractions;
using PXToolBox.Outputs.Tools;
using PXToolBoxDev.Corel;
using PXToolBoxDev.Integrations;

namespace PXToolBoxDev.Nesting
{
    /// <summary>
    /// Lê as peças tampa-buraco do arquivo .cdr de reserva (<see cref="FillerPieceLibraryConfigStore"/>)
    /// importando-o direto numa página nova ("TapaBuraco") do PRÓPRIO documento ativo — nunca abrindo
    /// um segundo <see cref="Document"/>. Pedido do usuário, 2026-11-30, depois de dois travamentos
    /// reais do Corel: o desenho anterior (documento da reserva aberto à parte + Shape.Copy/Layer.Paste
    /// pela área de transferência do Windows, com Document.Activate() indo e voltando entre os dois
    /// documentos a cada peça) é um padrão COM bem mais arriscado do que importar num documento só.
    /// <see cref="IVGLayer.Import"/>/<see cref="IVGShape.CopyToLayer"/> dentro do MESMO documento nunca
    /// precisam de Document.Activate() nem da área de transferência — API confirmada por reflexão
    /// sobre Corel.Interop.VGCore.dll instalado nesta máquina (Shape.CopyToLayer ENTRE documentos é
    /// recusado pelo Corel — ver docs/ARCHITECTURE.md, item 88 — mas dentro do mesmo documento é o
    /// jeito padrão de duplicar entre camadas/páginas). <b>Comportamento em tempo de execução não
    /// verificado dentro do CorelDRAW real</b> — só a existência/assinatura dos métodos foi confirmada.
    ///
    /// A página "TapaBuraco" é só uma área de trabalho temporária: criada em <see
    /// cref="ReadCandidates"/>, apagada em <see cref="Discard"/> (chamado sempre, com ou sem sucesso).
    /// Se uma página "TapaBuraco" de uma execução anterior (ex.: travamento) ainda existir, é apagada
    /// antes de criar a nova — nunca acumula.
    ///
    /// Uma instância por janela de "Encaixar peças" aberta (ver ControlUI.NestingHost): guarda a
    /// página/camada de trabalho e as formas candidatas lidas entre <see cref="ReadCandidates"/> e
    /// <see cref="Import"/>/<see cref="Discard"/>.
    /// </summary>
    internal sealed class FillerPieceLibraryService
    {
        private const string StagingPageName = "TapaBuraco";

        private readonly Application _app;
        private Page? _stagingPage;
        private Layer? _stagingLayer;
        private List<Shape> _candidateShapes = new List<Shape>();

        public FillerPieceLibraryService(Application app) => _app = app;

        /// <summary>Null com o motivo em <paramref name="message"/> (nunca erro — sempre um "não dá
        /// pra tentar aqui"): sem arquivo configurado, arquivo inexistente, ou arquivo sem nenhuma
        /// peça com caixa válida. Lê TODAS as camadas do arquivo de reserva, sem filtrar por nome
        /// (pedido do usuário, 2026-11-30: a reserva dele tem peças genéricas, numa camada só, pra
        /// usar em qualquer tecido — nunca organizada por camada-por-tecido). <paramref
        /// name="tecidoName"/> só identifica, no resultado, qual tecido pediu a leitura (pra
        /// mensagens) — não filtra mais nada aqui; o controle de "este tecido aceita peça
        /// tampa-buraco" continua em <c>TecidoRegistryStore</c>, antes de chamar isto. Mantém a
        /// página de trabalho aberta internamente para <see cref="Import"/> — chame <see
        /// cref="Discard"/> se não for importar nada.</summary>
        public FillerPieceLibraryReadResult? ReadCandidates(string tecidoName, out string message)
        {
            message = "";
            Discard();

            var path = FillerPieceLibraryConfigStore.ReadConfiguredPath();
            if (string.IsNullOrWhiteSpace(path))
            {
                message = "nenhum arquivo de peças tampa-buraco configurado (painel › Tecidos (peças tampa-buraco)).";
                return null;
            }

            if (!File.Exists(path))
            {
                message = $"arquivo de peças tampa-buraco não encontrado nesta máquina: {path}";
                return null;
            }

            var document = _app.ActiveDocument;
            if (document == null)
            {
                message = "abra um documento antes de tentar peças tampa-buraco.";
                return null;
            }

            try
            {
                RemoveLeftoverStagingPage(document);

                // Trocar de página ativa (pra importar na "TapaBuraco") esvazia a seleção atual —
                // achado pelo usuário, 2026-11-30: o Apply seguinte recusava com "a seleção mudou
                // desde a prévia" mesmo sem o usuário ter mexido em nada, igual ao bug antigo de
                // trocar de DOCUMENTO ativo (ver histórico desta classe). Restaura a seleção
                // explicitamente ao voltar — não basta voltar pra página original.
                var originalSelection = _app.ActiveSelectionRange;
                var originalActivePage = document.ActivePage;
                document.BeginCommandGroup("PX tampa-buraco — importar reserva");
                try
                {
                    _stagingPage = document.AddPages(1);
                    _stagingPage.Name = StagingPageName;
                    _stagingLayer = _stagingPage.CreateLayer(StagingPageName);

                    _stagingPage.Activate();
                    var options = _app.CreateStructImportOptions();
                    options.MaintainLayers = false;

                    // Achado do usuário, 2026-12-01: com Import(...) (a versão simples, void), só 1
                    // das 4 peças do arquivo de reserva chegava de verdade — desagrupar o resultado só
                    // revelava o que já tinha sido trazido (1 objeto), nunca os outros 3. ImportEx(...)
                    // devolve um ICorelImportFilter com Finish() — API confirmada por reflexão sobre
                    // Corel.Interop.VGCore.dll instalado nesta máquina (Reset/Finish/HasDialog/ShowDialog) —
                    // e é o padrão de duas fases do VGCore pra operações de importação; Import(...) pode
                    // devolver antes do Corel terminar de materializar tudo. Troca pra ImportEx + Finish
                    // explícito, pra garantir que o import esteja de fato completo antes de ler/desagrupar.
                    var importFilter = _stagingLayer.ImportEx(path, cdrFilter.cdrCDR, options);
                    importFilter.Finish();

                    // O próprio Import pode embrulhar o conteúdo inteiro do arquivo de reserva num
                    // grupo só, mesmo quando o arquivo em si tem as peças como objetos independentes
                    // (confirmado pelo usuário abrindo o arquivo: 4 objetos nomeados, numa camada só,
                    // sem agrupar). Desagrupa UMA VEZ cada grupo de topo recém-chegado,
                    // promovendo os filhos pra camada — nunca recursivo (um grupo de verdade, com uma
                    // peça só feita de vários objetos, continua intacto; só desfaz o embrulho do Import).
                    foreach (Layer importedLayer in _stagingPage.Layers)
                    {
                        if (importedLayer.IsSpecialLayer) continue;
                        var topShapes = new List<Shape>();
                        for (var i = 1; i <= importedLayer.Shapes.Count; i++) topShapes.Add((Shape)importedLayer.Shapes[i]);
                        foreach (var top in topShapes)
                        {
                            if (top.Type == cdrShapeType.cdrGroupShape) top.UngroupEx();
                        }
                    }
                }
                finally
                {
                    try { originalActivePage?.Activate(); } catch (Exception) { /* página original fechada/apagada — segue. */ }
                    try { originalSelection?.CreateSelection(); } catch (Exception) { /* melhor esforço. */ }
                    document.EndCommandGroup();
                }

                // Lê de TODAS as camadas da página de trabalho, nunca só de _stagingLayer: achado do
                // usuário, 2026-11-30 — um arquivo de reserva confirmado com 4 grupos independentes,
                // numa página só, numa camada só, ainda assim só 1 virava candidata. A página de
                // trabalho é isolada (só esta leitura mexe nela), então não tem risco de pegar
                // conteúdo de outra coisa — só o Import pode ter colocado as formas numa camada que
                // o Corel criou sozinho (ex.: do próprio arquivo de reserva), e não necessariamente em
                // _stagingLayer, apesar de "MaintainLayers = false" e de Import ter sido chamado nela.
                var candidates = new List<FillerPieceCandidate>();
                var shapes = new List<Shape>();
                var iShapes = new List<ICorelShape>();
                foreach (Layer layer in _stagingPage.Layers)
                {
                    if (layer.IsSpecialLayer) continue; // guias/desktop — nunca candidatas.
                    foreach (var piece in new CorelLayerAdapter(layer).Shapes)
                    {
                        var native = ((CorelShapeAdapter)piece).Native;
                        var widthMm = _app.ToMillimeters(native.SizeWidth, document);
                        var heightMm = _app.ToMillimeters(native.SizeHeight, document);
                        if (!(widthMm > 0) || !(heightMm > 0)) continue; // mesma regra do Exportar imagem: sem caixa não entra.
                        candidates.Add(new FillerPieceCandidate(
                            string.IsNullOrWhiteSpace(native.Name) ? "Peça tampa-buraco" : native.Name, widthMm, heightMm));
                        shapes.Add(native);
                        iShapes.Add(piece);
                    }
                }

                if (candidates.Count == 0)
                {
                    message = "nenhuma peça tampa-buraco com caixa válida encontrada no arquivo de reserva.";
                    Discard();
                    return null;
                }

                // Contorno real das candidatas (pedido do usuário, 2026-11-30: "Tentar peças
                // tampa-buraco" também pelo contorno) — melhor esforço: sem contorno legível, as
                // candidatas continuam válidas só pela caixa (ContourShapes fica null, ver
                // FillerPieceFit.TryFitContour).
                try
                {
                    var millimeter = _app.Millimeter(document);
                    var reading = new NestingService().ReadContours(new ShapeListSelection(iShapes), millimeter);
                    candidates = candidates.Select((c, i) => new FillerPieceCandidate(c.Name, c.Width, c.Height, reading.Pieces[i].Shapes)).ToList();
                }
                catch (Exception)
                {
                    // segue só pela caixa.
                }

                _candidateShapes = shapes;
                return new FillerPieceLibraryReadResult(tecidoName, candidates);
            }
            catch (Exception ex)
            {
                message = $"não foi possível importar o arquivo de peças tampa-buraco — {ex.Message}";
                Discard();
                return null;
            }
        }

        /// <summary>Apaga, se existir, uma página "TapaBuraco" deixada por uma execução anterior que
        /// não chegou a chamar <see cref="Discard"/> (ex.: o Corel travou) — nunca acumula páginas de
        /// trabalho no documento do usuário.</summary>
        private static void RemoveLeftoverStagingPage(Document document)
        {
            foreach (Page page in document.Pages)
            {
                if (string.Equals(page.Name, StagingPageName, StringComparison.OrdinalIgnoreCase))
                {
                    try { page.Delete(); }
                    catch (Exception) { /* melhor esforço — segue mesmo assim. */ }
                }
            }
        }

        /// <summary>Apaga a página "TapaBuraco" desta leitura (sempre seguro chamar, mesmo sem nada
        /// aberto) — nunca deixa a página de trabalho no documento do usuário.</summary>
        public void Discard()
        {
            if (_stagingPage != null)
            {
                try
                {
                    var document = _app.ActiveDocument;
                    var originalSelection = _app.ActiveSelectionRange; // precaução — ver ReadCandidates.
                    if (document != null)
                    {
                        document.BeginCommandGroup("PX tampa-buraco — limpar reserva");
                        try { _stagingPage.Delete(); }
                        finally
                        {
                            try { originalSelection?.CreateSelection(); } catch (Exception) { /* melhor esforço. */ }
                            document.EndCommandGroup();
                        }
                    }
                    else
                    {
                        _stagingPage.Delete();
                    }
                }
                catch (Exception)
                {
                    // já apagada (ex.: pelo usuário) — nada a fazer.
                }
            }

            _stagingPage = null;
            _stagingLayer = null;
            _candidateShapes = new List<Shape>();
        }

        /// <summary>Copia as candidatas aceitas (índices de <see cref="ReadCandidates"/>) para
        /// <paramref name="targetLayer"/> (mesmo documento — ver observação de classe), nas posições
        /// já calculadas (<paramref name="placements"/>: centro da peça, na unidade nativa do
        /// documento) — e apaga a página "TapaBuraco" ao final, com ou sem sucesso. A mesma candidata
        /// pode aparecer em mais de um placement (multiplicação): <see cref="IVGShape.CopyToLayer"/>
        /// nunca consome a peça de origem. <c>GroupName</c> (pedido do usuário, 2026-12-02 — "deveria
        /// formar somente um grupo com o nome bloco_… no caso do exemplo") agrupa as peças coladas com
        /// esse mesmo nome num grupo só: junto com o grupo "bloco_…" das peças reais daquela folha, se
        /// já existir em <paramref name="targetLayer"/> (deixa UM grupo, não duas peças soltas ao
        /// lado) — senão, cria um grupo novo só com elas. Null = sem agrupar (modo página/rolo sem
        /// várias áreas, onde as peças reais também ficam soltas).</summary>
        public OperationResult Import(IReadOnlyList<(int CandidateIndex, double CenterX, double CenterY, double RotationDegrees, string? GroupName)> placements,
            Layer targetLayer)
        {
            if (_stagingLayer == null || _candidateShapes.Count == 0)
                return OperationResult.Fail(OperationStatus.ExecutionFailed, "nenhuma peça tampa-buraco lida — calcule de novo.");

            var imported = 0;
            var newShapesByGroup = new Dictionary<string, List<Shape>>();
            try
            {
                foreach (var (index, centerX, centerY, rotationDegrees, groupName) in placements)
                {
                    if (index < 0 || index >= _candidateShapes.Count) continue;

                    var copy = new CorelShapeAdapter(_candidateShapes[index].CopyToLayer(targetLayer));
                    if (rotationDegrees != 0) copy.Rotate(rotationDegrees);
                    copy.PositionX += centerX - copy.CenterX;
                    copy.PositionY += centerY - copy.CenterY;
                    imported++;

                    if (!string.IsNullOrEmpty(groupName))
                    {
                        if (!newShapesByGroup.TryGetValue(groupName!, out var list))
                            newShapesByGroup[groupName!] = list = new List<Shape>();
                        list.Add(copy.Native);
                    }
                }

                foreach (var entry in newShapesByGroup)
                    MergeIntoNamedGroup(targetLayer, entry.Key, entry.Value);
            }
            catch (Exception ex)
            {
                return OperationResult.Fail(OperationStatus.ExecutionFailed,
                    $"importou {imported} peça(s) tampa-buraco antes de um erro — {ex.Message}. Ctrl+Z desfaz o que já foi feito.");
            }
            finally
            {
                Discard();
            }

            return OperationResult.Success($"{imported} peça(s) tampa-buraco importada(s) e posicionada(s). Ctrl+Z desfaz.");
        }

        /// <summary>Junta <paramref name="newShapes"/> (peças tampa-buraco recém-coladas) com o grupo
        /// já existente chamado <paramref name="groupName"/> em <paramref name="targetLayer"/> (o
        /// "bloco_…" das peças reais daquela folha, criado por ApplyAreas/ApplyContourAreas um passo
        /// antes de chamar <see cref="Import"/>) — ou, sem esse grupo (ex.: "Agrupar blocos"
        /// desmarcado), agrupa só as novas entre si. Sempre resulta em NO MÁXIMO um grupo de topo com
        /// esse nome; só 1 peça nova e nenhum grupo existente não forma grupo (nada a juntar).</summary>
        private void MergeIntoNamedGroup(Layer targetLayer, string groupName, List<Shape> newShapes)
        {
            if (newShapes.Count == 0) return;

            Shape? existingGroup = null;
            for (var i = 1; i <= targetLayer.Shapes.Count; i++)
            {
                var candidate = (Shape)targetLayer.Shapes[i];
                if (candidate.Name == groupName) { existingGroup = candidate; break; }
            }

            if (existingGroup == null && newShapes.Count < 2) return;

            var range = _app.CreateShapeRange();
            if (existingGroup != null) range.Add(existingGroup);
            foreach (var shape in newShapes) range.Add(shape);

            var group = range.Group();
            group.Name = groupName;
        }

        /// <summary>Lista fixa de candidatas como <see cref="ICorelSelection"/>, só pra reusar <see
        /// cref="NestingService.ReadContours"/> (mesma leitura de contorno das peças reais).</summary>
        private sealed class ShapeListSelection : ICorelSelection
        {
            public ShapeListSelection(IReadOnlyList<ICorelShape> shapes) => Shapes = shapes;
            public IReadOnlyList<ICorelShape> Shapes { get; }
            public int Count => Shapes.Count;
        }
    }
}
