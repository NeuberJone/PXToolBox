using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using CorelApplication = Corel.Interop.VGCore.Application;
using CorelDocument = Corel.Interop.VGCore.Document;
using PXToolBox.Core.Measurement;
using PXToolBox.Core.Naming;
using PXToolBox.Core.Nesting;
using PXToolBox.Core.Result;
using PXToolBox.Outputs.Abstractions;
using PXToolBox.Outputs.Tools;
using PXToolBoxDev.Corel;
using PXToolBoxDev.Integrations;
using PXToolBoxDev.Favorites;
using PXToolBoxDev.PanelLayout;

namespace PXToolBoxDev
{
    /// <summary>
    /// Painel raiz do add-on PX Tool Box DEV, hospedado pelo CorelDRAW como um item de UI do
    /// tipo "wpfhost" (ver docs/ARCHITECTURE.md e Packaging/AppUI.xslt). Cada botão chama um
    /// serviço de PXToolBox.Outputs através dos adaptadores em Corel/*, nunca manipula COM
    /// diretamente — mantendo a lógica de negócio isolada e testável.
    /// </summary>
    public partial class ControlUI : UserControl
    {
        private readonly CodeToggleService _codeToggle = new CodeToggleService();
        private readonly RenameSelectedObjectsService _renameSelected = new RenameSelectedObjectsService();
        private readonly PieceTypeRenameService _pieceTypeRename = new PieceTypeRenameService();
        private readonly LayerVisibilityService _layerVisibility = new LayerVisibilityService();
        private readonly MeasurementSumService _measurementSum = new MeasurementSumService();
        private readonly GridPreparationService _grid = new GridPreparationService();
        private readonly StandardSizeService _standardSize = new StandardSizeService();
        private readonly SisboltMarkingService _sisboltMarking = new SisboltMarkingService();
        private readonly NestRotationService _nestRotation = new NestRotationService();
        private readonly PieceTypeMarkingService _pieceTypeMarking = new PieceTypeMarkingService();
        private readonly SingleItemGroupService _singleItemGroup = new SingleItemGroupService();
        private readonly RotationResetService _rotationReset = new RotationResetService();
        private readonly TextToCurvesService _textToCurves = new TextToCurvesService();
        private readonly LayerStandardService _layerStandard = new LayerStandardService();
        private readonly MoldToolsService _moldTools = new MoldToolsService(() => MoldSettingsStore.Load().Settings);
        private readonly MoldDefineService _moldDefine;
        private readonly RibanaNamingService _ribanaNaming;
        private readonly MoldLogoPropagationService _moldLogos = new MoldLogoPropagationService(() => MoldSettingsStore.Load().Settings);
        private readonly MoldValidationService _moldValidation = new MoldValidationService(() => MoldSettingsStore.Load().Settings);
        private readonly TapeMeasureService _tapeMeasure = new TapeMeasureService();
        private readonly SliceCutService _sliceCut = new SliceCutService();
        private readonly SliceGuideService _sliceGuides = new SliceGuideService();
        private readonly NestingService _nesting = new NestingService();
        private readonly MoldDuplicationService _moldDuplication = new MoldDuplicationService(() => MoldSettingsStore.Load().Settings);
        private readonly MoldSaveService _moldSave = new MoldSaveService();
        private readonly HorizontalAlignmentLinkService _horizontalAlignmentLink = new HorizontalAlignmentLinkService();
        private readonly MoldPreparationService _mold = new MoldPreparationService();
        private readonly OutputPreparationService _output = new OutputPreparationService();
        private readonly IntersectGroupService _intersectGroup = new IntersectGroupService();
        private readonly PageRenameService _pageRename = new PageRenameService();
        private readonly ListForgeLauncher _listForge = new ListForgeLauncher(
            ListForgeConfigStore.ReadConfiguredPath,
            ListForgeConfigStore.SaveConfiguredPath,
            System.IO.File.Exists,
            StartListForgeProcess);
        private readonly NexorLauncher _nexor = new NexorLauncher(
            NexorConfigStore.ReadConfiguredPath,
            NexorConfigStore.SaveConfiguredPath,
            System.IO.File.Exists,
            StartNexorProcess);

        private CorelApplication? _app;
        private ListForgeIntegrated.ClassicWorkspaceWindow? _listForgeIntegratedWindow;
        private Production.OrderContextWindow? _orderContextWindow;

        public ControlUI()
        {
            InitializeComponent();
            ToTypeCombo.ItemsSource = PieceTypeCode.All.Select(p => p.Code).ToList();
            ToTypeCombo.SelectedIndex = 0;
            MoldPieceTypeCombo.ItemsSource = PieceTypeCode.All.Select(p => $"{p.Code} — {p.DisplayName}").ToList();
            MoldPieceTypeCombo.SelectedIndex = 0;
            RefreshMoldSizes();
            MoldSettingsStore.Changed += () => Dispatcher.BeginInvoke(new Action(RefreshMoldSizes));
            MoldSortCombo.ItemsSource = new[] { "Do maior para o menor", "Do menor para o maior" };
            MoldSortCombo.SelectedIndex = 0;
            MoldDirectionCombo.ItemsSource = new[] { "Vertical", "Horizontal" };
            MoldDirectionCombo.SelectedIndex = 0;
            // Margens da TAG (cm) na unidade do documento, como a distância do Distribuir (mm).
            _moldDefine = new MoldDefineService(() => MoldSettingsStore.Load().Settings,
                cm => _app == null ? cm : _app.FromCentimeters(cm));
            _ribanaNaming = new RibanaNamingService(cm => _app == null ? cm : _app.FromCentimeters(cm));
            MoldCopyDirectionCombo.ItemsSource = new[] { "À esquerda", "À direita", "Acima", "Abaixo" };
            MoldCopyDirectionCombo.SelectedIndex = 0;
            FromTypeCombo.ItemsSource = new[] { AnyTypeLabel }.Concat(PieceTypeCode.All.Select(p => p.Code)).ToList();
            FromTypeCombo.SelectedIndex = 0;

            OutputFolderTextBox.TextChanged += (_, _) => UpdateOutputFolderPreview();
            UseRollSubfolderCheckBox.Checked += (_, _) => UpdateOutputFolderPreview();
            UseRollSubfolderCheckBox.Unchecked += (_, _) => UpdateOutputFolderPreview();
            UpdateOutputFolderPreview();
            UpdateListForgePathText();
            UpdateNexorPathText();
            AppVersionText.Text = $"PX Tool Box DEV • v{ResolveAppVersion()}";

            // SelectionChange (DIVGApplicationEvents, confirmado por reflexão sobre
            // Corel.Interop.VGCore.dll) atualiza o estado do botão de Tamanho Padrão sem
            // polling. Loaded/Unloaded evitam subscription duplicada se este painel for
            // escondido/reexibido pelo host sem destruir a instância (Unloaded sempre
            // desinscreve antes; Loaded reinscreve de forma idempotente via DetachSelectionChange
            // dentro de AttachSelectionChange).
            Loaded += (_, _) => AttachSelectionChange();
            Unloaded += (_, _) => OnPanelUnloaded();

            InitializeFavorites();
            Loaded += (_, _) => AttachFavoritesChanged();
            Unloaded += (_, _) => DetachFavoritesChanged();

            InitializeSectionLayout();
            UpdateRecentOrderContextsButton();
            Loaded += (_, _) => AttachSectionLayoutChanged();
            Unloaded += (_, _) => DetachSectionLayoutChanged();

            Connect();
        }

