using System;
using System.IO;
using System.Text;
using System.Windows;
using PXToolBoxDev.Integrations;

namespace PXToolBoxDev
{
    /// <summary>"Configurações" (pedido do usuário, 2026-11-30): botões de exportar/importar TODAS
    /// as configurações das ferramentas do PX Tool Box nesta máquina de uma vez só, sem precisar
    /// abrir o ListForge Integrado — ver <see cref="PxSettingsPortability"/>.</summary>
    public partial class ControlUI
    {
        private void OnExportPxSettings(object sender, RoutedEventArgs e)
        {
            var document = PxSettingsPortability.Export();

            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Exportar configurações do PX Tool Box DEV",
                Filter = "Arquivo JSON (*.json)|*.json",
                FileName = "pxtoolbox-dev-configuracoes.json",
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                AtomicFileWriter.WriteTextSafely(dialog.FileName, PxSettingsPortability.Serialize(document));
                PxSettingsStatusText.Text = $"Configurações exportadas: {dialog.FileName}";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                PxSettingsStatusText.Text = $"Não foi possível exportar: {ex.Message}";
            }
        }

        private void OnImportPxSettings(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Importar configurações do PX Tool Box DEV",
                Filter = "Arquivo JSON (*.json)|*.json",
            };
            if (dialog.ShowDialog() != true) return;

            string json;
            try
            {
                json = File.ReadAllText(dialog.FileName);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                PxSettingsStatusText.Text = $"Não foi possível ler o arquivo: {ex.Message}";
                return;
            }

            var validation = PxSettingsPortability.Validate(json);
            if (!validation.IsValid)
            {
                PxSettingsStatusText.Text = $"Não foi possível importar: {validation.FailureReason}";
                return;
            }

            var summary = new StringBuilder();
            summary.AppendLine("Configurações reconhecidas neste arquivo:");
            foreach (var line in validation.RecognizedFieldSummaries) summary.AppendLine($"  • {line}");

            if (validation.IncompatibleFieldSummaries.Count > 0)
            {
                summary.AppendLine();
                summary.AppendLine("Campos incompatíveis (serão ignorados):");
                foreach (var line in validation.IncompatibleFieldSummaries) summary.AppendLine($"  • {line}");
            }

            summary.AppendLine();
            summary.AppendLine("Confirma a substituição das configurações atuais por estas? Um backup recuperável do estado atual será salvo antes.");

            var choice = MessageBox.Show(summary.ToString(), "Importar configurações — confirmação", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (choice != MessageBoxResult.Yes)
            {
                PxSettingsStatusText.Text = "Importação cancelada — nada foi alterado.";
                return;
            }

            // Backup recuperável do estado ATUAL antes de aplicar — nunca prossegue sem ele.
            try
            {
                var backupDocument = PxSettingsPortability.Export();
                var backupPath = Path.Combine(
                    ListForgeIntegratedSettingsStore.ConfigDirectoryForDisplay,
                    $"pxtoolbox-dev-configuracoes-backup-{DateTime.Now:yyyyMMdd-HHmmss}.json");
                AtomicFileWriter.WriteTextSafely(backupPath, PxSettingsPortability.Serialize(backupDocument));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                PxSettingsStatusText.Text = $"Importação cancelada: não foi possível salvar um backup recuperável antes de aplicar ({ex.Message}).";
                return;
            }

            var applyResult = PxSettingsPortability.Apply(validation.Document!);
            PxSettingsStatusText.Text = $"Configurações importadas e aplicadas ({applyResult.AppliedSummaries.Count} item(ns)). " +
                "Favoritos/layout/personalização do painel já valem; feche e reabra janelas de ferramentas (Encaixar peças, Moldes…) pra ver as outras.";
        }
    }
}
