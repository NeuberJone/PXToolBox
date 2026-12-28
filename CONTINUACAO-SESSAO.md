# Continuação de sessão — PX Tool Box (gerado 2026-11-30, antes de reiniciar o PC)

Este arquivo é só uma nota de trabalho temporária pra retomar a conversa com o Claude Code
depois do reboot. Pode apagar depois de ler/colar o conteúdo relevante numa nova sessão.

## 1. Estado real do git AGORA (confirmado, não é suposição)

Branch atual: `feat/nest-rotation-and-architecture-audit`

**Nada foi commitado.** Working tree tem uma mistura de DOIS trabalhos diferentes, todos ainda
como alterações não commitadas:

- Um refactor/auditoria de arquitetura + rotação de encaixe (`nest-rotation-and-architecture-audit`)
  já em andamento ANTES desta conversa — dezenas de arquivos M/D em `src/`, `host/`, `tests/`,
  `docs/` (nesting, ControlUI.*.cs, Corel adapters, etc.). Não foi meu trabalho desta sessão.
- O **PX Validator MVP** (trabalho desta sessão), como arquivos novos não rastreados (`??`):
  - `host/PXToolBox.CorelHost.Dev/ControlUI.Validacao.cs`
  - `host/PXToolBox.CorelHost.Dev/Integrations/Config/` (inclui `PxValidatorSettingsStore.cs`)
  - `host/PXToolBox.CorelHost.Dev/Integrations/Contracts/`
  - `host/PXToolBox.CorelHost.Dev/Nesting/FillerPieceLibraryService.cs` (isso é de ANTES desta
    sessão — tampa-buraco, ver seção 3)
  - (e outros arquivos novos do Validator: `src/PXToolBox.Outputs/Tools/PxValidatorService.cs`,
    `PxValidatorOptions.cs`, `src/PXToolBox.Outputs/Abstractions/TextFontInfo.cs`,
    `FindingSeverity.cs`, `host/PXToolBox.CorelHost.Dev/Validation/` com
    `IPxValidatorHost.cs`/`PxValidatorWindow.xaml(.cs)`, `tests/PXToolBox.Tests/PxValidatorServiceTests.cs`,
    `PxValidatorSettingsStoreTests.cs` — confirme com `git status` de novo ao retomar, pois o
    `ImageExport/` que aparece como `??` é resíduo da reversão do "comprovante mobile", não do
    Validator)
  - Diversos `M` já listados acima (`ControlUI.xaml`, `ControlUI.xaml.cs`, `PanelSectionCatalog.cs`,
    `PanelToolCatalog.cs`, `Manual/user-manual.json`, `docs/mvp-smoke-test.md`, testes de painel) são
    compartilhados entre os dois trabalhos — **não dá pra separar só com `git status`**, vai
    precisar olhar o diff.

**Ação na próxima sessão**: rodar `git status` e `git diff --stat` de novo assim que abrir, não
confiar só neste arquivo — o estado pode ter mudado.

## 2. O que foi entregue nesta sessão: PX Validator MVP

Ferramenta nova dentro do PX Tool Box (painel → seção "Validação" → "Validar documento (PX
Validator)…"), que varre o documento Corel aberto e aponta 8 categorias de erro antes de
montagem/exportação, com severidade Bloqueante/Aviso/Info e relatório navegável (clique na linha
seleciona o objeto no Corel):

1. Peças/tamanhos ausentes (Bloqueante se contagem = 0 e esperado > 0)
2. Quantidades divergentes (Aviso)
3. Nomes/números fora da área do grupo-peça (Aviso)
4. Fontes não aprovadas (Aviso — nunca "fonte faltando", o Corel substitui silenciosamente)
5. PowerClips vazios (Aviso)
6. Elementos fora do mapa/página (Aviso)
7. Duplicatas (peça sobreposta nela mesma — não qualquer repetição do mesmo tipo) (Aviso)
8. Tecido/camada não cadastrado em `tecidos.json` (Aviso)

Escopo decidido pelo usuário: **só isso**, nada de contrato novo com o Nexor (Nexor não tem
pedido/cliente formal hoje — ver `docs/integrations/nexor-order-context.md` — e `AGENTS.md` proíbe
infraestrutura de integração genérica antes de necessidade concreta).

Perfil: só 1 implícito por máquina (8 checkboxes + lista de fontes aprovadas), persistido em
`PxValidatorSettingsStore` (JSON local). **Quantidade esperada por tipo de peça NUNCA é
persistida** — é digitada na janela a cada execução (decisão deliberada, não esquecimento).

### Verificação real feita (e o que NÃO foi feito)

- Compilação real: OK (Core/Outputs/host, 0 erros).
- Testes automatizados reais: **net48 1049/1049, net8.0 533/533** — todos verdes, incluindo os
  ~30 testes novos do Validator.
