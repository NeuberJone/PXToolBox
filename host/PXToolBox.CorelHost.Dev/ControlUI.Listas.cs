using PXToolBoxDev.Integrations;
using System;
using System.Windows;

namespace PXToolBoxDev
{
    // Seção "Listas" do painel (ver ControlUI.xaml: ListsSection; integração com o ListForge).
    public partial class ControlUI
    {
        /// <summary>
        /// "Abrir ListForge Integrado". Reaproveita a mesma janela (ClassicWorkspaceWindow)
        /// entre cliques — evita abrir várias áreas de trabalho duplicadas, e preserva a lista
        /// em edição ao alternar o foco entre o Corel e o integrado (a janela não é recriada
        /// nem fechada sozinha). Não depende de documento aberto no CorelDRAW nem do executável
        /// do standalone — só do núcleo compartilhado (ListForge.Core).
        /// </summary>
        private void OnOpenListForgeIntegrated(object sender, RoutedEventArgs e)
        {
            if (_listForgeIntegratedWindow == null || !_listForgeIntegratedWindow.IsLoaded)
            {
                _listForgeIntegratedWindow = new ListForgeIntegrated.ClassicWorkspaceWindow(_app);
                _listForgeIntegratedWindow.Closed += (_, _) => _listForgeIntegratedWindow = null;
                _listForgeIntegratedWindow.Show();
                // Show() não garante foco nativo do Win32 quando quem chama é uma Window WPF
                // hospedada por reflexão dentro do processo do Corel (ver ThreadKeyboardRouter —
                // candidato a causa real do bloqueio de teclado: sem isso, GetFocus() pode
                // continuar apontando para a janela do Corel mesmo com esta janela visível).
                _listForgeIntegratedWindow.Activate();
                return;
            }

            if (_listForgeIntegratedWindow.WindowState == WindowState.Minimized)
            {
                _listForgeIntegratedWindow.WindowState = WindowState.Normal;
            }
            _listForgeIntegratedWindow.Activate();
        }

        /// <summary>
        /// "Abrir ListForge Standalone ↗". Deliberadamente NÃO passa por RunWithWorkspace/Connect
        /// — o ListForge standalone é um app externo e deve abrir mesmo sem documento (ou sem
        /// conexão) com o CorelDRAW, ao contrário de todo outro botão deste painel.
        /// </summary>
        private void OnOpenListForgeStandalone(object sender, RoutedEventArgs e)
        {
            var result = _listForge.TryOpenConfigured();
            if (result.Status == ListForgeLaunchStatus.NeedsPathSelection)
            {
                PromptForListForgePathAndOpen(result.Message);
                return;
            }

            ReportListForgeResult(result);
        }

        private void OnLocateListForgeExecutable(object sender, RoutedEventArgs e) => PromptForListForgePathAndOpen(null);

        private void PromptForListForgePathAndOpen(string? reasonForPrompt)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Executável (*.exe)|*.exe",
                Title = "Localizar ListForge.exe",
                CheckFileExists = true
            };

            var currentPath = ListForgeConfigStore.ReadConfiguredPath();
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
                    ? "Localizar ListForge: seleção cancelada — nenhum caminho foi alterado."
                    : $"Abrir ListForge: {reasonForPrompt} Seleção cancelada — nenhum caminho foi alterado.");
                return;
            }

            ReportListForgeResult(_listForge.OpenWithSelectedPath(dialog.FileName));
        }

        private void ReportListForgeResult(ListForgeLaunchResult result)
        {
            SetStatus($"ListForge: {result.Message}");
            UpdateListForgePathText();
        }

        private void UpdateListForgePathText()
        {
            var configured = ListForgeConfigStore.ReadConfiguredPath();
            ListForgePathText.Text = string.IsNullOrWhiteSpace(configured)
                ? "Nenhum caminho do ListForge configurado ainda."
                : $"Caminho configurado: {configured}";
            ListForgePathText.ToolTip = configured;
        }

        /// <summary>
        /// Processo real, sem shell e sem argumentos (ver ListForgeLauncher — nenhum mecanismo
        /// de ativação de instância existente é inventado aqui). WorkingDirectory afeta só o
        /// processo filho — nunca Environment.CurrentDirectory do processo do Corel.
        /// </summary>
        private static int StartListForgeProcess(string exePath, string workingDirectory)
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
