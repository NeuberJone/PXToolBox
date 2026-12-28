using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PXToolBoxDev.Integrations;
using PXToolBoxDev.ListForgeIntegrated;

namespace PXToolBoxDev.Tecidos
{
    /// <summary>Cadastro dos tecidos que aceitam peça tampa-buraco e do caminho do arquivo .cdr com
    /// a reserva — ver TecidosWindow.xaml. Só cadastra; "Encaixar peças" é quem lê e usa.</summary>
    public partial class TecidosWindow : Window
    {
        private readonly List<(TextBox Name, CheckBox Accepts)> _rows = new();
        private readonly ITecidosHost? _host;
        private readonly ThreadKeyboardRouter _keyboardRouter;

        public TecidosWindow(ITecidosHost? host = null)
        {
            InitializeComponent();
            _host = host;
            _keyboardRouter = new ThreadKeyboardRouter(this);
            LibraryPathBox.Text = FillerPieceLibraryConfigStore.ReadConfiguredPath() ?? "";
            foreach (var tecido in TecidoRegistryStore.LoadAll())
            {
                AddRow(tecido.Name, tecido.AcceptsFillerPieces);
            }
        }

        private void Window_Loaded(object sender, RoutedEventArgs e) => _keyboardRouter.Install();

        private void Window_Activated(object sender, EventArgs e) => _keyboardRouter.ReassertFocus();

        private void Window_Closed(object? sender, EventArgs e) => _keyboardRouter.Uninstall();

        private void OnChooseLibraryFile(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Arquivo de peças tampa-buraco",
                Filter = "CorelDRAW (*.cdr)|*.cdr",
                CheckFileExists = false,
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                FillerPieceLibraryConfigStore.SaveConfiguredPath(dialog.FileName);
                LibraryPathBox.Text = dialog.FileName;
                MessageText.Text = "Arquivo de peças tampa-buraco salvo.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageText.Text = $"Não foi possível salvar o caminho do arquivo — {ex.Message}";
            }
        }

        private void OnClearLibraryFile(object sender, RoutedEventArgs e)
        {
            try
            {
                FillerPieceLibraryConfigStore.ClearConfiguredPath();
                LibraryPathBox.Text = "";
                MessageText.Text = "Arquivo de peças tampa-buraco removido desta máquina.";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageText.Text = $"Não foi possível apagar o caminho do arquivo — {ex.Message}";
            }
        }

        private void OnAddTecido(object sender, RoutedEventArgs e) => AddRow("", false);

        /// <summary>"Buscar camadas do documento ativo" (pedido do usuário, 2026-11-27): evita
        /// digitar o nome à mão — tem que bater exatamente com o nome da camada, que é a chave
        /// usada por TecidoRegistryStore.Accepts.</summary>
        private void OnFetchLayers(object sender, RoutedEventArgs e)
        {
            if (_host == null)
            {
                MessageText.Text = "Não foi possível buscar camadas — painel indisponível.";
                return;
            }

            var layers = _host.ReadDocumentLayerNames(out var message);
            if (layers == null)
            {
                MessageText.Text = $"Buscar camadas: {message}";
                return;
            }

            var added = AddNewRows(layers);
            MessageText.Text = added > 0
                ? $"{added} camada(s) nova(s) adicionada(s) — marque “Aceita peça tampa-buraco” nas que puderem receber e clique em “Salvar tecidos”."
                : $"Nenhuma camada nova: as {layers.Count} camada(s) do documento já estão na lista.";
        }

        /// <summary>"Buscar nomes dos perfis de Encaixar peças" (pedido do usuário, 2026-11-27): os
        /// perfis salvos (NestingProfileStore, nesta máquina) já carregam o nome que "Encaixar peças"
        /// usa como tecido fora de "Separar por camada" (ver NestingWindow.CurrentTecidoName) — só
        /// leitura de arquivo, sem precisar do Corel/painel.</summary>
        private void OnFetchNestingProfileNames(object sender, RoutedEventArgs e)
        {
            var (profiles, readable, _) = NestingProfileStore.Load();
            if (!readable)
            {
                MessageText.Text = "Buscar perfis: o arquivo de perfis de Encaixar peças está ilegível nesta máquina.";
                return;
            }

            var names = profiles.Select(p => p.Name.Trim()).Where(n => n.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (names.Count == 0)
            {
                MessageText.Text = "Nenhum perfil salvo em “Encaixar peças” nesta máquina ainda.";
                return;
            }

            var added = AddNewRows(names);
            MessageText.Text = added > 0
                ? $"{added} nome(s) de perfil adicionado(s) — marque “Aceita peça tampa-buraco” nos que puderem receber e clique em “Salvar tecidos”."
                : $"Nenhum nome novo: os {names.Count} perfil(is) salvo(s) já estão na lista.";
        }

        /// <summary>Adiciona uma linha (desmarcada) por nome que ainda não está na lista — comparando
        /// sem diferenciar maiúsculas/minúsculas. Devolve quantas linhas novas entraram.</summary>
        private int AddNewRows(IEnumerable<string> names)
        {
            var existing = new HashSet<string>(_rows.Select(r => r.Name.Text.Trim()), StringComparer.OrdinalIgnoreCase);
            var added = 0;
            foreach (var name in names)
            {
                if (!existing.Add(name)) continue;
                AddRow(name, false);
                added++;
            }

            return added;
        }

        private void AddRow(string name, bool accepts)
        {
            var nameBox = new TextBox { Text = name, Width = 200, VerticalContentAlignment = VerticalAlignment.Center };
            var acceptsCheck = new CheckBox
            {
                Content = "Aceita peça tampa-buraco", IsChecked = accepts,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 10, 0),
            };
            var removeButton = new Button
            {
                Content = "Remover", Background = System.Windows.Media.Brushes.Transparent,
                Foreground = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString("#E4E4E6")!,
                BorderBrush = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString("#3C3C40")!,
            };

            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(removeButton, Dock.Right);
            row.Children.Add(removeButton);
            row.Children.Add(nameBox);
            row.Children.Add(acceptsCheck);

            var entry = (nameBox, acceptsCheck);
            removeButton.Click += (_, _) =>
            {
                TecidosPanel.Children.Remove(row);
                _rows.Remove(entry);
            };

            _rows.Add(entry);
            TecidosPanel.Children.Add(row);
        }

        private void OnSaveTecidos(object sender, RoutedEventArgs e)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (nameBox, _) in _rows)
            {
                var trimmed = nameBox.Text.Trim();
                if (trimmed.Length == 0) continue;
                if (!names.Add(trimmed))
                {
                    MessageText.Text = $"Tecido repetido: “{trimmed}”. Corrija antes de salvar.";
                    return;
                }
            }

            var tecidos = _rows
                .Select(r => new TecidoSetting(r.Name.Text.Trim(), r.Accepts.IsChecked == true))
                .Where(t => t.Name.Length > 0)
                .ToList();

            try
            {
                TecidoRegistryStore.SaveAll(tecidos);
                MessageText.Text = $"{tecidos.Count} tecido(s) salvo(s).";
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                MessageText.Text = $"Não foi possível salvar os tecidos — {ex.Message}";
            }
        }

        private void OnCloseClick(object sender, RoutedEventArgs e) => Close();
    }
}