- Instalador Dev real gerado: `0.1.0-dev.152` em
  `C:\Projetos\PXToolBox\dist\dev\0.1.0-dev.152\installer\PXToolBox-DEV-Setup-0.1.0-dev.152.exe`.
- **Nenhum smoke test real dentro do CorelDRAW foi executado** — só está escrito como passo a
  passo em `docs/mvp-smoke-test.md`, seção `§4bs`.

### Branch e commits sugeridos (ainda não executados — nunca rodo git sozinho)

Como o PX Validator está misturado na mesma working tree do trabalho de
`nest-rotation-and-architecture-audit`, antes de comitar vai ser preciso **separar os arquivos do
Validator pra uma branch própria** (`feat/px-validator-mvp`) ou decidir comitar tudo junto — isso
é uma decisão do usuário, não minha, e ainda não foi tomada.

Mensagens de commit sugeridas pro Validator (3, por responsabilidade):
1. `feat(outputs): adiciona ICorelShape.ReadTextFont e o PX Validator (FindingSeverity, PxValidatorService, PxValidatorOptions)`
2. `feat(host): janela do PX Validator, seção Validação e PxValidatorSettingsStore`
3. `docs: manual e smoke test do PX Validator MVP`

(cada um terminando com `Co-Authored-By: Claude Sonnet 5 <noreply@anthropic.com>`)

Plano completo aprovado (se precisar reler o raciocínio inteiro): procurar no histórico de plan
mode, arquivo local `C:\Users\PC_Ryzen\.claude\plans\replicated-marinating-umbrella-of-f391cc4a-c63a-44b8-9d2d-8c45ef49db32.md`
(pode já não existir mais depois do reboot — se não existir, o resumo acima já cobre o essencial).

## 3. Pergunta ainda em aberto — arquivo "tampa-buraco" (filler piece)

O usuário comentou de passagem, no meio da sessão: *"Falta terminar de resolver também a questão
do arquivo tapa buraco que não foi testado ainda"* — referindo-se à feature de peças
tampa-buraco/filler (`FillerPieceLibraryService.cs`, `FillerPieceFit.cs`, construída numa sessão
anterior).

Eu perguntei de volta se ele **já rodou o teste e achou um problema específico**, ou se é só a
**lembrança de que o smoke test real no Corel ainda está pendente** (que já está documentado em
`docs/mvp-smoke-test.md`, seções §4bm/§4bn/§4bo/§4br). **Ele ainda não respondeu.** Não fiz nenhuma
mudança de código por causa disso — só retomar essa pergunta quando ele voltar, não assumir nada.

## 4. Regras permanentes do projeto (não esquecer ao retomar)

De `AGENTS.md` + memória (resumo, ler os arquivos originais se precisar do texto completo):

- Nunca afirmar que testes/build/instalador rodaram se não rodaram de verdade — distinguir sempre
  revisão estática, compilação real, testes automatizados reais e smoke test real no Corel.
- Toda ferramenta nova/alterada/removida precisa atualizar `Manual/user-manual.json` na mesma
  entrega (`UserManualTests` falha senão).
- Toda entrega inclui sugestão de branch + mensagem(ns) de commit por responsabilidade.
- **Nunca rodar git por conta própria** — commit/branch só com instrução explícita do usuário.
- Gerar instalador Dev depois de cada implementação sem precisar perguntar
  (`build-release.ps1 -Channel Dev -Version <próxima>`).
- Nunca script COM contra a instância já aberta do Corel do usuário.
- Nunca "SISBolt" na UI visível do PX; nunca referenciar MoldMotor na UI do PX.
- Corel alvo é 2026 (v27) — nunca "2025" nem "28".
- Nunca usar `Get-Content`/`Set-Content` do PowerShell 5.1 em texto UTF-8 (gera mojibake em
  acentos) — usar Edit/sed/Python.
- `build-release.ps1 -Channel Stable` deve continuar recusando empacotar.
- Não criar infraestrutura genérica de integração entre produtos (Nexor/ListForge/PX) antes de
  existir necessidade concreta.

## 5. Como retomar

1. Abrir uma nova sessão do Claude Code na pasta `C:\Projetos\PXToolBox`.
2. Colar/apontar para este arquivo (`CONTINUACAO-SESSAO.md`) e pedir pra ler.
3. Pedir que rode `git status`/`git diff --stat` de novo pra confirmar o estado real (pode ter
   mudado desde que este arquivo foi escrito).
4. Decidir com o Claude: separar o Validator numa branch própria agora, ou seguir trabalhando
   antes de comitar qualquer coisa.
5. Responder a pergunta pendente sobre o arquivo tampa-buraco (seção 3) quando for conveniente.