        // ---- Favoritos (ver Favorites/PanelToolCatalog.cs) ----

        private PanelFavoritesList _favorites = new PanelFavoritesList(null);
        private Dictionary<string, Button> _favoriteSources = new Dictionary<string, Button>();
        private bool _favoritesChangedAttached;
        private bool _savingFavorites;
        private List<string> _visibleFavoriteIds = new List<string>();
        private bool _favoritesShowLabels;
        private bool _loadingFavoritesDisplay;
        private FavoriteDragReorder? _favoriteDrag;

        /// <summary>Liga cada Id estável do catálogo ao botão original da sua seção — só em
        /// memória; o que é gravado é o Id. O botão é achado pelo mesmo Id em
        /// <c>AutomationProperties.AutomationId</c> (todo botão de ferramenta das seções tem um).</summary>
        private void InitializeFavorites()
        {
            _favoriteSources = FindToolButtons(SectionsHost)
                .Where(b => PanelToolCatalog.Find(AutomationProperties.GetAutomationId(b)) != null)
                .ToDictionary(b => AutomationProperties.GetAutomationId(b), b => b);

            foreach (var source in _favoriteSources)
            {
                AttachFavoriteMenu(source.Key, source.Value);
            }

            _favoriteDrag = new FavoriteDragReorder(FavoritesItems, FavoritesDropIndicator, OnFavoriteDropped);
            ReloadFavorites();
        }

        /// <summary>Todos os botões com AutomationId sob <paramref name="root"/> (árvore lógica:
        /// inclui as seções recolhidas, cujo conteúdo ainda não tem árvore visual).</summary>
        internal static IEnumerable<Button> FindToolButtons(DependencyObject root)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                if (child is Button button && !string.IsNullOrEmpty(AutomationProperties.GetAutomationId(button)))
                {
                    yield return button;
                }

