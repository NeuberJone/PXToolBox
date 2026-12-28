using System.Collections.Generic;
using PXToolBox.Core.Measurement;

namespace PXToolBox.Outputs.Abstractions
{
    public interface ICorelDocument
    {
        string Name { get; set; }

        /// <summary>Caminho completo do arquivo, ou string vazia se o documento ainda não foi salvo.</summary>
        string FullFileName { get; }

        DocumentUnit? Unit { get; }

        /// <summary>
        /// Converte um valor na unidade NATIVA de Shape.Width/Height/Outline.Width (<see
        /// cref="Unit"/> — Document.Unit) pra unidade que a régua/barra de propriedades do Corel
        /// mostra NESTE momento — real: Application.ConvertUnits(valor, Document.Unit,
        /// Document.Rulers.HUnits).
        ///
        /// <para><b>CORRIGIDO em 2026-11-25, por evidência real direta</b> (não suposição): até
        /// aqui, o nome e o comentário deste método afirmavam que Shape.Width/Height SEMPRE
        /// retornam em polegadas, independente da unidade do documento — e convertiam com
        /// Application.ConvertUnits(valor, <b>cdrInch</b>, Rulers.HUnits), sempre com cdrInch
        /// fixo como origem. Um retângulo novo de 10×10cm, desenhado direto no Corel (documento
        /// com Document.Unit = centímetro), veio com Shape.Width/Height = 10/10 — NÃO
        /// 3,937/3,937 (que seria o valor em polegadas). Convertendo com cdrInch fixo como
        /// origem, o Tamanho Padrão gravava 25,4×25,4cm pra um objeto de 10×10cm real: 2,54×
        /// maior que o correto (bug relatado pelo usuário, nunca corrigido antes por falta de
        /// repro). A fonte real é <see cref="Unit"/> (Document.Unit), não cdrInch fixo — e isso
        /// já era consistente com <c>CorelUnits.FromMillimeters</c>/<c>ToMillimeters</c>
        /// (host/.../Corel/CorelUnits.cs), que SEMPRE trataram Document.Unit como "a unidade das
        /// coordenadas e medidas que o Corel devolve para as formas" — só esta conversão
        /// (Tamanho Padrão/Exportar imagem) assumia cdrInch fixo, divergindo do resto do
        /// código.</para>
        ///
        /// <para>A evidência histórica que levou à suposição errada (documentos em mm/cm onde
        /// ler Document.Unit/Application.Unit diretamente devolvia cdrInch mesmo com a régua
        /// mostrando outra unidade) continua válida — ela só mostrava que essas DUAS
        /// propriedades, lidas cruamente, não necessariamente refletem a régua; nunca provava
        /// que Shape.Width/Height ignoram Document.Unit. Nesses casos antigos, Document.Unit
        /// provavelmente ERA cdrInch de verdade (e por isso Shape.Width saía em polegadas) — só
        /// não batia com a régua, que é uma configuração separada no Corel. Document.Rulers.
        /// HUnits/VUnits continuam corretos como DESTINO (o que a régua mostra); o que mudou é
        /// só a ORIGEM da conversão.</para>
        /// </summary>
        double ConvertFromDocumentUnit(double value);

        /// <summary>Inverso de <see cref="ConvertFromDocumentUnit"/>: da unidade nativa de
        /// Shape.Width/Height (<see cref="Unit"/>) pra polegadas — real: Application.
        /// ConvertUnits(valor, Document.Unit, cdrInch). Usado pelo cálculo de pixels de
        /// "Exportar imagem em alta resolução" (ImageExportService), que precisa do tamanho
        /// físico em polegadas pra multiplicar pelo DPI (pontos por POLEGADA, por definição).
        /// Mesma correção de 2026-11-25 que <see cref="ConvertFromDocumentUnit"/> — antes,
        /// ImageExportService usava shape.Width/Height direto, assumindo (incorretamente) que já
        /// estavam em polegadas.</summary>
        double ConvertToInches(double value);

        ICorelPage ActivePage { get; }

        /// <summary>
        /// Camada ativa (destacada no Gerenciador de Objetos). A API do CorelDRAW não expõe
        /// multi-seleção de camadas — só esta, singular — por isso ferramentas que precisam de
        /// "camada(s) selecionada(s)" usam esta propriedade e deixam isso explícito na UI, nunca
        /// substituindo silenciosamente por "todas as camadas" ou "camadas dos objetos
        /// selecionados" (ver PieceTypeRenameService.RenameActiveLayer).
        /// </summary>
        ICorelLayer? ActiveLayer { get; }

        IReadOnlyList<ICorelPage> Pages { get; }

        /// <summary>
        /// Todas as camadas do documento, cada uma uma única vez: as camadas locais de cada
        /// página mais as camadas da página mestra (onde ficam as camadas mestras e as
        /// especiais). Lida de novo a cada acesso — nunca guardar a lista entre operações.
        /// </summary>
        IReadOnlyList<ICorelLayer> AllLayers { get; }

        /// <summary>
        /// Identidade opaca do documento durante a sessão — no host, o próprio objeto COM (RCW).
        /// Só pode ser comparada com <see cref="object.ReferenceEquals"/>; nunca invocada nem
        /// convertida. Um arquivo fechado e reaberto é um objeto novo, com identidade nova.
        /// </summary>
        object Identity { get; }

        void SaveAsCdr(string fullPath);

        /// <summary>Salva SÓ a seleção atual num arquivo novo, sem que o documento passe a apontar
        /// para ele (Document.SaveAsCopy com Range = cdrSelection, sobrescrevendo).</summary>
        void SaveSelectionAsCopy(string fullPath);

        /// <summary>Imagem PNG (RGB, fundo transparente) SÓ da seleção atual, com o tamanho pedido em pixels
        /// (Document.ExportBitmap com Range = cdrSelection + ExportFilter.Finish). Não muda o documento.</summary>
        void ExportSelectionPng(string fullPath, int widthPixels, int heightPixels);

        /// <summary>
        /// Exporta a seleção atual (ver <see cref="ICorelShape.SelectAlone"/>) num arquivo de imagem,
        /// no formato e nas opções de <paramref name="spec"/> — "Exportar imagem em alta resolução"
        /// (ImageExportService). Nunca muda o documento: a conversão opcional para bitmap antes de um
        /// PDF (<see cref="ICorelShape.ConvertToBitmapForExport"/>) acontece numa CÓPIA, apagada depois
        /// de exportar, por quem chama este método — nunca aqui.
        /// </summary>
        void ExportSelectionAsImage(string fullPath, ImageExportSpec spec);
    }
}
