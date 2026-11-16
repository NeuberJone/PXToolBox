using System;
using System.IO;
using System.Linq;
using Xunit;

namespace PXToolBox.Tests
{
    /// <summary>
    /// Fronteira do Corel no código-fonte: conversão de unidade só em host\…\Corel (CorelUnits). Lê os arquivos do
    /// repositório — não precisa do Corel. Ver docs/architecture-audit.md, A3, e docs/ARCHITECTURE.md, 90.
    /// </summary>
    public sealed class CorelBoundaryTests
    {
        private static readonly string Root = FindRoot();

        private static string FindRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "PXToolBox.slnx"))) dir = dir.Parent;
            return dir?.FullName ?? throw new InvalidOperationException("PXToolBox.slnx não encontrado acima de " + AppContext.BaseDirectory);
        }

        [Fact]
        public void UnitConversion_OnlyInsideTheCorelFolder()
        {
            var corelDir = Path.Combine(Root, "host", "PXToolBox.CorelHost.Dev", "Corel") + Path.DirectorySeparatorChar;
            // Só o host: src\ é netstandard sem o interop do Corel (não compila uma chamada) e cita ConvertUnits só
            // em comentários.
            var offenders = Directory.EnumerateFiles(Path.Combine(Root, "host"), "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)
                            && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)
                            && !f.StartsWith(corelDir, StringComparison.OrdinalIgnoreCase))
                .Where(f => File.ReadAllText(f).Contains("ConvertUnits("))
                .Select(f => f.Substring(Root.Length + 1))
                .ToList();

            Assert.True(offenders.Count == 0,
                "ConvertUnits fora de host\\PXToolBox.CorelHost.Dev\\Corel — use CorelUnits: " + string.Join(", ", offenders));
        }
    }
}
