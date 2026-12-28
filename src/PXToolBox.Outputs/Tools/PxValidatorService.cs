using System;
using System.Collections.Generic;
using System.Linq;
using PXToolBox.Core.Naming;
using PXToolBox.Outputs.Abstractions;

namespace PXToolBox.Outputs.Tools
{
    /// <summary>Categoria de um achado — uma por item pedido no roadmap mestre ("PX Validator
    /// MVP", docs/roadmap-master-prioritized.md, item 4).</summary>
    public enum PxValidatorCategory
    {
        MissingPiece,
        Quantity,
        NameOutsideArea,
        Font,
        EmptyPowerClip,
        OutsideMap,
        Duplicate,
        Fabric,
    }

    /// <summary>Um achado do PX Validator — navegável por objeto (<see cref="Shape"/>, null para
    /// achados do documento/camada inteira, ex.: tecido não cadastrado).</summary>
    public sealed class Finding
    {
        public Finding(FindingSeverity severity, PxValidatorCategory category, ICorelShape? shape,
            string path, string message, string suggestion)
        {
            Severity = severity;
            Category = category;
            Shape = shape;
            Path = path;
            Message = message;
            Suggestion = suggestion;
        }

        public FindingSeverity Severity { get; }
        public PxValidatorCategory Category { get; }
        public ICorelShape? Shape { get; }

        /// <summary>Caminho até o objeto (camada › grupo › … › objeto) — pra localizar mesmo sem clicar na linha.</summary>
        public string Path { get; }

        /// <summary>Justificativa do achado.</summary>
        public string Message { get; }

        /// <summary>Correção sugerida.</summary>
        public string Suggestion { get; }
    }

    /// <summary>Resultado de <see cref="PxValidatorService.Validate"/> — nunca altera o documento.</summary>
    public sealed class PxValidatorReport
    {
        public PxValidatorReport(IReadOnlyList<Finding> findings, int shapeCount, bool truncated)
        {
            Findings = findings;
            ShapeCount = shapeCount;
            Truncated = truncated;
        }

        /// <summary>Bloqueantes primeiro, depois avisos, depois informativos.</summary>
        public IReadOnlyList<Finding> Findings { get; }

        public int ShapeCount { get; }

        /// <summary>True se a página tinha mais shapes que <see cref="PxValidatorService.MaxShapes"/> — o
        /// excesso não foi percorrido (documento de verdade deve ficar bem abaixo disso).</summary>
        public bool Truncated { get; }

        public int BlockingCount => Findings.Count(f => f.Severity == FindingSeverity.Blocking);
        public int WarningCount => Findings.Count(f => f.Severity == FindingSeverity.Warning);
        public int InfoCount => Findings.Count(f => f.Severity == FindingSeverity.Info);

        public string Summary => ShapeCount == 0
            ? "Nenhum objeto na página ativa."
            : Findings.Count == 0
                ? $"{ShapeCount} objeto(s) na página ativa: nenhum problema encontrado."
                : $"{ShapeCount} objeto(s) na página ativa: {BlockingCount} bloqueante(s), {WarningCount} aviso(s), {InfoCount} informativo(s).";
    }

    /// <summary>
    /// "PX Validator" (MVP, pedido do usuário via roadmap mestre, 2026-11-29): confere o documento
    /// aberto no Corel por erros comuns de produção antes de montar/exportar — só leitura, nunca
    /// altera nada. Fora do escopo desta entrega (decisão do usuário): qualquer contrato novo com
    /// o Nexor — o Nexor não tem hoje pedido/cliente/tecido planejado estruturado pra comparar
    /// contra o documento, então "tecido incompatível" aqui é só "camada não cadastrada em
    /// Tecidos", e "quantidade esperada" é digitada na própria janela, nunca persistida.
    /// </summary>
    public sealed class PxValidatorService
    {
        /// <summary>Acima disso a varredura para (documento de teste deve ficar bem abaixo).</summary>
        public const int MaxShapes = 3000;

        /// <summary>Tolerância de "mesma dimensão" pra duplicatas, em % da maior das duas medidas.</summary>
        private const double DuplicateSizeTolerancePercent = 0.01;

        private sealed class Walked
        {
            public Walked(ICorelShape shape, string path, ICorelShape? parent, string layerName)
            {
                Shape = shape;
                Path = path;
                Parent = parent;
                LayerName = layerName;
            }

            public ICorelShape Shape { get; }
            public string Path { get; }
            public ICorelShape? Parent { get; }
            public string LayerName { get; }
        }

