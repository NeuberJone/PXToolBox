using System;
using System.IO;

namespace PXToolBoxDev.Integrations
{
    /// <summary>
    /// Pasta de saída padrão de "Exportar imagem em alta resolução" nesta máquina — mesmo padrão
    /// de <see cref="OutputFolderConfigStore"/> (arquivo próprio, "image-export-folder.txt", dado
    /// local da máquina, nunca nas preferências portáteis: uma pasta de rede ou de disco de uma
    /// máquina não vale para outra). Arquivo separado do de Preparar Escudo/Bandeira/Faixa de
    /// Capitão — são destinos diferentes, não faz sentido compartilhar um padrão.
    /// </summary>
    public static class ImageExportFolderConfigStore
    {
        private static string? _filePathOverride;

        private static string DefaultFilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PXToolBox", "Dev", "config", "image-export-folder.txt");

        private static string FilePath => _filePathOverride ?? DefaultFilePath;

        /// <summary>Só para testes — aponta esta classe para um arquivo temporário isolado,
        /// nunca o real do usuário.</summary>
        public static void SetFilePathForTesting(string? path) => _filePathOverride = path;

        /// <summary>null quando nunca definida, apagada ou ilegível.</summary>
        public static string? ReadConfiguredPath()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                var text = File.ReadAllText(FilePath).Trim();
                return text.Length == 0 ? null : text;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        public static void SaveConfiguredPath(string path)
        {
            var directory = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(FilePath, path.Trim());
        }

        /// <summary>Apaga a pasta padrão desta máquina (volta a pedir pra escolher).</summary>
        public static void ClearConfiguredPath()
        {
            if (File.Exists(FilePath))
            {
                File.Delete(FilePath);
            }
        }
    }
}