                foreach (var nested in FindToolButtons(child))
                {
                    yield return nested;
                }
            }
        }

        private void AttachFavoriteMenu(string toolId, Button original)
        {
            var item = new MenuItem { Style = (Style)FindResource("Px.MenuItem") };
            var menu = new ContextMenu { Style = (Style)FindResource("Px.ContextMenu") };
            menu.Items.Add(item);
            menu.Opened += (_, _) => item.Header = _favorites.Contains(toolId) ? "Remover dos favoritos" : "Adicionar aos favoritos";
            item.Click += (_, _) => ChangeFavorites(f => f.Contains(toolId) ? f.Remove(toolId) : f.Add(toolId));
            original.ContextMenu = menu;
            // "Mostrar últimas camadas ocultadas" passa a maior parte do tempo desabilitado.
            ContextMenuService.SetShowOnDisabled(original, true);
        }

        private void ChangeFavorites(Func<PanelFavoritesList, bool> change)
        {
            if (!change(_favorites))
            {
                return;
            }

            RebuildFavorites();
            try
            {
                _savingFavorites = true;
                ListForgeIntegratedSettingsStore.SavePanelFavorites(_favorites.IdsToPersist);
            }
            catch (Exception ex)
            {
                SetStatus($"Favoritos alterados nesta sessão, mas NÃO salvos: {ex.Message}");
            }
            finally
            {
                _savingFavorites = false;
            }
        }

        private void ReloadFavorites()
        {
            var loaded = ListForgeIntegratedSettingsStore.LoadPanelFavorites();
            _favorites = new PanelFavoritesList(loaded.Ids);
            _favoritesShowLabels = ListForgeIntegratedSettingsStore.LoadPanelFavoritesShowLabels();
            _loadingFavoritesDisplay = true;
            FavoritesShowLabelsCheckBox.IsChecked = _favoritesShowLabels;
            _loadingFavoritesDisplay = false;
            RebuildFavorites();
            if (!string.IsNullOrEmpty(loaded.Notice))
            {
                SetStatus(loaded.Notice);
            }
        }

        private void RebuildFavorites()
        {
            FavoritesItems.Children.Clear();
            var visible = _favorites.Visible.Where(t => _favoriteSources.ContainsKey(t.Id)).ToList();
            _visibleFavoriteIds = visible.Select(t => t.Id).ToList();
            FavoritesEmptyText.Visibility = visible.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            FavoritesShowLabelsCheckBox.Visibility = visible.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

            // Com nome: um botão por linha, na largura da seção (ItemWidth segue o Grid que
            // contém o WrapPanel); só ícone: quadrados que quebram linha.
            if (_favoritesShowLabels && FavoritesItems.Parent is FrameworkElement column)
            {
                FavoritesItems.SetBinding(WrapPanel.ItemWidthProperty, new System.Windows.Data.Binding(nameof(FrameworkElement.ActualWidth)) { Source = column });
            }
            else
            {
                System.Windows.Data.BindingOperations.ClearBinding(FavoritesItems, WrapPanel.ItemWidthProperty);
                FavoritesItems.ClearValue(WrapPanel.ItemWidthProperty);
            }

            var shortcutStyle = (Style)FindResource(_favoritesShowLabels ? "Px.FavoriteLabelButton" : "Px.FavoriteIconButton");
            for (var i = 0; i < visible.Count; i++)
            {
                var tool = visible[i];
                var content = _favoritesShowLabels ? CreateFavoriteLabelContent(tool) : CreateFavoriteIcon(tool);
                var shortcut = FavoriteShortcut.Create(_favoriteSources[tool.Id], tool.Label, content, shortcutStyle);
                shortcut.ContextMenu = CreateFavoriteShortcutMenu(tool, isFirst: i == 0, isLast: i == visible.Count - 1);
                ContextMenuService.SetShowOnDisabled(shortcut, true);
                FavoritesItems.Children.Add(shortcut);
            }
        }

        /// <summary>"Mostrar nomes": ícone (com a marca da seção) e o nome da ferramenta. O nome
        /// acompanha o Foreground do botão, como o ícone (estado ativo do Px.StateButton).</summary>
        private UIElement CreateFavoriteLabelContent(PanelToolCatalog.Tool tool)
        {
            var label = new TextBlock
            {
                Text = tool.Label,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0),
            };
            label.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding(nameof(Control.Foreground))
            {
                RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Button), 1),
            });
            var row = new DockPanel { LastChildFill = true };
            var icon = CreateFavoriteIcon(tool);
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);
            row.Children.Add(label);
            return row;
        }

        private void OnFavoritesShowLabelsChanged(object sender, RoutedEventArgs e)
        {
            if (_loadingFavoritesDisplay) return;

            _favoritesShowLabels = FavoritesShowLabelsCheckBox.IsChecked == true;
            RebuildFavorites();
            try
            {
                _savingFavorites = true;
                ListForgeIntegratedSettingsStore.SavePanelFavoritesShowLabels(_favoritesShowLabels);
            }
            catch (Exception ex)
            {
                SetStatus($"Favoritos: modo de exibição alterado nesta sessão, mas NÃO salvo: {ex.Message}");
            }
            finally
            {
                _savingFavorites = false;
            }
        }

        // Glifo da fonte de ícones do Windows, ou a sigla do botão original (MA/FE/C); "+"
        // âmbar no canto para quem cria algo novo. Cor herdada do botão: segue o estado ativo.
        private UIElement CreateFavoriteIcon(PanelToolCatalog.Tool tool)
        {
            var icon = tool.Icon;
            var symbol = new TextBlock
            {
                Text = icon.Symbol,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.NoWrap,
            };
            // O estilo implícito de TextBlock deste painel fixaria Px.Text: o ícone acompanha o
            // Foreground do botão (Px.StateButton troca para Px.AccentText quando ativo). Remoção
            // (nunca tem estado ativo): sempre vermelho.
            var removal = icon.IsRemoval ? (System.Windows.Media.Brush)FindResource("Px.Removal") : null;
            if (removal != null)
            {
                symbol.Foreground = removal;
            }
            else
            {
                symbol.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding(nameof(Control.Foreground))
                {
                    RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(Button), 1),
                });
            }
            if (icon.IsText)
            {
                symbol.FontWeight = FontWeights.SemiBold;
                // Duas linhas (NO/NU) ou três caracteres não cabem a 12 num quadrado de 36.
                symbol.TextAlignment = TextAlignment.Center;
                if (icon.Symbol.Contains("\n"))
                {
                    symbol.FontSize = 9;
                    symbol.LineHeight = 10;
                    symbol.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
                }
                else
                {
                    symbol.FontSize = 12;
                }
            }
            else
            {
                symbol.FontFamily = (System.Windows.Media.FontFamily)FindResource("Px.IconFont");
                symbol.FontSize = 16;
            }

            UIElement content = symbol;
            var badgeText = BadgeFor(tool);
            if (!string.IsNullOrEmpty(badgeText))
            {
                // Marca da seção (até duas letras, Tool.Badge) presa no canto superior direito do
                // quadrado; o símbolo desce um pouco para as duas não se encostarem (com 11 e
                // margem negativa, "Co"/"Ca" invadiam NO/MA — conferido na renderização).
                var badge = new TextBlock
                {
                    Text = badgeText,
                    FontWeight = FontWeights.Bold,
                    FontSize = removal != null ? 11 : 9,
                    Foreground = removal ?? (System.Windows.Media.Brush)FindResource("Px.Favorite"),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = removal != null ? new Thickness(0, -3, 3, 0) : new Thickness(0, -2, 0, 0),
                };
                if (removal == null)
                {
                    symbol.Margin = new Thickness(0, 7, 0, 0);
                }

                var grid = new Grid { Width = 32, Height = 32 };
                grid.Children.Add(symbol);
                grid.Children.Add(badge);
                content = grid;
            }

            if (removal == null)
            {
                return content;
            }

            // Moldura vermelha ocupando o quadrado do atalho — a diferença visível de longe.
            return new Border
            {
                Width = 32,
                Height = 32,
                CornerRadius = new CornerRadius(3),
                BorderThickness = new Thickness(1.5),
                BorderBrush = removal,
                Background = (System.Windows.Media.Brush)FindResource("Px.RemovalSurface"),
                Child = content,
            };
        }

        // Posições do painel (só os atalhos mostrados). Um favorito conhecido cujo botão não
        // existe neste painel não aparece: a posição é convertida para a da lista inteira.
        private bool OnFavoriteDropped(int from, int insertBefore)
        {
            if (from < 0 || from >= _visibleFavoriteIds.Count) return false;

            var id = _visibleFavoriteIds[from];
            var all = _favorites.Visible.Select(t => t.Id).ToList();
            var target = insertBefore < _visibleFavoriteIds.Count ? all.IndexOf(_visibleFavoriteIds[insertBefore]) : all.Count;
            var changed = false;
            ChangeFavorites(f => changed = f.MoveTo(id, target));
            return changed;
        }

        private ContextMenu CreateFavoriteShortcutMenu(PanelToolCatalog.Tool tool, bool isFirst, bool isLast)
        {
            var menu = new ContextMenu { Style = (Style)FindResource("Px.ContextMenu") };
            menu.Items.Add(FavoriteMenuItem(_favoritesShowLabels ? "Mover para cima" : "Mover para a esquerda", !isFirst, () => ChangeFavorites(f => f.MoveUp(tool.Id))));
            menu.Items.Add(FavoriteMenuItem(_favoritesShowLabels ? "Mover para baixo" : "Mover para a direita", !isLast, () => ChangeFavorites(f => f.MoveDown(tool.Id))));
            menu.Items.Add(FavoriteMenuItem($"Remover dos favoritos (continua em {tool.Section})", true, () => ChangeFavorites(f => f.Remove(tool.Id))));
            return menu;
        }

        private MenuItem FavoriteMenuItem(string header, bool enabled, Action onClick)
        {
            var item = new MenuItem { Header = header, IsEnabled = enabled, Style = (Style)FindResource("Px.MenuItem") };
            item.Click += (_, _) => onClick();
            return item;
        }

        // Importação na tela de Configurações (ou este próprio painel) gravou favoritos.
        private void OnStoredFavoritesChanged()
        {
            if (_savingFavorites) return;
            Dispatcher.BeginInvoke(new Action(ReloadFavorites));
        }

        private void AttachFavoritesChanged()
        {
            if (_favoritesChangedAttached) return;
            ListForgeIntegratedSettingsStore.PanelFavoritesChanged += OnStoredFavoritesChanged;
            _favoritesChangedAttached = true;
        }

        private void DetachFavoritesChanged()
        {
            ListForgeIntegratedSettingsStore.PanelFavoritesChanged -= OnStoredFavoritesChanged;
            _favoritesChangedAttached = false;
        }

        // ---- Layout das seções (ver PanelLayout/PanelSectionCatalog.cs) ----

        private PanelSectionLayout _sectionLayout = PanelSectionLayout.Default();
        private Dictionary<string, Expander> _sectionElements = new Dictionary<string, Expander>();

        // Personalização (PanelLayout/PanelCustomization): nomes, seções criadas, ferramentas
        // movidas. As seções criadas são Expanders montados aqui; as ferramentas movidas viram
        // atalhos completos no fim da seção de destino e o original fica oculto na de origem.
        private PanelCustomization _customization = PanelCustomization.Default();
        private readonly Dictionary<string, Expander> _customSectionElements = new Dictionary<string, Expander>();
        private readonly Dictionary<string, StackPanel> _movedToolPanels = new Dictionary<string, StackPanel>();
        private readonly List<Button> _hiddenByPlacement = new List<Button>();
        private readonly List<UIElement> _hiddenStructure = new List<UIElement>();
        private IReadOnlyDictionary<string, string> _sectionBadges = new Dictionary<string, string>();
        private bool _sectionLayoutChangedAttached;
        private bool _savingSectionLayout;

        private void InitializeSectionLayout()
        {
            _sectionElements = new Dictionary<string, Expander>
            {
                [PanelSectionCatalog.Favorites] = FavoritesSection,
                [PanelSectionCatalog.Grid] = GridSection,
                [PanelSectionCatalog.Assembly] = AssemblySection,
                [PanelSectionCatalog.Validation] = ValidationSection,
                [PanelSectionCatalog.Molds] = MoldsSection,
                [PanelSectionCatalog.Codes] = CodesSection,
                [PanelSectionCatalog.Layers] = LayersSection,
                [PanelSectionCatalog.Output] = OutputSection,
                [PanelSectionCatalog.ToolsPieceType] = PieceTypeSection,
                [PanelSectionCatalog.ToolsObjects] = ObjectsSection,
                [PanelSectionCatalog.ToolsMeasures] = MeasuresSection,
                [PanelSectionCatalog.Lists] = ListsSection,
                [PanelSectionCatalog.Production] = ProductionSection,
                [PanelSectionCatalog.Settings] = SettingsSection,
                [PanelSectionCatalog.Diagnostics] = DiagnosticsSection,
            };

            ReloadSectionLayout();
        }

        private void ReloadSectionLayout()
        {
            var loaded = ListForgeIntegratedSettingsStore.LoadPanelSectionLayout();
            _customization = ListForgeIntegratedSettingsStore.LoadPanelCustomization();
            _sectionLayout = new PanelSectionLayout(loaded.Entries, _customization.CustomSections.Select(s => s.Id));
            ApplySectionLayout();
            if (!string.IsNullOrEmpty(loaded.Notice))
            {
                SetStatus(loaded.Notice);
            }
        }

        /// <summary>
        /// Reordena os MESMOS Expanders em <c>SectionsHost</c> e oculta (Collapsed) os
        /// desmarcados — nada é recriado: campos preenchidos, seções abertas/fechadas, favoritos
        /// e os botões originais (que os atalhos acionam mesmo com a seção oculta) continuam
        /// como estavam. O status do último comando fica depois das seções; quando Diagnóstico é
        /// a última visível, logo antes dela — que é a posição do layout padrão.
        /// </summary>
        private void ApplySectionLayout()
        {
            ApplyCustomization();
            var elements = _sectionElements.Concat(_customSectionElements).ToDictionary(p => p.Key, p => p.Value);
            var ordered = _sectionLayout.Sections.Where(e => elements.ContainsKey(e.Id)).ToList();
            var desired = new List<UIElement>();
            foreach (var entry in ordered)
            {
                var section = elements[entry.Id];
                section.Visibility = entry.Visible && !IsToolFilterActive ? Visibility.Visible : Visibility.Collapsed;
                desired.Add(section);
            }

            var lastVisible = ordered.LastOrDefault(e => e.Visible);
            var statusIndex = lastVisible?.Id == PanelSectionCatalog.Diagnostics ? desired.IndexOf(DiagnosticsSection) : desired.Count;
            desired.Insert(statusIndex, StatusPanel);

            if (SectionsHost.Children.Cast<UIElement>().SequenceEqual(desired))
            {
                return;
            }

            SectionsHost.Children.Clear();
            foreach (var element in desired)
            {
                SectionsHost.Children.Add(element);
            }
        }

        /// <summary>Nomes das seções, seções criadas e ferramentas movidas — refeito por inteiro a
        /// cada mudança (só atalhos e Expanders criados aqui; os originais nunca são recriados).</summary>
        private void ApplyCustomization()
        {
            foreach (var element in _hiddenByPlacement.Cast<UIElement>().Concat(_hiddenStructure))
            {
                element.ClearValue(VisibilityProperty);
            }

            _hiddenByPlacement.Clear();
            _hiddenStructure.Clear();
            foreach (var panel in _movedToolPanels.Values)
            {
                (panel.Parent as Panel)?.Children.Remove(panel);
            }

            _movedToolPanels.Clear();

            // Seções criadas: Expander próprio (some quando a seção é removida).
            var customIds = _customization.CustomSections.Select(s => s.Id).ToList();
            foreach (var gone in _customSectionElements.Keys.Where(id => !customIds.Contains(id)).ToList())
            {
                SectionsHost.Children.Remove(_customSectionElements[gone]);
                _customSectionElements.Remove(gone);
            }

            foreach (var id in customIds.Where(id => !_customSectionElements.ContainsKey(id)))
            {
                _customSectionElements[id] = new Expander { IsExpanded = true };
            }

            // Conteúdo das seções criadas é só o que foi movido para elas: refeito do zero.
            foreach (var section in _customSectionElements.Values)
            {
                section.Content = new StackPanel();
            }

            var all = _sectionElements.Concat(_customSectionElements).ToList();
            foreach (var pair in all)
            {
                pair.Value.Header = _customization.TitleOf(pair.Key);
                var tools = _customization.MovedInto(pair.Key).Where(_favoriteSources.ContainsKey).ToList();
                if (tools.Count == 0 || pair.Value.Content is not Panel content) continue;

                var moved = new StackPanel();
                foreach (var toolId in tools)
                {
                    var original = _favoriteSources[toolId];
                    var tool = PanelToolCatalog.Find(toolId)!;
                    var shortcut = FavoriteShortcut.Create(original, tool.Label, new TextBlock { Text = tool.Label, TextWrapping = TextWrapping.Wrap }, original.Style);
                    AttachFavoriteMenu(toolId, shortcut);
                    moved.Children.Add(shortcut);
                    original.Visibility = Visibility.Collapsed;
                    _hiddenByPlacement.Add(original);
                }

                content.Children.Add(moved);
                _movedToolPanels[pair.Key] = moved;
            }

            foreach (var section in _sectionElements.Values)
            {
                if (section.Content is Panel panel) TidySectionStructure(panel);
            }

            foreach (var section in _customSectionElements.Values.Where(e => ((Panel)e.Content).Children.Count == 0))
            {
                ((Panel)section.Content).Children.Add(new TextBlock
                {
                    Text = "Seção vazia. Em \"Personalizar painel…\", escolha esta seção para as ferramentas que quer aqui.",
                    Style = (Style)FindResource("Px.MutedText"),
                });
            }

            _sectionBadges = _customization.SectionBadges(all.Select(p => p.Key));
            RebuildFavorites();
        }

        /// <summary>
        /// Depois de mover ferramentas para outras seções: um grupo (trecho entre linhas
        /// separadoras) cujos botões foram TODOS movidos perde também o subtítulo — senão sobrava
        /// "Tamanho Padrão" sozinho entre duas linhas, parecendo um botão desabilitado (relato do
        /// usuário, dev.76). Linhas separadoras repetidas, no começo ou no fim também somem.
        /// Campos, textos de estado e qualquer outro conteúdo mantêm o grupo.
        /// </summary>
        private void TidySectionStructure(Panel panel)
        {
            var children = panel.Children.Cast<UIElement>().ToList();
            var segment = new List<UIElement>();

            void CloseSegment()
            {
                var movedAway = 0;
                var keeps = false;
                foreach (var element in segment.Where(e => e is not TextBlock))
                {
                    var tools = element is Button b && !string.IsNullOrEmpty(AutomationProperties.GetAutomationId(b))
                        ? new List<Button> { b }
                        : FindToolButtons(element).ToList();
                    if (tools.Count > 0 && tools.All(_hiddenByPlacement.Contains))
                    {
                        movedAway += tools.Count;
                    }
                    else
                    {
                        keeps = true;
                    }
                }

                if (movedAway > 0 && !keeps)
                {
                    foreach (var element in segment.Where(e => e.Visibility == Visibility.Visible))
                    {
                        element.Visibility = Visibility.Collapsed;
                        _hiddenStructure.Add(element);
                    }
                }

                segment.Clear();
            }

            foreach (var child in children)
            {
                if (child is Separator)
                {
                    CloseSegment();
                    continue;
                }

                segment.Add(child);
            }

            CloseSegment();

            // Linhas separadoras: nenhuma no começo, no fim ou duas seguidas.
            var lastVisibleWasSeparator = true;
            Separator? pending = null;
            foreach (var child in children.Where(c => c.Visibility == Visibility.Visible))
            {
                if (child is Separator separator)
                {
                    if (lastVisibleWasSeparator)
                    {
                        separator.Visibility = Visibility.Collapsed;
                        _hiddenStructure.Add(separator);
                    }
                    else
                    {
                        pending = separator;
                    }

                    lastVisibleWasSeparator = true;
                    continue;
                }

                lastVisibleWasSeparator = false;
                pending = null;
            }

            if (pending != null)
            {
                pending.Visibility = Visibility.Collapsed;
                _hiddenStructure.Add(pending);
            }
        }

        // ---- Buscar ferramenta (topo do painel) ----

        private bool IsToolFilterActive => ToolFilterBox.Text.Trim().Length > 0;

        private void OnToolFilterChanged(object sender, TextChangedEventArgs e) => ApplyToolFilter();

        private void OnClearToolFilter(object sender, RoutedEventArgs e)
        {
            ToolFilterBox.Text = string.Empty;
            ToolFilterBox.Focus();
        }

        private void OnToolFilterKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key != System.Windows.Input.Key.Escape || ToolFilterBox.Text.Length == 0) return;
            ToolFilterBox.Text = string.Empty;
            e.Handled = true;
        }

        /// <summary>Com texto: esconde as seções (sem mexer no layout salvo) e mostra os atalhos das
        /// ferramentas que combinam, por seção, na ordem do painel. Vazio: seções como o layout manda.</summary>
        private void ApplyToolFilter()
        {
            var query = ToolFilterBox.Text.Trim();
            ToolFilterHint.Visibility = ToolFilterBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            ToolFilterClearButton.Visibility = ToolFilterBox.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

            var elements = _sectionElements.Concat(_customSectionElements).ToDictionary(p => p.Key, p => p.Value);
            foreach (var entry in _sectionLayout.Sections.Where(e => elements.ContainsKey(e.Id)))
            {
                elements[entry.Id].Visibility = entry.Visible && query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            }

            ToolFilterResults.Children.Clear();
            ToolFilterResults.Visibility = query.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (query.Length == 0) return;

            var sectionOrder = _sectionLayout.Sections.Select(s => s.Id).ToList();
            var catalogOrder = PanelToolCatalog.All.Select(t => t.Id).ToList();
            int Position(List<string> list, string id) => list.IndexOf(id) is var index && index >= 0 ? index : int.MaxValue;
            var candidates = _favoriteSources
                .Select(source =>
                {
                    var sectionId = _customization.SectionOf(source.Key);
                    return new PanelToolFilter.Candidate(source.Key, PanelToolCatalog.Find(source.Key)!.Label, sectionId,
                        _customization.TitleOf(sectionId), source.Value.ToolTip as string ?? string.Empty);
                })
                .OrderBy(c => Position(sectionOrder, c.SectionId))
                .ThenBy(c => Position(catalogOrder, c.Id));
            var matches = PanelToolFilter.Filter(candidates, query);

            var muted = (Style)FindResource("Px.MutedText");
            if (matches.Count == 0)
            {
                ToolFilterResults.Children.Add(new TextBlock { Text = $"Nenhuma ferramenta com “{query}”. ✕ ou Esc limpa a busca.", Style = muted, TextWrapping = TextWrapping.Wrap });
                return;
            }

            ToolFilterResults.Children.Add(new TextBlock
            {
                Text = $"{matches.Count} ferramenta(s) com “{query}”. Clique no nome da seção para abrir a seção inteira (campos como nome e tamanho ficam lá).",
                Style = muted,
                TextWrapping = TextWrapping.Wrap,
            });
            foreach (var group in matches.GroupBy(m => m.SectionId))
            {
                var sectionId = group.Key;
                var link = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(group.First().SectionTitle))
                {
                    ToolTip = "Limpa a busca e abre esta seção.",
                    Foreground = (System.Windows.Media.Brush)FindResource("Px.Accent"),
                };
                link.Click += (_, _) => GoToSection(sectionId);
                ToolFilterResults.Children.Add(new TextBlock(link) { Style = (Style)FindResource("Px.SectionLabel"), Margin = new Thickness(0, 8, 0, 2) });
                foreach (var match in group)
                {
                    var original = _favoriteSources[match.Id];
                    var shortcut = FavoriteShortcut.Create(original, match.Label, new TextBlock { Text = match.Label, TextWrapping = TextWrapping.Wrap }, original.Style);
                    AutomationProperties.SetAutomationId(shortcut, "filter." + match.Id);
                    // Mesmo menu de "Adicionar/Remover dos favoritos" do botão original (ver
                    // AttachFavoriteMenu) — pedido do usuário (2026-11-25): poder favoritar direto
                    // do resultado da busca, sem precisar abrir a seção onde a ferramenta está.
                    shortcut.ContextMenu = original.ContextMenu;
                    ContextMenuService.SetShowOnDisabled(shortcut, true);
                    ToolFilterResults.Children.Add(shortcut);
                }
            }
        }

        /// <summary>Do resultado da busca para a seção: limpa a busca, abre a seção e rola até ela.</summary>
        private void GoToSection(string sectionId)
        {
            ToolFilterBox.Text = string.Empty;
            var elements = _sectionElements.Concat(_customSectionElements).ToDictionary(p => p.Key, p => p.Value);
            if (!elements.TryGetValue(sectionId, out var section) || section.Visibility != Visibility.Visible)
            {
                SetStatus($"A seção \"{_customization.TitleOf(sectionId)}\" está oculta — mostre-a em \"Personalizar painel…\".");
                return;
            }

            section.IsExpanded = true;
            Dispatcher.BeginInvoke(new Action(section.BringIntoView), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        /// <summary>Para testes: digita na busca e devolve os Ids mostrados, na ordem.</summary>
        public IReadOnlyList<string> SearchToolsForTesting(string query)
        {
            ToolFilterBox.Text = query;
            return ToolFilterResults.Children.OfType<Button>()
                .Select(b => AutomationProperties.GetAutomationId(b).Substring("filter.".Length)).ToList();
        }

        /// <summary>Marca do canto do atalho: "−" para remoção; senão a da seção ONDE a
        /// ferramenta está agora, pelo nome atual.</summary>
        private string BadgeFor(PanelToolCatalog.Tool tool)
        {
            if (tool.Icon.IsRemoval) return "−";
            return _sectionBadges.TryGetValue(_customization.SectionOf(tool.Id), out var badge) ? badge : tool.Badge;
        }

        private void OnCustomizePanel(object sender, RoutedEventArgs e)
        {
            // Sem Owner, como OrderContextPathDialog: o painel é um docker nativo do Corel, não
            // uma Window WPF.
            var window = new PanelCustomizationWindow(_sectionLayout, _customization, SavePanelCustomization);
            if (window.ShowDialog() == true)
            {
                SetStatus("Layout do painel salvo.");
            }
        }

        // Chamado por "Salvar" da janela: grava primeiro e só então aplica — se a gravação
        // falhar, o painel continua como estava e a janela mostra o erro.
        private string? SavePanelCustomization(PanelSectionLayout draft, PanelCustomization customization)
        {
            try
            {
                _savingSectionLayout = true;
                ListForgeIntegratedSettingsStore.SavePanelCustomization(customization, draft.ToPersist());
            }
            catch (Exception ex)
            {
                return $"Não foi possível salvar o layout: {ex.Message} O painel não foi alterado.";
            }
            finally
            {
                _savingSectionLayout = false;
            }

            _customization = customization.Clone().Normalize();
            _sectionLayout = draft;
            ApplySectionLayout();
            return null;
        }

        // Importação de preferências na tela de Configurações gravou um layout.
        private void OnStoredSectionLayoutChanged()
        {
            if (_savingSectionLayout) return;
            Dispatcher.BeginInvoke(new Action(ReloadSectionLayout));
        }

        private void AttachSectionLayoutChanged()
        {
            if (_sectionLayoutChangedAttached) return;
            ListForgeIntegratedSettingsStore.PanelSectionLayoutChanged += OnStoredSectionLayoutChanged;
            _sectionLayoutChangedAttached = true;
        }

        private void DetachSectionLayoutChanged()
        {
            ListForgeIntegratedSettingsStore.PanelSectionLayoutChanged -= OnStoredSectionLayoutChanged;
            _sectionLayoutChangedAttached = false;
        }

        /// <summary>
        /// Lê a versão real embutida no assembly em tempo de build (ver
        /// PXToolBoxWriteVersionInfo em PXToolBox.CorelHost.Dev.csproj, que grava
        /// AssemblyInformationalVersion a partir de -p:PxToolBoxVersion, passado pelo
        /// build-release.ps1). Nunca cravada aqui — numa build local fora do script de
        /// release, o padrão "0.0.0-dev.local" deixa isso óbvio, em vez de mostrar um número de
        /// versão real que não corresponde ao que foi de fato compilado.
        /// </summary>
        private static string ResolveAppVersion() =>
            typeof(ControlUI).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion
            ?? "0.0.0-dev.local";

        /// <summary>Construtor alternativo, caso o host "wpfhost" instancie passando a CorelApplication (ver CorelApplicationLocator).</summary>
        public ControlUI(object app) : this()
        {
            if (app is CorelApplication application)
            {
                SetApp(application);
            }
        }

        private void Connect() => SetApp(CorelApplicationLocator.TryGetRunningApplication());

        private bool _selectionChangeAttached;
        private bool _documentCloseAttached;

        /// <summary>Único ponto que troca <see cref="_app"/> — sempre desinscreve do app
        /// anterior antes de trocar a referência e reinscreve no novo, nunca deixando um
        /// handler "pendurado" numa instância COM antiga nem duplicando a subscription no
        /// mesmo app (ver AttachSelectionChange/DetachSelectionChange).</summary>
        private void SetApp(CorelApplication? newApp)
        {
            DetachSelectionChange();
            _app = newApp;
            AttachSelectionChange();
            UpdateConnectionStatus();
            UpdateStandardSizeButtonState();
            UpdateRestoreHiddenLayersButtonState();
        }

        /// <summary>DIVGApplicationEvents.SelectionChange (confirmado por reflexão sobre
        /// Corel.Interop.VGCore.dll) — evento sem parâmetros; quem recebe deve reconsultar a
        /// seleção atual. Idempotente: nunca duplica se já estiver inscrito.</summary>
        private void AttachSelectionChange()
        {
            if (_app == null || _selectionChangeAttached) return;
            try
            {
                _app.SelectionChange += OnCorelSelectionChange;
                _selectionChangeAttached = true;
                _app.DocumentClose += OnCorelDocumentClose;
                _documentCloseAttached = true;
            }
            catch
            {
                // Evento indisponível nesta instância/versão — Alternar/Atualizar continuam
                // funcionando normalmente (não dependem deste evento); só a atualização
                // automática do estado do botão fica sem esse gatilho.
            }
        }

        private void DetachSelectionChange()
        {
            if (_app != null && _selectionChangeAttached)
            {
                try { _app.SelectionChange -= OnCorelSelectionChange; }
                catch { /* app já encerrado/desconectado — nada a desinscrever de verdade */ }
            }
            if (_app != null && _documentCloseAttached)
            {
                try { _app.DocumentClose -= OnCorelDocumentClose; }
                catch { /* idem */ }
            }
            _selectionChangeAttached = false;
            _documentCloseAttached = false;
        }

        // Mesma thread STA do host (nenhum outro handler deste arquivo usa Dispatcher.Invoke
        // pra chamar COM — este painel já roda inteiro na thread do CorelDRAW).
        private void OnCorelSelectionChange() => UpdateStandardSizeButtonState();

        private void UpdateConnectionStatus()
        {
            if (_app == null)
            {
                DocStateText.Text = "Não conectado ao CorelDRAW.";
                DiagnosticsText.Text = "Não conectado ao CorelDRAW (ver CorelApplicationLocator).";
                return;
            }

            var document = _app.ActiveDocument;
            DocStateText.Text = document == null
                ? "Nenhum documento aberto."
                : "Documento aberto.";
            DiagnosticsText.Text = $"Conectado ao CorelDRAW ({_app.Version}).";
        }

        /// <summary>Reflete o estado real da seleção na aparência do botão Alternar Tamanho
        /// Padrão (Tag → Px.StateButton); a dica e o nome de acessibilidade dizem o estado em
        /// texto. Chamado no connect/reconnect, depois de cada operação (RunWithWorkspace) e a
        /// cada SelectionChange — nunca faz polling.</summary>
        private void UpdateStandardSizeButtonState()
        {
            StandardSizeSelectionState state;
            try
            {
                if (_app == null || _app.ActiveDocument == null)
                {
                    state = StandardSizeSelectionState.Unavailable;
                }
                else
                {
                    var selection = new CorelWorkspaceAdapter(_app).ActiveSelection;
                    state = _standardSize.InspectSelection(selection);
                }
            }
            catch
            {
                // Falha ao consultar app/documento/seleção — nunca apresentado como "inativo"
                // (fingiria desmarcado quando a resposta real é "não sei").
                state = StandardSizeSelectionState.Unknown;
            }

            ShowSelectionState(ToggleStandardSizeButton, state, "Tamanho Padrão",
                "Adiciona ou remove a propriedade Tamanho Padrão dos objetos selecionados.");
            UpdateSisboltMarkingButtonStates();
        }

        /// <summary>Mesmo tratamento do Tamanho Padrão para as marcações do SISBolt (Esticar,
        /// Ignorar métricas, Mão Livre) e para os botões de código NO/NU/AP/TS (ativo = o objeto
        /// selecionado já tem esse nome) — chamado junto com ele (seleção, conexão, depois de
        /// cada operação). Atalhos dos Favoritos seguem o Tag do botão original.</summary>
        private void UpdateSisboltMarkingButtonStates()
        {
            ICorelSelection? selection = null;
            var failed = false;
            try
            {
                if (_app != null && _app.ActiveDocument != null)
                {
                    selection = new CorelWorkspaceAdapter(_app).ActiveSelection;
                }
            }
            catch
            {
                failed = true;
            }

            StandardSizeSelectionState StateOf(SisboltMarking marking)
            {
                if (failed) return StandardSizeSelectionState.Unknown;
                try { return _sisboltMarking.InspectSelection(selection, marking); }
                catch { return StandardSizeSelectionState.Unknown; }
            }

            ShowSelectionState(StretchToMoldButton, StateOf(SisboltMarking.StretchToMold), "Esticar no Tamanho do Molde",
                "Liga ou desliga a marcação STRETCH_PROPS nos objetos selecionados — o objeto é esticado no tamanho do molde na montagem; o tamanho não muda agora. Desligar remove a marcação. Preserva Tamanho Padrão e as demais propriedades.");
            ShowSelectionState(IgnoreVariableMetricsButton, StateOf(SisboltMarking.IgnoreVariableMetrics), "Ignorar métricas da variável",
                "Liga ou desliga a marcação que ignora as métricas da variável nos textos de variável selecionados (ex.: NO). Desligar remove a marcação. Não muda texto, nome nem geometria.");
            ShowSelectionState(FreeHandButton, StateOf(SisboltMarking.FreeHand), "Mão Livre",
                "Liga ou desliga a marcação FREE_HAND_PROPS nos textos selecionados com o nome NO, NU, AP ou TS (só eles podem ser ligados). Desligar remove a marcação. Não muda texto, nome nem geometria.");

            StandardSizeSelectionState CodeState(ObjectCode code)
            {
                if (failed) return StandardSizeSelectionState.Unknown;
                try { return _codeToggle.InspectSelection(selection, code); }
                catch { return StandardSizeSelectionState.Unknown; }
            }

            ShowSelectionState(ToggleNoButton, CodeState(ObjectCode.No), "NO",
                "Ativo quando o objeto selecionado já tem o nome 'NO'. Clicar alterna para 'Texto Nome' (e vice-versa).");
            ShowSelectionState(ToggleNuButton, CodeState(ObjectCode.Nu), "NU",
                "Ativo quando o objeto selecionado já tem o nome 'NU'. Clicar alterna para 'Texto Número' (e vice-versa).");
            ShowSelectionState(ToggleApButton, CodeState(ObjectCode.Ap), "AP",
                "Ativo quando o objeto selecionado já tem o nome 'AP'. Clicar alterna para 'Texto Apelido' (e vice-versa).");
            ShowSelectionState(ToggleTsButton, CodeState(ObjectCode.Ts), "TS",
                "Ativo quando o objeto selecionado já tem o nome 'TS'. Clicar alterna para 'Texto Tipo Sanguíneo' (e vice-versa).");

            StandardSizeSelectionState RotationState(ContourNester.Rotations? rotation)
            {
                if (failed) return StandardSizeSelectionState.Unknown;
                try { return _nestRotation.InspectSelection(selection, rotation); }
                catch { return StandardSizeSelectionState.Unknown; }
            }

            const string rotationNote = " Clique de novo pra desligar (a peça volta a herdar do tecido). 0° = a peça como está desenhada. O tecido (perfil do encaixe) pode limitar. Grava só uma propriedade do PX na peça: nome, tamanho e as outras marcações (Tamanho Padrão, Mão Livre…) não mudam.";
            ShowSelectionState(NestRotationFixedButton, RotationState(ContourNester.Rotations.None), "Giro no encaixe: não girar",
                "As peças selecionadas nunca giram no encaixe." + rotationNote);
            ShowSelectionState(NestRotationHalfTurnButton, RotationState(ContourNester.Rotations.HalfTurn), "Giro no encaixe: girar 180°",
                "As peças selecionadas podem virar de cabeça para baixo no encaixe pelo contorno (pela caixa, 180° não muda nada)." + rotationNote);
            ShowSelectionState(NestRotationQuarterTurnsButton, RotationState(ContourNester.Rotations.QuarterTurns), "Giro no encaixe: girar 90°",
                "As peças selecionadas podem girar 90°, 180° e 270° no encaixe (ex.: mangas e golas)." + rotationNote);
            ShowSelectionState(NestRotationFreeButton, RotationState(ContourNester.Rotations.FreeAngle), "Giro no encaixe: não travar ângulo",
                "As peças selecionadas testam vários ângulos no encaixe pelo contorno (de 15° em 15°, não só 90°/180°/270°); pela caixa, vale o mesmo que girar 90°." + rotationNote);

            StandardSizeSelectionState MarkingState(PieceTypeCode type)
            {
                if (failed) return StandardSizeSelectionState.Unknown;
                try { return _pieceTypeMarking.InspectSelection(selection, type); }
                catch { return StandardSizeSelectionState.Unknown; }
            }

            const string pieceTypeMarkingNote = " Clique de novo pra remover a marcação. Grava uma propriedade própria do PX na peça — nunca no nome: convive com qualquer nome e com “Alterar Tipo de Peça” (que só renomeia). Nome, tamanho e as outras marcações não mudam.";
            ShowSelectionState(MarkPieceTypeCam1Button, MarkingState(PieceTypeCode.Cam1), "Marcar tipo: Camisa Manga Curta", "Marca as peças selecionadas como “Camisa Manga Curta” (CAM1)." + pieceTypeMarkingNote);
            ShowSelectionState(MarkPieceTypeCam2Button, MarkingState(PieceTypeCode.Cam2), "Marcar tipo: Camisa Manga Longa", "Marca as peças selecionadas como “Camisa Manga Longa” (CAM2)." + pieceTypeMarkingNote);
            ShowSelectionState(MarkPieceTypeReg1Button, MarkingState(PieceTypeCode.Reg1), "Marcar tipo: Regata", "Marca as peças selecionadas como “Regata” (REG1)." + pieceTypeMarkingNote);
            ShowSelectionState(MarkPieceTypeCol1Button, MarkingState(PieceTypeCode.Col1), "Marcar tipo: Colete", "Marca as peças selecionadas como “Colete” (COL1)." + pieceTypeMarkingNote);
            ShowSelectionState(MarkPieceTypeCal1Button, MarkingState(PieceTypeCode.Cal1), "Marcar tipo: Calça", "Marca as peças selecionadas como “Calça” (CAL1)." + pieceTypeMarkingNote);
            ShowSelectionState(MarkPieceTypeSho1Button, MarkingState(PieceTypeCode.Sho1), "Marcar tipo: Short", "Marca as peças selecionadas como “Short” (SHO1)." + pieceTypeMarkingNote);
        }

        /// <summary>Tag → Px.StateButton (ativo = cor de acento; misto = só a borda); dica e
        /// nome de acessibilidade dizem o estado em texto.</summary>
        private static void ShowSelectionState(Button button, StandardSizeSelectionState state, string label, string description)
        {
            button.Tag = state switch
            {
                StandardSizeSelectionState.AllMarked => "Active",
                StandardSizeSelectionState.Mixed => "Mixed",
                _ => null,
            };
            var stateText = state switch
            {
                StandardSizeSelectionState.Unavailable => "indisponível (sem documento ou seleção)",
                StandardSizeSelectionState.AllMarked => "ATIVO nesta seleção",
                StandardSizeSelectionState.NoneMarked => "inativo nesta seleção",
                StandardSizeSelectionState.Mixed => "MISTO nesta seleção (só parte dos objetos)",
                StandardSizeSelectionState.Unknown => "estado desconhecido (falha ao ler)",
                _ => "",
            };
            button.ToolTip = $"{label}: {stateText}. {description}";
            System.Windows.Automation.AutomationProperties.SetHelpText(button, $"{label}: {stateText}");
        }

        private void UpdateOutputFolderPreview()
        {
            var machineDefault = OutputFolderConfigStore.ReadConfiguredPath();
            var effective = EffectiveOutputFolder();
            var origin = !string.IsNullOrWhiteSpace(OutputFolderTextBox.Text) ? "digitada acima"
                : machineDefault != null ? "padrão desta máquina"
                : "padrão original";
            if (RollSubfolder() != null)
            {
                origin += " + subpasta do rolo";
            }
            OutputFolderPreviewText.Text = $"Destino: {effective} ({origin})";
            OutputFolderPreviewText.ToolTip = effective;
            ResetDefaultOutputFolderButton.IsEnabled = machineDefault != null;
            ResetDefaultOutputFolderButton.ToolTip = machineDefault != null
                ? $"Apaga a pasta padrão desta máquina ({machineDefault}) e volta a usar {OutputPreparationService.DefaultOutputFolder}."
                : $"Nenhuma pasta padrão definida nesta máquina — já vale {OutputPreparationService.DefaultOutputFolder}.";
            UpdateReplacementModePreview();
        }

        /// <summary>Habilitado só com registro em memória; a dica explica o motivo quando não
        /// há. Antes, descarta o registro se o documento de origem não está mais aberto (só lê
        /// Application.Documents); camadas são verificadas no clique.</summary>
        private void UpdateRestoreHiddenLayersButtonState()
        {
            try
            {
                if (_app != null && _layerVisibility.LastHidden != null)
                {
                    _layerVisibility.DiscardIfSourceClosed(new CorelWorkspaceAdapter(_app).OpenDocuments);
                }
            }
            catch
            {
                // Falha ao ler os documentos abertos — o clique refaz a verificação.
            }

            var record = _layerVisibility.LastHidden;
            RestoreHiddenLayersButton.IsEnabled = record != null;
            RestoreHiddenLayersButton.ToolTip = record == null
                ? _layerVisibility.UnavailableReason
                  ?? "Indisponível: nenhuma camada foi ocultada por \"Ocultar camadas dos objetos selecionados\" nesta sessão."
                : $"Mostra de novo só as {record.Entries.Count} camada(s) ocultada(s) pela última operação ({string.Join(", ", record.Entries.Select(x => x.LayerName))}) no documento \"{record.DocumentName}\", que precisa estar ativo. Não mostra outras camadas. Registro só nesta sessão — fechar o documento o descarta. Desfazível com Ctrl+Z.";
        }

        // Painel fechado/descarregado: sem DocumentClose inscrito, o registro não seria mais
        // mantido em dia — solta as referências de sessão (sem ReleaseComObject; ver
        // LayerVisibilityService.ReleaseSessionState).
        private void OnPanelUnloaded()
        {
            DetachSelectionChange();
            if (_layerVisibility.LastHidden != null)
            {
                _layerVisibility.ReleaseSessionState("Indisponível: o painel foi fechado depois da última ocultação — registro descartado.");
            }
            UpdateRestoreHiddenLayersButtonState();
        }

        // DIVGApplicationEvents.DocumentClose(Document Doc), confirmado por reflexão. Só
        // compara a identidade do documento que está fechando com a do registro.
        private void OnCorelDocumentClose(CorelDocument doc)
        {
            _layerVisibility.OnDocumentClosed(doc);
            UpdateRestoreHiddenLayersButtonState();
        }

        /// <summary>Subpasta do rolo, se houver contexto carregado e a opção estiver marcada.</summary>
        private string? RollSubfolder() =>
            _loadedOrderContext != null && UseRollSubfolderCheckBox.IsChecked == true
                ? Production.OrderContextSummary.RollFolderName(_loadedOrderContext)
                : null;

        private string EffectiveOutputFolder() =>
            OutputPreparationService.WithSubfolder(
                OutputPreparationService.ResolveOutputFolder(OutputFolderTextBox.Text, OutputFolderConfigStore.ReadConfiguredPath()),
                RollSubfolder());

        private void RunOnSelection(string commandName, Func<ICorelWorkspace, OperationResult> operation) =>
            RunWithWorkspace(commandName, (ws, _) => operation(ws));

        private void RunOnDocument(string commandName, Func<ICorelDocument, OperationResult> operation) =>
            RunWithWorkspace(commandName, (_, doc) => operation(doc));

        private void RunOnActivePage(string commandName, Func<ICorelPage, OperationResult> operation) =>
            RunWithWorkspace(commandName, (_, doc) => operation(doc.ActivePage));

        /// <summary>Roda a operação como um único passo de Desfazer e mostra o resultado no
        /// status. Devolve o resultado (null se não chegou a rodar: sem conexão/documento ou
        /// exceção) — a maioria dos chamadores ignora.</summary>
        private OperationResult? RunWithWorkspace(string commandName, Func<ICorelWorkspace, ICorelDocument, OperationResult> operation)
        {
            if (_app == null)
            {
                Connect();
            }

            if (_app == null)
            {
                SetStatus($"{commandName}: não conectado ao CorelDRAW.");
                return null;
            }

            var document = _app.ActiveDocument;
            if (document == null)
            {
                SetStatus($"{commandName}: nenhum documento aberto.");
                return null;
            }

            var workspace = new CorelWorkspaceAdapter(_app);
            var documentAdapter = new CorelDocumentAdapter(document);

            // Agrupa a operação como um único passo de desfazer. EndCommandGroup é sempre
            // chamado (inclusive em falha) — mas isso não desfaz sozinho o que já rodou; cada
            // serviço de Outputs valida pré-condições antes de alterar o documento para reduzir
            // o risco de deixar estado parcial em caso de erro (ver docs/ARCHITECTURE.md).
            document.BeginCommandGroup(commandName);
            try
            {
                var result = operation(workspace, documentAdapter);
                SetStatus($"{commandName}: {result.Message}");
                return result;
            }
            catch (Exception ex)
            {
                // Pedido do usuário, 2026-11-30 (depois de uma "Falha inesperada" sem detalhe o
                // bastante pra diagnosticar de um print): grava tipo + pilha em
                // PxLogger.CurrentLogPath (nunca a mensagem — pode ecoar dado do usuário, ver
                // PxLogger) pra toda falha inesperada de um comando do painel, não só do Integrado.
                PxLogger.Error(commandName, "Falha inesperada em comando do painel.", ex);
                SetStatus($"{commandName}: falha inesperada — {ex.Message}");
                return OperationResult.Fail(OperationStatus.ExecutionFailed, $"Falha inesperada — {ex.Message}");
            }
            finally
            {
                document.EndCommandGroup();
                UpdateConnectionStatus();
                UpdateStandardSizeButtonState();
                UpdateRestoreHiddenLayersButtonState();
            }
        }

        private void SetStatus(string message)
        {
            StatusText.Text = $"{DateTime.Now:HH:mm:ss}  {message}";
            StatusPanel.Visibility = Visibility.Visible;
        }
    }
}