        public PxValidatorReport Validate(ICorelPage page, PxValidatorOptions options)
        {
            var truncated = false;
            var walked = Walk(page, ref truncated);

            var findings = new List<Finding>();
            if (options.CheckMissingPiece || options.CheckQuantity) findings.AddRange(CheckQuantities(walked, options));
            if (options.CheckNameOutsideArea) findings.AddRange(CheckNamesOutsideArea(walked));
            if (options.CheckFont) findings.AddRange(CheckFonts(walked, options));
            if (options.CheckEmptyPowerClip) findings.AddRange(CheckEmptyPowerClips(walked));
            if (options.CheckOutsideMap) findings.AddRange(CheckOutsideMap(walked, page));
            if (options.CheckDuplicate) findings.AddRange(CheckDuplicates(walked));
            if (options.CheckFabric) findings.AddRange(CheckFabric(page, options));

            var ordered = findings.OrderBy(f => f.Severity).ToList();
            return new PxValidatorReport(ordered, walked.Count, truncated);
        }

        /// <summary>Percorre todos os shapes de todas as camadas (menos as especiais), descendo em
        /// grupos (<see cref="ICorelShape.Shapes"/>) e em conteúdo de PowerClip (<see
        /// cref="ICorelShape.PowerClipShapes"/>) SEPARADAMENTE — nunca confundir as duas (ver o
        /// próprio comentário de ICorelShape.Shapes). Uma leitura que lança num shape nunca aborta
        /// os demais (mesma garantia de PageCaptureService.Read) — o shape problemático simplesmente
        /// não entra na lista.</summary>
        private static List<Walked> Walk(ICorelPage page, ref bool truncated)
        {
            var result = new List<Walked>();
            foreach (var layer in page.Layers.Where(l => !l.IsSpecialLayer))
            {
                List<ICorelShape> shapes;
                try { shapes = layer.Shapes.ToList(); }
                catch (Exception) { continue; }

                foreach (var shape in shapes) Visit(shape, layer.Name, layer.Name, null, result, ref truncated);
            }

            return result;
        }

        /// <summary>Uma leitura que lança neste shape (nome, filhos, conteúdo de PowerClip) nunca
        /// aborta os irmãos — o shape problemático simplesmente não entra na lista.</summary>
        private static void Visit(ICorelShape shape, string path, string layerName, ICorelShape? parent,
            List<Walked> result, ref bool truncated)
        {
            if (result.Count >= MaxShapes)
            {
                truncated = true;
                return;
            }

            string name;
            List<ICorelShape> children;
            List<ICorelShape> powerClipChildren;
            try
            {
                name = shape.Name ?? "";
                children = shape.Shapes.ToList();
                powerClipChildren = shape.PowerClipShapes.ToList();
            }
            catch (Exception)
            {
                return;
            }

            var ownPath = $"{path} › {(name.Length > 0 ? name : "(sem nome)")}";
            result.Add(new Walked(shape, ownPath, parent, layerName));

            foreach (var child in children) Visit(child, ownPath, layerName, shape, result, ref truncated);
            foreach (var child in powerClipChildren) Visit(child, ownPath + " (PowerClip)", layerName, shape, result, ref truncated);
        }

        /// <summary>Ausente (Bloqueante, esperado &gt; 0 e nenhum encontrado) e divergente (Aviso,
        /// encontrado ≠ esperado, mas &gt; 0) — por <see cref="PieceTypeCode"/>, único jeito de
        /// agrupar "tipo de peça" sem depender de nome (tamanho fica fora do MVP: quem precisa disso
        /// por tamanho já tem "Validar molde" no Cadastro de moldes).</summary>
        private static IEnumerable<Finding> CheckQuantities(List<Walked> walked, PxValidatorOptions options)
        {
            var found = walked
                .Select(w => PieceTypeMarkingService.Read(w.Shape))
                .Where(code => code != null)
                .GroupBy(code => code!.Code)
                .ToDictionary(g => g.Key, g => g.Count());

            foreach (var entry in options.ExpectedQuantitiesByPieceType)
            {
                var code = entry.Key;
                var expected = entry.Value;
                if (expected <= 0) continue;
                var actual = found.TryGetValue(code, out var count) ? count : 0;
                var displayName = PieceTypeCode.TryParse(code, out var piece) ? piece!.DisplayName : code;

                if (actual == 0 && options.CheckMissingPiece)
                {
                    yield return new Finding(FindingSeverity.Blocking, PxValidatorCategory.MissingPiece, null,
                        "(documento)", $"Nenhuma peça do tipo “{displayName}” encontrada — esperada(s) {expected}.",
                        "Monte/marque a peça com “Tipo de peça”, ou corrija a quantidade esperada se não for pra ter.");
                }
                else if (actual != expected && options.CheckQuantity)
                {
                    yield return new Finding(FindingSeverity.Warning, PxValidatorCategory.Quantity, null,
                        "(documento)", $"Tipo “{displayName}”: {actual} encontrada(s), {expected} esperada(s).",
                        "Confira se faltou ou sobrou peça antes de montar/exportar.");
                }
            }
        }

