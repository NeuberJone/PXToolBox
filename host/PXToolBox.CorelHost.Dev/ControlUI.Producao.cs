using PXToolBoxDev.Integrations;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace PXToolBoxDev
{
    // Seção "Produção" do painel (ver ControlUI.xaml: ProductionSection; integração com o Nexor).
    public partial class ControlUI
    {
        /// <summary>
        /// "Abrir Nexor ↗" — primeira etapa da integração com Produção (ver AGENTS.md). Mesmo
        /// padrão de OnOpenListForgeStandalone: deliberadamente NÃO passa por
        /// RunWithWorkspace/Connect — o Nexor é um app externo e deve abrir mesmo sem documento
        /// (ou sem conexão) com o CorelDRAW. Nenhuma interface do Nexor é incorporada, nenhum
        /// dado de pedido é lido/compartilhado e nexor.db nunca é tocado por este botão.
        /// </summary>
        private void OnOpenNexor(object sender, RoutedEventArgs e)
        {
            var result = _nexor.TryOpenConfigured();
            if (result.Status == NexorLaunchStatus.NeedsPathSelection)
            {
                PromptForNexorPathAndOpen(result.Message);
                return;
            }

            ReportNexorResult(result);
        }

        private void OnLocateNexorExecutable(object sender, RoutedEventArgs e) => PromptForNexorPathAndOpen(null);

        private void PromptForNexorPathAndOpen(string? reasonForPrompt)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Executável (*.exe)|*.exe",
                Title = "Localizar executável do Nexor",
                CheckFileExists = true
            };

            var currentPath = NexorConfigStore.ReadConfiguredPath();
            if (!string.IsNullOrWhiteSpace(currentPath))
            {
                try
                {
                    dialog.InitialDirectory = System.IO.Path.GetDirectoryName(currentPath);
                }
                catch (ArgumentException)
                {
                    // Caminho antigo malformado — ignora e abre o seletor sem pasta inicial.
                }
            }

            if (dialog.ShowDialog() != true)
            {
                SetStatus(reasonForPrompt == null
                    ? "Localizar Nexor: seleção cancelada — nenhum caminho foi alterado."
                    : $"Abrir Nexor: {reasonForPrompt} Seleção cancelada — nenhum caminho foi alterado.");
                return;
            }

            ReportNexorResult(_nexor.OpenWithSelectedPath(dialog.FileName));
        }

        private void ReportNexorResult(NexorLaunchResult result)
        {
            SetStatus($"Nexor: {result.Message}");
            UpdateNexorPathText();
        }

        private void UpdateNexorPathText()
        {
            var configured = NexorConfigStore.ReadConfiguredPath();
            NexorPathText.Text = string.IsNullOrWhiteSpace(configured)
                ? "Nenhum caminho do Nexor configurado ainda."
                : $"Caminho configurado: {configured}";
            NexorPathText.ToolTip = configured;
        }

        // O contexto carregado é da SESSÃO do painel, só em memória e só para consulta (ver
        // Integrations/OrderContextService.cs e docs/integrations/nexor-order-context.md): o
        // resumo na seção Produção o mostra; a janela de detalhes só exibe o mesmo objeto. Uma
        // importação nova só o substitui quando dá certo — cancelar ou falhar mantém o anterior.
        private Integrations.OrderContextService.OrderContext? _loadedOrderContext;

        // Arquivo de onde veio o contexto carregado — só para marcar o item em "Recentes".
        private string? _loadedOrderContextPath;

        // Saídas salvas com o contexto carregado (resultado de execução, PX → Nexor) — também só
        // da sessão, em memória, até o usuário exportar o arquivo.
        private readonly Integrations.ExecutionResultService.Session _executionResult = new Integrations.ExecutionResultService.Session();

        /// <summary>
        /// "Carregar contexto de produção…" (o Nexor não tem pedido comercial formal — isto é um
        /// trabalho de impressão dentro de um rolo). Deliberadamente NÃO passa por
        /// RunWithWorkspace/Connect — funciona sem documento aberto no CorelDRAW.
        /// </summary>
        private void OnLoadOrderContextClick(object sender, RoutedEventArgs e) => PromptForOrderContextFileAndLoad();

        private void PromptForOrderContextFileAndLoad()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Carregar contexto de produção (Nexor)",
                Filter = "Arquivo JSON (*.json)|*.json",
            };
            if (dialog.ShowDialog() != true)
            {
                ReportOrderContextNotReplaced("seleção cancelada");
                return;
            }

            string json;
            try
            {
                json = System.IO.File.ReadAllText(dialog.FileName);
            }
            catch (Exception ex)
            {
                ReportOrderContextNotReplaced($"não foi possível ler o arquivo — {ex.Message}");
                return;
            }

            var validation = Integrations.OrderContextService.Validate(json);
            if (!validation.IsValid)
            {
                ReportOrderContextNotReplaced(validation.FailureReason!);
                return;
            }

            SetLoadedOrderContext(validation.Context!, dialog.FileName);
        }

        /// <summary>
        /// "Colar caminho do contexto…" — alternativa ao seletor (ver
        /// Production/OrderContextPathDialog): mesma validação, mesmo caráter só leitura/só
        /// memória, mesma regra de só substituir em caso de sucesso.
        /// </summary>
        private void OnPasteOrderContextPathClick(object sender, RoutedEventArgs e)
        {
            var dialog = new Production.OrderContextPathDialog();
            if (dialog.ShowDialog() != true)
            {
                ReportOrderContextNotReplaced("cancelado");
                return;
            }

            SetLoadedOrderContext(dialog.ResultContext!, dialog.ResultPath);
        }

        /// <summary>
        /// "Recentes…": menu com os últimos arquivos carregados (OrderContextHistoryStore). Abre
        /// onde está o mouse — funciona igual pelo atalho dos Favoritos, com a seção recolhida.
        /// </summary>
        private void OnShowRecentOrderContexts(object sender, RoutedEventArgs e)
        {
            var entries = Integrations.OrderContextHistoryStore.Load();
            if (entries.Count == 0)
            {
                UpdateRecentOrderContextsButton();
                SetStatus("Contexto de produção: nenhum contexto recente nesta máquina.");
                return;
            }

            var menu = new ContextMenu
            {
                Style = (Style)FindResource("Px.ContextMenu"),
                Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint,
            };
            foreach (var entry in entries)
            {
                var path = entry.Path;
                var isLoaded = string.Equals(path, _loadedOrderContextPath, StringComparison.OrdinalIgnoreCase);
                var item = new MenuItem
                {
                    Header = RecentOrderContextHeader(entry, isLoaded),
                    Style = (Style)FindResource("Px.MenuItem"),
                    ToolTip = path,
                };
                item.Click += (_, _) => LoadOrderContextFromHistory(path);
                menu.Items.Add(item);
            }

            menu.Items.Add(new Separator());
            var clear = new MenuItem { Header = "Limpar lista de recentes", Style = (Style)FindResource("Px.MenuItem") };
            clear.Click += (_, _) => ChangeOrderContextHistory(Integrations.OrderContextHistoryStore.Clear, "Lista de contextos recentes limpa (os arquivos .json não foram tocados).");
            menu.Items.Add(clear);
            menu.IsOpen = true;
        }

        private UIElement RecentOrderContextHeader(Integrations.OrderContextHistoryStore.Entry entry, bool isLoaded)
        {
            var name = System.IO.Path.GetFileName(entry.Path);
            var folder = ShortFolder(System.IO.Path.GetDirectoryName(entry.Path) ?? "");
            var when = entry.LoadedAtUtc == DateTimeOffset.MinValue ? "" : $" · {entry.LoadedAtUtc.ToLocalTime():dd/MM HH:mm}";
            var panel = new StackPanel { MaxWidth = 320 };
            panel.Children.Add(new TextBlock
            {
                Text = isLoaded ? $"{name} (carregado)" : name,
                FontWeight = isLoaded ? FontWeights.SemiBold : FontWeights.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            panel.Children.Add(new TextBlock
            {
                Text = folder + when,
                Style = (Style)FindResource("Px.MutedText"),
                Margin = new Thickness(0),
                TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
            return panel;
        }

        // Início (unidade/servidor) e as duas últimas pastas — o caminho inteiro fica na dica.
        internal static string ShortFolder(string folder)
        {
            var parts = folder.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length <= 3) return folder;

            var start = folder.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\" + parts[0] : parts[0];
            return $@"{start}\…\{parts[parts.Length - 2]}\{parts[parts.Length - 1]}";
        }

        /// <summary>Mesmo caminho de "Colar caminho do contexto": lê e valida agora; falhar
        /// mantém o contexto anterior. Arquivo sumido: oferece tirar da lista (pasta de rede
        /// desconectada também cai aqui — por isso pergunta, nunca remove sozinho).</summary>
        private void LoadOrderContextFromHistory(string path)
        {
            var result = Integrations.OrderContextPathLoader.Load(path);
            if (result.IsValid)
            {
                SetLoadedOrderContext(result.Context!, result.NormalizedPath);
                return;
            }

            ReportOrderContextNotReplaced(result.FailureReason!);
            if (System.IO.File.Exists(path) || System.IO.Directory.Exists(path)) return;

            var choice = MessageBox.Show(
                $"O arquivo não foi encontrado:\n{path}\n\nSe estiver numa pasta de rede, ela pode só estar desconectada. Tirar este item da lista de recentes? (Nada mais é apagado.)",
                "PX Tool Box DEV",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (choice == MessageBoxResult.Yes)
            {
                ChangeOrderContextHistory(() => Integrations.OrderContextHistoryStore.Remove(path), "Item tirado da lista de contextos recentes.");
            }
        }

        private void ChangeOrderContextHistory(Func<IReadOnlyList<Integrations.OrderContextHistoryStore.Entry>> change, string? doneMessage)
        {
            try
            {
                change();
                if (doneMessage != null) SetStatus(doneMessage);
            }
            catch (Exception ex)
            {
                SetStatus($"Não foi possível atualizar a lista de contextos recentes: {ex.Message}");
            }

            UpdateRecentOrderContextsButton();
        }

        private void UpdateRecentOrderContextsButton() =>
            RecentOrderContextsButton.IsEnabled = Integrations.OrderContextHistoryStore.Load().Count > 0;

        private void ReportOrderContextNotReplaced(string reason)
        {
            reason = reason.TrimEnd('.', ' ');
            SetStatus(_loadedOrderContext == null
                ? $"Contexto de produção: {reason}."
                : $"Contexto de produção: {reason} — o contexto anterior continua carregado.");
        }

        /// <summary>Só depois de uma validação bem-sucedida: troca o contexto da sessão,
        /// atualiza o resumo e, se a janela de detalhes estiver aberta, ela também.</summary>
        private void SetLoadedOrderContext(Integrations.OrderContextService.OrderContext context, string? sourcePath)
        {
            _loadedOrderContext = context;
            _loadedOrderContextPath = sourcePath;
            _executionResult.SetContext(context);
            UpdateOrderContextSummary();
            if (_orderContextWindow != null && _orderContextWindow.IsLoaded)
            {
                _orderContextWindow.LoadContext(context);
            }

            SetStatus("Contexto de produção carregado — resumo na seção Produção; \"Ver detalhes\" mostra tudo.");
            if (!string.IsNullOrEmpty(sourcePath))
            {
                // Só o caminho; uma falha aqui não desfaz o carregamento.
                ChangeOrderContextHistory(() => Integrations.OrderContextHistoryStore.Record(sourcePath!, DateTimeOffset.UtcNow), null);
            }
        }

        private void UpdateOrderContextSummary()
        {
            var context = _loadedOrderContext;
            OrderContextSummaryPanel.Visibility = context == null ? Visibility.Collapsed : Visibility.Visible;
            ShowOrderContextDetailsButton.IsEnabled = context != null;
            ClearOrderContextButton.IsEnabled = context != null;
            var hasSuggestion = context != null && Production.OrderContextSummary.SuggestLayoutName(context) != null;
            UseOrderContextLayoutNameButton.IsEnabled = hasSuggestion;
            UseOrderContextRenameButton.IsEnabled = hasSuggestion;
            NameActivePageFromContextButton.IsEnabled = hasSuggestion;
            UseRollSubfolderCheckBox.IsEnabled = context != null;
            UpdateOutputFolderPreview();
            var outputCount = context == null ? 0 : _executionResult.Outputs.Count;
            ExportExecutionResultButton.IsEnabled = outputCount > 0;
            OrderContextOutputsText.Text = outputCount == 0
                ? "Nenhuma saída salva com este contexto nesta sessão."
                : $"Saídas salvas nesta sessão: {outputCount} ({string.Join(", ", _executionResult.Outputs.Select(o => o.Label))}).";
            if (context == null)
            {
                OrderContextRollText.Text = "";
                OrderContextJobText.Text = "";
                OrderContextPedidoText.Text = "";
                OrderContextExportedText.Text = "";
                return;
            }

            var summary = Production.OrderContextSummary.Build(context);
            OrderContextRollText.Text = summary.RollLine;
            OrderContextJobText.Text = summary.JobLine;
            OrderContextPedidoText.Text = summary.PedidoLine ?? "";
            OrderContextPedidoText.Visibility = summary.PedidoLine == null ? Visibility.Collapsed : Visibility.Visible;
            OrderContextExportedText.Text = summary.ExportedLine;
        }

        private void FillFromOrderContext(System.Windows.Controls.TextBox target, string fieldName)
        {
            if (!TryGetOrderContextName(out var suggestion)) return;

            var previous = target.Text;
            target.Text = suggestion;
            SetStatus(string.IsNullOrWhiteSpace(previous) || previous == suggestion
                ? $"{fieldName}: \"{suggestion}\" (do contexto de produção)."
                : $"{fieldName}: \"{suggestion}\" (do contexto de produção) — antes era \"{previous}\".");
        }

        /// <summary>Produção → "Nomear página ativa com o contexto": a mesma sugestão, como
        /// nome da página ativa (um passo de desfazer).</summary>
        private void OnNameActivePageFromContext(object sender, RoutedEventArgs e)
        {
            if (!TryGetOrderContextName(out var suggestion)) return;

            RunOnActivePage("Nomear página ativa com o contexto", page => _pageRename.Rename(page, suggestion));
        }

        private bool TryGetOrderContextName(out string suggestion)
        {
            var value = _loadedOrderContext == null ? null : Production.OrderContextSummary.SuggestLayoutName(_loadedOrderContext);
            if (value == null)
            {
                SetStatus(_loadedOrderContext == null
                    ? "Usar contexto de produção: nenhum contexto carregado (seção Produção)."
                    : "Usar contexto de produção: o arquivo não traz pedido informado nem arquivo de origem.");
                suggestion = "";
                return false;
            }

            suggestion = value;
            return true;
        }

        /// <summary>"Ver detalhes": a janela existente, com o contexto da sessão.</summary>
        private void OnShowOrderContextDetails(object sender, RoutedEventArgs e)
        {
            if (_loadedOrderContext == null)
            {
                SetStatus("Contexto de produção: nenhum contexto carregado.");
                return;
            }

            if (_orderContextWindow == null || !_orderContextWindow.IsLoaded)
            {
                _orderContextWindow = new Production.OrderContextWindow();
                _orderContextWindow.Closed += (_, _) => _orderContextWindow = null;
                _orderContextWindow.RequestLoadAnother += (_, _) => PromptForOrderContextFileAndLoad();
                _orderContextWindow.RequestClear += (_, _) => ClearLoadedOrderContext();
            }

            _orderContextWindow.LoadContext(_loadedOrderContext);
            if (_orderContextWindow.WindowState == WindowState.Minimized)
                _orderContextWindow.WindowState = WindowState.Normal;
            _orderContextWindow.Show();
            _orderContextWindow.Activate();
        }

        private void OnClearOrderContext(object sender, RoutedEventArgs e)
        {
            if (_loadedOrderContext == null)
            {
                SetStatus("Contexto de produção: nenhum contexto carregado.");
                return;
            }

            var outputsNote = _executionResult.Outputs.Count == 0
                ? ""
                : $"\n\nAs {_executionResult.Outputs.Count} saída(s) registrada(s) com este contexto também são esquecidas — exporte o resultado antes, se for usar. Os arquivos .cdr continuam onde foram salvos.";
            var choice = MessageBox.Show(
                "Limpar o contexto de produção carregado nesta sessão? Isso não afeta o Nexor, o arquivo exportado nem nenhum dado do ListForge ou do documento." + outputsNote,
                "PX Tool Box DEV",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (choice != MessageBoxResult.Yes) return;

            ClearLoadedOrderContext();
        }

        /// <summary>Esquece o contexto da sessão (nada é gravado ou apagado em disco) e fecha a
        /// janela de detalhes, se aberta.</summary>
        private void ClearLoadedOrderContext()
        {
            _loadedOrderContext = null;
            _loadedOrderContextPath = null;
            _executionResult.SetContext(null);
            UpdateOrderContextSummary();
            _orderContextWindow?.Close();
            SetStatus("Contexto de produção limpo nesta sessão.");
        }

        /// <summary>
        /// Produção → "Exportar resultado para o Nexor…": grava o PxExecutionResult (ver
        /// Integrations/ExecutionResultService e docs/integrations/px-execution-result.md) onde o
        /// usuário escolher — por padrão, na pasta da última saída salva. Não passa por
        /// RunWithWorkspace: não usa o Corel.
        /// </summary>
        private void OnExportExecutionResult(object sender, RoutedEventArgs e)
        {
            var context = _executionResult.Context;
            if (context == null || _executionResult.Outputs.Count == 0)
            {
                SetStatus("Exportar resultado: nenhuma saída salva com o contexto carregado nesta sessão.");
                return;
            }

            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Exportar resultado de execução para o Nexor",
                Filter = "Arquivo JSON (*.json)|*.json",
                FileName = Integrations.ExecutionResultService.SuggestFileName(context),
            };
            var lastFolder = System.IO.Path.GetDirectoryName(_executionResult.Outputs[_executionResult.Outputs.Count - 1].FilePath);
            if (!string.IsNullOrEmpty(lastFolder) && System.IO.Directory.Exists(lastFolder))
            {
                dialog.InitialDirectory = lastFolder;
            }

            if (dialog.ShowDialog() != true)
            {
                SetStatus("Exportar resultado: cancelado — nada foi gravado.");
                return;
            }

            try
            {
                var json = Integrations.ExecutionResultService.Build(context, _executionResult.Outputs, DateTimeOffset.UtcNow, Integrations.PxVersionInfo.PxToolBoxVersion);
                System.IO.File.WriteAllText(dialog.FileName, json, new System.Text.UTF8Encoding(false));
                Integrations.PxLogger.Info("ExecutionResultExport", $"Resultado de execução exportado ({_executionResult.Outputs.Count} saída(s)).", dialog.FileName);
                SetStatus($"Resultado exportado ({_executionResult.Outputs.Count} saída(s)): {dialog.FileName}. O Nexor não foi alterado.");
            }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                SetStatus($"Exportar resultado: não foi possível gravar — {ex.Message}");
            }
        }

        /// <summary>
        /// Processo real, sem shell e sem argumentos (ver NexorLauncher — nenhum mecanismo de
        /// ativação de instância existente é inventado aqui). WorkingDirectory afeta só o
        /// processo filho — nunca Environment.CurrentDirectory do processo do Corel.
        /// </summary>
        private static int StartNexorProcess(string exePath, string workingDirectory)
        {
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = workingDirectory,
                UseShellExecute = false
            };

            using var process = System.Diagnostics.Process.Start(startInfo);
            if (process == null)
            {
                throw new InvalidOperationException("O sistema não retornou um processo iniciado.");
            }

            return process.Id;
        }
    }
}
