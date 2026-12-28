using System;
using System.IO;

namespace PXToolBoxDev.Integrations
{
    /// <summary>
    /// Caminho (nesta máquina) do arquivo .cdr com a reserva de "peças tampa-buraco" — pedido do
    /// usuário, 2026-11-26: um único arquivo com todas as peças dentro (cada uma na camada do seu
    /// tecido), que "Encaixar peças" abre por baixo dos panos para testar o preenchimento de sobras.
    /// Mesmo padrão de <see cref="ImageExportFolderConfigStore"/> (arquivo próprio, dado local da
    /// máquina — um caminho de rede ou de disco de uma máquina não vale para outra).
    /// </summary>
    public static class FillerPieceLibraryConfigStore
    {
        private static string? _filePathOverride;

        private static string DefaultFilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PXToolBox", "Dev", "config", "filler-piece-library-path.txt");

        private static string FilePath => _filePathOverride ?? DefaultFilePath;

        /// <summary>Só para testes — nunca o arquivo real do usuário.</summary>
        public static void SetFilePathForTesting(string? path) => _filePathOverride = path;

        /// <summary>null quando nunca definido, apagado ou ilegível.</summary>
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

        /// <summary>Apaga o caminho configurado nesta máquina (volta a pedir pra escolher).</summary>
        public static void ClearConfiguredPath()
        {
            if (File.Exists(FilePath))
            {
                File.Delete(FilePath);
            }
        }
    }
}