        /// <summary>Texto artístico (nome/número impresso na peça) cuja caixa sai da caixa do grupo
        /// que o contém — sinal de peça que escapou da área de impressão.</summary>
        private static IEnumerable<Finding> CheckNamesOutsideArea(List<Walked> walked)
        {
            foreach (var w in walked)
            {
                if (!w.Shape.IsArtisticText) continue;
                if (w.Parent == null) continue;

                var textLeft = w.Shape.CenterX - w.Shape.Width / 2;
                var textRight = w.Shape.CenterX + w.Shape.Width / 2;
                var textBottom = w.Shape.CenterY - w.Shape.Height / 2;
                var textTop = w.Shape.CenterY + w.Shape.Height / 2;

                var parentLeft = w.Parent.CenterX - w.Parent.Width / 2;
                var parentRight = w.Parent.CenterX + w.Parent.Width / 2;
                var parentBottom = w.Parent.CenterY - w.Parent.Height / 2;
                var parentTop = w.Parent.CenterY + w.Parent.Height / 2;

                if (textLeft >= parentLeft && textRight <= parentRight && textBottom >= parentBottom && textTop <= parentTop) continue;

                yield return new Finding(FindingSeverity.Blocking, PxValidatorCategory.NameOutsideArea, w.Shape, w.Path,
                    $"“{w.Shape.Name}” está fora da área da peça que o contém.",
                    "Reposicione o texto pra dentro da peça antes de exportar.");
            }
        }

        /// <summary>Fonte fora da lista aprovada — nunca "fonte faltando" (o Corel substitui em
        /// silêncio; o único sinal honesto é qual fonte está de fato aplicada agora).</summary>
        private static IEnumerable<Finding> CheckFonts(List<Walked> walked, PxValidatorOptions options)
        {
            if (options.ApprovedFontFamilies.Count == 0) yield break;

            foreach (var w in walked)
            {
                var font = w.Shape.ReadTextFont();
                if (font == null) continue;
                if (options.ApprovedFontFamilies.Any(f => string.Equals(f.Trim(), font.Value.FontFamily.Trim(), StringComparison.OrdinalIgnoreCase))) continue;

                yield return new Finding(FindingSeverity.Warning, PxValidatorCategory.Font, w.Shape, w.Path,
                    $"Texto “{font.Value.Text}” está com a fonte “{font.Value.FontFamily}”, fora da lista de fontes aprovadas.",
                    "Troque pela fonte aprovada ou adicione esta à lista, se for esperado.");
            }
        }

        private static IEnumerable<Finding> CheckEmptyPowerClips(List<Walked> walked)
        {
            foreach (var w in walked)
            {
                if (!w.Shape.HasPowerClipContents) continue;
                if (w.Shape.PowerClipShapes.Count != 0) continue;

                yield return new Finding(FindingSeverity.Blocking, PxValidatorCategory.EmptyPowerClip, w.Shape, w.Path,
                    "PowerClip vazio — nada aparece aqui na exportação.",
                    "Coloque a arte dentro do PowerClip ou remova-o.");
            }
        }

        /// <summary>Caixa do shape sem nenhuma sobreposição com a página — fica de fora do mapa
        /// impresso. Aviso (não Bloqueante): peça de referência/sobra fora da página de propósito
        /// é comum na produção.</summary>
        private static IEnumerable<Finding> CheckOutsideMap(List<Walked> walked, ICorelPage page)
        {
            var pageLeft = page.CenterX - page.Width / 2;
            var pageRight = page.CenterX + page.Width / 2;
            var pageBottom = page.CenterY - page.Height / 2;
            var pageTop = page.CenterY + page.Height / 2;

            foreach (var w in walked)
            {
                if (w.Parent != null) continue; // só nível mais alto da camada — filho segue o pai.

                var left = w.Shape.CenterX - w.Shape.Width / 2;
                var right = w.Shape.CenterX + w.Shape.Width / 2;
                var bottom = w.Shape.CenterY - w.Shape.Height / 2;
                var top = w.Shape.CenterY + w.Shape.Height / 2;

                if (left < pageRight && right > pageLeft && bottom < pageTop && top > pageBottom) continue;

                yield return new Finding(FindingSeverity.Warning, PxValidatorCategory.OutsideMap, w.Shape, w.Path,
                    "Objeto totalmente fora da página ativa.",
                    "Confirme se é sobra/referência de propósito ou se precisa voltar pro mapa.");
            }
        }

