using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PXToolBox.Core.Result;
using PXToolBox.Outputs.Abstractions;

namespace PXToolBox.Outputs.Tools
{
    /// <summary>
    /// "Nomear ribana" — pedido do usuário, 2026-11-26/27: duplica a peça selecionada, cria um
    /// texto centralizado com o nome da pasta do documento (1 cm menor que a peça, nos dois lados
    /// que ela permitir sem distorcer o texto), em texto branco com contorno preto (pedido do
    /// usuário, 2026-12-15 — a versão anterior copiava a formatação de um texto de referência
    /// também selecionado; a seleção agora é só a peça) — agrupa o texto com a peça duplicada e
    /// nomeia o grupo com esse mesmo nome. Peça já agrupada (ex.: ribana com 2 objetos): o texto
    /// entra como irmão desses objetos, nunca um grupo dentro de outro (pedido do usuário, 2026-12-28).
    ///
    /// A seleção precisa ter exatamente 1 objeto: a peça (pode ser um grupo).
    ///
    /// "Nome da pasta" aqui NÃO é <c>OrderContextService.PedidoLabel</c> (o identificador do Nexor,
    /// que o próprio código daquela classe diz nunca dever ser chamado de "pedido" na UI) — é
    /// literalmente o nome da pasta onde o arquivo .cdr está salvo (confirmado com o usuário).
    /// </summary>
    public sealed class RibanaNamingService
    {
        public const string LabelFont = "Arial";

        /// <summary>Texto branco com contorno preto (pedido do usuário, 2026-12-15) — a espessura
        /// acompanha a escala do texto (<see cref="ShapeOutline.ScaleWithShape"/>), já que o texto é
        /// redimensionado logo depois de aplicada. Valor calibrado pra ficar equivalente a uns 12 pt
        /// no resultado final (pedido do usuário, 2026-12-28, com referência visual: 0,3 mm rendia
        /// só 0,468 mm no documento real — ~9,04x o valor anterior pra chegar em ~4,23 mm = 12 pt).</summary>
        private const double LabelOutlineWidthMillimeters = 2.7;

        /// <summary>Tamanho inicial (pt) só para medir a proporção do texto — o tamanho final é
        /// escalado a partir daqui, nunca usado como está.</summary>
        private const double SeedFontSizePoints = 100;

        private readonly Func<double, double> _centimetersToDocument;

        /// <param name="centimetersToDocument">Converte 1 cm para a unidade do documento; sem ele,
        /// 1 cm = 1 unidade (testes).</param>
        public RibanaNamingService(Func<double, double>? centimetersToDocument = null)
        {
            _centimetersToDocument = centimetersToDocument ?? (cm => cm);
        }

        public OperationResult NameRibana(ICorelSelection selection, IShapeArrangement arrangement, string? documentFullFileName)
        {
            if (selection.Count != 1)
                return Refuse("Selecione a peça (um único objeto) antes de usar esta ferramenta.");

            var original = selection.Shapes[0];

            var folderName = FolderNameOf(documentFullFileName);
            if (folderName == null) return Refuse("Não foi possível descobrir o nome da pasta — salve o documento numa pasta antes de usar esta ferramenta.");

            var layer = original.Layer;
            if (layer == null) return Refuse("Não foi possível descobrir a camada da peça selecionada.");

            var margin = _centimetersToDocument(1);
            var piece = original.Duplicate();
            var targetWidth = piece.Width - margin;
            var targetHeight = piece.Height - margin;
            if (!(targetWidth > 0) || !(targetHeight > 0))
            {
                piece.Delete();
                return Refuse("A peça é pequena demais para o texto ficar 1 cm menor que ela.");
            }

            var label = layer.CreateArtisticText(folderName, LabelFont, SeedFontSizePoints);
            if (!(label.Width > 0) || !(label.Height > 0))
            {
                piece.Delete();
                label.Delete();
                return Refuse("Não foi possível medir o texto criado a partir do nome da pasta.");
            }

            // Texto branco com contorno preto (pedido do usuário, 2026-12-15). Cantos/pontas
            // arredondados e contorno atrás do preenchimento (pedido do usuário, 2026-12-28): sem
            // isso, o contorno fica fino e com cantos vivos — comparado pelo usuário contra a
            // referência desejada (Caneta de contorno: Cantos "arredondado", "Atrás do
            // preenchimento" marcado).
            label.SetUniformFill(255, 255, 255);
            label.SetOutline(new ShapeOutline(0, 0, 0, LabelOutlineWidthMillimeters, roundCorners: true, behindFill: true, scaleWithShape: true));

            // Uma escala só, nos dois eixos — nunca largura e altura escaladas por frações
            // diferentes, o que esmagaria/alongaria as letras. A dimensão que exige a MENOR escala
            // é quem limita: o texto fica exatamente 1 cm menor que a peça nela, e mais do que 1 cm
            // menor na outra (a menos que a peça e o texto tenham a mesma proporção).
            var scale = Math.Min(targetWidth / label.Width, targetHeight / label.Height);
            label.Width *= scale;
            label.Height *= scale;
            label.PositionX += piece.CenterX - label.CenterX;
            label.PositionY += piece.CenterY - label.CenterY;
            label.OrderToFront();

            // Peça selecionada é ela mesma um grupo (ex.: ribana com 2 objetos): o texto entra
            // agrupado JUNTO com esses objetos, como irmãos — não como um grupo dentro de outro
            // grupo (pedido do usuário, 2026-12-28). Peça simples (sem filhos): comportamento de
            // sempre, só ela + o texto.
            IReadOnlyList<ICorelShape> members = piece.Shapes.Count > 0 ? piece.Ungroup() : new[] { piece };
            var group = arrangement.Group(members.Concat(new[] { label }).ToList());
            group.Name = folderName;
            arrangement.Select(new[] { group });

            return OperationResult.Success($"Peça duplicada e agrupada com o texto \"{folderName}\", centralizado.");
        }

        private static string? FolderNameOf(string? documentFullFileName)
        {
            if (string.IsNullOrWhiteSpace(documentFullFileName)) return null;
            var folder = Path.GetDirectoryName(documentFullFileName);
            if (string.IsNullOrWhiteSpace(folder)) return null;
            var name = Path.GetFileName(folder);
            return string.IsNullOrWhiteSpace(name) ? null : name;
        }

        private static OperationResult Refuse(string message) =>
            OperationResult.Fail(OperationStatus.InvalidSelection, message + " Nada foi alterado.");
    }
}
