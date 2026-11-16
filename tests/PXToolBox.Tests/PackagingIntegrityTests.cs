using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace PXToolBox.Tests
{
    /// <summary>
    /// Coerência dos arquivos que fazem o add-on DEV carregar no CorelDRAW: projeto do host, registro do docker
    /// (Packaging/*.xslt), instalador e localizador da Application. Lê os arquivos do repositório — não precisa do
    /// Corel e não substitui o smoke test real (docs/mvp-smoke-test.md). Ver docs/ARCHITECTURE.md, 87.
    /// </summary>
    public sealed class PackagingIntegrityTests
    {
        // Identidade do DEV: mudar um destes desfaz o docker já registrado nos PCs ou faz o instalador tratar a
        // atualização como outro programa. Só com análise de impacto (AGENTS.md).
        private const string ToggleGuid = "0dd0d869-201a-40a9-b3d0-801f9138f700";
        private const string HostGuid = "c7124037-25c8-4d03-80b2-97b716ed95ef";
        private const string DockerGuid = "332244c0-4471-4da8-bff8-1b2ed48a9dd8";
        private const string InstallerAppId = "{{2B9B9C7B-9A5D-4C53-9E34-2C2F6A5E8F2A}";

        // GUIDs do próprio CorelDRAW (os mesmos no MoldMotor e no eCutDocker), não do PX.
        private const string CorelToggleCategory = "2cc24a3e-fe24-4708-9a74-9c75406eebcd";
        private const string CorelDockersMenu = "3eaa9bbe-28fd-4672-9128-02974ee96332";

        private const string HostDir = @"host\PXToolBox.CorelHost.Dev";

        private static readonly string Root = FindRoot();

        private static string FindRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "PXToolBox.slnx"))) dir = dir.Parent;
            return dir?.FullName ?? throw new InvalidOperationException("PXToolBox.slnx não encontrado acima de " + AppContext.BaseDirectory);
        }

        private static string FullPath(string relative) => Path.Combine(Root, relative);

        private static string Read(string relative) => File.ReadAllText(FullPath(relative));

        private static XDocument Xml(string relative) => XDocument.Load(FullPath(relative));

        private static string Element(XDocument project, string name) => project.Descendants(name).Single().Value.Trim();

        /// <summary>Valor de um "#define Nome "valor"" do script do Inno Setup.</summary>
        private static string Define(string iss, string name) =>
            Regex.Match(iss, $@"^#define\s+{name}\s+""([^""]*)""", RegexOptions.Multiline).Groups[1].Value;

        private static string Single(string text, string pattern)
        {
            var matches = Regex.Matches(text, pattern, RegexOptions.Multiline);
            Assert.True(matches.Count == 1, $"esperado 1 trecho '{pattern}', achados {matches.Count}");
            return matches[0].Groups[1].Value;
        }

        [Fact]
        public void Docker_GuidsPointToEachOther_AndAreTheDevOnes()
        {
            var app = Xml($@"{HostDir}\Packaging\AppUI.xslt");
            var items = app.Descendants("itemData").ToList();
            var toggle = items.Single(i => (string?)i.Attribute("type") == "checkButton");
            var hosted = items.Single(i => (string?)i.Attribute("type") == "wpfhost");
            var docker = app.Descendants("dockerData").Single();

            Assert.Equal(ToggleGuid, (string?)toggle.Attribute("guid"));
            Assert.Equal($"*Docker('{DockerGuid}')", (string?)toggle.Attribute("check"));
            Assert.Equal(CorelToggleCategory, (string?)toggle.Attribute("dynamicCategory"));
            Assert.Equal(HostGuid, (string?)hosted.Attribute("guid"));
            Assert.Equal(DockerGuid, (string?)docker.Attribute("guid"));
            Assert.Equal(HostGuid, (string?)docker.Descendants("item").Single().Attribute("guidRef"));

            // O menu Janela > Janelas de encaixe recebe o botão de alternância — nunca o wpfhost direto, que
            // embute o painel comprimido numa barra (docs/ARCHITECTURE.md, 3).
            var user = Read($@"{HostDir}\Packaging\UserUI.xslt");
            var refs = Regex.Matches(user, @"guidRef='([0-9a-f-]+)'|guidRef=""([0-9a-f-]+)""")
                .Cast<Match>().Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Distinct().ToList();
            Assert.Equal(new[] { ToggleGuid }, refs);
            Assert.Contains($"commandBarData[@guid='{CorelDockersMenu}']", user);

            var own = new[] { ToggleGuid, HostGuid, DockerGuid };
            Assert.Equal(3, own.Distinct().Count());
            Assert.DoesNotContain(CorelToggleCategory, own);
            Assert.DoesNotContain(CorelDockersMenu, own);
        }

        [Fact]
        public void HostedType_MatchesAssembly_InstallFolder_AndControl()
        {
            var project = Xml($@"{HostDir}\PXToolBox.CorelHost.Dev.csproj");
            var assembly = Element(project, "AssemblyName");
            var ns = Element(project, "RootNamespace");
            var folder = Define(Read(@"installer\PXToolBoxDev.iss"), "MyAddonFolderName");

            // Exclusivos do DEV: a distribuição de produção usará "PXToolBox", nunca estes (AGENTS.md).
            Assert.Equal(("PXToolBoxDev", "PXToolBoxDev", "PXToolBoxDev"), (assembly, ns, folder));

            var hosted = Xml($@"{HostDir}\Packaging\AppUI.xslt").Descendants("itemData")
                .Single(i => (string?)i.Attribute("type") == "wpfhost");
            Assert.Equal($@"Addons\{folder}\{assembly}.dll,{ns}.ControlUI", (string?)hosted.Attribute("hostedType"));

            var control = Read($@"{HostDir}\ControlUI.xaml.cs");
            Assert.Matches($@"namespace\s+{ns}\b", control);
            Assert.Matches(@"public\s+partial\s+class\s+ControlUI\b", control);
            Assert.Contains($"x:Class=\"{ns}.ControlUI\"", Read($@"{HostDir}\ControlUI.xaml"));
        }

        [Fact]
        public void CorelVersion_IsTheSameInEveryFile()
        {
            // Trocar de CorelDRAW (ex.: v27 → v28) é mudar TODOS juntos — e testar no Corel novo antes.
            var host = Single(Read($@"{HostDir}\PXToolBox.CorelHost.Dev.csproj"), @"Graphics Suite\\(\d+)</CorelDrawInstallDir>");
            var versions = new[]
            {
                ("testes", Single(Read(@"tests\PXToolBox.Tests\PXToolBox.Tests.csproj"), @"Graphics Suite\\(\d+)</CorelDrawInstallDir>")),
                ("instalador", Define(Read(@"installer\PXToolBoxDev.iss"), "MyCorelVersionSegment")),
                ("aviso do instalador", Single(Read(@"installer\InstallInfo.txt"), @"Graphics Suite\\(\d+)\\Programs64\\Addons\\PXToolBoxDev")),
                ("ProgID", Single(Read($@"{HostDir}\Corel\CorelApplicationLocator.cs"), @"""CorelDRAW\.Application\.(\d+)""")),
            };

            foreach (var (where, version) in versions) Assert.True(version == host, $"{where}: v{version}, host: v{host}");
            Assert.Contains(@"Graphics Suite\{#MyCorelVersionSegment}\Programs64\Addons\{#MyAddonFolderName}", Read(@"installer\PXToolBoxDev.iss"));
        }

        [Fact]
        public void Installer_KeepsDevIdentity_AndShipsWhatTheAddonNeeds()
        {
            var iss = Read(@"installer\PXToolBoxDev.iss");
            Assert.Equal(InstallerAppId, Single(iss, @"^AppId=(.+)$").Trim());
            Assert.Equal("PXToolBox-DEV-Setup-{#MyAppVersion}", Single(iss, @"^OutputBaseFilename=(.+)$").Trim());

            var project = Xml($@"{HostDir}\PXToolBox.CorelHost.Dev.csproj");

            // .addon e XSLT na raiz da pasta do add-on (o Corel não procura em subpasta) e copiados na publicação.
            var content = project.Descendants("Content").ToDictionary(c => (string)c.Attribute("Include")!, c => c);
            foreach (var file in new[] { "CorelDrw.addon", "AppUI.xslt", "UserUI.xslt" })
            {
                var item = content[$@"Packaging\{file}"];
                Assert.Equal(file, item.Element("Link")?.Value);
                Assert.Equal("PreserveNewest", item.Element("CopyToOutputDirectory")?.Value);
                Assert.True(File.Exists(FullPath($@"{HostDir}\Packaging\{file}")), file);
            }

            // Corel.Interop.* pertencem à instalação do Corel: nunca vão no pacote do PX.
            var interop = project.Descendants("Reference").Where(r => ((string)r.Attribute("Include")!).StartsWith("Corel.Interop.")).ToList();
            Assert.NotEmpty(interop);
            Assert.All(interop, r => Assert.Equal("false", r.Element("Private")?.Value));
            Assert.DoesNotContain(project.Descendants("PackageReference"), p => ((string)p.Attribute("Include")!).StartsWith("Corel."));

            // Manual e notas da versão vão embutidos na DLL.
            foreach (var resource in project.Descendants("EmbeddedResource"))
                Assert.True(File.Exists(FullPath(Path.Combine(HostDir, (string)resource.Attribute("Include")!))), (string?)resource.Attribute("Include"));
        }
    }
}