        /// <summary>Mesmo tipo de peça (ou mesmo nome, sem tipo marcado) + dimensões quase iguais +
        /// caixas se sobrepondo em boa parte — nunca só "mesmo tipo/tamanho na camada" (um encaixe
        /// normal tem várias cópias legítimas da mesma peça espalhadas pela camada; só a sobreposição
        /// no mesmo lugar indica cópia colada por engano).</summary>
        private static IEnumerable<Finding> CheckDuplicates(List<Walked> walked)
        {
            var groups = walked
                .Where(w => w.Parent == null) // peça de nível mais alto da camada, não cada parte dela.
                .GroupBy(w => (w.LayerName, Key: PieceTypeMarkingService.Read(w.Shape)?.Code ?? w.Shape.Name ?? ""));

            foreach (var group in groups)
            {
                if (string.IsNullOrWhiteSpace(group.Key.Key)) continue;
                var list = group.ToList();
                for (var i = 0; i < list.Count; i++)
                {
                    for (var j = i + 1; j < list.Count; j++)
                    {
                        if (!SimilarSizeAndOverlapping(list[i].Shape, list[j].Shape)) continue;
                        yield return new Finding(FindingSeverity.Warning, PxValidatorCategory.Duplicate, list[j].Shape, list[j].Path,
                            $"Parece duplicata de “{list[i].Path}” (mesmo tipo/nome, dimensões parecidas e no mesmo lugar).",
                            "Confirme se não é uma cópia colada por engano.");
                    }
                }
            }
        }

        /// <summary>"No mesmo lugar" = as caixas se sobrepõem em pelo menos metade da área da menor —
        /// nunca peças iguais só porque estão no mesmo encaixe.</summary>
        private static bool SimilarSizeAndOverlapping(ICorelShape a, ICorelShape b)
        {
            var biggestWidth = Math.Max(a.Width, b.Width);
            var biggestHeight = Math.Max(a.Height, b.Height);
            if (biggestWidth <= 0 || biggestHeight <= 0) return false;
            var similarSize = Math.Abs(a.Width - b.Width) / biggestWidth <= DuplicateSizeTolerancePercent
                && Math.Abs(a.Height - b.Height) / biggestHeight <= DuplicateSizeTolerancePercent;
            if (!similarSize) return false;

            var overlapWidth = Math.Min(a.CenterX + a.Width / 2, b.CenterX + b.Width / 2) - Math.Max(a.CenterX - a.Width / 2, b.CenterX - b.Width / 2);
            var overlapHeight = Math.Min(a.CenterY + a.Height / 2, b.CenterY + b.Height / 2) - Math.Max(a.CenterY - a.Height / 2, b.CenterY - b.Height / 2);
            if (overlapWidth <= 0 || overlapHeight <= 0) return false;

            var smallerArea = Math.Min(a.Width * a.Height, b.Width * b.Height);
            return smallerArea > 0 && overlapWidth * overlapHeight / smallerArea >= 0.5;
        }

        /// <summary>Camada com pelo menos um objeto cujo nome não está cadastrado em Tecidos — o
        /// único sinal de "tecido" disponível hoje é essa convenção de nome de camada (ver
        /// TecidoRegistryStore no host); de propósito, não é incompatibilidade real planejado ×
        /// tecido (isso depende do contrato com o Nexor, fora desta entrega).</summary>
        private static IEnumerable<Finding> CheckFabric(ICorelPage page, PxValidatorOptions options)
        {
            foreach (var layer in page.Layers.Where(l => !l.IsSpecialLayer))
            {
                if (layer.Shapes.Count == 0) continue;
                if (options.KnownTecidoNames.Any(n => string.Equals(n.Trim(), layer.Name.Trim(), StringComparison.OrdinalIgnoreCase))) continue;

                yield return new Finding(FindingSeverity.Warning, PxValidatorCategory.Fabric, null, layer.Name,
                    $"Camada “{layer.Name}” não está cadastrada em Tecidos.",
                    "Confira se é o tecido certo e cadastre em “Tecidos (peças tampa-buraco)” se for.");
            }
        }
    }
}
