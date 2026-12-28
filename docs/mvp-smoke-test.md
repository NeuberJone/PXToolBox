# Smoke test — PX Tool Box DEV no CorelDRAW 2026

## O que já foi executado e verificado nesta entrega (automatizado, sem abrir o CorelDRAW)

Comandos reais, executados nesta máquina, com o resultado mostrado:

```powershell
dotnet build PXToolBox.slnx -c Release
# Compilação com êxito. 0 Aviso(s). 0 Erro(s).

dotnet test tests\PXToolBox.Tests\PXToolBox.Tests.csproj -c Release
# Aprovado! - Com falha: 0, Aprovado: 47, Ignorado: 0, Total: 47

.\build-release.ps1 -Version 0.1.0-dev.1 -Channel Dev
# Build DEV 0.1.0-dev.1 gerada com sucesso.
# Instalador real gerado: dist\dev\0.1.0-dev.1\installer\PXToolBox-DEV-Setup-0.1.0-dev.1.exe

.\test-release.ps1 -Version 0.1.0-dev.1 -Channel Dev
# Validação de pacote concluída com sucesso.
```

Isso comprova: o código compila, a lógica de Saídas passa nos testes unitários (incluindo o
caso crítico do Grid com camadas ocultas, ver abaixo), e o pipeline de build/instalador
funciona de ponta a ponta localmente.

### Validação adicional — comparação do Preparar Grid com a macro de referência

Rodada posterior, focada em validar "Preparar Grid" com camadas ocultas (FE/C) contra a macro
VBA de referência. Nenhuma divergência de comportamento foi encontrada (ver seção 3 abaixo para
a análise completa) — só foi adicionado um teste automatizado cobrindo um caso que ainda não
tinha cobertura (restauração de visibilidade quando o processamento falha no meio, não só
quando é bem-sucedido). Nenhum código de produção foi alterado.

```powershell
dotnet build host\PXToolBox.CorelHost.Dev\PXToolBox.CorelHost.Dev.csproj
# Compilação com êxito. 0 Aviso(s). 0 Erro(s).

dotnet test tests\PXToolBox.Tests\PXToolBox.Tests.csproj
# Aprovado! - Com falha: 0, Aprovado: 48, Ignorado: 0, Total: 48
```

Validação no CorelDRAW real **não executada nesta rodada** (sem acesso ao Corel neste
ambiente) — ver o roteiro da seção 3 abaixo, ainda pendente de execução manual.

### Rodada de correções pós-teste real (2026-10)

**Achado antes de corrigir qualquer coisa, por instrução explícita de checar fonte × build ×
instalação primeiro**: o reposicionamento de "Preparar Grid Novo" para "Preparação e saída" e a
compactação da área de Status (ambos de uma entrega anterior) **nunca foram empacotados** — o
último instalador existente até este ponto era `0.1.0-dev.2`, gerado ANTES dessas duas
mudanças de fonte. Ou seja: se o teste real do usuário foi feito com `0.1.0-dev.2` (ou
anterior), capturas mostrando "Preparar Grid Novo" ainda em "Grid" ou a caixa de Status antiga
refletem a **versão instalada desatualizada**, não uma regressão nova. Build `0.1.0-dev.3`
(gerada nesta rodada) inclui essas duas mudanças pela primeira vez, junto com as correções
abaixo.

Correções desta rodada, com o que foi verificado:

- **"Remover NO/NU da página" — mensagem de status inconsistente**: o rótulo do botão já tinha
  sido trocado, mas o nome do comando passado para `RunWithWorkspace` continuava
  `"Expandir NO/NU"`, aparecendo como prefixo da linha de Status (`"Expandir NO/NU: Código NO/NU
  removido..."`, incoerente). Corrigido para `"Remover NO/NU da página"` em
  `ControlUI.xaml.cs`. Comportamento do comando (página inteira, recursivo, NO→TextoNome,
  NU→TextoNumero, nunca AP/TS) **inalterado** — verificado por revisão estática, sem teste novo
  necessário (nenhuma regra mudou).
- **Contraste da lista de Tipo de Peça**: o `ComboBox` não tinha template próprio — o WPF usa o
  tema do sistema para o popup da lista suspensa, que ignora o `Foreground` claro configurado no
  controle fechado, resultando em texto claro sobre fundo claro no popup. Corrigido com um
  template completo (controle fechado, popup, item normal/sob o mouse/selecionado/desabilitado)
  em `ControlUI.xaml`. **Verificação automatizada**: nenhuma (é renderização visual, não tem
  como cobrir com teste de unidade). **Relato do usuário (05/11/2026): baixo contraste observado na caixa de seleção** — (dev.58: a caixa de filtro da comparação do ListForge Integrado tinha mesmo texto claro sobre fundo claro e foi corrigida; a de Tipo de peça do painel já estava legível — ver 4n)
  conferência visual no Corel pendente até confirmação.
- **"Somar Altura (m)" não funcionava — causa confirmada por comparação com a macro original**:
  `MeasurementSumService.SumHeightOnly` restringia a unidades mm/cm/m, uma suposição incorreta
  de uma migração anterior. `Referência/Macros/modulos/Medidas.txt` mostra que
  `SomaAlturasSelecionadasEmMetros` e `SomaMedidasSelecionadas` usam o MESMO conjunto de
  unidades (mm/cm/m/polegada/pé/jarda) — não há essa diferença no original. Corrigido para
  aceitar as mesmas 6 unidades que o modo com escolha. **Verificação automatizada**: novo teste
  `SumHeightOnly_AcceptsInchFootYard_SameAsChoiceMode` (substituiu um teste anterior que
  afirmava, incorretamente, que polegada/pé/jarda deviam ser rejeitados). **Validação no Corel
  com o documento real do usuário: pendente** (precisa confirmar a unidade do documento de
  teste). **Atualização (2026-10, rodada posterior)**: esta correção confirmou que
  `SumHeightOnly`/"Somar Altura (m)" e `SumSelected` (modo Height)/"Somar Altura" sempre
  produziam exatamente o mesmo resultado — o botão "(m)" era uma duplicata, removido a pedido do
  usuário. Ver `docs/migrated-tools.md`.
- **Somas sem janela de resultado**: `RunSum` agora mostra uma janela (`MessageBox`) com a
  operação, o resultado e a unidade após uma soma bem-sucedida, e só afirma "copiado para a área
  de transferência" se a cópia realmente não lançou exceção — aplicado às quatro operações de
  soma (inclusive "Somar Altura (m)"). Seleção vazia ou unidade não reconhecida continuam sem
  janela nenhuma (só a mensagem de erro no Status), nunca apresentando um resultado zerado como
  sucesso. **Validação no Corel: pendente.**
- **"Preparar Grid" não centraliza — causa confirmada e CORRIGIDA**: o usuário enviou o
  documento de reprodução (`Referência/GRID DESCENTRALIZADO.cdr`) e as capturas de tela. Com
  CorelDRAW já aberto nesta máquina, foi possível conectar via COM (`New-Object -ComObject
  "CorelDRAW.Application"`, reaproveitando a instância já em execução) e medir o estado real: a
  página foi redimensionada corretamente (tamanho bate exatamente com a caixa delimitadora dos
  objetos + 30), mas o conjunto de objetos ficou parado na posição original, sem a translação
  esperada. Reproduzido de forma isolada e não-destrutiva (documento novo descartável, nunca o
  arquivo do usuário): **redimensionar `Page.SizeWidth`/`SizeHeight` desloca o referencial em
  que `Shape.CenterX`/`CenterY` são relidos** (a página é redimensionada em torno do seu próprio
  centro) — o código calculava o centro combinado dos objetos ANTES do resize e reaproveitava
  esse valor depois, misturando dois referenciais. Corrigido em
  `GridPreparationService.ResizePageToFitAndCenter`: o centro agora é relido DEPOIS do resize,
  igual ao que a macro VBA original já fazia (relê `conjunto.CenterX` só no próprio `.Move`). Ver
  `docs/migrated-tools.md`, "Bug confirmado e corrigido". **Verificação automatizada**: novo
  teste `PrepareGrid_CentersCombinedBoundingBoxExactlyOnPageCenter` (os fakes `FakePage`/
  `FakeShape` agora simulam o mesmo deslocamento de referencial, então o teste falha sem a
  correção e passa com ela). **Validado diretamente no CorelDRAW real** desta máquina com uma
  reprodução isolada do algoritmo — mas **não validado rodando o comando real do add-on
  instalado** dentro do painel (ver pendência abaixo).
- **Alterar Tipo de Peça — redesenhado**: trocado "De/Para" por uma única caixa de destino e
  dois botões: "Alterar tipo dos objetos selecionados" (reconhece o tipo pelo NOME de cada
  objeto selecionado, mesma convenção pontuada de `LayerName` já usada para camadas — não é uma
  convenção nova) e "Alterar tipo da camada ativa" (por decisão do usuário: a API do CorelDRAW
  não expõe multi-seleção de camadas — confirmado por reflexão sobre `Corel.Interop.VGCore.dll`
  — então a ação atua só na camada ativa, com isso explícito no rótulo e no tooltip, nunca
  chamada de "camadas selecionadas" no plural). Ver `docs/migrated-tools.md`. A ferramenta
  antiga (documento inteiro, com "De") continua no serviço e nos testes, só não está mais ligada
  a nenhum botão. **Relato do usuário (05/11/2026): funcionou no cenário testado.**
- **Preparar Molde Novo / Preparar Grid Novo**: marcados como "revisão funcional pendente" em
  `docs/migrated-tools.md`, comportamento preservado sem alteração.
- **Preparar Escudo/Bandeira/Faixa de Capitão, Renomear Objetos, Agrupar Interseção**:
  confirmados pelo usuário no cenário testado — registrado em `docs/migrated-tools.md`, sem
  generalizar para outros casos.

```powershell
dotnet build host\PXToolBox.CorelHost.Dev\PXToolBox.CorelHost.Dev.csproj
# Compilação com êxito. 0 Aviso(s). 0 Erro(s).

dotnet test tests\PXToolBox.Tests\PXToolBox.Tests.csproj
# Aprovado! - Com falha: 0, Aprovado: 55, Ignorado: 0, Total: 55

.\build-release.ps1 -Version 0.1.0-dev.5 -Channel Dev
# Build DEV 0.1.0-dev.5 gerada com sucesso (inclui a correção de centralização do Grid e o
# redesenho de Alterar Tipo de Peça).
# Instalador: dist\dev\0.1.0-dev.5\installer\PXToolBox-DEV-Setup-0.1.0-dev.5.exe
```

### Rodada de consolidação (26/10/2026) — status item a item

Antes de iniciar módulos novos, esta rodada reinspecionou o repositório (sem refazer nenhuma
correção já implementada) e gerou a build `0.1.0-dev.6` para conferência. Estado de cada item
pendente do teste do usuário:

| Item | Status |
| --- | --- |
| Preparar Grid centraliza (incl. FE/C ocultas) | Implementado e **verificado automaticamente** (`PrepareGrid_CentersCombinedBoundingBoxExactlyOnPageCenter`) e **validado no Corel real** com reprodução isolada do algoritmo (ver seção acima). **Validação do botão real do painel: pendente.** |
| Remover NO/NU sem mensagem "expandir" | Implementado e **verificado automaticamente** por leitura direta do código (`OnExpandNoNu`/`CodeToggleService`, sem ocorrência de "expandir" em nenhuma mensagem). **Validação visual no Corel: pendente.** |
| Seletores legíveis (fechado/aberto/selecionado) | Implementado (template próprio de `ComboBox`/`ComboBoxItem`). **Relato do usuário (05/11/2026): baixo contraste observado na caixa de seleção.** (dev.58: a caixa de filtro da comparação do ListForge Integrado tinha mesmo texto claro sobre fundo claro e foi corrigida; a de Tipo de peça do painel já estava legível — ver 4n) Conferência visual no Corel **pendente até confirmação** (contraste não é verificável por teste automatizado). |
| Tipo de peça: caixa única + ações separadas | Implementado (`ToTypeCombo` + `OnChangeSelectedObjectsType`/`OnChangeActiveLayerType`), respeitando o limite real da API (`ActiveLayer`, sem simular seleção múltipla de camadas). **Verificado automaticamente** (5 testes dedicados). **Relato do usuário (05/11/2026): funcionou no cenário testado** — não generalizado para outros casos. |
| Todas as somas: sempre em metros, qualquer unidade do documento | Implementado — "Somar Altura (m)" **removido** (2026-10, duplicata exata de "Somar Altura"); mesmo conjunto de 6 unidades (mm/cm/m/polegada/pé/jarda) aceito pelos 3 botões restantes, igual à macro original. Rótulos/tooltips de "Somar Altura"/"Largura"/"Ambas" corrigidos — diziam "na unidade do documento", mas sempre convertiam para metros. **Verificado automaticamente.** **Validação com valor conhecido no Corel: pendente.** |
| Todas as somas: copiar + janela de resultado | Implementado (`RunSum`): janela só após sucesso, mensagem de cópia só quando `CopyToClipboard` não lança excessão. **Verificado automaticamente** (fluxo de sucesso/falha testado na camada de serviço; a chamada de UI/clipboard em si não é coberta por teste automatizado). **Validação visual no Corel: pendente.** |
| Preparar Grid Novo em "Preparação e saída" | Implementado — confirmado por leitura direta do XAML atual. **Validação visual no Corel: pendente.** |
| Status compacto, sem retângulo vazio reservado | Implementado — confirmado por leitura direta do XAML atual (sem altura fixa, sem espaço reservado quando vazio). **Validação visual no Corel: pendente.** |

Build e testes desta rodada:

```powershell
dotnet test tests\PXToolBox.Tests\PXToolBox.Tests.csproj -c Release
# Aprovado! - Com falha: 0, Aprovado: 55, Ignorado: 0, Total: 55

dotnet build host\PXToolBox.CorelHost.Dev\PXToolBox.CorelHost.Dev.csproj -c Release
# Compilação com êxito. 0 Aviso(s). 0 Erro(s).

.\build-release.ps1 -Version 0.1.0-dev.6 -Channel Dev
# Build DEV 0.1.0-dev.6 gerada com sucesso. Nenhuma mudança de código nesta rodada — todas as
# correções já estavam no repositório (ver tabela acima); esta build existe só para dar ao
# usuário um instalador alinhado com o estado atual do código, para a conferência manual.
# Instalador: dist\dev\0.1.0-dev.6\installer\PXToolBox-DEV-Setup-0.1.0-dev.6.exe
```

**Nenhuma versão anterior foi apagada** — `dist\dev\0.1.0-dev.1` até `0.1.0-dev.5` continuam no
disco.

**Como confirmar que o Corel carregou a versão `0.1.0-dev.6`:** o painel não exibe número de
versão (`AssemblyVersion` do host fica fixo em `0.1.0.0`, não acompanha o `-dev.N`). A forma
confiável é: instalar `PXToolBox-DEV-Setup-0.1.0-dev.6.exe`, reiniciar o CorelDRAW, e conferir em
**Configurações do Windows → Apps instalados** (ou Painel de Controle → Programas) que "PX Tool
Box DEV" aparece com a versão `0.1.0-dev.6` — esse texto vem do `AppVersion` do instalador
(`installer/PXToolBoxDev.iss`), gravado a cada build. Isso confirma o instalador usado; não prova
por si só que o CorelDRAW já recarregou o add-on — para isso, feche e reabra o CorelDRAW depois
de instalar.

**Isso NÃO comprova** que o add-on carrega dentro do CorelDRAW real, nem que a UI funciona —
só um teste manual dentro do Corel comprova isso. É o próximo passo concreto. **Esta build não
deve ser chamada de "estabilizada"** — ela compilou e passou os testes automatizados, mas nenhum
dos oito itens acima foi validado pelo usuário dentro do CorelDRAW real ainda.

### Correção `fix/dev-docker-registration` — o que foi verificado, e o que ainda não

A primeira correção (`fix/dev-docker-hosting`) trocou o registro de um item solto em
`uiConfig/commandBars` para um `dockerData` real em `uiConfig/dockers`, alternado por um
`checkButton` no menu Janela → Janelas de encaixe — o mesmo padrão usado pelo MoldMotor e pelo
exemplo oficial do SDK da Corel (eCutDocker). Isso **não foi suficiente**: instalado e testado
de fato nesta máquina, o painel continuou comprimido e o item não apareceu no menu. Investigando
com evidências (ver `docs/ARCHITECTURE.md`, seção "Registro incorreto já persistido"), a causa
real foi confirmada por leitura direta dos sete arquivos `.cdws` desta máquina: o CorelDRAW só
mescla `UserUI.xslt` num workspace quando ele é **criado** — nunca ao reabrir o app, nem quando
o add-on é só atualizado. Como todo workspace já existia antes da correção, nenhum deles herdou
o registro novo sozinho, e todos continuaram com o item antigo. A correção `fix/dev-docker-registration`
estende `scripts/repair-dev-docker-registration.ps1` para também inserir o item que falta, além
de remover o antigo.

Verificado nesta máquina:
- Instalação confirmada correta: hash SHA-256 do `PXToolBoxDev.dll` instalado é idêntico ao
  build do repositório e ao pacote do instalador — não é um binário antigo nem duplicado. Sem
  instalações duplicadas de PX Tool Box em nenhum outro lugar do disco.
- `AppUI.xslt`/`UserUI.xslt` instalados são, byte a byte, os corrigidos (confirmado por leitura
  direta do arquivo instalado).
- Causa raiz confirmada por leitura direta dos sete `.cdws` reais: todos com o item antigo na
  barra padrão, nenhum com o item novo no menu de Janelas de encaixe (enquanto os itens
  equivalentes do MoldMotor e do eCutDocker, no mesmo menu, estão presentes).
- `scripts/repair-dev-docker-registration.ps1` (versão com remoção + inserção) foi executado de
  fato contra **cópias isoladas** dos sete arquivos `.cdws` reais desta máquina — corrigiu os
  sete, preservou os itens do SISBolt/MoldMotor/eCutDocker e todo o resto do conteúdo, manteve
  o XML válido, e uma segunda execução não encontrou mais nada a corrigir (idempotente).
- **Executado de fato contra os sete arquivos `.cdws` reais em uso** (26/10/2026, com o usuário
  confirmando o CorelDRAW fechado antes): removeu o item antigo e inseriu o item novo nos sete,
  com backup de cada um (`<arquivo>.cdws.bak-20261026-1140xx`). Confirmado por leitura direta
  dos arquivos após a gravação: item antigo ausente, item novo presente no menu "Janelas de
  encaixe", XML válido, SISBolt intacto nos sete.
- **Validado pelo usuário no CorelDRAW real** (26/10/2026, depois do reparo acima): o docker
  "PX Tool Box DEV" passou a aparecer corretamente como janela de encaixe lateral, igual ao
  MoldMotor — não mais preso na barra superior. Confirmação literal do usuário: "Deu bom".

**Ainda não confirmado explicitamente item a item** (a correção do ponto principal — docker
lateral em vez de embutido na barra — está validada; os pontos abaixo do roteiro completo da
seção 2 não foram individualmente re-confirmados nesta rodada):
- Redimensionar e desencaixar mantendo o conteúdo utilizável.
- Fechar e reabrir pelo mesmo item de menu.
- Executar uma ferramenta de dentro do docker já no novo formato.
- Persistência do estado (aberto/fechado, posição) depois de reiniciar o CorelDRAW de novo.

## Roteiro manual (a executar no Windows)

### 0. Preparação — necessária mesmo se você já tentou a correção anterior

**Com o CorelDRAW fechado** (salve seus documentos e feche o aplicativo normalmente — não
force o encerramento do processo):

```powershell
# 1) Instalar/atualizar a build corrigida (opção A ou B):
.\dist\dev\0.1.0-dev.1\installer\PXToolBox-DEV-Setup-0.1.0-dev.1.exe
# ou: powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\install-dev-local.ps1

# 2) Corrigir o registro já persistido em cada workspace (remove o item antigo, insere o
#    item que falta no menu "Janelas de encaixe"):
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\repair-dev-docker-registration.ps1

# Para só ver o que seria alterado, sem gravar nada:
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\repair-dev-docker-registration.ps1 -WhatIf
```

A ordem importa: o passo 2 só funciona corretamente depois do passo 1, porque o item que ele
insere referencia o `checkButton` definido no `AppUI.xslt` corrigido. O script do passo 2 só
altera o registro do PX Tool Box DEV — preserva barras personalizadas, o SISBolt, o MoldMotor e
qualquer outro add-in. Faz backup de cada `.cdws` alterado antes de gravar
(`<arquivo>.cdws.bak-<data>-<hora>`).

### 2. Abrir o CorelDRAW e validar o docker

1. Abra o CorelDRAW 2026.
2. Procure "PX Tool Box DEV" em **Janela → Janelas de encaixe** e clique para abrir (o item é
   um alternador: clicar de novo fecha o docker).
3. **Se não aparecer no menu**: confirme que rodou o passo 0 (instalar **e depois** rodar
   `repair-dev-docker-registration.ps1`) com o workspace que você está usando agora. Reiniciar
   o CorelDRAW sozinho **não resolve** — confirmado nesta máquina por evidência direta (ver
   `docs/ARCHITECTURE.md`, seção "Registro incorreto já persistido"): o item só entra no menu
   se o `.cdws` do seu workspace for corrigido pelo script, nunca só por reabrir o app.
4. Confira, nesta ordem (lista de validação pedida para esta correção):
   1. Abrir a janela pelo menu Janela → Janelas de encaixe.
   2. Conferir que ela aparece encaixada (não embutida numa barra, não comprimida).
   3. Redimensionar o docker e desencaixá-lo (arrastar para fora da borda) — o conteúdo deve
      permanecer organizado verticalmente e utilizável, não cortado.
   4. Fechar e reabrir pelo mesmo item de menu.
   5. Executar uma ferramenta qualquer do painel (ex.: "Alternar NO (Nome)" com algo
      selecionado) e confirmar que funciona normalmente dentro do docker.
   6. Reiniciar o CorelDRAW e confirmar que o docker preserva o estado (aberto/fechado,
      posição) entre sessões.
   - Posição inicial (lateral direita): o Corel decide isso por padrão na primeira vez que o
     docker é criado nesse workspace — não há atributo no XSLT que force isso (ver
     `docs/ARCHITECTURE.md`). Se não abrir à direita na primeira vez, arraste-o lá uma vez; o
     Corel deve lembrar a posição depois.
5. Anote: "Conectado ao CorelDRAW (...)" deve aparecer no topo do painel. Se aparecer "Não
   conectado ao CorelDRAW", ver `docs/ARCHITECTURE.md`, seção "Ponto em aberto" — é o primeiro
   problema a investigar (provavelmente a hipótese de conexão via `GetActiveObject` precisa de
   ajuste).

### 3. Caso crítico — Grid com camadas ocultas

**Trabalhe sempre numa cópia do documento real** (nunca no original) — salve uma cópia antes de
começar, ex.: `Copia-teste-grid.cdr`.

Referência de comportamento confirmada por comparação direta com a macro VBA (ver
`Referência/Macros/modulos/Grid.bas`, `Sub PreparaGrid`, e `src/PXToolBox.Outputs/Tools/
GridPreparationService.cs`) — leitura linha a linha confere com a revisão candidata:
- **Alcance**: a página ativa inteira (todas as camadas não-especiais), nunca só a seleção.
- **Camadas ocultas (FE/C) e bloqueadas**: objetos de camadas ocultas **PARTICIPAM** do Grid —
  não é uma escolha arbitrária desta migração, a macro de referência exige isso explicitamente
  (torna cada camada temporariamente visível antes de coletar os objetos). Uma camada
  bloqueada (`Editable = False`) com objetos existentes faz o comando **falhar antes de tocar
  em qualquer coisa** — nem a visibilidade chega a ser alterada.
- **Estados temporários**: cada camada não-especial é tornada visível temporariamente para a
  coleta e o deslocamento; a visibilidade **original de cada camada é sempre restaurada**
  (mesmo se a camada estava oculta e bloqueada ao mesmo tempo, mesmo se o processamento falhar
  no meio — coberto por teste automatizado com falha forçada, ver abaixo). Nenhum objeto é
  agrupado, desagrupado ou movido para outra camada — cada um permanece na camada onde estava,
  só a posição (translação) e o nome mudam.
- **Resultado esperado**: página redimensionada à caixa delimitadora combinada de todos os
  objetos (+30 unidades do documento) e tudo centralizado; cada objeto renomeado para o
  segmento após o primeiro ponto do nome da sua camada (ex.: `CAM1.PP.MA` → objeto renomeado
  `PP`); página renomeada `DESIGN`; documento renomeado com prefixo `SISBolt_` (só se o nome
  ainda era o padrão "Sem título-N"); camadas organizadas por tipo/categoria
  (`OrganizarCamadas`); camadas vazias excluídas só depois de restaurar a visibilidade.
- **Dúvida não resolvida pela referência, documentada e não alterada**: a macro original chama
  `Utilidades.VerificarGerenciadorObjetos()` antes de tudo, que só exibe uma caixa de diálogo
  "O Gerenciador de Objetos está aberto?" e cancela se o usuário responder "Não" — é uma
  precaução do ambiente antigo de VBA, sem lógica de negócio. O add-on atual não reproduz essa
  caixa de diálogo (não há evidência de que o host .NET dependa do Gerenciador de Objetos estar
  aberto para os mesmos acessos a `Layer`/`Shape` funcionarem corretamente). Ao validar, preste
  atenção especial a qualquer comportamento estranho que só aconteça com o Gerenciador de
  Objetos fechado — se encontrar algo, é essa a hipótese a investigar primeiro.

Documento de teste sugerido: 3 camadas chamadas `CAM1.PP.MA`, `CAM1.PP.FE`, `CAM1.PP.C`, cada
uma com um objeto simples (ex.: um retângulo nomeado qualquer coisa).

**Cenário principal:**
1. Registre o estado inicial de cada camada (MA visível, FE visível, C visível).
2. Oculte `CAM1.PP.FE` e `CAM1.PP.C` (ícone de olho no Gerenciador de Objetos).
3. Clique **Preparar Grid** no painel.
4. Confira o resultado (página/documento renomeados, objetos renomeados — ver lista acima).
5. Mostre `CAM1.PP.FE` e `CAM1.PP.C` novamente.
6. Confira integridade: os três objetos continuam existindo, na mesma camada original (não
   foram agrupados nem movidos), na posição translada esperada, com o nome `PP`.
7. **Desfazer (Ctrl+Z) uma vez** deve desfazer toda a operação de uma vez só (um único
   `BeginCommandGroup`/`EndCommandGroup`), incluindo a renomeação de página/documento/objetos e
   o redimensionamento da página.

**Comparação de controle:** repita o mesmo documento (ou uma cópia nova) com as três camadas
visíveis o tempo todo, e confirme que o resultado final é equivalente (mesma renomeação,
mesmo redimensionamento) — a única diferença observável deve ser que, no cenário com FE/C
ocultas, elas voltam a ficar ocultas ao final (o comando não as deixa visíveis).

**Falha controlada:** force uma falha (ex.: bloqueie `CAM1.PP.MA` com um objeto dentro antes de
clicar) e confirme que: nenhuma camada muda de visibilidade, nenhum objeto é tocado, e o Status
do painel mostra a mensagem "Desbloqueie a camada antes de preparar o Grid: CAM1.PP.MA".

Isso replica o comportamento coberto pelos testes automatizados em
`GridPreparationServiceTests`: `PrepareGrid_HiddenFeAndC_ParticipateAndVisibilityIsRestored`
(camadas ocultas participam e têm a visibilidade restaurada),
`PrepareGrid_LockedLayerWithShapes_FailsBeforeMutatingAnything` (falha antes de qualquer
mutação) e `PrepareGrid_ExceptionDuringProcessing_StillRestoresVisibilityBeforePropagating`
(mesmo com uma exceção no meio do processamento, a visibilidade original é restaurada antes de
propagar o erro) — agora com o COM real em vez do fake em memória.

**Nota sobre o painel**: "Preparar Grid Novo" não fica mais na seção "Grid" — foi movido para
"Preparação e saída" (ver `fix/dev-panel-sections-status`). "Preparar Grid" (este roteiro)
continua sozinho em "Grid".

### 4. Demais ferramentas (teste rápido, uma vez cada)

- **NO/NU/AP/TS**: selecione um texto, clique para alternar, confira que o nome mudou; clique
  de novo, confira que voltou.
- **Renomear Objetos Selecionados**: selecione 1+ objetos, digite um nome, confira que todos
  foram renomeados.
- **Alterar Tipo de Peça**: num documento com camadas `CAM1.*`, escolha De=CAM1, Para=SHO1,
  confirme que as camadas foram renomeadas para `SHO1.*` (**funcionou no cenário testado**,
  relato do usuário de 05/11/2026). Enquanto isso, confira o **contraste
  da lista suspensa** (texto legível com fundo escuro, item sob o mouse e selecionado
  diferenciados) — corrigido nesta rodada, mas o usuário relatou **baixo contraste observado
  na caixa de seleção** (05/11/2026) (dev.58: a caixa de filtro da comparação do ListForge Integrado tinha mesmo texto claro sobre fundo claro e foi corrigida; a de Tipo de peça do painel já estava legível — ver 4n); conferência visual pendente até confirmação. A simplificação da ferramenta em si (uma caixa só,
  duas ações: objetos/camadas selecionados) **não foi implementada ainda** — pendente de decisão
  do usuário (ver `docs/mvp-smoke-test.md`, "Pendências desta rodada").
- **Preparar Escudo/Bandeira/Faixa de Capitão**: com objetos selecionados, clique e confira
  que a página foi redimensionada ao conteúdo e renomeada.
- **Somar Altura / Largura / Ambas**: seleção de medidas, sempre em metros nos três botões
  (**"Somar Altura (m)" foi removido, 2026-10** — era uma duplicata exata de "Somar Altura": os
  dois sempre somavam em metros, independente da unidade do documento; ver `docs/migrated-tools.md`).
  Selecione objetos com tamanhos conhecidos, clique e confira: (1) uma janela aparece com a
  operação, o resultado e a unidade (sempre "m"); (2) a janela afirma que o valor foi copiado;
  (3) confirme colando (Ctrl+V) em qualquer lugar; (4) repita com o documento em
  polegadas/pé/jarda — não deve falhar com "Unidade não reconhecida" (bug corrigido numa rodada
  anterior, preservado); (5) com nada selecionado, clique e confirme que NENHUMA janela de
  sucesso aparece, só a mensagem de erro no Status.
- **Preparar Molde Novo**: num documento com camadas de 3 segmentos e grupos com subitens,
  confira a normalização do nome da camada e a renomeação dos subitens não reconhecidos.
- **Agrupar Interseção**: com objetos sobrepostos (mesma posição/tamanho, mais algum objeto
  menor por cima), confira quantos grupos foram criados e confirme visualmente se o resultado
  é o esperado para este comando. **Já confirmado pelo usuário no cenário testado** (2026-10;
  reafirmado em 05/11/2026 — ver `docs/migrated-tools.md`); repita só para casos diferentes.

### 4b. ListForge Standalone — seção "Listas" (nova nesta rodada)

Não depende de documento aberto no CorelDRAW — pode ser testado mesmo sem abrir nenhum `.cdr`.

1. **Primeira configuração**: com o PX recém-instalado (sem `%LOCALAPPDATA%\PXToolBox\Dev\config\listforge-path.txt`),
   clique "Abrir ListForge ↗". Confirme que abre o seletor de arquivo automaticamente (status
   explica "Nenhum caminho do ListForge configurado ainda"). Selecione
   `C:\Projetos\ListForge\bin\Release\net8.0-windows\ListForge.exe` (build Release já presente
   nesta máquina) ou o instalador oficial do ListForge, se preferir testar com ele instalado.
2. **Persistência**: feche e reabra o CorelDRAW (ou só o docker). Clique "Abrir ListForge ↗" de
   novo — deve abrir direto, sem pedir o caminho outra vez.
3. **Caminho com espaços**: aponte para um executável dentro de uma pasta com espaço no nome;
   confirme que abre normalmente.
4. **Arquivo inexistente**: renomeie/mova o `.exe` configurado fora do PX, clique "Abrir
   ListForge ↗" — confirme que o status explica que o arquivo não foi encontrado (pode ter sido
   movido ou removido) e abre o seletor para escolher outro.
5. **Cancelamento do seletor**: clique "Localizar executável…" e cancele a janela — confirme
   que o status diz que a seleção foi cancelada e que o caminho configurado NÃO mudou.
6. **Falha ao iniciar**: configure um caminho que existe mas não é executável válido (ex.: um
   `.txt` renomeado para `.exe`) — confirme que o status reporta a falha ao iniciar, sem travar
   o painel nem impedir uma nova tentativa depois.
7. **Sem documento aberto**: feche todos os documentos do CorelDRAW (ou abra o Corel sem criar
   nenhum) e confirme que "Abrir ListForge ↗" funciona do mesmo jeito — ao contrário de todo
   outro botão do painel, esta seção não exige documento nem conexão ativa.
8. **Isolamento DEV/Prod**: confirme que o arquivo de configuração fica em
   `%LOCALAPPDATA%\PXToolBox\Dev\config\listforge-path.txt` (não em `ApplicationData`/roaming,
   não misturado com nenhuma configuração do ListForge standalone em si). **Não há como testar
   o isolamento contra a distribuição Prod nesta entrega — ela ainda não existe.**

**Verificado automaticamente** (sem abrir nenhum processo real, `ListForgeLauncherTests` e
`ListForgeConfigStoreTests`, perna `net48` de `dotnet test`): primeira configuração, caminho
nunca configurado vs. configurado-mas-ausente (mensagens distintas), caminho com espaços,
caminho inexistente, falha ao iniciar sem interromper tentativas futuras, mensagem de sucesso
nunca afirma "pronto para uso", persistência real em disco (round-trip), e que o arquivo fica
sob `LocalApplicationData`. **Os 8 itens acima, exercitando o botão real dentro do CorelDRAW
com o ListForge real, estão pendentes de validação manual.**

### 4b-bis. Nexor — seção "Produção" (nova nesta rodada, iteração 24)

Não depende de documento aberto no CorelDRAW. Primeira etapa da integração com Produção — só
abrir o executável existente, mesmo padrão do item 4b acima, configuração independente. Ver
`docs/ARCHITECTURE.md`, seção 14, para como a distribuição real foi localizada (não suposta).

1. **Primeira configuração**: com o PX recém-instalado (sem
   `%LOCALAPPDATA%\PXToolBox\Dev\config\nexor-path.txt`), clique "Abrir Nexor ↗". Confirme que
   abre o seletor de arquivo automaticamente (status explica "Nenhum caminho do Nexor
   configurado ainda"). Selecione `C:\Projetos\ProjetoJocasta\dist\Nexor-1.6.29.exe` (o mesmo
   executável que o atalho da barra de tarefas já usa nesta máquina) ou uma versão mais nova, se
   já existir.
2. **Persistência**: feche e reabra o CorelDRAW (ou só o docker). Clique "Abrir Nexor ↗" de
   novo — deve abrir direto, sem pedir o caminho outra vez.
3. **Caminho com espaços**: aponte para uma cópia do executável dentro de uma pasta com espaço
   no nome; confirme que abre normalmente.
4. **Arquivo inexistente**: renomeie/mova o `.exe` configurado fora do PX, clique "Abrir
   Nexor ↗" — confirme que o status explica que o arquivo não foi encontrado (pode ter sido
   movido ou removido) e abre o seletor para escolher outro.
5. **Cancelamento do seletor**: clique "Localizar executável…" e cancele a janela — confirme
   que o status diz que a seleção foi cancelada e que o caminho configurado NÃO mudou.
6. **Falha ao iniciar**: configure um caminho que existe mas não é executável válido (ex.: um
   `.txt` renomeado para `.exe`) — confirme que o status reporta a falha ao iniciar, sem travar
   o painel nem impedir uma nova tentativa depois.
7. **Sem documento aberto**: feche todos os documentos do CorelDRAW (ou abra o Corel sem criar
   nenhum) e confirme que "Abrir Nexor ↗" funciona do mesmo jeito.
8. **Independência da configuração do ListForge**: configure caminhos diferentes para ListForge
   e Nexor (item 4b e este item); confirme que trocar um nunca altera o outro (arquivos
   `listforge-path.txt`/`nexor-path.txt` distintos, ambos sob
   `%LOCALAPPDATA%\PXToolBox\Dev\config\`).
9. **Sem leitura de `nexor.db`**: confirme (por inspeção dos logs do módulo, se necessário) que
   nenhuma operação deste botão lê ou altera `C:\Projetos\Nexor\nexor.db` ou qualquer banco do
   Nexor — a integração desta etapa é só abrir o processo.

**Verificado automaticamente** (sem abrir nenhum processo real, `NexorLauncherTests` e
`NexorConfigStoreTests`, perna `net48` de `dotnet test`): mesma cobertura do item 4b (primeira
configuração, caminho ausente vs. nunca configurado, espaços, inexistente, falha ao iniciar sem
interromper tentativas futuras, mensagem de sucesso nunca afirma "pronto para uso", persistência
em disco) mais a independência real entre as configurações de ListForge e Nexor. **Os 9 itens
acima, exercitando o botão real dentro do CorelDRAW com o Nexor real, estão pendentes de
validação manual.**

### 4c. ListForge Integrado — modo Clássico ("Abrir ListForge Integrado", nova nesta rodada)

Não depende de documento aberto no CorelDRAW. Ver `docs/listforge-classic-parity.md` para o
inventário completo de paridade com o standalone e `docs/ARCHITECTURE.md`, seção 10, para o
mecanismo de teclado.

**-1. Regressão da abertura da janela (CorelDRAW chegou a fechar de verdade por esta causa, ver
`docs/ARCHITECTURE.md`, seção 10, iteração 8 — confirmado corrigido pelo usuário em `0.1.0-dev.15`)**

1. Clique "Abrir ListForge Integrado" e confirme que a janela abre normalmente, sem o CorelDRAW
   fechar ou travar. Repita fechando e reabrindo a janela algumas vezes.
2. Clique no campo "Separador da entrada" e apague/retype o valor — confirme que não há nenhum
   efeito colateral perceptível (este era exatamente o campo cujo valor inicial no XAML disparava
   o crash).

**0. Regressão de teclado e atalhos (prioridade máxima — sem isto, nada abaixo funciona)**

1. Clique "Abrir ListForge Integrado". Clique no campo "Entrada / edição" e digite
   `JOÃO,07,G` seguido de Enter e `MARIA,10,BLM` — confirme que o texto inteiro aparece no campo,
   sem nenhuma ferramenta do Corel ser ativada (atenção especial a teclas que são atalho do
   Corel: `B`, `T`, `Z`, `S`, `F2`, etc.).
2. Teste Enter, Backspace, Delete e as quatro setas dentro do campo — devem funcionar como num
   editor de texto normal.
3. Teste Ctrl+C/Ctrl+V/Ctrl+A/Ctrl+Z (copiar/colar/selecionar tudo/desfazer) no campo de entrada.
4. Repita a digitação nos campos "Localizar"/"Substituir" (dentro do Expander) e no campo de URL
   do diálogo "Extrair lista de link..." (ver item 1 abaixo) — todos usam o mesmo mecanismo.
5. Clique fora da janela do ListForge Integrado, de volta no Corel, e confirme que os atalhos do
   próprio Corel voltam a funcionar normalmente (ex.: `B` ativa a ferramenta de Retângulo).
6. Feche e reabra a janela do ListForge Integrado (botão no painel principal) — confirme que a
   digitação continua funcionando (sem precisar reiniciar o CorelDRAW) e que nenhum hook
   duplicado causa efeito perceptível (ex.: caracteres digitados em duplicidade).

**1. Extrair lista de link (rodada anterior)**

1. Clique "Extrair lista de link...". Digite no campo de URL (confirme que a digitação funciona
   — mesmo mecanismo de teclado do item 0) um link válido que retorne uma lista no formato já
   aceito pelo ListForge standalone. Escolha "Nova lista" e clique "Extrair".
2. Confirme que o texto extraído substitui a entrada atual e que o Status informa quantos
   registros foram extraídos.
3. Repita com "Acrescentar à lista atual" (com texto já presente no campo de entrada) — confirme
   que o texto novo é adicionado ao final, sem apagar o que já estava lá.
4. Teste um link inválido (404, não-JSON, ou formato vazio) — confirme que aparece uma mensagem
   de erro clara, sem travar a janela nem alterar a entrada atual.
5. Compare o texto extraído do mesmo link no ListForge Standalone — deve ser idêntico.

**2. Lista avançada / mapeamento de peça por slot JSON (rodada anterior)**

1. Digite uma lista com múltiplos tamanhos por linha (ex.: `JOAO,10,P,G,M`). Abra o Expander
   "Lista avançada (mapeamento de peça por slot)" e marque "Ativar lista avançada" — confirme que
   aparecem seletores (um por posição de tamanho detectada).
2. Escolha um tipo de peça diferente em cada seletor (ex.: 1º = Regata, 2º = Manga Curta, 3º =
   Short) e clique Processar — confira na aba "Prévia JSON" que cada tamanho foi mapeado para o
   campo correto.
3. Edite a entrada (adicione/remova um tamanho) — confirme que a quantidade de seletores se
   ajusta automaticamente.
4. Escolha o mesmo tipo de peça em dois seletores e clique Processar — confirme que aparece um
   aviso de validação (ordem personalizada não pode repetir o mesmo tipo), sem travar a janela.
5. Compare o JSON gerado com a mesma entrada/ordem no ListForge Standalone (ativando "Lista
   avançada" lá também) — os campos devem ser idênticos.

**3. Resumo de tamanhos processados (rodada anterior)**

1. Processe uma lista com múltiplos tamanhos repetidos entre linhas diferentes (ex.:
   `JOAO,10,G` e `MARIA,11,2-G`). Confirme que aparece, acima da área de saída, um resumo somando
   a quantidade por tamanho (ex.: "G: 3").
2. Clique "Limpar tudo" — confirme que o resumo desaparece.

**4. Processar com prévia de confirmação (rodada anterior — agora o botão "Processar" padrão)**

1. Digite `ANA,10,G` e `BIA,11,M` (uma por linha) e clique "Processar" (o botão primário, com
   prévia). Confirme que abre uma janela "Prévia do processamento" mostrando: 2 registros
   analisados, 2 válidos, 0 avisos, 0 inválidos, "G: 1"/"M: 1" em Tamanhos, "Manga Curta: 2" em
   Tipos de peça.
2. Clique "Voltar" — confirme que a janela fecha, o Status diz "Processamento aguardando
   confirmação" e a aba de saída continua com o resultado anterior (nada foi processado).
3. Clique "Processar" de novo e, na prévia, clique "Processar agora" — confirme que a saída e o
   JSON são preenchidos normalmente, igual ao botão "Processar rápido".
4. Digite uma linha inválida (ex.: `PEDRO,99`, sem tamanho) e clique "Processar" — confirme que
   a prévia mostra 1 inválido, a seção "Confirmação" avisando para corrigir, e o botão "Processar
   agora" desabilitado. Clique "Voltar", clique no aviso correspondente na lista de avisos/erros
   da janela principal (atrás da prévia) e confirme que o cursor vai até a linha errada.
5. Compare a mesma entrada (`ANA,10,G\nBIA,11,M`) processando com prévia no ListForge Standalone
   — os números (registros/válidos/avisos/inválidos/tamanhos/tipos de peça) devem ser idênticos.
6. Clique "Processar rápido (sem prévia)" — confirme que processa direto, sem abrir a janela de
   prévia (mesmo comportamento de antes desta rodada).

**5. Bloqueio de resultado desatualizado, navegação de avisos/erros, Localizar/Substituir (rodada anterior)**

1. Processe uma lista, depois edite a entrada (ou mude separador/capitalização/ordenação) sem
   processar de novo — confirme que aparece o aviso "A entrada ou as opções mudaram..." e que
   clicar em Copiar/Salvar/Gerar JSON pede confirmação antes de continuar.
2. Digite uma lista com uma linha inválida — clique no item correspondente na lista de
   avisos/erros e confirme que o cursor vai até a linha certa no campo de entrada.
3. Use Localizar/Substituir (próximo/anterior/substituir/substituir tudo, com e sem "Diferenciar
   mai/min") no campo de entrada.

**6. Comparar entrada/saída (rodada anterior)**

1. Digite `ANA,10,G` e `BIA,11,M`, clique "Processar" (qualquer um dos dois botões) e depois
   "Comparar entrada/saída". Confirme que abre uma janela "Comparação entre entrada e saída" com
   o resumo (2 na entrada, 2 na saída, 2 correspondentes, 0 problemas) e a mensagem "Nenhum
   registro foi perdido ou adicionado durante a organização."
2. Clique num item da grade "Diferenças detectadas" e confirme que a linha correspondente é
   selecionada/rolada nos painéis "Entrada original"/"Saída organizada".
3. Use o filtro (ComboBox) para mostrar só uma categoria (ex.: "Correspondentes") e confirme que
   a grade e o texto "Exibindo X de Y" atualizam. Use "Diferença anterior"/"Próxima diferença"
   para navegar entre os problemas (se não houver nenhum nesta entrada, teste com uma entrada que
   gere avisos — ex.: altere manualmente só a saída processando uma lista diferente depois).
4. Clique "Copiar relatório" e confirme (colando em qualquer editor) que o texto inclui o resumo
   e as diferenças para revisão.
5. Clique "Fechar". Edite a entrada (sem processar de novo) e clique "Comparar entrada/saída" —
   confirme que aparece o aviso "A entrada ou as opções foram alteradas..." em vez de abrir a
   comparação com dados antigos.
6. Clique "Limpar tudo" e depois "Comparar entrada/saída" sem processar — confirme a mensagem
   "Não há dados suficientes para comparação."
7. Processe `joão da silva,10,g` com capitalização "Tudo maiúsculo" e compare — confirme que a
   diferença de nome aparece como "Transformado" (não "Alterado"), com o motivo "capitalização
   configurada".
8. Compare a mesma entrada/opções no ListForge Standalone (botão "Comparar entrada e saída" lá)
   — os números do resumo e as categorias devem ser idênticos.

**7. Salvar avançado (rodada anterior)**

1. Com Lista avançada DESATIVADA, clique "Salvar avançado..." — confirme a mensagem "Ative
   Lista avançada antes de usar o Salvar avançado." (sem abrir diálogo nenhum).
2. Ative Lista avançada, mas sem processar — clique "Salvar avançado..." — confirme "Processe a
   lista antes de usar o Salvar avançado."
3. Processe uma lista com Lista avançada ativa, clique "Salvar avançado..." — confirme que abre
   o diálogo com nome base sugerido, modo "Arquivos soltos" marcado por padrão, e que **digitar
   no campo de nome funciona normalmente** (mesmo mecanismo de teclado — não deve ativar
   ferramenta nenhuma do Corel). Escolha uma pasta, clique "Salvar" — confirme 3 arquivos
   (`-entrada.txt`, `-saida.txt`, `.json`) na pasta escolhida, com o conteúdo esperado.
4. Repita processando a mesma lista e salvando com o MESMO nome base/pasta — confirme que NÃO
   sobrescreve os 3 arquivos anteriores: um novo conjunto com sufixo `_v2` aparece ao lado.
5. Repita no modo "Arquivo ZIP" — confirme um único `.zip` com os 3 arquivos dentro (sem pasta
   extra), comparando o conteúdo com a mesma exportação no ListForge Standalone.
6. Clique "Cancelar" no diálogo — confirme que nenhum arquivo foi criado.
7. Edite a entrada depois de processar (sem reprocessar) e clique "Salvar avançado..." — confirme
   o mesmo aviso de resultado desatualizado já usado por Copiar/Salvar/Gerar JSON.
8. Para testar falha de gravação: escolha uma pasta e, antes de clicar "Salvar" no diálogo, torne
   essa pasta somente leitura (ou escolha uma pasta sem permissão) — confirme uma mensagem de
   erro clara, sem a janela principal travar ou perder a lista digitada.

**8. Configurações (nova nesta rodada)**

1. Clique "Configurações...". Confirme que o texto no topo mostra o caminho real
   (`%LocalAppData%\PXToolBox\Dev\config\listforge-integrated-settings.json`).
2. Altere o tamanho de fonte (ex.: 18), clique "Salvar" — confirme que os campos de entrada/
   saída/JSON mudam de tamanho imediatamente. Feche e reabra o ListForge Integrado (fechar a
   janela e clicar "Abrir ListForge Integrado" de novo) — confirme que o tamanho de fonte
   escolhido **persistiu**.
3. Digite um valor inválido de fonte (ex.: "abc" ou "999") e clique "Salvar" — confirme uma
   mensagem de validação clara, sem fechar a janela nem salvar nada.
4. Ative "Usar sempre esta pasta ao exportar" e "Usar sempre este nome base ao exportar",
   escolha uma pasta e um nome, salve. Processe uma lista e clique "Salvar saída" — confirme que
   **não abre diálogo nenhum**, salvando direto no local configurado.
5. Mude o formato padrão do Salvar avançado para "Arquivo ZIP", salve, feche e reabra o
   ListForge Integrado, clique "Salvar avançado..." — confirme que o ZIP já vem marcado por
   padrão.
6. Clique "Restaurar padrões" — confirme o aviso explicando que afeta só este módulo — e depois
   "Cancelar" no diálogo de Configurações — confirme que a configuração salva anteriormente **não
   foi alterada** (reabra Configurações para confirmar).
7. Clique "Exportar configurações...", salve o `.json`. Mude algum valor sem salvar, clique
   "Importar configurações..." e escolha o arquivo exportado — confirme que os campos voltam aos
   valores exportados (ainda exige "Salvar" para valer).
8. Clique "Abrir pasta de configuração" — confirme que o Explorer abre exatamente
   `%LocalAppData%\PXToolBox\Dev\config\`, e que o arquivo `listforge-integrated-settings.json`
   está lá (nunca um arquivo do ListForge Standalone).
9. Para testar configuração corrompida: feche o PX, edite
   `listforge-integrated-settings.json` manualmente deixando o JSON inválido (ex.: apague uma
   chave), reabra o ListForge Integrado — confirme um aviso na barra de status explicando que a
   configuração foi preservada num arquivo "`.corrompido-<data>.json`" na mesma pasta e que os
   padrões foram usados, **sem o PX sobrescrever o arquivo original por conta própria**.
10. Confirme, ao longo de todos os itens acima, que nada disto abre, lê ou grava qualquer
    arquivo do ListForge Standalone (o atalho "Abrir ListForge Standalone ↗" continua
    funcionando independente, com sua própria configuração).

**9. Perfis de trabalho (nova nesta rodada)**

1. Configure o separador, a capitalização, a ordenação e ative "Lista avançada" com uma ordem de
   tipos de peça. Clique "Novo..." no combo "Perfil de trabalho", dê um nome (ex.: "Camisetas") —
   confirme que o novo perfil aparece selecionado no combo e que os controles continuam com os
   mesmos valores (o perfil novo nasce com o estado atual da tela).
2. Mude o separador. Confirme que o nome do perfil no combo passa a mostrar um "*" (alteração não
   salva) e que o botão "Salvar perfil" fica habilitado. Clique "Salvar perfil" — confirme que o
   "*" desaparece.
3. Mude o separador outra vez, mas agora clique "Descartar alterações" — confirme que o campo
   volta ao valor salvo do perfil (não ao valor digitado) e que o "*" desaparece.
4. Crie um segundo perfil ("Calças", por exemplo) com opções diferentes do primeiro. Alterne entre
   os dois perfis no combo (sem alterações pendentes) — confirme que cada troca aplica exatamente
   as opções daquele perfil e que **a lista digitada em "Entrada" nunca é apagada** ao trocar.
5. Com um perfil selecionado, mude uma opção (gerando alteração não salva) e troque para o outro
   perfil no combo — confirme a pergunta "Existem alterações não salvas... Sim/Não/Cancelar".
   Teste as três respostas: "Cancelar" mantém o perfil atual selecionado; "Não" descarta e troca;
   "Sim" salva no perfil anterior e troca.
6. Clique "Renomear..." no perfil "Camisetas", mude o nome — confirme que o combo atualiza.
   Tente renomear para um nome já usado por outro perfil (ex.: o nome atual de "Calças") —
   confirme a mensagem de nome duplicado, sem aplicar a troca.
7. Clique "Duplicar" em qualquer perfil que não seja o Padrão — confirme uma cópia independente
   ("Nome - Cópia") que se torna o perfil ativo; edite uma opção na cópia e confirme que o
   original não é afetado.
8. Clique "Excluir..." num perfil que não seja o Padrão — confirme o pedido de confirmação e que,
   após excluir, se esse perfil estava ativo, o PX volta automaticamente para o perfil "Padrão".
   Selecione o perfil "Padrão" e confirme que os botões "Renomear..."/"Excluir..." aparecem
   desabilitados (o Padrão nunca pode ser renomeado nem excluído).
9. Clique "Restaurar perfil Padrão..." — confirme o aviso de que afeta só o perfil Padrão (não os
   demais), e que, após confirmar, o perfil Padrão volta às configurações oficiais
   (separador "," / Original / Original / lista avançada desativada).
10. Processe uma lista com um perfil ativo e depois troque de perfil (ou altere uma opção) —
    confirme o mesmo aviso de resultado desatualizado já usado por Copiar/Salvar/Gerar JSON (as
    opções do perfil afetam o processamento, então contam como "entrada mudou").
11. Feche e reabra o ListForge Integrado — confirme que todos os perfis criados, o perfil ativo
    selecionado e suas opções **persistiram** exatamente como estavam.
12. Abra "Configurações..." com um perfil não-Padrão ativo — confirme que o texto informa qual
    perfil está sendo editado ali (formato do Salvar avançado/pasta/nome), e que salvar ali não
    afeta os outros perfis.
13. Confirme, ao longo de todos os itens acima, que nada disto abre, lê ou grava qualquer arquivo
    do ListForge Standalone.

**10. Tamanhos customizados (nova nesta rodada)**

1. Clique "Tamanhos customizados...". Confirme que os 4 grupos (Masculino/Feminino/Infantil/
   Meião) aparecem com os tamanhos oficiais pré-preenchidos (ex.: Masculino: "PP, P, M, G, GG,
   XG, XGG, XXGG, XLGG") e que o resumo abaixo lista os tamanhos válidos atuais.
2. Adicione um tamanho novo ao grupo Masculino (ex.: "PP, P, M, G, GG, XG, XGG, XXGG, XLGG,
   GIGANTE"), clique "Salvar". Processe uma lista contendo "FULANO,2,GIGANTE" — confirme que é
   reconhecido normalmente (sem erro de validação).
3. Remova um tamanho que estava na configuração oficial (ex.: apague "XG" do campo de Masculino),
   salve. Processe uma lista contendo "FULANO,2,XG" — confirme que aparece como erro de
   validação ("Tamanho inválido: XG"), **nunca** convertido silenciosamente para outro tamanho
   (ex.: XGG).
4. Digite uma ordenação personalizada diferente da oficial num grupo (ex.: inverta a ordem dos
   tamanhos-base do grupo Infantil) e confirme, após processar uma lista com tamanhos desse
   grupo, que a ordem de reconhecimento/exportação reflete a configuração salva.
5. Apague todo o conteúdo do campo "Tamanhos base" de um grupo (deixe vazio) e clique "Salvar" —
   confirme a mensagem de validação ("Informe ao menos um tamanho-base para {grupo}."), que a
   janela continua aberta com os valores digitados nos OUTROS grupos preservados, e que nada é
   salvo no disco.
6. Com um tamanho customizado válido digitado, clique "Cancelar" — confirme que a configuração
   ativa (verificada reabrindo a tela) **não foi alterada**.
7. Clique "Restaurar tamanhos padrão" — confirme o aviso de que afeta só os tamanhos (não perfis,
   fonte ou Salvar avançado) e, depois de "Salvar", que os 4 grupos voltam aos valores oficiais.
8. Processe uma lista, depois abra "Tamanhos customizados..." e salve qualquer alteração —
   confirme o mesmo aviso de resultado desatualizado já usado por Copiar/Salvar/Gerar JSON
   (tamanhos afetam o processamento, então contam como "entrada mudou").
9. Troque de perfil de trabalho (combo na janela principal) e confirme que os tamanhos
   customizados **continuam os mesmos** — são independentes de perfil, valem para todos.
10. Feche e reabra o ListForge Integrado — confirme que os tamanhos customizados **persistiram**
    exatamente como foram salvos.
11. Confirme, ao longo de todos os itens acima, que nada disto abre, lê ou grava qualquer arquivo
    do ListForge Standalone.

**11. Backup automático de entrada (nova nesta rodada)**

1. Abra uma lista nova (sem arquivo associado), digite algo e clique "Salvar Como" para um
   arquivo novo — confirme que salva normalmente e que NENHUM backup é criado (primeiro
   salvamento, nada para preservar).
2. Edite a entrada e clique "Salvar Entrada" (sobrescrevendo o mesmo arquivo) — confirme que um
   backup do conteúdo ANTERIOR aparece em "Abrir pasta de backups", com nome
   `{nome}_{data}_{hora}{extensão}`, e que o arquivo original foi atualizado com o novo conteúdo.
3. Clique "Salvar Entrada" de novo SEM alterar nada — confirme que NENHUM backup novo é criado
   (conteúdo em disco é igual ao que seria salvo).
4. Clique "Salvar Como" escolhendo um arquivo que já existe (de outra lista, por exemplo) —
   confirme que um backup do conteúdo ANTERIOR desse arquivo é criado, mesmo que o conteúdo da
   lista atual seja diferente (backup incondicional em "Salvar como").
5. Salve duas listas com o mesmo nome de arquivo, mas vindas de pastas diferentes, sobrescrevendo
   cada uma mais de uma vez — confirme que os backups de cada uma coexistem sem um sobrescrever o
   outro (nome com sufixo numérico se colidirem no mesmo segundo).
6. Cancele o diálogo de "Salvar Como" — confirme que nada foi alterado (nem o arquivo, nem a
   pasta de backups).
7. Para testar falha de backup: torne a pasta de backups temporariamente somente leitura (ou
   sem permissão) antes de salvar — confirme uma mensagem clara informando que o backup falhou e
   que a entrada NÃO foi salva, e que o arquivo original permanece intacto (abra-o para
   confirmar).
8. Confirme, abrindo os arquivos envolvidos, que o conteúdo do backup e do arquivo salvo estão
   corretos e íntegros (nunca truncados, nunca em outro formato).
9. Clique "Abrir pasta de backups" no painel Diagnóstico — confirme que abre
   `%LocalAppData%\PXToolBox\Dev\ListForge\Backups\`, nunca a pasta de backups do ListForge
   Standalone.

**12. Diagnóstico e pacote de suporte (concluído nesta rodada)**

1. Abra o ListForge Integrado — no painel Diagnóstico, confirme que o texto de informações de
   suporte mostra: versão do PX Tool Box DEV, versão do núcleo ListForge, versão do CorelDRAW
   (deve mostrar a versão real do Corel aberto, não "não disponível"), runtime/arquitetura,
   caminho de configuração e caminho de logs.
2. Clique "Copiar informações de suporte" e cole em qualquer editor de texto — confirme que o
   texto colado é **idêntico** ao exibido na tela, e que não contém nenhum segredo/credencial.
3. Clique "Abrir pasta de logs" — confirme que abre
   `%LocalAppData%\PXToolBox\Dev\logs\`, com um arquivo `pxtoolbox-integrated-<data>.log` do
   dia atual.
4. Abra esse arquivo de log num editor de texto — confirme que contém a linha de "Startup" com
   as versões, e que **não** contém nenhum conteúdo de lista, nome/número de jogador digitado,
   nem o texto de nenhuma mensagem de excessão (só o tipo da excessão e a pilha, quando houver
   uma falha registrada).
5. Force uma falha (ex.: processar com uma entrada inválida que gere excessão, ou tentar salvar
   avançado numa pasta sem permissão) — confirme que aparece uma nova linha "ERROR" no log
   correspondente à ação, sem derrubar o CorelDRAW nem ocultar a mensagem de erro já mostrada na
   interface.
6. Clique "Gerar pacote de suporte..." — confirme que a mensagem de confirmação lista o conteúdo
   (versões/ambiente, resumo seguro de configurações, logs recentes) antes de pedir o destino.
7. Cancele na mensagem de confirmação — confirme que nada foi gerado. Clique de novo e cancele
   na escolha da pasta — confirme de novo que nada foi gerado.
8. Gere o pacote de verdade, escolhendo uma pasta de destino — confirme que um `.zip` aparece
   lá, com nome `pxtoolbox-listforge-support-<data>-<hora>.zip`.
9. Abra o `.zip` e confirme que contém exatamente `support-info.txt`, `settings-summary.txt` e
   uma pasta `logs/` com os logs recentes — **nunca** a lista digitada, nenhum documento do
   Corel, nenhum backup de entrada, nenhum arquivo de produção.
10. Abra `settings-summary.txt` e confirme que **não** contém o nome do perfil de trabalho, a
    pasta de saída nem o nome de lista padrão configurados (só campos seguros: tamanho de fonte,
    opções de processamento, resumo de tamanhos customizados).
11. Repita a geração do pacote enquanto o arquivo de log do dia está aberto/travado por outro
    programa (ex.: um editor de texto com bloqueio exclusivo) — confirme que o pacote ainda é
    gerado, com uma mensagem informando que aquele log específico não pôde ser incluído.
12. Confirme, ao longo de todos os itens acima, que a pasta de backups de entrada (item 11,
    acima) permanece intacta — a retenção de logs nunca deve removê-la ou seu conteúdo.

**13. Histórico de processamentos (nova nesta rodada)**

1. Com o histórico vazio (primeira execução, ou depois de "Limpar histórico"), clique
   "Histórico..." — confirme a mensagem "Nenhum processamento foi registrado ainda." (sem
   travar).
2. Processe uma lista e clique "Processar"/"Processar com prévia" várias vezes — confirme que
   **nenhum** registro aparece no histórico só por processar (abra "Histórico..." de novo para
   checar).
3. Clique "Salvar saída", escolhendo um arquivo — confirme que um novo registro aparece no topo
   do histórico, com a data/hora atual, a quantidade de linhas e o caminho exato do `.txt`
   salvo.
4. Clique "Gerar JSON" — confirme um novo registro com o caminho do `.json`.
5. Ative "Lista avançada", processe e clique "Salvar avançado..." (arquivos soltos e, numa
   segunda rodada, modo ZIP) — confirme um registro com o caminho do ZIP (modo ZIP) ou de um dos
   arquivos gerados, incluindo o `.json` quando existir (modo soltos).
6. Selecione um registro e clique "Abrir pasta da saída" — confirme que o Explorer abre com o
   arquivo correspondente já selecionado. Apague esse arquivo manualmente e repita — confirme a
   mensagem "O arquivo de saída não foi encontrado." (sem travar).
7. Abra um arquivo de texto pelo botão "Abrir Lista", extraia uma lista por "Extrair lista de
   link" e aplique uma edição manual da saída/JSON ("Permitir edição... nesta sessão" ativo) —
   salve a saída/JSON após cada uma e confirme, no histórico, que o nome/tipo de origem exibido
   corresponde: nome do arquivo (sem o caminho completo) para "Abrir Lista", "Lista extraída de
   link" para o link, e "Lista de saída editada"/"JSON editado" para a edição manual, conforme o
   caso. Clique "Limpar tudo" e salve algo colado diretamente — confirme "Texto colado".
8. Clique "Limpar histórico" — confirme a pergunta de confirmação Sim/Não; clique Não e confirme
   que nada foi apagado; clique de novo e confirme Sim — confirme que a lista fica vazia e que
   NENHUM arquivo de saída já salvo em disco foi apagado (abra um dos arquivos para confirmar).
9. Force uma falha ao gravar o histórico (ex.: torne
   `%LocalAppData%\PXToolBox\Dev\config\listforge-integrated-history.json` temporariamente
   somente leitura) e clique "Salvar saída" — confirme que a exportação em si **continua
   funcionando normalmente** (arquivo salvo, mensagem de sucesso) e que a falha do histórico só
   aparece no log do módulo (`Abrir pasta de logs`), nunca numa mensagem de erro que sugira que a
   exportação falhou.
10. Gere o pacote de suporte (painel Diagnóstico) e confirme que o `.zip` **não** contém o
    arquivo `listforge-integrated-history.json` nem qualquer nome de arquivo/lista do histórico.
11. Feche e reabra o ListForge Integrado — abra "Histórico..." de novo e confirme que os
    registros **persistiram** (lidos do arquivo em disco, não só da sessão anterior).

**14. Importação de documentos — PDF/Word/Excel (nova nesta rodada)**

Prepare previamente um PDF real com texto selecionável, um `.docx` real (parágrafos e, se
possível, uma tabela) e um `.xlsx` real (várias linhas, incluindo um valor com zero à esquerda
como tamanho, ex.: "07", formatado como texto) — todos com nomes, acentos e números reais de
lista, para comparar com o ListForge Standalone usando os MESMOS arquivos.

1. Clique "Abrir Lista...", selecione o PDF — confirme que o conteúdo extraído aparece na própria
   caixa de entrada (editável), com uma mensagem avisando para revisar antes de processar.
   Compare o texto extraído com o mesmo PDF aberto no ListForge Standalone — devem corresponder.
2. Repita com o `.docx` e com o `.xlsx` — confirme que acentos (ex.: "João") e o valor com zero à
   esquerda ("07") aparecem exatamente assim, nunca convertidos (ex.: nunca "7").
3. Se o `.xlsx` tiver mais de uma planilha, confirme que só a PRIMEIRA é lida (mesma regra do
   standalone — sem diálogo de escolha de planilha).
4. Digite algo na entrada (deixando alterações não salvas) e importe outro documento — confirme
   a pergunta de confirmação; responda Não e confirme que a entrada NÃO foi substituída; importe
   de novo e responda Sim — confirme que substitui normalmente.
5. Tente importar um PDF digitalizado (sem texto selecionável, só imagem) — confirme a mensagem
   explicando que não foi possível extrair texto e sugerindo imagem/OCR, sem apresentar uma
   importação vazia como sucesso.
6. Tente abrir uma imagem (.png/.jpg) pela mesma caixa de diálogo (escolha "Todos os arquivos") —
   confirme a mensagem específica informando que OCR não está disponível nesta distribuição, sem
   travar e sem tentar converter a imagem.
7. Tente importar um arquivo corrompido/renomeado (ex.: um `.txt` renomeado para `.docx`) —
   confirme uma mensagem de erro clara, sem travar o Corel e sem apagar a entrada atual.
8. Confirme que a extração de um arquivo grande (vários MB) não bloqueia a interface do PX nem
   do Corel — outros painéis devem continuar respondendo durante a importação.
9. Depois de importar, confirme que Processar/Comparar entrada-saída/Edição manual/Salvar
   avançado/Histórico continuam funcionando normalmente sobre o texto importado, como se tivesse
   sido digitado à mão.
10. Confirme, abrindo os logs do módulo, que nenhuma linha contém o conteúdo da lista importada
    (nomes/números de jogador) — só o tipo da operação e, no máximo, o caminho do arquivo.

### 4c-bis. ListForge Integrado — modo PX (nova nesta rodada, iteração 23)

Não depende de documento aberto no CorelDRAW. Modo "PX — em desenvolvimento", sobre o MESMO
estado de sessão do modo Clássico (ver item 4c) — nenhum destes passos testa uma segunda
implementação de regras, só a apresentação PX e a troca entre os dois modos. Ver
`docs/ARCHITECTURE.md`, seção 10, "Modo PX implementado", para o mecanismo de reparenting.

1. Com "Abrir ListForge Integrado" aberto no modo Clássico (padrão), clique no botão "PX — em
   desenvolvimento" no topo da janela — confirme que a janela muda para o layout de 3 etapas
   (Lista/Revisão/Resultado) sem fechar nem travar o Corel.
2. Antes de trocar de modo, digite algo em "Entrada / edição" no Clássico (ex.:
   `JOÃO,07,G`); troque para PX — confirme que o MESMO texto aparece na etapa Lista do PX (não
   uma caixa vazia). Edite o texto em PX e volte para Clássico — confirme que a edição persiste
   lá também. Repita a ida e volta algumas vezes.
3. Na etapa Lista do PX, confirme que separador/capitalização/ordenação, Localizar/Substituir e
   a seção expansível "Lista avançada" (com a mesma quantidade de posições que apareceria no
   Clássico para a mesma configuração) funcionam normalmente.
4. Clique "Avançar para Revisão →" — confirme contagens reais (registros/válidos/avisos/
   inválidos) e uma tabela com uma linha por registro da entrada atual — nunca dados de exemplo.
5. Digite uma linha sem nome (ex.: só `,07,G`) e volte a Revisão — confirme que aparece um aviso
   "nome não informado" na lista de avisos; clique nesse aviso — confirme que a janela volta à
   etapa Lista com a linha correspondente selecionada/visível no campo de entrada.
6. Na Revisão, clique "Processar" — confirme um indicador "Processando..." temporário (sem
   nenhuma porcentagem ou tempo estimado) e que a janela abre a etapa Resultado ao concluir.
   Clique "Processar" repetidamente/rápido — confirme que não dispara dois processamentos
   simultâneos.
7. Em Resultado, confirme as abas "Lista organizada"/"JSON" mostrando o resultado real
   (inspecionável antes de copiar/exportar) e que Copiar/Salvar/Gerar JSON/Comparar
   entrada-saída/Salvar avançado/Histórico funcionam exatamente como no Clássico.
8. Volte a Lista, altere a entrada (sem voltar a Revisão) e clique "Processar" direto —
   confirme que a tela RECUSA processar o instantâneo desatualizado e atualiza a Revisão em vez
   de produzir um resultado associado à entrada antiga.
9. Force uma falha de processamento se possível (ex.: entrada que o núcleo rejeita) — confirme
   que a entrada/opções permanecem intactas e que o erro aparece na própria etapa Revisão, sem
   fechar a janela nem limpar nada.
10. Com algo digitado/processado, clique "Nova lista" — confirme que pergunta antes de
    descartar. Com a entrada vazia e sem resultado, clique "Nova lista" novamente — confirme que
    NÃO pergunta (nada a perder).
11. Confirme que "Configurações...", "Tamanhos customizados...", o combo de perfil de trabalho,
    o texto de acesso, a barra de status e o Expander "Diagnóstico" continuam acessíveis dentro
    do modo PX (topo da janela).
12. Repita o teste de teclado do item 4c (passo "0") dentro do modo PX — digite acentuação,
    Enter, Backspace, setas — confirme que nenhuma tecla ativa uma ferramenta do Corel.
13. Feche e reabra "Abrir ListForge Integrado" depois de ter deixado o modo PX ativo — confirme
    que a janela abre novamente no modo PX (preferência por perfil persistida).

### 4d. Inspecionar Shape.Properties (nova — ferramenta de diagnóstico, exclusiva DEV)

Sem relação com o ListForge Integrado. Painel DEV → "Diagnóstico" → "Inspecionar
Shape.Properties". **100% somente leitura** — confirme ao longo de todos os itens abaixo que
nenhuma Shape.Properties, nome, camada ou documento é alterado.

1. Sem nenhum documento aberto no CorelDRAW, clique "Inspecionar propriedades" (rótulo até a
   dev.48: "Inspecionar Shape.Properties") — confirme a
   mensagem "Nenhum documento aberto." (janela abre, sem travar).
2. Com um documento aberto e nada selecionado, clique — confirme "Selecione um objeto para
   inspecionar."
3. Selecione 2+ objetos, clique — confirme "Selecione apenas um objeto."
4. Selecione um objeto comum (sem nenhuma Shape.Properties conhecida), clique — confirme que
   abre o inspetor mostrando Nome/Tipo/Camada/Página/StaticID/Largura/Altura corretos, e "Count:
   0" com a mensagem "Nenhuma Shape.Properties encontrada neste objeto." (deixando claro que não
   é erro).
5. **Experimento SISBolt**: com o mesmo objeto, (A) copie o relatório ("Copiar tudo", cole num
   editor de texto para guardar); (B) ative "Tamanho padrão" no SISBolt nesse objeto, abra o
   inspetor de novo (ou clique "Atualizar") e copie o relatório de novo; (C) copie o objeto B
   para outro documento, inspecione-o e copie; (D) desative "Tamanho padrão" no objeto original e
   copie mais uma vez. Compare os 4 relatórios — confirme que `Count` e as entradas de
   `Properties` mudam entre eles de forma consistente com ativar/desativar "Tamanho padrão" (sem
   interpretar qual propriedade especificamente — só observar os dados brutos, como pedido).
6. Com o inspetor aberto, exclua o objeto original no Corel (ou feche o documento) e clique
   "Atualizar" — confirme "O objeto original não está mais disponível." (sem travar a janela).
7. Clique "Copiar tudo" e cole em qualquer editor — confirme que o texto corresponde exatamente
   ao que está na grade. Clique "Salvar relatório..." e confirme que o `.txt` salvo tem o mesmo
   conteúdo.
8. Se encontrar (ou puder forçar) um objeto com uma propriedade cujo valor não seja um tipo
   simples (ex.: um Point/Vector/Curve armazenado), confirme que a linha mostra `<tipo COM:
   ...>` em vez de travar ou mostrar algo ilegível, e que as OUTRAS propriedades do mesmo objeto
   continuam aparecendo normalmente.

### 4e. Controles de Tamanho Padrão na seção Grid (DEV)

Este roteiro valida a escrita feita pelo PX contra o contrato confirmado do SISBolt: nome
exato `KEEP_DESIGN_SIZE`, ID 0 Boolean `True` e ID 1 Double igual à largura atual do objeto.

1. Selecione um objeto sem `KEEP_DESIGN_SIZE` e confirme no inspector que a propriedade não
   existe. Clique **Alternar Tamanho Padrão** e confirme ID 0/ID 1; confirme que qualquer
   propriedade de nome vazio ou outro nome permaneceu inalterada.
2. Altere a largura do objeto sem usar o comando do PX, clique **Atualizar Tamanho Padrão** e
   confirme que o ID 1 mudou para a nova largura, sem o PX redimensionar o objeto.
3. Clique **Alternar Tamanho Padrão** novamente e confirme que todas as entradas com nome
   `KEEP_DESIGN_SIZE` foram removidas fisicamente, em vez de permanecerem com `False`.
4. Selecione vários objetos em estado misto e clique **Alternar Tamanho Padrão**; confirme que
   todos terminam marcados e atualizados. Com todos marcados, repita e confirme que todos são
   removidos. Confirme também a mensagem de status e que um único Ctrl+Z desfaz toda a seleção.
5. Selecione um grupo e confirme que somente o grupo recebe a propriedade; os filhos não são
   percorridos. Copie o grupo/objeto para outro documento e confirme no inspector que a
   propriedade acompanha o objeto.
6. **Tamanho Padrão — estado no botão (dev.48, sem smoke test ainda).** Não há mais linha de texto de estado.
   Confirme ao mudar a seleção: todos marcados → "Alternar Tamanho Padrão" com a cor de acento
   (azul, como era o "Preparar Grid"); estado misto → botão comum só com borda azul mais
   grossa; nenhum marcado, sem seleção ou sem documento → botão comum. A dica do botão diz o
   estado em texto. Confirme também que "Preparar Grid" agora tem a aparência dos demais
   botões.

> **Pendência registrada em 2026-11-17**: usuário relatou que "a função de tamanho padrão não
> está funcionando corretamente" no Corel real. Repro ainda não coletado (duas tentativas de
> AskUserQuestion para precisar o sintoma não resultaram em detalhe concreto — usuário optou
> por registrar e seguir, deixando a investigação para depois). `git diff` daquela sessão
> confirmou que `StandardSizeService`, `ControlUI.Grid.cs`, `UpdateStandardSizeButtonState`/
> `ShowSelectionState` e `CorelDocumentAdapter.ConvertFromInches` não foram tocados naquela
> rodada — então, se for regressão, não é dela.

### 4e-bis. Repro dirigido (2026-11-25): tamanhos diferentes virando o tamanho de UM objeto só

Sintoma relatado agora, mais específico: "objetos que deveriam ter diferentes tamanhos padrão,
mas todos ficam com o tamanho do mesmo objeto, provavelmente o primeiro a ser verificado".

**O que já foi conferido antes de pedir este roteiro** (não é o ponto de partida — é o que já
foi eliminado): `StandardSizeService.Toggle`/`UpdateSelection` leem `shape.Width`/`Height` POR
OBJETO dentro do laço (nunca um valor só fora dele), e `SelectionOf_MultipleShapes_
IsNeverConfusedWithASingleGroupSelection` (`StandardSizeServiceTests.cs`) já prova, com objetos
fake de 10×10 e 20×20, que a lógica grava `KEEP_DESIGN_SIZE` [1]/[2] = 10/10 e 20/20
respectivamente — nunca o mesmo valor pros dois. Ou seja: a camada de negócio (testável sem
Corel) está correta; se o sintoma é real, o defeito está na camada COM (`CorelShapeAdapter`/
`CorelSelectionAdapter`/`CorelCollections.ToShapeList`) ou é específico do Corel real, e só um
teste dentro dele consegue mostrar isso — automatizar com fakes não alcança essa camada.
`UpdateSelection` também foi normalizado nesta rodada pra capturar `ICorelSelection.Shapes` uma
vez só (como `Toggle` já fazia) em vez de 3 vezes — mesmo sem confirmação de que isso causava o
bug, elimina uma inconsistência real entre os dois métodos antes de seguir investigando.

**Hipótese a confirmar ou descartar**: o indexador do `ShapeRange` real (`native[i]` em
`CorelCollections.ToShapeList`) devolve, pra índices diferentes, o MESMO objeto COM (em vez de
um Shape distinto por posição) — nesse caso toda leitura/escrita subsequente (`Width`,
`Properties[...]`) acabaria recaindo sempre sobre o mesmo objeto real, não importa qual posição
da seleção o PX pensa que está tratando.

**Passos** (precisa de 3 objetos de tamanhos BEM diferentes, para não haver dúvida visual):

1. Crie 3 retângulos simples, bem diferentes: A = 5×5 cm, B = 10×10 cm, C = 15×15 cm (qualquer
   unidade, desde que sejam claramente diferentes). Não agrupe.
2. Selecione SÓ o retângulo A e clique **Alternar Tamanho Padrão**. Abra Diagnóstico →
   "Inspecionar Shape.Properties" nele e anote ID 1/ID 2 de `KEEP_DESIGN_SIZE`. Repita
   individualmente pra B e pra C (um de cada vez, desligando o inspector e reabrindo pro
   próximo). **Anote os 3 valores.** Se aqui já saírem errados (ex.: todos os 3 valores batendo
   com o tamanho de A mesmo selecionando só B ou só C), o defeito nem depende de seleção
   múltipla — é mais grave e mais fácil de achar.
3. Clique de novo **Alternar Tamanho Padrão** em cada um (A, B, C), individualmente, para
   DESLIGAR a marcação dos 3 (volta ao estado sem `KEEP_DESIGN_SIZE`).
4. Agora selecione A, B e C **juntos** (Shift+clique nos 3) e clique **Alternar Tamanho
   Padrão** uma única vez. Em seguida, inspecione CADA UM dos 3 objetos, um de cada vez (só dá
   pra inspecionar um por vez — ver aviso "Selecione apenas um objeto"), e anote ID 1/ID 2 de
   cada.
5. Compare os valores do passo 4 com os do passo 2 (os valores ESPERADOS de cada objeto,
   medidos individualmente). Relate exatamente: os 3 bateram com os valores individuais (sem
   bug)? Os 3 saíram iguais entre si (bug confirmado, e qual valor — o de A, B ou C)? Ou saíram
   errados de um jeito diferente (valores que não correspondem a nenhum dos 3)?
6. Repita o passo 4 com **Atualizar Tamanho Padrão** em vez de Alternar (o outro botão, que
   nunca desliga) — útil pra saber se o defeito é só no Toggle ou nos dois.
7. Se o passo 2 (individual, um objeto por vez) já sair errado, registre isso GRANDE — muda o
   diagnóstico por completo (deixa de ser "problema de seleção múltipla" e passa a ser
   "Width/Height ou Properties lendo o shape errado mesmo sem seleção múltipla envolvida").

Leve o resultado (valores exatos do passo 2 e do passo 4-6, não só "funcionou"/"não
funcionou") de volta pra próxima sessão — sem isso, qualquer "correção" seria tentativa no
escuro numa camada (COM real) que não dá pra testar automaticamente nem script
(regra do projeto: nunca automatizar COM no Corel real aberto do usuário).

> **Repro coletado e causa corrigida no mesmo dia (2026-11-25)** — ver `docs/ARCHITECTURE.md`,
> §109, pro histórico completo. Resumo: não era "mesmo objeto" (o segundo objeto testado era
> cópia do primeiro, tamanho igual por desenho, não bug) — era conversão de unidade: Shape.
> Width/Height vêm na unidade NATIVA do documento (`Document.Unit`), não sempre em polegadas
> como o código assumia. Decisivo: um retângulo NOVO de 10×10cm (nunca tocou PowerClip) gravou
> `KEEP_DESIGN_SIZE` = 25,4/25,4 — 2,54× maior que o real. Corrigido em
> `ICorelDocument.ConvertFromDocumentUnit`/`ConvertToInches`; afetava também "Exportar imagem em
> alta resolução" (mesma suposição errada no cálculo de pixels). **Falta confirmar no Corel
> real**, com o próximo instalador Dev: repita o passo 4 (retângulo 10×10cm, Alternar Tamanho
> Padrão, inspecionar) e confirme `KEEP_DESIGN_SIZE` = 10/10, não 25,4/25,4; se usar "Exportar
> imagem", confirme que o arquivo gerado tem as dimensões físicas corretas (ex.: 10cm a 150 DPI
> ≈ 591px, não 1500px).

### 4f. Persistência de perfis de trabalho/configurações/tamanhos (correção da iteração 27)

Valida a correção do erro "Não foi possível salvar os perfis de trabalho: Não foi possível
remover o arquivo a ser substituído." — ver `docs/ARCHITECTURE.md`, seção 17. A lógica de
gravação (`Integrations/AtomicFileWriter.cs`) já foi validada automaticamente com bloqueios
reais de arquivo (ver `AtomicFileWriterTests`); este roteiro cobre o que só pode ser
confirmado dentro do CorelDRAW real.

1. **Criar/renomear/duplicar/excluir perfis**: no ListForge Integrado, abra "Perfil de
   trabalho" e exercite os quatro botões em sequência — confirme que cada ação aparece
   imediatamente na lista e que o status não mostra nenhum erro.
2. **Salvar repetidamente**: clique "Salvar perfil" várias vezes seguidas, rapidamente —
   confirme que nenhuma delas produz o erro relatado.
3. **Fechar e reabrir**: feche o ListForge Integrado (e, se possível, o CorelDRAW) depois de
   criar/renomear um perfil, reabra e confirme que a alteração está lá — nunca confie só na
   tela aberta como prova de que foi salva.
4. **Arquivo bloqueado ou sem permissão**: com o ListForge Integrado aberto, abra
   `%LocalAppData%\PXToolBox\Dev\config\listforge-integrated-settings.json` em outro programa
   de um jeito que o bloqueie para escrita (ex.: um editor que mantém o arquivo aberto com
   exclusividade), tente salvar um perfil no PX e confirme: a alteração continua visível na
   tela do PX, o status/mensagem deixa claro que NÃO foi salva em disco, e nada trava o PX.
   Libere o bloqueio e tente salvar de novo — confirme que funciona.
5. **Preservação do arquivo anterior após falha**: repita o passo 4, mas em vez de liberar o
   bloqueio, feche o PX/Corel com a alteração ainda não salva. Reabra e confirme que o
   arquivo de configuração contém exatamente o estado ANTERIOR à tentativa falha (perfis
   antigos intactos, nada truncado ou corrompido).
6. **Configurações e tamanhos customizados usam a mesma rotina**: repita uma verificação
   rápida do passo 4 também pela tela "Configurações" e pela tela "Tamanhos customizados" —
   confirme a mesma mensagem clara de "não foi salvo" em vez do erro técnico original.

### 4g. Preferências portáteis (Configurações → "Exportar/Importar preferências...")

Distinto do botão já existente "Exportar/Importar configurações..." — este cobre só o recurso
novo (ver `docs/ARCHITECTURE.md`, seção 18).

1. Exporte preferências com um nome de perfil que tenha acento (ex.: "Padrão") e confirme, num
   editor de texto, que o nome do perfil NÃO foi alterado no JSON (sem minúsculas forçadas).
2. Importe esse mesmo arquivo numa instalação limpa (ou depois de "Restaurar padrões") e
   confirme o resumo mostrado antes de aplicar, e que "Salvar" ainda é necessário para valer.
3. Edite o arquivo manualmente para citar um perfil que não existe nesta instalação e confirme
   que a importação ignora essa entrada (reportada, não um erro fatal) sem criar perfil novo.
4. Edite o arquivo para um `schemaVersion` diferente e confirme a mensagem clara de versão não
   suportada. Edite para um tamanho de fonte fora do intervalo e confirme que só esse campo é
   ignorado (o restante do arquivo continua aplicável).
5. Confirme que um backup recuperável aparece na pasta de configuração antes da importação ser
   aplicada.
6. **(dev.78)** Em "Personalizar painel…", renomeie uma seção, crie uma seção com duas
   ferramentas e ligue "Mostrar nomes" nos Favoritos. Exporte as preferências; depois
   "Restaurar padrão" no painel, desligue "Mostrar nomes" e importe o arquivo → o resumo cita a
   personalização e "Mostrar nomes"; após "Salvar", o painel volta exatamente como estava (nomes,
   seção criada na mesma posição, ferramentas nela, Favoritos com nome), sem reabrir o Corel.
   Exporte de novo com o painel sem personalização e importe → a personalização é desfeita.

### 4h. Contexto de pedido (Produção → "Carregar contexto de pedido...")

Ver `docs/integrations/nexor-order-context.md` para o contrato e
`docs/ARCHITECTURE.md`, seções 19–20, para o que foi e não foi implementado (só a importação no
PX; exportação do lado do Nexor ainda não existe).

1. Carregue `docs/integrations/order-context-example.json` — confirme que a janela mostra
   "Contexto recebido — não sincronizado com o Nexor", a data de exportação convertida para o
   horário local, o rolo/máquina de origem e a etiqueta de pedido.
2. Confirme que o caminho do arquivo referenciado aparece como texto (nunca aberto
   automaticamente) e que a janela informa se o arquivo existe ou não nesta máquina.
3. Com o contexto já carregado, clique "Carregar outro contexto..." — confirme que pede
   confirmação antes de substituir.
4. Clique "Limpar contexto" — confirme que pede confirmação e que a janela fecha/limpa sem
   afetar o ListForge Integrado (entrada/resultado preservados se estiver aberto ao mesmo
   tempo).
5. Tente carregar um JSON inválido e um com `schemaVersion` desconhecido — confirme mensagens
   claras no status do painel, sem travar.
6. Confirme que o botão funciona sem nenhum documento aberto no CorelDRAW.

**(dev.62) Resumo na seção Produção — pendente no Corel.** Gere no Nexor um arquivo de um
trabalho COM pedido e outro de um trabalho SEM pedido.

1. Docker estreito, seção Produção: sem contexto, não há resumo e "Ver detalhes"/"Limpar
   contexto" estão desabilitados (a dica explica).
2. Carregue o arquivo com pedido: o resumo mostra rolo/máquina, trabalho de impressão (nome do
   arquivo, tipo e tecido), "Pedido informado" e a data; nada é cortado. A janela de detalhes não
   abre sozinha.
3. "Carregar contexto…" de novo e cancele; depois escolha um arquivo inválido: o resumo
   continua o mesmo e o status diz que o contexto anterior foi mantido. Repita com "Colar
   caminho do contexto…".
4. Carregue o arquivo sem pedido: é aceito (até a dev.61 era recusado); a linha "Pedido
   informado" some; "Ver detalhes" mostra "(não informado neste arquivo)".
5. "Limpar contexto" → Sim: o resumo some, os botões desabilitam, a janela de detalhes (se
   aberta) fecha. O Nexor e o arquivo não mudam.
6. **(dev.63)** Com o arquivo com pedido carregado, Preparação e saída → "Usar contexto de
   produção": "Nome do layout" recebe o pedido informado e o status mostra o valor anterior.
   Preparar Escudo salva "Escudo - <pedido>.cdr". Com o arquivo sem pedido, o campo recebe o
   nome do arquivo de origem. Depois de "Limpar contexto", o botão fica desabilitado.
7. **(dev.64)** Com o arquivo com pedido carregado:
   - Outras ferramentas — Objetos → "Usar contexto de produção": o campo recebe o pedido;
     selecionar objetos e "Renomear Objetos Selecionados" aplica o nome.
   - Produção → "Nomear página ativa com o contexto": a aba da página mostra o pedido; o
     status traz o nome anterior; Ctrl+Z volta o nome.
   - Preparação e saída: "Destino" termina em `\<nome do rolo>`. Preparar Escudo cria a
     subpasta (se não existir) e salva nela; o status termina com "Contexto: rolo … ·
     trabalho …" e o log do dia tem a linha `OutputSave`.
   - Desmarcar "Salvar na subpasta do rolo": salva direto na pasta de saída, como antes.
   - "Limpar contexto": os dois botões novos e a opção ficam desabilitados.
8. **(dev.65)** Com um contexto carregado e nenhuma saída salva: "Exportar resultado para o
   Nexor…" desabilitado; o resumo diz "Nenhuma saída salva…".
   - Preparar Escudo e Bandeira: o resumo mostra "Saídas salvas nesta sessão: 2 (Escudo,
     Bandeira)"; o botão habilita.
   - Exportar: o "Salvar como" sugere `px-resultado-<rolo>-<jobHash>.json` na pasta das
     saídas; o arquivo tem os dois caminhos reais dos .cdr e nenhum status. O Nexor não muda.
   - "Limpar contexto": a confirmação avisa as 2 saídas registradas.
   - Favoritos: adicionar "Alternar NO" e "Remover NO da página" — o de remover aparece em
     vermelho, com moldura.
9. **(dev.67) Recentes.** Numa instalação sem histórico, "Recentes…" fica desabilitado.
   - Carregue dois contextos diferentes (um pelo seletor, outro por "Colar caminho"):
     "Recentes…" abre um menu junto ao mouse com os dois, o mais recente primeiro, nome do
     arquivo, pasta e horário; o carregado agora aparece "(carregado)".
   - Escolha o outro: ele é carregado (resumo muda) e sobe para o topo. Feche e reabra o
     CorelDRAW: a lista continua, mas nenhum contexto é carregado sozinho.
   - Renomeie/mova um dos `.json` e escolha-o: o contexto anterior continua carregado e aparece
     a pergunta para tirar o item da lista ("Não" mantém; "Sim" tira só da lista).
   - Exporte de novo do Nexor sobre o mesmo arquivo e escolha-o: vale o conteúdo novo.
   - "Limpar lista de recentes": a lista some; os arquivos `.json` continuam onde estavam.
   - Adicione "Contextos de produção recentes" aos Favoritos: o atalho abre o mesmo menu, com a
     seção Produção recolhida.

### 4i. Camadas → ocultar camadas dos selecionados / mostrar últimas ocultadas

**Validação real recebida (parcial):** em `0.1.0-dev.48`, CorelDRAW 27.1.0.129, o usuário
executou o passo 0 (diagnóstico de identidade) **sem falhas**. Nessa execução passaram a
ocultação/restauração pelo serviço real, a identidade após renomear/reordenar e o descarte do
registro ao fechar/reabrir o documento. Isso **não** equivale à aprovação do roteiro 4i: os
passos 1–16 continuam pendentes, inclusive o 16 (fechar e reabrir o docker). O resultado vale
para aquela máquina/versão/sessão, não como garantia da API.

**Pendente — os passos 1–16 abaixo não foram executados no CorelDRAW real.** Teste direto na versão
corrigida mais recente (`0.1.0-dev.48` ou posterior): ela contém o ocultar (dev.45), o mostrar
(dev.46), o registro só em memória (dev.47) e o diagnóstico de identidade (dev.48). Não é
preciso instalar a dev.45/46 — o comportamento delas foi substituído (a dev.46 ainda gravava
marcação no documento; não a instale). Até agora só há testes automatizados com fakes (ver
`LayerVisibilityServiceTests`), que não comprovam o comportamento da API no Corel.

O ponto central a confirmar é a identidade de sessão (`docs/ARCHITECTURE.md`, 32.2–32.3): se o
Corel não devolver o mesmo objeto para a mesma camada/documento, o passo 2 já mostra
"Restauração indisponível" — anote isso como resultado (o recurso fica indisponível, mas seguro).

0. **Diagnóstico de identidade (dentro do add-on).** Em **Diagnóstico → "Testar identidade
   de camadas…"** (até a dev.48: "Diagnóstico de identidade de camadas…"): leia o aviso (cria
   um documento temporário, renomeia/reordena/
   exclui/desfaz camadas nele, salva em `%TEMP%`, fecha, reabre, fecha e apaga o arquivo;
   não toca seus documentos nem grava `Properties`) e confirme com "Sim". Ao terminar (dev.52 ou
   posterior), o painel mostra só um resumo ("Diagnóstico concluído: nenhuma falha" ou "N
   falhas"); confirme que ele bate com a linha "Resultado:" do relatório. "Ver relatório" abre o
   relatório completo numa área de altura limitada com rolagem própria (o painel não se estica
   com ele) e "Ocultar relatório" fecha. Clique "Copiar relatório" (até a dev.51: "Copiar teste
   de identidade") e guarde o texto junto do resultado deste roteiro. Confirme também: nenhum
   documento a mais aberto, o documento que estava ativo voltou a ser o ativo, e "Arquivo
   temporário apagado: sim". Cada `[FALHOU]` ou `[ERRO]` é um resultado a registrar, não um
   motivo para repetir até passar; `[OBS]` registra comportamentos que o serviço já trata nos
   dois sentidos. Um relatório sem falhas vale para esta máquina/versão/sessão — não é
   garantia universal da API. Com "Não", confirme "Diagnóstico cancelado — nada foi feito."
1. Abra o PX com um documento: confirme "Mostrar últimas camadas ocultadas" **desabilitado**
   e que a dica (passando o mouse) explica que não há ocultação registrada.
2. Selecione objetos em duas camadas (vários objetos na mesma camada inclusive) e oculte —
   confirme que só essas duas camadas ficam ocultas, citadas uma vez cada no status, SEM a
   frase "Restauração indisponível"; o botão de mostrar fica habilitado e a dica lista as
   camadas e o documento.
3. Ctrl+Z uma vez — confirme que as duas voltam juntas (um passo). Refaça a ocultação.
4. Oculte uma terceira camada à mão (Gerenciador de Objetos). Clique "Mostrar últimas" —
   confirme que só as duas do passo 2 voltam e a terceira continua oculta; o botão volta a
   ficar desabilitado. Ctrl+Z desfaz a restauração num passo só.
5. Selecione objeto em camada já oculta (pelo Gerenciador de Objetos) junto com um em camada
   visível — confirme "Já oculta(s), não registrada(s)" e que, ao mostrar, a já oculta continua
   oculta.
6. Depois de uma ocultação, clique "Ocultar" sem seleção — confirme que o botão de mostrar
   continua habilitado e ainda restaura a ocultação anterior.
7. Oculte, reordene as camadas/páginas e renomeie uma das camadas ocultadas — confirme que
   "Mostrar últimas" ainda mostra as camadas certas.
8. Oculte, exclua uma das camadas ocultadas, clique "Mostrar últimas" — confirme que a outra
   volta e a excluída aparece como "Não encontrada(s)", sem erro.
9. Oculte duas camadas, exclua uma e desfaça só a exclusão (Ctrl+Z) — anote se ela volta a ser
   encontrada ou aparece como "Não encontrada(s)" (ambos seguros; mostra se o Corel recria o
   objeto no Desfazer).
10. Oculte no documento A, ative o documento B, clique "Mostrar últimas" — confirme a recusa
    ("Ative o documento de origem") sem nenhuma mudança em B; volte para A e restaure.
11. Oculte no documento A e feche A sem salvar — confirme que o botão fica desabilitado logo
    após fechar, com dica dizendo que o documento de origem foi fechado; nada alterado em B.
12. Oculte no documento A, SALVE, feche e reabra o mesmo arquivo — confirme o botão
    desabilitado e que "Mostrar últimas" não age no arquivo reaberto (camadas continuam
    ocultas como foram salvas).
13. Ainda com o arquivo do passo 12: confirme que nenhuma propriedade `PXToolBox.LastHiddenLayers`
    aparece no documento nem nas camadas (por exemplo, por macro VBA consultando
    `ActiveDocument.Properties.Exists("PXToolBox.LastHiddenLayers", 1)` e o mesmo em cada
    `Layer.Properties`).
14. Selecione um objeto na camada de Guias junto com outro comum — confirme que Guias nunca é
    ocultada nem mostrada.
15. Teste com uma camada MESTRA (camada em todas as páginas): oculte e mostre — confirme que não
    aparece "Restauração indisponível" nem "invalidada" por ela ser listada duas vezes.
16. Oculte camadas (botão de mostrar habilitado), feche o docker do PX e reabra-o — confirme
    o botão desabilitado com a dica "o painel foi fechado depois da última ocultação" e que as
    camadas continuam ocultas (Ctrl+Z ainda as mostra). Isto confirma o descarte do registro ao
    encerrar o painel, que o diagnóstico do passo 0 não simula.

### 4j. Favoritos do painel (dev.51; atalhos em ícone desde a dev.53)

**Pendente — nada abaixo foi executado no CorelDRAW real.** (Uso real parcial: na dev.50 o
usuário salvou um favorito, o que mostra a gravação funcionando, mas não substitui este roteiro.)
Já verificado fora do Corel: testes automatizados (lista, catálogo, persistência, configuração
antiga/corrompida, Ids desconhecidos, exportação/importação, atalho disparando o clique do
original, dica com o nome) e renderização do painel compilado (`docs/ARCHITECTURE.md`, 35 e
35.1). As pendências anteriores (4i — inclusive o passo 0, Diagnóstico — e 4e passo 6, Tamanho Padrão)
continuam valendo, independentes
desta seção.

1. Instale a dev.53 (ou posterior) com a configuração que você já tem: favoritos já salvos
   aparecem como ícones; sem favoritos, "Favoritos" mostra a orientação "Clique com o botão
   direito…". Perfis e demais configurações do ListForge Integrado continuam iguais.
2. Botão direito em "Preparar Grid" → "Adicionar aos favoritos": aparece o ícone de grade. Repita
   com "Alternar Tamanho Padrão" e "Mostrar últimas camadas ocultadas" (desabilitado: o menu
   precisa abrir mesmo assim). Teste também pelo teclado (Tab até o botão, Shift+F10).
3. Pare o mouse sobre cada ícone: a dica mostra o nome da ferramenta (negrito) e a dica do botão
   original. Os ícones aparecem (não quadrados vazios) — dependem das fontes de ícones do
   Windows. **(dev.57)** A dica tem fundo escuro e texto claro, legível, e quebra
   linha; as dicas dos botões originais também.
4. Botão direito num ícone: "Mover para a esquerda"/"Mover para a direita" mudam a ordem (o
   primeiro não move para a esquerda, o último não move para a direita); "Remover dos favoritos"
   remove só o atalho (o original continua na seção). No menu do botão original, o texto vira
   "Remover dos favoritos" para os que já são favoritos.
5. Clique cada ícone e confirme a mesma mensagem e o mesmo efeito do botão original (um passo
   de Ctrl+Z, quando o original faz um).
6. Com objetos que tenham Tamanho Padrão selecionados: ícone e original ficam azuis juntos;
   misto → só a borda; sem seleção → comum.
7. "Mostrar últimas camadas ocultadas": ícone desabilitado/habilitado junto com o original e
   com a mesma dica.
8. Feche e reabra o CorelDRAW: favoritos e ordem continuam.
9. Com o ListForge Integrado aberto, mude favoritos no painel e depois salve algo no ListForge
   (ex.: Configurações → Salvar): os favoritos não podem voltar ao estado antigo.
10. Configurações → "Exportar preferências…": o resumo/arquivo lista os favoritos atuais.
    Remova favoritos, "Importar preferências…" desse arquivo → resumo mostra os favoritos →
    confirmar → Salvar: o painel volta a mostrá-los na mesma ordem, sem reabrir.
11. Confirme que nenhum documento do Corel ficou modificado só por adicionar/remover/ordenar
    favoritos.
12. **(dev.56) Todos os botões.** Botão direito em botões de outras seções — Agrupar Interseção,
    Preparar Escudo, Somar Altura, Abrir ListForge Integrado, Abrir Nexor, Inspecionar
    propriedades, os NO/NU/AP/TS de alternar e de remover — oferece "Adicionar aos favoritos".
    Cada ícone tem dica com o nome e faz o mesmo que o original; Escudo/Bandeira/Faixa pelo
    atalho usam o layout e a pasta preenchidos na seção. Favoritos salvos antes da dev.56
    continuam aparecendo.
13. **(dev.66) Arrastar e soltar.** Com pelo menos 4 favoritos (de preferência quebrando em duas
    linhas): arraste um ícone com o botão esquerdo — ele fica esmaecido e uma barra âmbar mostra
    onde vai entrar; solte e a ordem muda (e continua depois de fechar e reabrir o CorelDRAW).
    Arraste da segunda linha para o início da primeira e do primeiro para o fim. Soltar no próprio
    lugar não muda nada; soltar fora dos Favoritos (no documento, em outra seção) cancela e não
    executa nada no documento. Um clique curto continua executando a ferramenta (sem mover). Um
    atalho desabilitado ("Mostrar últimas camadas ocultadas") também pode ser arrastado. O menu
    do botão direito (mover/remover) continua igual.
14. **(dev.72) Ícones.** Nenhum ícone se repete nos Favoritos; Mão Livre é uma mão; a letra
    laranja no canto é a seção (G, Co, Ca, PS, T, O, M, L, Pr, D) e não encosta no símbolo nem
    nas siglas (NO, MA…) a 100% e 150%. Remoção continua vermelha com "−".
15. **(dev.73) Seções e "Mostrar nomes".** Seções na ordem nova (Montagem logo depois do Grid,
    com as cinco ferramentas; Objetos, Tipo de peça e Medidas com nome curto). Com a ordem já
    personalizada antes, ela continua e a Montagem aparece depois do Grid. Nenhum texto do painel
    cita "SISBolt". Nos Favoritos, "Mostrar nomes" ligado: um botão por linha com ícone e nome,
    estado ativo/misto igual; arraste para cima/baixo com barra horizontal. Desligado: ícones.
    Fechar e reabrir o Corel mantém o modo.

### 4k. Personalizar painel (dev.53)

**Pendente — nada abaixo foi executado no CorelDRAW real.** Já verificado fora do Corel: 20
testes automatizados e o painel compilado renderizado e exercitado com configuração isolada
(`docs/ARCHITECTURE.md`, 36).

0. (Próxima build DEV depois da dev.53) Com o docker estreito e Camadas aberta, a legenda
   "Alternar visibilidade de todas as camadas MA, FE ou C da página ativa:" quebra linha sem
   cortar, e MA/FE/C continuam lado a lado, alinhados.
1. Com a dev.53 instalada, o cabeçalho mostra "Personalizar painel…" ao lado de "PX Tool Box
   DEV", mesmo sem documento aberto. Num docker estreito, o botão não pode cortar nem empurrar
   o título para fora.
2. Antes de mexer: preencha "Nome do layout"/"Pasta de saída" em Preparação e saída, deixe
   Camadas aberta e, se der, oculte camadas com "Ocultar camadas dos objetos selecionados".
3. "Personalizar painel…": a lista mostra as 11 seções na ordem atual, todas marcadas. Mova
   Diagnóstico para o topo, desmarque Favoritos e Códigos, e clique **Cancelar**: o painel não
   muda.
4. Repita e clique **Salvar**: Diagnóstico no topo, Favoritos e Códigos somem; o painel não pisca
   nem fecha; os campos preenchidos, Camadas aberta e "Mostrar últimas camadas ocultadas"
   habilitado continuam iguais.
5. Com uma ferramenta favorita cuja seção está oculta (ex.: oculte Grid e reexiba Favoritos), o
   ícone continua funcionando igual ao original.
6. Exiba Favoritos de novo: os mesmos atalhos, na mesma ordem.
7. Feche e reabra o docker e depois o CorelDRAW: o layout continua.
8. "Restaurar layout padrão" → Salvar: ordem original, tudo visível; favoritos e ordem deles
   intactos.
9. Configurações do ListForge Integrado → "Exportar preferências…": o resumo inclui "Layout do
   painel". Mude o layout, importe esse arquivo → Salvar: o painel volta ao layout exportado sem
   reabrir. Importe um arquivo exportado antes da dev.53 (sem layout): o layout atual não muda.
10. Teclado: Tab/Espaço marcam e desmarcam; ▲/▼ mantêm o foco no botão depois de mover; Esc
    cancela.
11. Confirme que nenhum documento do Corel ficou modificado só por personalizar o painel.

12. **(dev.76) Nomes, seções criadas e lugar das ferramentas.** Em "Personalizar painel…":
   renomeie "Objetos" e salve — o título muda no painel e a letra dos favoritos acompanha.
   "+ Nova seção", nomeie, mova para perto do topo; em Ferramentas, mande "Alternar Mão Livre" e
   "Preparar Escudo" para ela. Salvar: a seção aparece com os dois botões; na origem eles somem;
   os botões funcionam (Escudo usa o nome do layout e a pasta de Preparação e saída). Feche e
   reabra o Corel: tudo continua. ✕ na seção criada → as ferramentas voltam. "Restaurar padrão"
   + Salvar → painel original. Nos Favoritos, a chave "Mostrar nomes" liga e desliga.
   **(dev.77)** Mova "Alternar" e "Atualizar Tamanho Padrão" para outra seção: no Grid não sobra
   o subtítulo "Tamanho Padrão" nem linha dupla. A janela "Personalizar painel" fica legível
   (nomes claros, movidas em azul).

### 4l. Remover códigos da página — por código ou todos (dev.55)

**Pendente — nada abaixo foi executado no CorelDRAW real.** Já verificado fora do Corel: testes
automatizados do serviço e o painel compilado carregado (`docs/ARCHITECTURE.md`, 37).

Use um documento de teste com objetos chamados NO, NU, AP e TS — soltos, dentro de grupo e dentro
de PowerClip, em mais de uma camada da página ativa — e um objeto com outro nome qualquer.

1. Seção Códigos aberta num docker estreito: a legenda "Alternar na seleção atual (…)" e
   "Remover da página ativa, um código por vez:" quebram linha sem cortar; NO/NU/AP/TS ficam lado a
   lado; "Remover todos os códigos (NO/NU/AP/TS) da página" quebra o texto sem cortar.
2. Clique o NO de remoção (não o de alternar): só os objetos NO viram "TextoNome", inclusive em
   grupo e PowerClip; NU/AP/TS não mudam. O status diz quantos objetos mudaram. Ctrl+Z desfaz em
   um passo.
3. Repita com NU ("TextoNumero"), AP ("Texto Apelido") e TS ("Texto Tipo Sanguíneo").
4. Desfaça tudo e clique "Remover todos os códigos…": os quatro mudam de uma vez; o objeto com
   outro nome não muda; um Ctrl+Z desfaz tudo.
5. "Remover NO/NU da página" continua igual a antes (só NO e NU).
6. Sem documento aberto: mensagem de status, nada muda. Página sem códigos: "… 0 objeto(s)".

### 4m. Notas da versão (dev.59)

**Pendente — este roteiro ainda não foi executado no CorelDRAW real.**

1. Com a dev.60 (ou posterior) instalada, confira a versão do rodapé e clique **Notas da versão**,
   no início da seção Diagnóstico (na dev.59 ficava no rodapé): a janela
   mostra o mesmo número e as seções Implementado, Alterado e Removido.
2. Confira as novidades do botão/janela em Implementado e a indicação de nenhum registro nas
   categorias vazias. Não devem aparecer novidades históricas de outras versões.
3. Redimensione a janela até a largura mínima: texto quebra linha e, quando necessário, há
   rolagem vertical; o botão Fechar continua acessível.
4. Feche pelo botão, reabra e feche por Esc. Repita sem documento aberto e sem acesso à internet.
5. O documento, as seleções e o estado das ferramentas permanecem iguais após a consulta.
6. Em build local (`0.0.0-dev.local`), confirme o aviso de build local sem notas de outra versão.
7. (dev.60) Botão direito em **Notas da versão** → "Adicionar aos favoritos": o ícone abre a mesma
   janela, inclusive com Diagnóstico oculto em "Personalizar painel…".

### 4n. Pasta de saída padrão e contraste da comparação (dev.58)

**Pendente — nada abaixo foi executado no CorelDRAW real.**

1. Preparação e saída com o campo "Pasta de saída" vazio: "Destino" mostra
   `Z:\Neuber\Saídas (padrão original)` e "Voltar ao padrão original" está desabilitado.
2. "Definir pasta padrão…" → escolha uma pasta de teste: "Destino" passa a dizer "padrão desta
   máquina". Preparar Escudo salva nela. Feche e reabra o CorelDRAW: continua valendo.
3. Digite outra pasta no campo: "Destino" diz "digitada acima" e ela vence o padrão; apague o
   campo e o padrão da máquina volta.
4. "Voltar ao padrão original": volta a `Z:\Neuber\Saídas`. Exportar preferências não inclui a
   pasta (é dado da máquina).
5. ListForge Integrado → comparação entrada/saída: a caixa de filtro fechada e a lista aberta têm
   fundo escuro e texto legível; item sob o mouse e selecionado diferenciados.

### 4o. Aplicar contorno do Grid (dev.61)

**Pendente — nada abaixo foi executado no CorelDRAW real.** Use uma cópia de um documento de Grid.

1. Num documento com 2+ páginas, objetos soltos e um grupo, e guias na página: clique
   **Aplicar contorno do Grid** (seção Grid). Todos os objetos de todas as páginas ficam com
   preenchimento branco e contorno preto fino — o mesmo resultado do passo equivalente do
   Preparar Grid Novo. O status diz quantos objetos mudaram.
2. As guias não mudam de cor/estilo.
3. Um Ctrl+Z desfaz tudo de uma vez.
4. Com Grid oculta em "Personalizar painel…", o atalho dos Favoritos faz o mesmo.

### 4p. Comparação antes/depois (dev.68)

**Pendente — não executado no CorelDRAW.**

1. Documento de teste com um retângulo e um grupo de dois objetos. Diagnóstico → "Comparar com
   a captura" começa desabilitado; "Capturar estado (antes)" habilita e mostra quantos objetos.
2. Sem mudar nada, "Comparar…": "Nenhuma diferença encontrada".
3. Mova e gire o retângulo, renomeie-o e marque Tamanho Padrão (Grid): capture antes, faça as
   mudanças, compare — o relatório mostra posição, rotação, nome e `KEEP_DESIGN_SIZE` [0], [1],
   [2] novos.
4. Agrupe objetos / desagrupe: objeto NOVO/REMOVIDO e "Dentro de" mudando.
5. Confirme que capturar/comparar não cria passo de Desfazer nem marca o documento como
   alterado. Copiar e "Salvar como .txt" funcionam; o campo "Ferramenta testada" aceita
   digitação dentro do Corel.
6. Depois: o roteiro de `docs/sisbolt-tools-investigation.md`, uma ferramenta do SISBolt por vez.
7. **(dev.69) Unidades.** O relatório mostra "Unidade da régua" e "Unidade efetiva da
   geometria (Document.Unit)" de cada captura, e o tamanho da página convertido — confira que
   bate com o tamanho da página no Corel. Para confirmar que Position*/Size* seguem
   `Document.Unit`, num documento de teste com um retângulo selecionado, na janela Imediata do
   editor de macros (Alt+F11, Ctrl+G):
   `? ActiveDocument.Unit, ActiveSelectionRange(1).SizeWidth` → anote;
   `ActiveDocument.Unit = cdrCentimeter` e repita `? ActiveSelectionRange(1).SizeWidth` (deve
   dar ×2,54). Com o PX: capture antes, rode a troca de unidade, compare — o retângulo **não**
   pode aparecer como movido nem redimensionado; só "Documento.Unit: cdrInch → cdrCentimeter".
   Volte com `ActiveDocument.Unit = cdrInch`. Repita o Tamanho Padrão do SISBolt: sem
   "Largura"/"Altura" e com as três entradas `KEEP_DESIGN_SIZE`.

6. **(dev.79)** Diagnóstico → "Roteiro de capturas…": a lista mostra os itens com ○; escolha
   um, siga os 4 passos e, na comparação, confira que "Item do roteiro" já vem com ele →
   "Salvar na pasta de capturas" → o item ganha ✓ no roteiro (aberto ao lado) e o próximo
   pendente fica selecionado. "Abrir pasta das capturas" mostra o arquivo `<item>__data.txt`.

### 4q. Ferramentas do SISBolt (dev.70)

**Pendente — não executado no CorelDRAW.** Para cada ferramenta, registre SEPARADAMENTE:
(A) as propriedades coincidem com as do SISBolt; (B) o SISBolt reconhece na montagem.

1. **Esticar no Tamanho do Molde** — dois retângulos simples iguais: um marcado por "Ativar
   Esticar no Tamanho do Molde" (PX), outro pela ferramenta do SISBolt. (A) Inspecionar
   propriedades: `STRETCH_PROPS` [0] Boolean True nos dois; um com Tamanho Padrão continua com
   as três entradas `KEEP_DESIGN_SIZE`; um Ctrl+Z desfaz. (B) Mesma montagem no SISBolt com os
   dois: o resultado coincide?
2. **Ignorar métricas da variável** — dois textos NO equivalentes, um por ferramenta. (A)
   `IGNORE_SISBOLT_VARIABLE_METRICS` [0] Boolean True; texto, nome e geometria iguais. (B) O
   SISBolt aplica o mesmo tratamento de métricas aos dois?
3. **Mão Livre** — idem com `FREE_HAND_PROPS` [0]. (B) resultado da montagem coincide?
4. **Criar grupo com item único** — capture antes/depois com o PX e com o SISBolt: grupo na
   mesma camada, um filho (o original, mesmo StaticID), grupo na frente e selecionado, nome
   igual, sem Properties; um Ctrl+Z desfaz. Repita com um objeto de outro nome no SISBolt
   (o nome do grupo se repete?) e veja se `ObjectData["Name"]` do grupo fica preenchido. (B)
   O SISBolt reconhece o grupo do PX no fluxo que o usa?
5. **Alinhamento horizontal automático** — dois objetos: a janela mostra os papéis; o olho dá
   zoom na referência; "Trocar papéis" inverte; Salvar grava o mesmo GUID (com hífens) em
   `GUID_IDENTIFIER_PROPS` [0] da referência e `ALIGNMENT_PROPS` [5] do objeto, sem mexer em
   [0]–[4]; um Ctrl+Z desfaz as duas escritas. Referência que já tem GUID: aviso e sem o botão Salvar.
   (B) Montagem com um par configurado pelo PX e outro pelo SISBolt: a centralização horizontal
   coincide?
6. Seleção errada (nenhum objeto; algo que não é texto em Ignorar métricas/Mão Livre) não
   altera nada.
7. **(dev.72; nomes "Alternar …" desde a dev.74) Estado no botão**, igual ao Tamanho Padrão, para
   Alternar Esticar no Tamanho do Molde, Alternar Ignorar métricas da variável e Alternar Mão
   Livre: selecione um objeto marcado → botão destacado; sem marcação → comum; dois objetos, só
   um marcado → só a borda (misto). Clicar com tudo marcado desliga (a entrada some no
   inspetor); misto ou desligado → liga em todos. O atalho dos Favoritos acompanha o estado.
   Desligue no SISBolt um objeto marcado e capture: ele remove a entrada (como o PX) ou grava
   False?
8. **(dev.75)** Alternar Mão Livre: liga em textos NO, NU, AP e TS; com um texto "Texto Nome" (ou
   qualquer outro nome) na seleção, avisa e não altera nada. Um texto NO marcado e renomeado
   depois ainda desliga.
9. **(dev.80) Resetar ângulo** — (a) curva girada 30°: fica em 0°, mesma aparência, posição e
   tamanho; (b) retângulo girado com Tamanho Padrão: vira curva, mesma aparência, marcação
   continua (inspetor); (c) grupo girado com 2–3 curvas: mesmo nome, mesmos filhos na mesma
   ordem, mesmo lugar na camada; (d) texto girado: não muda e o status avisa; (e) Ctrl+Z
   desfaz tudo de uma vez; (f) a montagem reconhece o objeto resetado pelo PX como o resetado
   pela ferramenta original?

### 4r. Padrão antigo e padrão novo (dev.81)

1. Molde com camadas CAM1.Frente.MA (grupo G com Tag, peça, x): Preparação e saída → padrão novo
   → Preparar Molde Novo → camadas CAM1.MOLDE.MA.Frente; objetos Tag, Frente, x.
2. "Converter documento" no molde → CAM1.Frente.MA.Frente; de novo → CAM1.MOLDE.MA.Frente.
   Status diz para qual padrão foi. Ctrl+Z desfaz de uma vez.
3. Grid antigo (CAM1.Frente.MA, CAM1.Costa.MA, CAM1.Frente.FE): Converter → CAM1.MOLDE.MA e
   CAM1.MOLDE.FE, com Frente_RECT/Costa_RECT do tamanho e no lugar exato de cada peça, no fundo.
4. Converter de novo → volta às camadas por peça, sem os _RECT; logos L1… na camada da peça
   em que estão.
5. Padrão novo → Preparar Grid Novo, a partir de um molde (antigo e novo): termina como no item 3.
6. Os botões do padrão antigo fazem exatamente o que faziam antes.
7. A montagem reconhece molde e Grid no padrão novo gerados pelo PX?

### 4s. Cadastro de moldes — fase 1 (dev.82)

1. Criar camadas para a seleção: selecione grupos G, M, BLG de duas peças (Tag, peça, x) → cada
   grupo vai para CAM1.MOLDE.MA.Peça / CAM1.MOLDE.FE.Peça; tamanho fora da lista, grupo com
   duas "peças" ou nome com espaço → não move e o status explica.
2. Maiúsculas: peça e camada .MOLDE. em maiúsculas; o x continua x.
3. Excluir camadas vazias: só as vazias da página ativa saem.
4. Distribuir: vertical e horizontal, maior/menor primeiro, com e sem distanciamento (mm).
   Conferir as distâncias reais na régua.
5. Criar Grid…: escolher o arquivo → o Grid abre com uma camada por categoria, peça, logos e
   PEÇA_RECT do tamanho e no lugar da peça, no fundo; o documento de moldes não mudou (nenhuma
   camada CAM1.MOLDE.MA sobrando, grupos intactos).
6. Selecionar RECT no Grid aberto seleciona todos os _RECT.
7. Ctrl+Z desfaz cada ferramenta de uma vez.
8. **(dev.83) Configurações de moldes…**: digitar nos campos dentro do Corel funciona; a prévia
   acompanha; com um campo obrigatório vazio, Salvar mostra o problema e não fecha. Mudar o sufixo
   infantil (ex.: ANOS) e salvar → Criar camadas aceita um grupo "8ANOS"; Restaurar padrão + Salvar
   volta ao de fábrica.

### 4t. Definir objetos (dev.84)

1. Desenhar uma peça (curva) e dois logos dentro dela; selecionar os três; Nome da peça "Frente",
   Tamanho G → Definir objetos. Esperado: grupo "G" selecionado com TAG, L1, L2, Frente, x (nessa
   ordem na janela de objetos); x com contorno vermelho de 0,2 mm sobre a peça; TAG "G" preta com
   contorno branco, embaixo e no centro da peça.
2. Conferir no Corel: a espessura do contorno do x e da TAG está em mm certos com o documento em
   outra unidade (cm ou polegadas).
3. Repetir com um tamanho M da mesma peça (logos na mesma posição relativa): os logos ganham L1 e L2
   iguais aos do G; a mensagem cita a numeração do grupo "G".
4. Um logo sem par no outro tamanho ganha o próximo número livre (L3).
5. Selecionar o grupo G e Definir de novo (ex.: Tamanho GG): vira "GG", TAG nova "GG", x recriado,
   logos com os mesmos nomes. Sem erro do Corel.
6. Dois objetos do mesmo tamanho selecionados → mensagem de ambiguidade, nada muda.
7. Configurações de moldes: desligar a cópia do laser e a TAG → Definir põe o contorno na própria
   peça e não cria TAG. Fonte "Arial Black" ausente → TAG em Arial.
8. Ctrl+Z desfaz o Definir objetos de uma vez.

### 4u. Detectar objetos em lote (dev.85)

1. Infantil com 6 tamanhos (2A…12A): desenhar 6 peças de tamanhos crescentes, cada uma com os mesmos
   logos na mesma posição; selecionar tudo; Nome da peça "Frente", categoria Infantil → Detectar.
   Esperado: 6 grupos 2A…12A (o menor é 2A), cada um com TAG, L1…, Frente, x; mesmos L em todos.
2. Masculino com só P, M e G: definir antes o G com Definir objetos; selecionar o grupo G e os
   conjuntos soltos de P e M → Detectar. Esperado: P e M certos pela área; logos iguais aos do G.
3. Sem nenhum grupo e faltando tamanhos → mensagem pedindo um conjunto por tamanho; nada muda.
4. Logo encostado/fora da peça: conferir a mensagem (conjunto a mais) e que nada mudou.
5. Ctrl+Z desfaz o lote inteiro de uma vez.

### 4v. Propagar logos (dev.86)

1. Montar G (com 2–3 logos) e P, M, GG da mesma peça sem logos (Definir objetos ou em lote).
   Selecionar os 4 grupos → Propagar logos. Esperado: P, M e GG ganham L1… na mesma posição relativa,
   menores/maiores na proporção da altura da peça; dentro do grupo, atrás da TAG e na frente da peça;
   o G não muda; os 4 grupos ficam selecionados.
2. Mover um logo do G, selecionar de novo os 4 (Tamanho = G) → Propagar. Esperado: só ajusta
   (0 novos); com Tamanho = um que não está na seleção, mensagem pedindo para escolher.
3. Selecionar G e um grupo de outra peça, ou um objeto solto → mensagem; nada muda.
4. Ctrl+Z desfaz a propagação inteira de uma vez.

### 4w. Duplicar peça (dev.87)

1. Com os grupos P, M, G de "Manga" (com logos), selecionar os 3; nome da cópia "Manga2", À esquerda,
   10 mm, Espelhar ligado → Duplicar peça. Esperado: 3 grupos novos P, M, G à esquerda, com a peça
   "Manga2" a 10 mm da original (régua), peça e x espelhados e coincidentes, TAG legível (não
   espelhada), logos com números novos (mesmos em todos os tamanhos); as cópias ficam selecionadas.
2. Repetir com Abaixo e 0 mm → as cópias anteriores somem e as novas ficam embaixo, encostadas, com os
   mesmos números de logo.
3. Nome igual ao da peça, vazio, com espaço, ou objeto solto na seleção → mensagem; nada muda.
4. Ctrl+Z desfaz a duplicação inteira de uma vez.

### 4x. Salvar molde (dev.88)

1. Documento de moldes já salvo: "Nome do molde" = "Camisa Teste" → Salvar molde…. Esperado: a janela
   abre na pasta do documento com "Camisa Teste.cdr"; salvar → o título do Corel passa a ser
   "Camisa Teste.cdr" e o arquivo abre normalmente depois (Arquivo → Abrir).
2. Documento novo (nunca salvo): a janela abre na pasta de moldes (se existir).
3. Nome vazio ou com "/" → mensagem; nenhuma janela abre. Cancelar a janela → "cancelado — nada foi
   salvo".

### 4y. Configurações de moldes nas preferências (dev.89)

1. Configurações de moldes… → mudar algo visível (ex.: nome da TAG "ETIQUETA") → Salvar.
2. ListForge integrado → Configurações → Exportar preferências… → o resumo/arquivo traz a linha
   "Configurações de moldes".
3. Voltar a TAG para "TAG" nas Configurações de moldes; depois Importar preferências… com o arquivo
   do passo 2 → a confirmação lista "Configurações de moldes" → Sim → Salvar. Abrir Configurações de
   moldes: TAG = "ETIQUETA".
4. Importar um arquivo antigo (sem "moldSettings") → as configurações de moldes não mudam.

### 4z. Posição e margens da TAG (dev.90)

1. Sem mexer nas configurações: Definir objetos → TAG embaixo, no centro, encostada na base da peça
   (igual à dev.84).
2. Configurações de moldes → Posição "Superior direita", margens direita 1 e superior 2 → Salvar.
   Definir objetos de novo (redefinir o grupo) → TAG dentro da peça, com a borda direita a 1 cm da
   direita da peça e o topo a 2 cm do topo (régua; documento em mm e depois em cm).
3. "Centro" com esquerda 2 → TAG no meio, 2 cm à direita do centro.
4. Margem -1 → a janela não salva.

### 4aa. Contorno interno por cor de tamanho (dev.91)

1. Configurações de moldes → ligar "Contorno interno na peça", 0,5 mm, estilos padrão → Salvar.
2. Definir objetos num G masculino e num BLG feminino → a peça de cada um ganha um contorno por
   dentro (Propriedades do objeto → contorno "Dentro"), cor da amostra do tamanho; masculino
   contínuo, feminino tracejado. O "x" continua vermelho 0,2 mm contínuo, centralizado.
3. Cor digitada "G #00FF00" → redefinir o G → contorno verde.
4. Desligar "Criar a cópia do laser" com o contorno interno ligado → a janela não salva.
5. Ctrl+Z desfaz o Definir objetos inteiro.

### 4ab. Manual de uso (dev.92)

1. Diagnóstico → "Manual de uso" → a janela abre em "Começando"; clicar de novo traz a mesma janela.
2. Escolher "Cadastro de moldes" → um cartão por ferramenta, na ordem do painel, com "Como usar" e
   "Observações".
3. Digitar "laser" em Filtrar (com o Corel atrás) → as letras entram no campo, não no Corel; a lista
   fica só com o que tem "laser" (Cadastro de moldes com a contagem); clicar nela mostra só essas
   ferramentas. ✕ volta à seção de antes, com tudo.
4. Botão direito em "Manual de uso" → Adicionar aos favoritos → o atalho abre a janela.

### 4ac. Validar molde (dev.93)

Num documento de moldes montado pelo PX (ex.: `TESTE MOLDES.cdr`, com uma cópia de trabalho):

1. Cadastro de moldes → "Validar molde" sem selecionar nada → abre a janela; status com o resumo
   ("N grupo(s) de tamanho de N peça(s) … Nada foi alterado."). Nada muda no desenho.
2. Num tamanho, renomear um logo para o número de outro (ex.: L1 → L2 só no M) → "Validar de novo" →
   ERRO de número trocado no M. Desfazer.
3. Mover um logo de um tamanho para longe → AVISO "não está no mesmo lugar"; apagar um logo → AVISO
   "falta"; "Propagar logos" nesses grupos → "Validar de novo" → os avisos somem.
4. Duplicar peça e conferir que a cópia não acusa "mesmo número em peças diferentes".
5. "Copiar" → colar no Bloco de Notas → o mesmo texto da janela.
6. Página sem grupos de tamanho → "Nenhum grupo de tamanho…".

### 4ad. Régua em tamanho real (dev.94)

1. Desenhar um retângulo de 100 × 50 mm, selecionar → Medidas → "Régua da largura" → embaixo, a 3 mm,
   faixa branca de 0 a 10 cm, traço a cada mm, números 1…10 e "10 cm (100 mm)" no fim; camada RÉGUA
   criada; o retângulo não mudou. Ctrl+Z → a régua some inteira.
2. "Régua da altura" → à esquerda, de baixo para cima, números 1…5. Medir a régua com a ferramenta de
   dimensão do Corel: 50 mm.
3. Distância 0 → "Régua da largura e da altura" → as duas encostadas, a partir do canto inferior
   esquerdo. Distância 10 → afastadas 10 mm. Distância "-1" ou "abc" → mensagem, nada criado.
4. Documento em polegadas (ou outra unidade) → a régua continua com 100 mm.
5. Objeto de 2,5 m → números a cada 5 cm; criação sem travar (medir o tempo).
6. Imprimir em 100% e conferir com uma trena de verdade.

### 4ae. Planejar divisão (Slice) (dev.96)

Primeira etapa de planejamento, ainda sem recorte de objetos.

1. Com um retângulo 200 × 100 cm selecionado, abra Montagem → “Planejar divisão (Slice)…”.
   Confira dimensões iniciais de 200 × 100 cm. Repita com Document.Unit em mm/cm/polegadas,
   mantendo as dimensões físicas. O plano em cm deve ser o mesmo.
2. Escolha 2 linhas, 2 colunas e sobreposição 1,5 cm. As quatro partes têm 100,75 × 50,75 cm;
   a faixa compartilhada é 1,5 cm e os limites externos permanecem nos 200 × 100 cm.
3. Escolha dimensão máxima 100 × 60 cm na área 210 × 95 cm e sobreposição 1,5 cm.
   Espere 3 colunas/2 linhas, avanço horizontal 98,5 cm e vertical 58,5 cm.
   A última coluna tem 13 cm; a última linha, 36,5 cm.
4. Teste vírgula/ponto, zero, negativo, vazio, sobreposição excessiva e mais de 1000 partes.
   Entrada inválida limpa a prévia e o relatório, apresenta o erro e desabilita copiar.
5. Copie o plano e confira medidas e coordenadas. Com a janela aberta, mude a seleção no Corel e
   clique de novo no botão: a mesma janela recebe as medidas novas. Feche a janela. Objetos, seleção,
   Properties, unidade e estado de gravação do documento devem permanecer iguais.
6. Abra sem documento/seleção. Confira a orientação. Adicione aos favoritos e mova a ferramenta
   para uma seção personalizada; os acessos devem abrir a mesma janela.
7. Teste teclado, digitação com hotkeys do Corel, escala 100/125/150%, janela redimensionada
   e texto grande. Registre qualquer falha de foco/contraste.

Registrar versão do PX/Corel e resultado por passo. As pendências anteriores continuam válidas.

### 4af. Buscar ferramenta (dev.96)

1. Clicar em "Buscar ferramenta…" e digitar "regua" → as letras entram no campo, não no Corel; ficam só
   as três réguas, sob "Medidas". Clicar em "Régua da largura" com um objeto selecionado → cria a régua
   como pelo botão da seção; o status aparece.
2. Digitar "camada" → várias ferramentas, agrupadas por seção, na ordem do painel. "xyzzy" → "Nenhuma
   ferramenta…".
3. Renomear uma seção em Personalizar painel e buscar pelo nome novo → as ferramentas dela aparecem.
4. Clicar no nome de uma seção no resultado → a busca limpa, a seção abre e o painel rola até ela.
5. ✕ e Esc → painel normal, com as mesmas seções abertas/fechadas de antes e o layout intacto.
6. **Favoritar pela busca (2026-11-25)**: digitar algo que ache uma ferramenta ainda não favoritada,
   clicar com o botão direito no resultado → menu mostra "Adicionar aos favoritos"; clicar → aparece na
   seção Favoritos, sem precisar abrir a seção onde a ferramenta está. Buscar de novo o mesmo termo →
   botão direito agora mostra "Remover dos favoritos"; clicar → sai dos Favoritos. Confirma que o menu
   do resultado da busca é o MESMO do botão original (clicar em "Adicionar/Remover" originado dos dois
   lugares dá o mesmo resultado).

### 4ag. Dividir em partes (Slice) no documento (dev.97)

Use um arquivo descartável.

1. Arte de 200 × 100 cm (um retângulo com um texto e um bitmap por cima), tudo selecionado. Montagem →
   "Dividir em partes (Slice)…", 2 linhas × 2 colunas, sobreposição 1,5 cm, afastamento 1 cm →
   "Dividir no Corel". Esperado: grupo "Divisão (Slice)" com 4 partes "Parte L1 C1"… sem contorno; cada
   uma mostra só o seu pedaço (texto continua texto, bitmap continua bitmap); partes afastadas 1 cm; a
   arte original oculta no lugar. Medir: cada parte 100,75 × 50,75 cm.
2. Ctrl+Z uma vez → partes somem e a arte original volta visível, igual a antes.
3. Afastamento 0 e "Apagar a arte original" → as partes ficam exatamente sobre a área da arte (a emenda
   de 1,5 cm visível nos contornos do PowerClip); o original não existe mais. Ctrl+Z restaura.
4. Com a janela aberta, selecionar outro objeto e clicar "Dividir no Corel" → aviso "A seleção atual
   tem … mas o plano é de …", nada criado. "Usar seleção atual" → medidas novas; agora divide.
5. Depois de dividir, o botão fica desligado; mudar um campo religa.
6. Dimensão máxima com mais de 50 partes → pergunta antes; "Não" → nada criado. Documento em
   polegadas → partes com as mesmas medidas em cm.
7. Abrir uma parte (Editar PowerClip) → a cópia da arte está inteira lá dentro, na posição original.

### 4ah. Encaixar peças (retangular) (dev.98)

Use um arquivo descartável.

1. Página A4 (ou maior) com 6–8 grupos de tamanhos diferentes espalhados, alguns fora da página.
   Selecionar todos → Montagem → "Encaixar peças (retangular)…". A janela diz quantas peças e o tamanho
   da página. "Página atual", margem 0,5, distância 0,5, giro desligado → prévia sem sobreposição;
   "Encaixar no Corel" → as peças ficam como na prévia, a partir do canto superior esquerdo da página,
   com 5 mm entre elas (medir duas). Tamanhos e conteúdo iguais.
2. Ctrl+Z uma vez → todas voltam para onde estavam.
3. "Rolo", largura 160, "Permitir girar 90°" e "Ajustar a página ao encaixe" → página 160 cm × o
   comprimento do relatório; peças em laranja na prévia saem giradas 90° no Corel, no lugar certo.
4. Uma peça maior que a página (página atual) → aparece em "Não couberam" e fica onde estava.
5. Com a janela aberta, mudar a seleção e clicar "Encaixar no Corel" → aviso "A seleção mudou…",
   nada se move. "Usar seleção atual" → lê de novo.
6. Grupo com PowerClip e texto → encaixa pela caixa, sem mudar o conteúdo. Documento em polegadas →
   mesmas medidas em cm.

### 4ai. Encaixar peças pelo contorno real (dev.99)

Use um arquivo descartável com peças reais (frente, costas, mangas, gola, escudo; algumas como
PowerClip com arte dentro, uma com texto por cima).

1. Selecionar tudo → "Encaixar peças…" → "Pelo contorno real", rolo 160, distância 0,5, "Não girar" →
   "Calcular encaixe". Anotar o tempo do relatório. A prévia mostra os formatos reais (não retângulos);
   peças pequenas aproveitam cavas/decotes. Mensagem "conferida: sem sobreposição…".
2. O relatório lista em "Pela caixa" só o que é texto/imagem ou ilegível — se uma peça normal (curva,
   PowerClip) aparecer ali, anotar o tipo dela (o contorno não veio do Corel).
3. "Encaixar no Corel" → as peças ficam como na prévia; medir a menor distância entre duas peças
   vizinhas (≥ 5 mm). Ctrl+Z uma vez → tudo volta.
4. "Só 180°" e depois "90°, 180° e 270°" → peças giradas saem giradas no Corel, no lugar da prévia
   (conferir uma peça assimétrica para ver se o giro foi para o lado certo).
5. Precisão 2 mm → encaixe mais justo, tempo maior (anotar). Precisão 0,1 → mensagem de limite.
6. Peça com furo (gola em anel) e uma peça pequena → a pequena pode entrar no furo.

### 4aj. Slice pelas guias da página (dev.100)

Arquivo descartável com uma arte de 200 × 100 cm.

1. Selecionar a arte → "Dividir em partes (Slice)…" → 1 linha × 3 colunas → "Criar guias do plano" →
   duas guias verticais em 66,67 e 133,33 cm da esquerda da arte, com nome "PX Slice". Ctrl+Z remove.
2. Criar de novo, arrastar uma guia para outro lugar e acrescentar uma guia horizontal sua → "Pelas
   guias da página" (ou "Ler as guias") → o texto diz 2 verticais e 1 horizontal; a prévia mostra as
   emendas nas posições novas.
3. Uma guia fora da arte e uma inclinada → contadas como ignoradas (a inclinada nem aparece).
4. "Dividir no Corel" → partes cortadas nas guias, com a sobreposição.
5. "Remover guias do Slice" → somem só as "PX Slice"; a sua guia horizontal fica. Guias na página
   mestra (todas as páginas) também são lidas.

### 4ak. Encaixar peças com quantidade (dev.101)

Arquivo descartável com 3 peças (uma PowerClip com arte, uma com texto).

1. "Encaixar peças…" → rolo 160 → "Quantidade por peça": 3, 2 e 0 → a prévia mostra 5 peças, com nomes
   "(1/3)"… no relatório; a peça com 0 não aparece.
2. "Encaixar no Corel" → 3 + 2 objetos no lugar da prévia; as cópias têm a mesma arte/PowerClip/texto
   e as mesmas marcações (inspecionar Properties de uma cópia). A peça com 0 não se moveu.
3. Ctrl+Z uma vez → as cópias somem e as originais voltam ao lugar.
4. Página pequena com quantidade que não cabe → "Não couberam: … (n/n)" e nenhuma cópia a mais criada.
5. Pelo contorno com "Só 180°" e 2 cópias → cada cópia girada só uma vez (conferir a direção da arte).

### 4al. Encaixar peças em várias áreas (dev.102)

Arquivo descartável com 4 a 6 peças de tamanhos diferentes (uma PowerClip com arte).

1. "Encaixar peças…" → "Várias áreas (retalhos)" → áreas `Retalho A: 60 x 40` e `100 x 150` → a prévia
   mostra as duas áreas lado a lado; o relatório tem uma linha por área com peças e aproveitamento.
2. Uma área com texto inválido (`60 x`) → mensagem com o número da área; "Encaixar no Corel" desligado.
3. Áreas válidas, "Desenhar as áreas no Corel" ligado, "Ajustar a página" desligado → "Encaixar no Corel":
   retângulos "Área: Retalho A (60 × 40 cm)" e "Área: Área 2 (100 × 150 cm)" a partir do canto superior
   esquerdo da página, 2 cm entre eles; cada peça dentro da área da prévia.
4. Ctrl+Z uma vez → os retângulos somem e as peças voltam ao lugar.
5. "Ajustar a página ao encaixe" ligado → página do tamanho das duas áreas (largura = soma + 2 cm) e as
   áreas encostadas no canto dela.
6. Pelo contorno, com quantidade 3 numa peça → conferir que cópias que não couberem em nenhuma área não
   foram criadas.

### 4am. Procurar o melhor encaixe e cancelar (dev.103)

Arquivo descartável com 10 a 20 peças de formatos variados (algumas compridas e finas).

1. Pela caixa, rolo 160: anotar o comprimento usado. Marcar "Procurar o melhor encaixe" → o relatório tem
   "Busca: 5 de 5 ordem(ns)…" e o comprimento é igual ou menor (ou mais peças couberam numa página).
2. Pelo contorno, precisão 2 mm, busca ligada → "Calcular encaixe": a mensagem mostra "ordem k de 5", o
   Corel e a janela continuam respondendo (mover a janela, rolar o documento) e aparece "Cancelar cálculo".
3. Durante a busca, "Cancelar cálculo" depois da 1ª ordem → fica um resultado com "(cancelada)" no
   relatório; "Encaixar no Corel" funciona com ele.
4. "Tempo máximo" 2 s com contorno lento → "(parou no tempo máximo)" no relatório.
5. Durante o cálculo, mudar a margem → o cálculo é descartado (nenhum resultado aparece depois).
6. Fechar a janela durante o cálculo → nenhum erro no painel.

### 4an. Ordem de preenchimento das áreas (dev.104)

Arquivo descartável com 6 a 10 peças; "Várias áreas" com "Grande: 140 x 120", "A: 70 x 90", "B: 30 x 30".

1. "Na ordem digitada" → o relatório não tem "Áreas preenchidas"; Grande recebe a maior parte.
2. "Menores primeiro (gasta retalhos)" → "Áreas preenchidas: menores primeiro"; B e A aparecem antes na
   prévia e no relatório. "Encaixar no Corel" com "Desenhar as áreas" → retângulos B, A, Grande, da esquerda
   para a direita, com as peças dentro de cada um. Ctrl+Z desfaz tudo.
3. "Maiores primeiro" → Grande primeiro.
4. Trocar para "Página atual" → as três opções ficam desligadas.

### 4ao. Perfis do encaixe (dev.105)

1. "Encaixar peças…" → "Perfis" mostra "Nenhum perfil salvo." (primeira vez).
2. Rolo 150, distância 1, giro 90°, busca ligada; nome "Teste rolo" → "Salvar" → aparece o botão
   "Teste rolo"; existe `%LocalAppData%\PXToolBox\Dev\config\nesting-profiles.json`.
3. Fechar a janela, abrir de novo com outra seleção → clicar em "Teste rolo" → os campos voltam e a prévia
   é recalculada; as quantidades continuam as da seleção.
4. Mudar o rolo para 160 e salvar com "teste ROLO" → continua um botão só (atualizado).
5. "Excluir" com o nome digitado → o botão some.
6. (Opcional) Estragar o arquivo num editor → ao abrir, aviso "Não foi possível ler os perfis…", Salvar e
   Excluir desligados, a janela encaixa normalmente e o arquivo não muda.

### 4ap. Perfis do encaixe nas preferências portáteis (dev.106)

Precisa de pelo menos 2 perfis salvos (4ao).

1. Configurações → "Exportar preferências" → abrir o .json: tem "nestingProfiles" com os perfis.
2. Excluir um perfil na janela do encaixe e deixar a janela aberta. "Importar preferências" com o arquivo do
   passo 1 → a confirmação lista "Perfis do encaixe (2): …" → "Sim" → "Salvar".
3. Voltar para a janela do encaixe → o perfil excluído reaparece. Salvar um perfil novo → os importados
   continuam lá.
4. Existe o backup `pxtoolbox-dev-preferencias-backup-….json` na pasta de configuração, com os perfis
   de antes.
5. (Opcional) Estragar `nesting-profiles.json`, importar e "Salvar" → aviso de que os perfis NÃO foram
   gravados; o arquivo estragado não muda.

### 4aq. Slice — contorno da arte na prévia (dev.107)

1. Arte com curvas, um grupo com logo, um texto e uma imagem → "Dividir em partes (Slice)…": a prévia mostra
   o contorno (texto e imagem como retângulos) e "Contorno da arte na prévia (texto, imagem… pela caixa)".
2. O contorno coincide com a arte: as bordas encostam na caixa da prévia, e as emendas cortam a arte nos
   mesmos lugares em que cortam no Corel depois de "Dividir no Corel" (conferir 2 linhas × 3 colunas).
3. Desmarcar "Mostrar o contorno da arte" → só as partes; marcar de novo → volta.
4. Trocar a seleção no Corel → "Usar seleção atual" → contorno novo.
5. Arte pesada (muitas curvas): a janela abre em tempo razoável; anotar o tempo. Se aparecer "arte pesada:
   só parte do contorno aparece", anotar quantos objetos.
6. Nada muda no documento ao abrir ou ao ler o contorno (Ctrl+Z não tem passo novo).

### 4ar. Slice — corte livre por guias inclinadas (dev.108)

Documento descartável. Arte com curvas, um texto e uma imagem.

1. Criar 2 guias inclinadas cruzando a arte (ex.: arrastar uma guia e girar, ou pelo diálogo de guias) e 1
   guia inclinada fora da arte. "Dividir em partes (Slice)…" → "Pelas guias da página": "… e 2 inclinada(s)
   sobre a arte; 1 fora dela", prévia com polígonos sobre o contorno da arte, relatório "linhas de corte livres".
2. Conferir na prévia que as linhas passam onde as guias estão no Corel (comparar com a tela).
3. Sobreposição 1,5 cm, afastar 2 cm → "Dividir no Corel": grupo "Divisão (Slice)" com "Parte 1"… polígonos sem
   contorno, cada um com a arte inteira em PowerClip; as partes afastadas do centro; a arte original oculta.
4. Juntar as partes de volta (afastar 0): as emendas se sobrepõem 1,5 cm e nada da arte some (texto e imagem
   continuam editáveis dentro do PowerClip).
5. Ctrl+Z uma vez → volta tudo; as guias continuam lá.
6. Duas guias quase juntas (menos de 0,5 mm) → mensagem "fina demais" e "Dividir no Corel" desligado.
7. Só guias retas (apagar as inclinadas, "Ler as guias") → volta ao plano retangular de antes.

### 4as. Encaixe — canto de início (dev.109)

Documento descartável, A4 em pé, com 3 retângulos e 2 curvas em L (uma delas com texto dentro).

1. "Encaixar peças…" → "Pela caixa", "Começar pelo canto" ↘ Inferior dir. → prévia com as peças no canto de
   baixo à direita e "Começa pelo canto inferior direito" no relatório → "Encaixar no Corel": no documento as
   peças ficam no mesmo canto, a 0,5 cm das bordas.
2. "Pelo contorno real", "90°, 180° e 270°", ↗ Superior dir. → "Calcular encaixe" → "Encaixar no Corel": as L
   encaixam como na prévia (girada para o lado certo, sem sobrepor), o texto continua dentro da sua L.
3. Ctrl+Z uma vez → tudo volta.
4. "Rolo": os cantos de baixo ficam desligados; com um deles marcado, a mensagem pede um canto de cima.
5. "Várias áreas" com 2 áreas e ↙ Inferior esq.: cada área enche a partir do canto de baixo à esquerda dela.
6. Salvar um perfil com ↘ e aplicá-lo noutra janela: o canto volta marcado.

Resultado (2026-11-11, dev.110, documento criado por script; posições lidas pelo COM só para conferir): passo 1 —
peças a 0,50 cm da direita e de baixo, sem sobreposição; passo 2 — a 0,50 cm da direita e do topo, sem
sobreposição pelo contorno, texto continua no PowerClip (só um retângulo girou; giro de peça assimétrica não
exercitado); passo 3 — um Ctrl+Z devolve tudo; passo 6 — perfil confirmado pelo usuário. Passos 4–5 sem resposta.

### 4at. Encaixe — comparar com o original (dev.110)

Documento descartável, A4 em pé, com 3 retângulos espalhados (um deles parcialmente fora da página, à esquerda).

1. Selecionar os 3 → "Encaixar peças…": no relatório, "Original: as peças ocupam L × A cm" — conferir L e A com a
   caixa da seleção no Corel (barra de propriedades), e "no encaixe, …".
2. "Mostrar a posição original": caixas cinza tracejadas exatamente onde os retângulos estão no Corel (inclusive o
   que sai da página); desmarcar some com elas sem recalcular.
3. "Pelo contorno real" → "Calcular encaixe" → marcar/desmarcar: o resultado continua e "Encaixar no Corel" segue
   ligado.
4. Quantidade 2 numa peça: a linha diz "só quando cada peça entra uma vez e todas cabem".

### 4au. Encaixe — rolo em folhas e quantidade opcional (dev.111)

Documento descartável com 6 a 10 peças (uma PowerClip com arte).

1. "Encaixar peças…": "Quantidade por peça" desligado e sem lista; ligar → uma linha por peça; desligar → some e
   cada peça volta a entrar uma vez.
2. "Rolo", largura 160, "Altura da folha" vazia: a prévia fica em pé mesmo com poucas peças.
3. "Altura da folha" 60 (ou o que obrigue 2+ folhas): relatório "Rolo de 160 cm em folhas de 60 cm: N folha(s),
   comprimento total …"; a prévia mostra as folhas uma embaixo da outra; os 4 cantos ficam disponíveis.
4. "Desenhar as áreas" e "Ajustar a página" ligados → "Encaixar no Corel": página 160 × N·60, retângulos
   "Área: Folha 1 (160 × 60 cm)"… empilhados a partir do topo, cada peça dentro da sua folha. Ctrl+Z desfaz tudo.
5. Pelo contorno com folhas: o mesmo, e "conferida: sem sobreposição".
6. Salvar perfil com altura 60, aplicar noutra janela: a altura volta.

### 4av. Encaixe — fileiras alinhadas e últimas opções (dev.112)

As mesmas peças G/GG da comparação com o eCut (2026-11-11).

1. "Encaixar peças…" → "Várias áreas" `175 x 1000` (3 linhas), "Pelo contorno real", distância 1,2, "Só 180°" →
   "Calcular encaixe": as peças em fileiras de 2, sem a peça sozinha no meio; anotar quantas peças e o
   aproveitamento por área e comparar com o eCut (folha 170 × 1000, 12 mm, 180°).
2. Anotar o tempo do cálculo (relatório).
3. Fechar a janela e abrir de novo: várias áreas, contorno, 1,2 e 180° continuam marcados; quantidades desligadas.
4. "Página atual" numa página menor que as peças: a mensagem diz o tamanho da página, o da maior peça e sugere
   "Rolo" ou "Várias áreas".

### 4aw. Encaixe — agrupar por bloco, lado a lado (dev.113)

1. "Encaixar peças…" → "Rolo" com largura e "Altura da folha" pequena o bastante para dar 2+ folhas; "Desenhar as
   áreas no Corel" e "Agrupar por bloco, lado a lado" marcados: a prévia mostra as folhas lado a lado; desmarcar
   volta a empilhar, sem recalcular.
2. "Aplicar": no Corel, as folhas lado a lado (2 cm entre elas); no Gerenciador de objetos, um grupo
   "Bloco: Folha 1", "Bloco: Folha 2"… com o retângulo e as peças de cada folha. Ctrl+Z desfaz tudo de uma vez.
3. "Várias áreas" com a opção: um grupo por área usada ("Bloco: Área 1"…); áreas sem peça não viram grupo.
4. Sem "Desenhar as áreas": os grupos só com as peças; uma folha com uma peça só também vira grupo.
5. Peças com PowerClip continuam intactas dentro do grupo.

Resultado (2026-11-11, documento criado por script — 5 retângulos de 40 × 30 cm; rolo 100, folha 70, sem giro;
conferência por COM, só leitura): passo 2 com áreas (dev.116) — "Bloco: Folha 1" (retângulo + 4 peças) e
"Bloco: Folha 2" (retângulo + 1 peça), lado a lado em X 0 e 102, sem sobreposição; Ctrl+Z uma vez devolve tudo.
Passo 4 (dev.116) — **falhou**: a folha 2, de uma peça só, ficou solta (sem grupo, sem nome): `Shape.Group()` de um
item dá `E_FAIL` no Corel 2026 (`docs/ARCHITECTURE.md`, 84). Corrigido na dev.117 e repetido: "Bloco: Folha 2" é
grupo com a P5; cada peça dentro da sua folha (canto ↘, margem 0, espaçamento 0,12); "2 blocos agrupados"; Ctrl+Z
uma vez devolve tudo, sem sobra do auxiliar. Passos 3 e 5 não exercitados.

### 4ax. Encaixe — separar por camada (dev.114)

1. Documento com duas camadas ("Tactel", "Dry fit") e peças nas duas; selecionar todas.
2. "Encaixar peças…" → "Rolo", "Separar por camada" marcado: o relatório mostra "Tactel — Rolo" e "Dry fit — Rolo",
   cada um com as peças da sua camada; a prévia mostra os dois rolos lado a lado.
3. "Desenhar as áreas" e "Agrupar por bloco" marcados → "Aplicar": no Gerenciador de objetos, o grupo
   "Bloco: Tactel — Rolo" dentro da camada Tactel e "Bloco: Dry fit — Rolo" dentro da Dry fit. Ctrl+Z desfaz tudo.
4. Com "Altura da folha": "Tactel — Folha 1", "Tactel — Folha 2"…; com "Agrupar por bloco", todas numa fileira.
5. Pelo contorno, o mesmo (conferido, sem sobreposição).

Resultado (2026-11-11/13, documento criado por script — camadas Tactel (3 peças) e Dry fit (2), 40 × 30 cm; rolo
100, altura da folha 200; conferência por COM, só leitura): dev.117 — **falhou**: os dois blocos foram agrupados e
ficaram lado a lado, mas o do Tactel foi parar na camada Dry fit (o Corel põe o grupo na camada do último objeto
selecionado; `docs/ARCHITECTURE.md`, 85). Corrigido na dev.118 e repetido com a mesma ordem de seleção: cada
camada só com o seu bloco ("Bloco: Dry fit — Folha 1" e "Bloco: Tactel — Folha 1"), retângulo dentro do bloco, em
X 0 e 102, sem sobreposição pelas posições; Ctrl+Z uma vez devolve tudo às camadas de origem. Passo 5 (contorno)
não exercitado.

### 4ay. Slice — linhas desenhadas (dev.115)

1. Arte qualquer (ex.: banner 200 × 100 cm). "Dividir em partes (Slice)…" → "Criar camada de cortes": a camada
   "Cortes (Slice)" aparece no Gerenciador de objetos. Anotar se ficou ativa.
2. Nessa camada, desenhar: uma linha vertical de cima a baixo da arte; uma horizontal da borda esquerda até a
   vertical (parando nela); uma curva (Bézier) de cima a baixo na metade direita.
3. Selecionar só a arte → "Pelas linhas desenhadas" (ou "Ler as linhas"): "3 linha(s) lida(s)"; a prévia mostra 4
   partes e as linhas tracejadas em vermelho; a curva é seguida.
4. Sobreposição 2 cm → as partes avançam 1 cm além de cada linha, não além das bordas da arte.
5. "Dividir no Corel": 4 PowerClips "Parte 1"…, com a arte dentro, nas formas da prévia; Ctrl+Z desfaz tudo. A
   camada de cortes continua lá, intacta.
6. Uma linha solta no meio da arte: o relatório diz que não separa nada.

Resultado (2026-11-13, dev.118, documento criado por script — grupo "Arte" 200 × 100 cm em (10, 10); as 3 linhas
desenhadas por script na camada criada pelo botão; conferência por COM, só leitura): passo 1 — "Criar camada de
cortes" criou a camada vazia, acima da arte, e a "Camada 1" continuou ativa. Passos 3 e 5, com os valores padrão
(sobreposição 1,5 cm, afastamento 1 cm) — 4 PowerClips "Parte 1"…"Parte 4" com a arte dentro, arte original oculta,
camada de cortes intacta. Nós lidos e descontado o afastamento (cada parte 1 cm para fora do centro da arte): as
partes compartilham 1,5 cm em cada linha (0,75 de cada lado), inclusive na curva (15 nós por lado); a horizontal
só divide a metade esquerda; as bordas de fora coincidem com as da arte. Ctrl+Z uma vez devolve a arte visível e
some com as partes. Passos 4 (com 2 cm) e 6 não exercitados.

### 4az. Slice — arte em cores na prévia (dev.116)

1. Arte colorida com imagem, texto e PowerClip; "Dividir em partes (Slice)…": a miniatura não aparece (desmarcada).
2. Marcar "Mostrar a arte em cores": a arte aparece em cores por baixo das partes, alinhada com o contorno cinza
   (anotar qualquer deslocamento ou margem) e com fundo transparente. Anotar o tempo.
3. Mudar linhas/colunas: a miniatura continua, sem nova espera. "Usar seleção atual" com outra arte: troca.
4. Conferir que nada mudou no documento (Ctrl+Z não tem passo novo) e que não sobrou PNG em
   `%TEMP%\PXToolBox-Dev`.

Resultado (2026-11-13, dev.118; documentos criados por script; o que aparece na janela foi observado pelo usuário,
o documento e a pasta temporária conferidos por COM/arquivos): grupo "Arte" (fundo bege 200 × 100 + círculo +
texto) — a arte aparece em cores, na hora, alinhada com o contorno cinza; mudar colunas não gera de novo; o
documento não mudou e não sobrou PNG (a pasta foi modificada no momento — o arquivo foi criado e apagado). Grupo
"Arte vazada" (círculo e quadrado em cantos opostos, sem fundo) — o vazio entre eles mostra o fundo escuro da
prévia, só tingido pelo azul translúcido das partes: a miniatura é transparente. Passos com imagem/PowerClip,
"Usar seleção atual" com outra arte e o histórico de desfazer não exercitados; arte pesada não medida.

### 4ba. Encaixe — distância entre blocos e legenda (dev.119)

1. Peças selecionadas; "Encaixar peças…" → "Rolo" em folhas (ou "Várias áreas") com pelo menos 2 blocos,
   "Agrupar por bloco" marcado. "Legenda em cada bloco" fica habilitada; desmarcar "Agrupar por bloco" a desabilita.
2. "Distância entre os blocos (cm)" = 10: a prévia afasta os blocos; "-1" mostra o erro e desabilita "Aplicar".
3. Aplicar com legenda: cada grupo "Bloco: …" contém "Legenda: …", em preto, acima do bloco e encostada na
   esquerda dele, com nome, medidas em cm e número de peças certos; os blocos ficam a 10 cm um do outro.
4. Um Ctrl+Z desfaz tudo (peças voltam, legendas e grupos somem).
5. Repetir com "Separar por camada": a legenda de cada tecido fica na camada dele.

### 4bb. Encaixe — giro de cada peça (dev.120)

> Confirmado manualmente no Corel real em 2026-11-16: só o passo 1 (selecionar peça, Montagem › "Girar 90°
> em 90°", botão destacado, Ctrl+Z, misto com as 4 selecionadas). Passos 2–6 (Diagnóstico, salvar/reabrir,
> Ctrl+D/Ctrl+C entre documentos, encaixe com giro, limite do tecido, desfazer o encaixe) **ainda pendentes**.

1. Documento com 4 peças: "Frente" e "Costas" (retângulos 40 × 60 cm), "Manga" (120 × 20 cm) e "Faixa" (120 × 20 cm).
   Selecionar "Manga" → Montagem › "Girar 90° em 90°": o botão fica destacado; Ctrl+Z desfaz (botão volta) e
   refazer. Selecionar "Faixa" → "Não girar (só 0°)". Selecionar as 4: "Herdar do tecido" e os outros dois botões
   mostram só a borda (misto).
2. Conferir em Diagnóstico › Inspecionar propriedades: "Manga" tem `PXTOOLBOX_NEST_ROTATION` = 2, "Faixa" = 0, e as
   outras entradas da peça (se houver, ex.: Tamanho Padrão) continuam lá; nomes não mudaram.
3. Salvar, fechar, reabrir: as marcações continuam (passo 2 de novo). Ctrl+D na "Manga": a cópia também tem 2.
   Ctrl+C na "Manga" e Ctrl+V em outro documento: anotar se a cópia mantém a marcação.
4. As 4 selecionadas → "Encaixar peças…" → "Rolo" de 100 cm, "1. O que tentar girar (peças sem giro próprio marcado no painel)": "Só 180°", pelo
   contorno: a Manga entra deitada (girada 90°), a Faixa fica em "Não couberam", Frente/Costas só 0° ou 180°; o
   relatório tem a linha "Giro próprio: Manga (90° em 90°), Faixa (não girar)".
5. "2. Limite do tecido (vale para TODAS as peças, mesmo com giro próprio marcado)": "0° e 180°" → recalcular: a Manga não cabe mais e o relatório diz "limitado: Manga".
   Salvar um perfil com esse limite, mudar o limite e aplicar o perfil: o limite volta.
6. Voltar para "sem limite", aplicar no Corel: peças no lugar, a Manga girada; um Ctrl+Z desfaz o encaixe inteiro e a
   marcação continua nas peças.

### 4bc. Medidas depois da conversão de unidade num lugar só (dev.122)

Refatoração interna (C2 de `docs/architecture-audit.md`): nenhuma medida deve mudar. Usar um documento de teste com
a régua em **centímetros** e, de preferência, repetir um passo com a régua em **polegadas**.

1. Régua (fita métrica) horizontal e vertical numa peça de 50 × 30 cm: os números e o espaçamento das marcas batem
   com a peça, como na dev.120; contorno da fita fino (0,2 mm) e marcas 0,1 mm.
2. Moldes: "Duplicar" com distância (ex.: 10 mm) e "Distribuir" com e sem distância: o espaço entre as cópias é o
   digitado. "Definir molde": margens da TAG (cm) e espessuras do contorno/laser iguais às da configuração.
3. Encaixe pela caixa e pelo contorno, com margem/distância (ex.: 1 cm) e "Áreas": aplicar no Corel; as posições
   batem com a prévia e a página/áreas têm as medidas do relatório.
4. Fatiar: ler a arte (medidas em mm na janela iguais às da seleção), prévia da miniatura, guias e cortes
   desenhados, aplicar com separação (ex.: 5 mm): pedaços com a separação digitada.
5. "Resetar ângulo" numa peça levemente girada: volta para 0°, como antes.
6. Um Ctrl+Z por operação, como antes.

### 4bd. Painel depois do ControlUI dividido por seção (C3)

Refatoração interna (C3 de `docs/architecture-audit.md`): nenhum botão deve mudar de lugar, nome ou
comportamento — só o código por trás foi reorganizado em arquivos por seção do painel.

1. Abrir o painel do PX Tool Box DEV no CorelDRAW: todas as seções aparecem (Favoritos, Grid, Montagem,
   Cadastro de moldes, Códigos, Camadas, Preparação e saída, Tipo de peça, Objetos, Medidas, Listas,
   Produção, Diagnóstico), recolhidas/expandidas como antes.
2. Clicar em um botão de cada seção, confirmando que ainda funciona: Grid › "Preparar Grid"; Montagem ›
   "Girar 90° em 90°" (Giro no encaixe); Cadastro de moldes › qualquer botão de cadastro; Códigos ›
   "Alternar NO"; Camadas › "Visibilidade MA"; Preparação e saída › "Tamanho Padrão"; Tipo de peça › mudar
   o tipo de um objeto selecionado; Objetos › "Agrupar Interseção"; Medidas › "Somar Altura"; Listas › abrir
   o ListForge; Produção › abrir o Nexor; Diagnóstico › "Inspecionar propriedades".
3. Favoritos: marcar/desmarcar um atalho de uma das seções movidas (ex.: um dos botões de Giro no encaixe) e
   confirmar que ele continua aparecendo/desaparecendo normalmente nos Favoritos.
4. Um Ctrl+Z por ação, como antes.

### 4be. Configurações do ListForge e do Nexor depois da reorganização de Integrations/ (C4)

Refatoração interna (C4 de `docs/architecture-audit.md`): nenhuma chave de configuração nem caminho salvo
deve mudar — só o arquivo físico de cada classe foi movido para `Integrations/Config/` ou
`Integrations/Contracts/`.

1. Listas › "Localizar o executável do ListForge": o caminho salvo antes da reorganização continua
   aparecendo; trocar o caminho e reabrir o painel (ou o Corel) confirma que a troca foi salva.
2. Produção › abrir o Nexor pelo caminho configurado; "Localizar o executável do Nexor" também continua
   com o caminho certo.
3. Carregar um contexto de pedido (arquivo OrderContext) e confirmar que "Mostrar detalhes" e o histórico de
   contextos recentes aparecem como antes.
4. Cadastro de moldes: abrir "Configurações" e confirmar que os valores salvos (margens, tamanhos) ainda
   carregam certo.
5. Fechar e reabrir o CorelDRAW: todas as configurações acima continuam depois de reiniciar (prova que o
   caminho no disco onde cada `*Store` grava não mudou, só a pasta do código-fonte).

### 4bf. "Não travar ângulo" no giro no encaixe (ARCHITECTURE.md, 93)

Peça nova: as 3 opções que já existiam (Não girar / Girar 180° / Girar 90°) não devem mudar de lugar nem
de comportamento — só a 4ª opção é nova, nos dois lugares.

1. Montagem › "Giro no encaixe": selecionar uma peça e clicar em "Não travar ângulo" — o botão fica
   destacado, os outros três ficam normais; Ctrl+Z desfaz. Diagnóstico › Inspecionar propriedades mostra
   `PXTOOLBOX_NEST_ROTATION` = 3.
2. Documento com uma peça em ângulo (ex.: um "L" ou uma peça com entalhe, não um retângulo — retângulo não
   mostra diferença) marcada "Não travar ângulo": "Encaixar peças…" → "Pelo contorno" → calcular. A peça
   pode ficar num ângulo que não é 0/90/180/270 (conferir no relatório e visualmente).
3. A mesma peça, mas "Pela caixa": só gira 0° ou 90°, igual à opção "Girar 90°" — nunca um ângulo
   intermediário (pela caixa não ganha nada com ângulo livre, ver ARCHITECTURE.md §93).
4. Na janela "Encaixar peças": marcar "Não travar ângulo" em "1. O que tentar girar (peças sem giro próprio
   marcado no painel)"; em "2. Limite do tecido" (dev.131: agora é um toggle — ver §4bj), ativar o toggle e
   marcar "Não travar ângulo" nas opções que aparecem. Salvar um perfil, trocar as opções e aplicar o
   perfil: tudo volta (inclusive se o toggle do limite estava ativado ou não).
5. Peça marcada "Não travar ângulo" com o toggle "2. Limite do tecido" ativado e "90° em 90°" (ou mais
   restrito) escolhido: o relatório avisa que a peça foi limitada, igual já acontecia com as outras
   marcações. Com o toggle desativado (padrão), nenhuma peça é limitada, mesmo com "Não travar ângulo".
6. Um Ctrl+Z por operação, como antes.
7. **Alternar (ARCHITECTURE.md, 94).** Com uma peça selecionada e nenhuma marcação: clique "Girar 90°" —
   fica destacado. Clique "Girar 90°" de novo — desliga (volta ao normal; Diagnóstico confirma que
   `PXTOOLBOX_NEST_ROTATION` não existe mais). Marque de novo "Girar 90°", depois clique "Girar 180°" — a
   peça troca para "Girar 180°" (nunca desliga ao clicar numa opção diferente da que já estava marcada).
   Repita com uma seleção de 2+ peças em estado misto (uma marcada, outra não): clicar numa opção marca as
   duas, nunca desliga só a que já tinha. Um Ctrl+Z por clique.

### 4bg. Marcar tipo de peça por propriedade e giro por tipo no encaixe (ARCHITECTURE.md, 96 e 97)

Ferramenta nova, pendente de smoke real: 6 botões em Tipo de peça › "Marcar tipo de peça" (Camisa Manga
Curta/Longa, Regata, Colete, Calça, Short). Nunca toca no nome do objeto — é uma propriedade independente
(`PXTOOLBOX_PIECE_TYPE`), que convive com a renomeação de "Alterar Tipo de Peça" acima.

1. Selecionar um objeto com QUALQUER nome (ex.: "Retângulo 3", sem a convenção TIPO.resto) e clicar
   "Camisa Manga Curta": o botão fica destacado; Diagnóstico › Inspecionar propriedades mostra
   `PXTOOLBOX_PIECE_TYPE` = "CAM1"; o NOME do objeto não muda. Ctrl+Z desfaz.
2. Clicar "Camisa Manga Curta" de novo com a peça toda selecionada: desliga (remove a propriedade).
3. Com a peça marcada "Camisa Manga Curta", clicar "Short": troca para "Short" (nunca desliga ao clicar
   numa opção diferente da que já estava marcada) — igual ao giro no encaixe (§94).
4. Seleção de 2+ peças em estado misto: clicar numa opção marca todas, nunca desliga só a que já tinha.
5. Duplicar (Ctrl+D) uma peça marcada e salvar/reabrir o arquivo: a marcação deve sobreviver (mesma
   infraestrutura de propriedade do Tamanho Padrão/Giro no encaixe — não verificado especificamente para
   esta propriedade ainda).
6. Confirma que marcar o tipo não afeta nenhuma outra marcação (Tamanho Padrão, Giro no encaixe, Mão
   Livre…) nem o resultado de "Alterar Tipo de Peça" (que continua olhando só o nome).

**Giro por tipo no "Encaixar peças" (ARCHITECTURE.md, 97) — ainda sem smoke real:**

7. Marcar uma peça (ex.: uma manga) como "Camisa Manga Longa" (passo 1 acima), sem nenhum giro próprio
   marcado nela (painel › Montagem › Giro no encaixe). Selecionar as peças e abrir "Encaixar peças…".
8. Abrir o Expander "Giro por tipo de peça (opcional)" e escolher "90°, 180° e 270°" em "Camisa Manga
   Longa": a prévia recalcula na hora (sem precisar clicar em nada mais) e a peça marcada pode girar, mesmo
   com "1. O que tentar girar (peças sem giro próprio marcado no painel)" = "Não girar".
9. Marcar a mesma peça com um giro PRÓPRIO (painel › Giro no encaixe) e repetir: o giro próprio vence —
   muda o giro na janela não deve mudar o resultado dessa peça.
10. "2. Limite do tecido (vale para TODAS as peças, mesmo com giro próprio marcado)" mais restrito que o escolhido para o tipo: a peça fica no limite do
    tecido (igual à marcação própria), mas não aparece na linha "Giro próprio" do relatório (giro por tipo
    nunca é "uma escolha que foi cortada").
11. Salvar um perfil com um giro de tipo escolhido, trocar para "Usar o padrão do tecido" e aplicar o
    perfil salvo: o combo volta à escolha salva.

### 4bh. Distância entre peças a partir do contorno aplicado (ARCHITECTURE.md, 101)

Relato do usuário: peça com um contorno aplicado (`Shape.Outline`, como a linha de corte a laser) ficava com
a borda real mais perto do pedido — ou colada — porque a "Distância entre as peças" só contava o caminho
interno. Correção pendente de smoke real.

1. Aplicar um contorno "Centralizado" de 4 mm (Ferramenta de contorno do Corel ou "Definir objetos" com
   laser ligado) em duas peças simples (ex.: dois retângulos de 5 × 5 cm). Selecionar as duas e abrir
   "Encaixar peças…", "Distância entre as peças" = 0.
2. "Pela caixa": calcular e aplicar. Medir a distância real entre as bordas visíveis (os contornos) das duas
   peças encaixadas no Corel — deve ser de pelo menos 4 mm (2× metade de cada contorno de 4 mm
   centralizado), nunca 0.
3. Repetir com "Pelo contorno real": mesma conferência visual (régua do Corel ou Diagnóstico).
4. Sem contorno nenhum aplicado (RemoveOutline/peça normal): a distância aplicada é exatamente a pedida,
   sem nenhuma soma extra (comportamento de antes, preservado).
5. Peça com contorno "Por dentro" (`cdrOutlineJustificationInside`): nenhuma soma extra (o contorno não sai
   do caminho).

### 4bi. Cor dos botões ao passar o mouse/focar/pressionar (ARCHITECTURE.md, 103)

Relato do usuário: em "Encaixar peças", o botão sob o mouse ficava esbranquiçado/ilegível — o chrome padrão
do Windows pintando por cima do tema escuro. Correção só visual (Template do Button), pendente de
conferência real — não dá pra automatizar, é sobre a cor renderizada.

1. Abrir cada uma destas janelas e passar o mouse, focar (Tab) e pressionar cada botão: "Encaixar peças…",
   "Dividir em partes (Slice)…", o inspetor de forma (Diagnóstico), a comparação antes/depois do ListForge
   Integrado, o histórico de processamento, o relatório de captura de página (Diagnóstico) e a prévia de
   processamento do ListForge Integrado.
2. Em nenhum estado (parado, sob o mouse, focado, pressionado, desabilitado) o botão deve ficar
   esbranquiçado ou com o texto ilegível — só a borda muda pra azul (acento) sob o mouse, e o fundo escurece
   um pouco quando pressionado.
3. Comparar com um botão de "Encaixar peças…" fazendo a mesma coisa (nunca teve o problema) — devem se
   comportar de forma igual agora.

### 4bj. Expander ilegível, "Precisão do contorno" removida, rótulos de giro mais claros (ARCHITECTURE.md, 105/106/107)

Três correções da mesma rodada (dev.131), só visuais/de texto — nenhum comportamento de cálculo mudou.

1. Em "Encaixar peças…", pelo contorno, abrir o Expander "Giro por tipo de peça (opcional)": o título do
   cabeçalho deve estar legível (texto claro sobre fundo escuro, igual aos outros Expanders do painel) —
   antes ficava preto sobre o fundo escuro. Passar o mouse/focar/clicar no cabeçalho: mesma cor de acento
   (azul) nas bordas que os outros Expanders, nunca esbranquiçado.
2. Confirmar que o campo "Precisão do contorno (mm)" não existe mais na tela (nem no modo "Pelo contorno
   real" nem em nenhum outro lugar). Calcular "Pelo contorno real" normalmente — deve funcionar sem pedir
   esse valor, usando uma grade fina fixa internamente (pode demorar um pouco mais em peças muito grandes,
   isso é esperado).
3. Salvar um perfil (com qualquer configuração) antes e depois desta atualização, se possível — confirmar
   que perfis salvos ANTES (que tinham um valor de precisão do contorno) continuam carregando sem erro
   (o campo antigo é só ignorado).
4. Na janela "Encaixar peças", confirmar os dois rótulos novos: "1. O que tentar girar (peças sem giro
   próprio marcado no painel)" e "2. Limite do tecido (vale para TODAS as peças, mesmo com giro próprio
   marcado)" — a primeira é "o que tentar", a segunda é "o limite" (repetir rapidamente o teste de §4bf
   acima para confirmar que as opções de giro em si não mudaram de comportamento).
5. **"2. Limite do tecido" agora é um toggle (pedido do usuário, 2026-11-23)**: por padrão vem
   DESATIVADO — nenhuma opção de giro aparece embaixo, e nenhuma peça é limitada (equivale a "Não travar
   ângulo"). Clicar no toggle mostra as 4 opções (Não girar/0° e 180°/90° em 90°/Não travar ângulo), com
   "90° em 90°" pré-selecionada; desativar de novo esconde as opções e volta a "sem limite", sem perder a
   escolha de qual opção estava marcada. Salvar um perfil com o toggle ativado (ou desativado) e aplicar
   depois de mudar: o estado do toggle volta junto. Perfil salvo ANTES desta versão (sem a chave do toggle)
   deve abrir com o toggle ATIVADO (preserva o comportamento antigo, que sempre tinha um limite).

### 4bk. Códigos ativos, seleção pós-encaixe nos grupos, tela de exportar imagem (dev.134/136/137/138)

Quatro entregas da mesma rodada (2026-11-26) — a última (dev.138) corrige um bug visual na própria
tela de dev.136.

1. **Botões NO/NU/AP/TS ativos (dev.134)**: selecionar um objeto cujo nome já tem um desses códigos
   (ex.: "CAM1.Frente NO") → o botão correspondente em "Códigos" deve aparecer destacado/ativo, igual
   à "Mão Livre" já fazia. Trocar a seleção para um objeto sem o código apaga o destaque.
2. **Seleção depois de "Encaixar" (dev.136)**: com "Agrupar por bloco" marcado, calcular e aplicar um
   encaixe (qualquer modo — retangular, contorno, várias áreas) → depois do "Encaixar" na janela, a
   seleção no Corel deve conter só os grupos/peças de nível mais alto (um item por bloco/peça), nunca
   os objetos individuais dentro de cada grupo. Repetir sem "Agrupar por bloco": a seleção final deve
   ser as peças originais (ainda assim uma por peça, não os sub-objetos).
3. **Tela "Exportar imagem" (dev.136/138)**: ver §4bl abaixo — a tela virou um assistente de 3
   etapas no mesmo dia (dev.139), então o roteiro de combos/nome/pasta/abrir/fechar está lá, já no
   formato final.
4. **Favoritar pela busca (dev.137)**: Diagnóstico → digitar algo na busca de ferramentas → botão
   direito num resultado da busca deve abrir o mesmo menu "Adicionar aos favoritos"/"Remover dos
   favoritos" que o botão original tem na sua seção. Favoritar por ali e limpar a busca → o atalho
   deve aparecer nos favoritos, igual a favoritar pelo botão original.

### 4bl. "Exportar imagem" em 3 etapas, com "Exportar rápido" (dev.139)

Reorganiza a janela de §4bk-3 num assistente (pedido do usuário, 2026-11-26) e corrige o bug dos
combos que não mostravam o valor selecionado.

1. **Primeira exportação desta máquina (sem `image-export-last.json` ainda)**: Montagem/Saídas →
   "Exportar" e também "Exportar imagem em alta resolução (rápido)" — os DOIS devem abrir a janela
   na "Etapa 1 de 3 — Fonte, formato e pasta". "Avançar" exige pasta de saída preenchida.
2. Na Etapa 1: "Formato de imagem" deve mostrar o texto da opção escolhida na caixa fechada (ex.:
   "PNG") — antes desta versão a caixa fechada ficava em branco/sem texto legível, mesmo com um
   item selecionado (só aparecia dentro da lista aberta). "Avançar" → Etapa 2.
3. Na Etapa 2 ("Nome do arquivo e opções"): "Modo de cor" também deve mostrar o texto selecionado
   na caixa fechada. Preencher "Nome do arquivo" (ou deixar em branco), DPI, modo de cor e as
   opções do formato (ex.: PNG transparente). "Avançar" exige DPI numérico > 0 → Etapa 3.
4. Na Etapa 3 ("Revisão"): confirmar que o resumo mostra exatamente a fonte/formato/modo de
   cor/DPI/nome/pasta escolhidos nas etapas 1 e 2. "Voltar" duas vezes deve chegar na Etapa 1 com
   tudo preservado. Marcar "Abrir a pasta de exportação ao terminar" e "Fechar esta janela ao
   terminar", depois clicar "Exportar": deve exportar, abrir o Explorer na pasta e fechar a janela
   sozinha. Numa exportação que falha (pasta inválida), a janela não fecha mesmo com a opção
   marcada.
5. Exportar 2+ objetos juntos com "Nome do arquivo" preenchido → arquivos saem como "nome (1)",
   "nome (2)"... (comportamento herdado de dev.136, só reconferir dentro do novo fluxo).
6. **Depois da primeira exportação com sucesso**: reabrir o painel → "Exportar" deve abrir de novo
   na Etapa 1, mas já com formato/pasta da última exportação preenchidos (pode mudar e avançar
   normalmente). "Exportar imagem em alta resolução (rápido)" deve abrir direto na Etapa 3, com
   TUDO da última exportação preenchido (incluindo modo de cor/DPI/opções) — exceto "Nome do
   arquivo", que deve estar em branco. Clicar "Exportar" ali deve funcionar sem precisar visitar as
   etapas 1/2.
7. Repetir o passo 6 depois de fechar e abrir o Corel de novo (não só o painel) — a configuração
   deve persistir entre sessões (arquivo em disco, não só em memória).
8. Com uma pasta padrão definida ("Definir como padrão") mas nenhuma exportação feita ainda: tanto
   "Exportar" quanto "Exportar rápido" devem abrir na Etapa 1 (a pasta padrão não conta como "já
   exportou uma vez"), mas a Etapa 1 já deve vir com essa pasta preenchida.

### 4bm. Cadastro de "Tecidos (peças tampa-buraco)" — só cadastro, ainda não usado no encaixe (dev.14x)

Pedido do usuário (2026-11-26): reduzir desperdício reaproveitando sobras pequenas ("peças
tampa-buraco") nos encaixes seguintes. Esta entrega é só a base (cadastro); "Encaixar peças" ainda
não lê nem usa nada disto — vem numa entrega seguinte.

1. Montagem → "Tecidos (peças tampa-buraco)…" abre uma janela própria (não modal).
2. "Escolher…" no arquivo de peças tampa-buraco: escolher qualquer caminho `.cdr` (o arquivo não
   precisa existir ainda — `CheckFileExists=false`) → o campo mostra o caminho. Fechar a janela e
   abrir de novo → o caminho continua lá (persistido nesta máquina). "Limpar" → campo volta vazio;
   fechar e abrir de novo confirma que ficou vazio.
3. "+ Adicionar tecido" várias vezes → cada clique adiciona uma linha (nome + checkbox "Aceita
   peça tampa-buraco" + "Remover"). Preencher nomes (ex.: "Tactel", "Dry fit"), marcar o checkbox
   em alguns. "Remover" numa linha tira ela da lista antes de salvar.
4. **Corrigido (dev.14x seguinte)**: digitar nos campos de nome deve escrever normalmente — a
   versão original desta janela não tinha o `ThreadKeyboardRouter` (mesmo mecanismo de
   ImageExportWindow/NestingWindow) e disparava os atalhos de teclado do Corel em vez de digitar.
5. **Novo (dev.14x seguinte)**: com um documento aberto no Corel com camadas (ex.: "Tactel",
   "Dry fit"), clique em "Buscar camadas do documento ativo" — deve adicionar uma linha por
   camada ainda não presente na lista (desmarcada), sem duplicar as que já estavam lá (nem as que
   só diferem em maiúsculas/espaços). Sem documento aberto, deve avisar o motivo, não travar.
6. "Salvar tecidos" → mensagem de confirmação com a contagem. Fechar e abrir de novo → os tecidos
   salvos (nome + marcação) devem reaparecer exatamente como ficaram.
7. Dois tecidos com o mesmo nome (sem diferenciar maiúsculas/minúsculas ou espaços nas pontas) →
   "Salvar tecidos" deve recusar com mensagem, sem apagar o que já estava salvo no arquivo.

### 4bn. "Tentar peças tampa-buraco" no Encaixar peças (dev.14x, multiplicação e contorno real dev.15x seguinte, correção abaixo na dev.15x seguinte)

**Correção importante (2026-11-30)**: achado pelo usuário em uso real — clicar em "Aplicar com
tampa-buraco" fechava a janela "Encaixar peças" sem nenhuma mensagem (Apply/ApplyAreas tentavam
reposicionar as peças tampa-buraco como se fossem peças reais da seleção, o que sempre falhava
com `IndexOutOfRangeException` sem tratamento). Corrigido separando as posições reais das de
tampa-buraco antes de chamar Apply/ApplyAreas/ApplyContour/ApplyContourAreas, e qualquer falha
dali pra frente agora aparece como mensagem no rodapé, nunca mais fecha a janela sem avisar —
reteste os passos 3-4 abaixo (e o passo 9, folhas) com atenção especial a isso.

**Segunda correção (2026-11-30)**: depois da correção acima, a janela de confirmação ("Aproveitamento:
X% → Y%...") abria ATRÁS da janela do Corel, sem o usuário perceber — por isso parecia que nada
acontecia ao clicar em "Aplicar". Corrigido forçando a janela pra frente ao abrir (mesma causa raiz
documentada em `ThreadKeyboardRouter`: esta hospedagem COM não garante foco/Z-order nativo só com
`Activate()`). Confira especificamente: a janela de confirmação aparece NA FRENTE do Corel, sem
precisar clicar em nada pra trazer ela à tona.

Continuação de §4bm: agora "Encaixar peças" de fato lê o arquivo e tenta preencher sobras.

**Quinta correção (2026-11-30)**: pedido do usuário — uma folha de 10 m com peças reais usando só
5 m não deve esticar até os 10 m só pra caber tampa-buraco; a peça tampa-buraco só pode passar um
pouco do que as peças reais já usam (nunca o nominal da folha). Corrigido: o cálculo de
tampa-buraco por folha agora usa uma altura sob medida (o que as peças reais já usam + o que a
maior candidata precisar), nunca a nominal da folha — **nunca altura livre** (uma tentativa
anterior usou altura livre/null, mas isso quebra com "Começar pelo canto" num canto de baixo —
achado pelo usuário, erro "escolha um canto de cima" mesmo com um canto de cima já escolhido, 1º
print desta seção). Confira no passo 9 abaixo: com uma folha bem mais alta do que o necessário, a(s)
peça(s) tampa-buraco aceita(s) deve(m) ficar perto de onde as peças reais terminam, nunca
espalhadas até o topo nominal da folha — e confira especificamente com "Começar pelo canto" num
canto de BAIXO (inferior esquerdo/direito), que foi o caso que quebrou.

**Sexta correção (2026-11-30), sugestão do usuário**: o Corel travou de verdade ao tentar peças
tampa-buraco em uso real. Causa provável: o desenho anterior abria o arquivo de reserva como um
SEGUNDO documento e, pra cada peça aceita, ia e voltava (`Document.Activate()`) entre os dois
documentos usando a área de transferência do Windows (Copiar/Colar) — um padrão COM bem mais
arriscado do que operar dentro de um documento só. Reescrito a pedido do usuário: agora o arquivo
de reserva é importado direto numa página nova chamada "TapaBuraco", dentro do PRÓPRIO documento
ativo (nunca um segundo documento, nunca a área de transferência); aceitar copia as peças daquela
página pra a camada de destino (dentro do MESMO documento) e apaga a página "TapaBuraco" ao final.
**Reteste os passos acima do zero com atenção especial a travamentos** — a mudança troca a parte
mais arriscada do mecanismo (nunca testada de fato dentro do Corel real). Confira também: depois
de aceitar (ou cancelar), nenhuma página "TapaBuraco" sobra no documento; se o Corel travar no
meio do teste, abra o documento de novo e tente outra vez — a próxima tentativa deve apagar
sozinha qualquer página "TapaBuraco" deixada pela anterior, antes de criar uma nova.

**Sétima correção (2026-11-30)**: achado pelo usuário em uso real (print) logo depois da sexta —
"não foi possível reposicionar as peças — a seleção mudou desde a prévia", sem o usuário ter
mexido em nada. Causa: ativar a página "TapaBuraco" pra importar (e voltar pra página original
depois) esvazia a seleção atual — o mesmo tipo de bug de antes (trocar de DOCUMENTO ativo também
esvaziava a seleção), agora com PÁGINA em vez de documento. Corrigido capturando a seleção
(`Application.ActiveSelectionRange`) antes de mexer nas páginas e restaurando ela explicitamente
(`ShapeRange.CreateSelection()`) depois de voltar — tanto ao ler as candidatas quanto ao apagar a
página "TapaBuraco" no fim. Reteste o passo 1 (ler as peças tampa-buraco) com atenção: a seleção
das peças reais na tela não pode mudar em nenhum momento, nem aparecer a mensagem acima.

**Oitava correção (2026-11-30)**: achado pelo usuário em uso real (print + log,
`pxtoolbox-integrated-2026-11-30.log`) logo depois da sétima — "não foi possível reposicionar as
peças — falha inesperada — referência de objeto não definida para uma instância de um objeto". O
registro de diagnóstico de "Falha inesperada" (novo nesta entrega — todo comando do painel agora
grava tipo + pilha, nunca a mensagem, em `%LocalAppData%\PXToolBox\Dev\logs\`) apontou a pilha exata: um
`NullReferenceException` dentro de `Shape/Layer.Group` com uma lista VAZIA de peças. Causa raiz: a
"altura sob medida" (sexta correção) às vezes faz o reencaixe (peças reais + candidatas tampa-buraco
juntas, com a altura mais apertada) empacotar PIOR do que o encaixe original só com as reais — ao
ponto de alguma peça real que antes cabia ficar sem caber, numa folha ficando com ZERO peças reais
depois de descartar as tampa-buraco (`RealPlacementsOnly`); "Agrupar por bloco" tentava então criar
um grupo vazio pra essa folha, e o Corel recusa com um ponteiro nulo. Corrigido em duas camadas:
(1) a altura sob medida agora é só uma preferência — se derrubar qualquer peça real que já cabia,
tenta de novo com a altura nominal da folha antes de aceitar; (2) por segurança, uma folha sem
NENHUMA peça (nem real nem tampa-buraco) nunca mais tenta formar um bloco (bug de robustez geral,
não só deste fluxo — tem teste automatizado novo,
`NestBlockOptionsTests.Apply_AreaWithNoPieces_SkipsTheBlock_NeverGroupsEmpty`). Reteste o mesmo
cenário do print (contorno, rolo em folhas/várias áreas, "Agrupar por bloco" ligado) — sem a
mensagem de falha inesperada, e nenhuma folha deve aparecer com 0 peças reais depois de aceitar.

**Nona correção (2026-11-30)**: achado pelo usuário em uso real, direto depois da oitava — "a
peça tampa-buraco foi duplicada 20 vezes" (reserva com 4 peças virou uma folha cheia delas). Causa:
a correção da oitava, ao perceber que a altura sob medida ia derrubar uma peça real, caía pra
altura NOMINAL da folha como "conserto" — e isso reabre exatamente o bug da quinta correção (uma
folha de 10 m esticando até os 10 m só pra caber tampa-buraco), com tanto espaço livre que o
reencaixe usa as 20 cópias permitidas de cada candidata (`FillerPieceFit.MaxCopiesPerCandidate`)
pra preencher tudo. Corrigido removendo esse "conserto": quando a altura sob medida derrubaria uma
peça real, a folha simplesmente fica SEM tampa-buraco (as peças reais mantêm o encaixe original,
intocado) — nunca mais cai pra altura nominal. Reteste o mesmo cenário: ou a(s) peça(s)
tampa-buraco aceitas ficam poucas e perto de onde as peças reais terminam, ou nenhuma é oferecida
nessa folha — nunca uma folha lotada de cópias.

**Décima correção (2026-12-01)**: achado pelo usuário em uso real, direto depois da nona — o mesmo
arquivo de reserva (confirmado pelo usuário: 1 página, 1 camada, 4 grupos independentes — cada
grupo é uma peça tampa-buraco) virava só **1 candidata** na leitura ("nenhuma das 1 peça(s)... coube
nas sobras"). Causa: a leitura das candidatas olhava só pra `_stagingLayer` (a camada que o próprio
PX cria na página de trabalho "TapaBuraco" antes de importar) — mas `Layer.Import(...)`, mesmo
chamado nessa camada e com `MaintainLayers = false`, nem sempre deixa as formas importadas
exatamente nela; o Corel pode colocar parte ou todas numa camada diferente dentro da mesma página
de trabalho. Corrigido lendo as candidatas de TODAS as camadas da página de trabalho (que é isolada
— só esta leitura mexe nela, nunca risco de pegar conteúdo de outra coisa), não só da camada
criada pelo PX; camadas especiais (guias/desktop) continuam de fora. Reteste o mesmo arquivo de
reserva (4 grupos): a mensagem deve reportar as 4 candidatas lidas (não 1), e o resto do fluxo
(nona correção: sem exagerar até a altura nominal) continua valendo.

**Décima primeira correção (2026-12-01)**: a décima correção não resolveu sozinha — o usuário
confirmou que já estava testando o dev.170 e a mensagem continuava "nenhuma das 1 peça(s)".
Causa real, confirmada pelo usuário com um teste manual (Arquivo › Importar no Corel): o próprio
Import do Corel embrulha o conteúdo inteiro do arquivo de reserva num GRUPO SÓ, mesmo o arquivo em
si tendo os 4 "Capuz" como objetos independentes, numa camada só (confirmado abrindo o arquivo
`TapaBuraco.cdr` direto — painel Objetos mostrando 4 itens nomeados, sem agrupar). Corrigido
desagrupando UMA VEZ (nunca recursivo) cada grupo de topo recém-importado, logo depois do Import,
antes de ler as candidatas — promove os filhos (as 4 peças nomeadas) pra camada, sem desfazer um
grupo de verdade que já fosse uma peça só feita de vários objetos (só o embrulho do Import é
desfeito). Reteste o mesmo arquivo de reserva: a mensagem deve reportar as 4 candidatas lidas.

**Décima segunda correção (2026-12-01)**: achado pelo usuário em uso real, direto depois da
décima primeira — "importou só uma das peças do arquivo, aí desagrupou ela, e veio só um dos
objetos". Ou seja: o desagrupar (décima primeira) estava certo, mas só tinha 1 peça pra desagrupar
— o `Layer.Import(...)` (versão simples, sem retorno) só materializava de fato 1 das 4 peças do
arquivo de reserva, mesmo pedindo pra importar o arquivo inteiro. Causa provável: `Import(...)`
pode devolver antes do Corel terminar de materializar tudo — o VGCore tem o padrão de duas fases
pra isso (`ImportEx(...)` devolve um `ICorelImportFilter` com `Finish()`, API confirmada por
reflexão sobre `Corel.Interop.VGCore.dll` instalado nesta máquina). Corrigido trocando pra
`ImportEx(...)` + `Finish()` explícito antes de desagrupar/ler as candidatas. **Comportamento não
verificado dentro do CorelDRAW real** (só a troca de API, não testada ao vivo) — reteste o mesmo
arquivo de reserva: a mensagem deve reportar as 4 candidatas lidas, cada uma reconhecível como uma
peça inteira (não um fragmento).

**Décima terceira correção (2026-12-01)**: achado pelo usuário em uso real, no "rolo em folhas" —
"está marcando uma manga longa como tapa buraco mas só tem as mesmas 4 peças de capuz, e está
aparecendo na prévia fora da área da montagem". Causa: `TryFillerPiecesSheets`/
`TryFillerPiecesContourSheets` passam pra `FillerPieceFit.TryFit`/`TryFitContour` só as peças reais
JÁ encaixadas NESTA folha, mas cada `NestItem`/`ContourPiece` mantém o índice da SELEÇÃO INTEIRA
(ex.: a folha 2 começa depois de todas as peças já postas na folha 1 — se a folha 1 tem 55 peças, a
folha 2 começa com índices 55, 56...). `TryFit`/`TryFitContour` exigem índice contíguo 0..N-1 pra
separar peça real de tampa-buraco (tudo índice ≥ contagem de reais vira tampa-buraco) — uma peça
real com índice já maior que a contagem de reais DESTA folha (ex.: 55 ≥ 3) caía sem querer na faixa
reservada às candidatas: virava "tampa-buraco" na confirmação (rotulada com o nome de uma candidata
qualquer da reserva, por coincidência de posição no cálculo) e sumia do encaixe de verdade (era
filtrada por engano em `RealPlacementsOnly` antes de ir pro Corel) — exatamente o "manga longa
virando Capuz" e o "fora da área" relatados. Corrigido reindexando as peças de cada folha pra
0..N-1 antes de chamar `TryFit`/`TryFitContour` (`FillerPieceFit.Reindex`/`ReindexContour`) e
devolvendo o índice original só depois de separar o que é real do que é tampa-buraco
(`RestoreOriginalItems`/`RestoreOriginalPieces`), já que `ApplyAreas`/`_sources` só entendem o
índice da seleção inteira. Coberto por 4 testes automatizados novos em `FillerPieceFitTests.cs`
reproduzindo o índice alto e confirmando que a peça real nunca mais some nem vira candidata.
Reteste "rolo em folhas" com uma reserva que tenha pelo menos 2 folhas (a segunda com poucas peças
reais e índice inicial alto): confira que SÓ nomes da reserva aparecem como tampa-buraco na
confirmação (nunca o nome de uma peça real da montagem) e que todas as peças reais da folha
aparecem dentro da área dela na prévia, nunca fora.

**Quarta correção (2026-11-30)**: achado pelo usuário em uso real — ao clicar em "Aplicar com
tampa-buraco", a mensagem dizia "a seleção mudou desde a prévia" mesmo sem o usuário ter mexido em
nada, e a janela "Encaixar peças" ia pra trás da janela do Corel de novo. Causa: abrir/achar a
reserva troca o documento ativo do Corel pra ela — na hora de reposicionar as peças reais, o PX
lia a seleção (vazia) da RESERVA, não a do documento de trabalho. Corrigido devolvendo o foco pro
documento de trabalho assim que a reserva é lida, e reforçando a janela "Encaixar peças" pra
frente também (mesmo truque do Topmost da confirmação). Confira: depois de ler a reserva, o
documento ativo no Corel continua sendo o de trabalho (confira pela barra de título/aba), e
"Aplicar com tampa-buraco" reposiciona de verdade, sem a mensagem de seleção mudada.

**Terceira correção (2026-11-30)**: achado pelo usuário em uso real — o arquivo de reserva dele
tem peças GENÉRICAS (usadas em vários tecidos), numa camada só, sem relação com o nome de nenhum
tecido ("Camada 1") — e a mensagem "nenhuma peça tampa-buraco do tecido encontrada" aparecia
sempre, porque a leitura só olhava a camada com o MESMO NOME do tecido. Corrigido: agora lê
TODAS as camadas do arquivo de reserva como candidatas, pra qualquer tecido aceito — o nome da
camada dentro da reserva não precisa mais bater com o nome do tecido.

Preparação: crie um .cdr com 1-2 retângulos pequenos (ex.: 10×10cm), em qualquer camada (não
precisa ter relação com nenhum tecido) — essa é a "reserva". Em "Tecidos (peças tampa-buraco)…",
aponte esse arquivo e cadastre "Tactel" marcado como aceitando. Numa página separada do seu
documento de trabalho, crie peças numa camada chamada "Tactel" que deixem uma sobra pequena ao
encaixar (ex.: duas peças de 60×100cm numa página de 100×100cm, rolo/página — não várias áreas).

1. Selecione essas peças ("Tactel") → "Encaixar peças…" → calcule (modo página ou rolo pela
   caixa, SEM "Várias áreas"/"Separar por camada"). O botão "Tentar peças tampa-buraco…" deve
   aparecer habilitado neste modo e também em "Pelo contorno real" (pedido do usuário,
   2026-11-30 — ver passo 1b), sem ele em várias áreas/separar por camada.
1b. **Pelo contorno real**: marque "Pelo contorno real" (em vez de "Pela caixa") e clique
   "Calcular encaixe" — o botão "Tentar peças tampa-buraco…" só aparece DEPOIS do cálculo (o
   contorno não calcula ao vivo). Repita os passos 2-7 abaixo nesse modo: a peça colada deve vir
   com a rotação real do encaixe pelo contorno (0°/90°/180°/270°, não só 0°/90° como na caixa) —
   confira visualmente se a peça tampa-buraco ficou na orientação mostrada na prévia, não girada
   errado. Troque para "Várias áreas (retalhos)" com contorno marcado e confirme que o botão some
   de novo.
2. Clique em "Tentar peças tampa-buraco…". Com a reserva/tecido certos: abre a janela de
   confirmação com "Aproveitamento: X% → Y%" e uma lista com checkbox por peça que coube. **Nunca
   é obrigatório usar todas as peças distintas da reserva** — só entram as que couberem.
2b. **Multiplicação (pedido do usuário, 2026-11-30)**: deixe uma sobra grande o bastante pra mais
   de uma cópia da MESMA peça da reserva caber (ex.: reserva só com um retalho 10×10cm e uma sobra
   de 10×30cm) — a janela de confirmação deve listar "Peça X — cópia 1/2" e "Peça X — cópia 2/2"
   como linhas separadas, cada uma com seu próprio checkbox. Desmarcar só a cópia 2 e aplicar: só
   uma cópia deve ser importada.
3. Desmarque uma das peças listadas (se houver mais de uma, incluindo cópias da mesma peça) e
   clique "Aplicar com tampa-buraco" — só as marcadas devem ser importadas.
4. Confira no Corel: as peças reais foram reposicionadas (podem não estar mais exatamente onde
   "Encaixar no Corel" sozinho teria deixado — é esperado, é um encaixe novo com as peças
   tampa-buraco somadas) e as peças tampa-buraco aceitas apareceram como cópias novas, na mesma
   camada da seleção original — a peça original na reserva (.cdr separado) deve continuar lá,
   intacta.
5. Confira a área de transferência do Windows depois: cole (Ctrl+V) em qualquer programa — deve
   voltar a ser o que você tinha copiado antes de clicar em "Aplicar" (não a peça tampa-buraco).
6. Ctrl+Z no documento de trabalho deve desfazer — em dois passos (primeiro a importação das
   peças tampa-buraco, depois o reposicionamento das peças reais) — até voltar ao estado de antes
   de calcular.
7. Clique em "Tentar peças tampa-buraco…" de novo sem nenhuma peça que caiba (ex.: sobra muito
   pequena) — deve avisar que nenhuma coube, sem abrir a janela de confirmação.
8. Sem tecido cadastrado, ou cadastrado sem aceitar, ou sem arquivo configurado: o botão deve
   avisar o motivo (texto no rodapé), nunca travar nem dar erro.
9. **Rolo em folhas (pedido do usuário, 2026-11-30)**: marque "Rolo" e preencha "Altura da folha"
   (ex.: peças que gerem 2-3 folhas) — SEM "Separar por camada". O botão "Tentar peças
   tampa-buraco…" deve aparecer (pela caixa, ao vivo; pelo contorno, depois de "Calcular
   encaixe"). Clique nele: a janela de confirmação deve mostrar CADA FOLHA separada (ex. "Folha
   1", "Folha 2"), cada uma com seu próprio "Aproveitamento: X% → Y%" e suas próprias peças/cópias
   — uma folha sem nenhuma que coube aparece só com a linha de aproveitamento, sem peças. Aceite
   peças de folhas diferentes ao mesmo tempo (inclusive a MESMA peça da reserva repetida em folhas
   diferentes) e confira: cada peça tampa-buraco foi parar na folha certa, a reposição das peças
   reais afetou todas as folhas corretamente (compare com "Encaixar no Corel" sem tampa-buraco), e
   com "Agrupar por bloco, lado a lado" marcado as peças tampa-buraco acompanham a folha quando
   ela se move (lado a lado em vez de empilhada). Marque "Várias áreas (retalhos)" (nomes
   digitados, não folhas) — o botão deve sumir (continua fora do escopo).

### 4bo. "Nome do perfil" como tecido do bloco / peças tampa-buraco (dev.14x seguinte)

Pedido do usuário (2026-11-27): o nome digitado em "Nome do perfil" (seção Perfis, Encaixar
peças) passa a ser o "tecido" usado pra nomear blocos (fora de "Separar por camada") e pra
"Tentar peças tampa-buraco" — evita digitar/bater o nome da camada à mão.

1. Sem "Separar por camada": selecione peças, "Várias áreas" (ou rolo em folhas) com "Agrupar
   por bloco" marcado, SEM nada em "Nome do perfil" → bloco sai sem tecido ("bloco_Folha 1",
   como antes). Digite "Tactel" em "Nome do perfil" → recalcule (mude qualquer campo) → bloco
   deve sair "bloco_Tactel — Folha 1".
2. "Separar por camada" marcado, com camadas reais de nomes diferentes (ex.: "Tactel", "Dry
   fit") e qualquer coisa em "Nome do perfil" (ex.: "Tactel") → os blocos devem continuar vindo
   pelo nome de CADA camada real, nunca pelo nome do perfil (confirma que não dá pra ficar
   "Tactel — Tactel — ..." nem perder a Dry fit).
3. Modo página/rolo simples (sem áreas, sem separar por camada): calcule, clique em "Tentar
   peças tampa-buraco…" sem nada em "Nome do perfil" → tecido vem da camada da seleção, como
   nas versões anteriores (dev.144/145). Preencha "Nome do perfil" com um tecido cadastrado em
   "Tecidos (peças tampa-buraco)" e clique de novo → agora usa o nome do perfil, mesmo que a
   camada real da seleção tenha outro nome.

### 4bp. Correção: nome do arquivo em branco usa a pasta do DOCUMENTO, não a de saída (dev.14x seguinte)

Pedido do usuário (2026-11-27): a entrega anterior (§4bl) usava, por engano, a pasta de SAÍDA da
exportação (destino escolhido na etapa 1) na 3ª parte do nome "Data - tecido - pasta". O correto
é a pasta onde o DOCUMENTO (.cdr) está salvo — pastas independentes, que podem até coincidir.
"Abrir a pasta de exportação ao terminar" continua abrindo a pasta de SAÍDA, sem mudança.

1. Salve o documento de trabalho numa pasta com nome claro (ex.: "C:\Pedidos\TesteRibana\arte.cdr").
   Configure a pasta de saída da exportação para OUTRO lugar (ex.: "C:\Exportações") — de propósito,
   diferente da pasta do documento.
2. "Exportar" → etapa 2, deixe "Nome do arquivo" em branco → etapa 3 (revisão): o resumo deve
   mostrar "...- TesteRibana" (nome da pasta do DOCUMENTO), nunca "...- Exportações" (pasta de
   saída).
3. Exporte. Confira o arquivo gerado em "C:\Exportações": o nome deve terminar em "- TesteRibana",
   não em "- Exportações".
4. Marque "Abrir a pasta de exportação ao terminar" e exporte de novo — o Explorer deve abrir em
   "C:\Exportações" (a pasta de SAÍDA), não na pasta do documento.
5. Com o documento ainda não salvo (Ctrl+N, não salvar): nome do arquivo em branco deve terminar
   em "- Documento não salvo", sem travar nem dar erro.

### 4bq. "Nomear ribana" (dev.14x seguinte; seleção simplificada 2026-12-15)

Pedido do usuário (2026-11-27, ajustado 2026-12-15): duplicar a peça selecionada (só ela, sem
precisar de um texto de referência), estampar o nome da pasta do documento (texto centralizado,
1 cm menor que a peça, branco com contorno preto), e agrupar os dois com esse nome.

1. Salve o documento numa pasta com nome claro (ex.: "C:\Pedidos\TesteRibana\arte.cdr").
2. Selecione só a peça (um retângulo/grupo qualquer, 1 objeto) → clique em "Nomear ribana"
   (Cadastro de moldes).
3. Confira: apareceu um grupo novo (peça duplicada + texto "TesteRibana" centralizado), branco com
   contorno preto. O texto deve caber dentro da peça com ~1 cm de margem na dimensão mais apertada.
   O grupo deve se chamar "TesteRibana". A peça original deve continuar exatamente como estava
   (não entrou no grupo).
4. Selecione 0 objetos, ou 2+ objetos → deve recusar com mensagem clara, sem alterar nada.
5. Com o documento ainda não salvo (Ctrl+N) → deve avisar que precisa salvar numa pasta, sem
   travar.
6. Ctrl+Z deve desfazer tudo de uma vez (duplicação, texto novo e agrupamento).

### 4br. "Buscar nomes dos perfis de Encaixar peças" em Tecidos (dev.14x seguinte)

Pedido do usuário (2026-11-27): os nomes já salvos em "Encaixar peças" › Perfis devem aparecer
como opção pra cadastrar em "Tecidos (peças tampa-buraco)", sem digitar de novo.

1. Em "Encaixar peças" › Perfis, salve 2-3 perfis com nomes diferentes (ex.: "Tactel", "Dry fit").
2. Abra "Tecidos (peças tampa-buraco)…" → clique em "Buscar nomes dos perfis de Encaixar peças" →
   deve adicionar uma linha (desmarcada) por nome de perfil salvo, sem duplicar nomes já na lista.
3. Clique de novo sem ter salvo nenhum perfil novo → deve avisar "nenhum nome novo", sem duplicar.
4. Sem nenhum perfil salvo nesta máquina ainda → deve avisar isso, sem travar.

### 4bs. "PX Validator" (MVP) — Validação (dev.15x seguinte)

Pedido do usuário (2026-11-29, roadmap mestre item 4): confere a página ativa por erros comuns de
produção antes de montar/exportar, sem nenhum contrato novo com o Nexor (decisão desta entrega).

1. Com um documento simples montado (2+ peças, pelo menos uma camada), abra Montagem → Validação →
   "Validar documento (PX Validator)…" — a validação deve rodar sozinha ao abrir a janela.
2. Clique numa linha da lista de achados → o objeto correspondente deve ficar selecionado no Corel
   (zoom/scroll até ele, se for o caso). "Anterior"/"Próximo" devem passear só pelos achados
   Bloqueante/Aviso (nunca Informativo), com volta ao início/fim.
3. Marque/desmarque algumas das 8 categorias, feche e abra a janela de novo (ou reabra o painel) →
   as marcações devem continuar como estavam (persistidas nesta máquina).
4. Digite "fontes aprovadas" (ex.: "Arial") com um texto artístico de outra fonte na página → deve
   aparecer um Aviso de fonte; com a lista vazia, nenhum aviso de fonte deve aparecer.
5. Digite uma linha "CAM1=2" em "quantidade esperada" sem nenhuma peça marcada com esse tipo
   (painel › Tipo de peça) → deve aparecer um achado Bloqueante de peça ausente; feche e reabra a
   janela → o campo deve voltar vazio (nunca é lembrado).
6. Monte um PowerClip vazio (de propósito) → deve aparecer um achado Bloqueante.
7. Posicione um texto (nome/número) fora da peça que o contém → deve aparecer um achado Bloqueante,
   com a seleção indo pro texto, não pra peça.
8. Cole uma peça por engano bem em cima de outra igual → deve aparecer um achado de duplicata; a
   mesma peça repetida mas espalhada pelo encaixe (normal) não deve gerar esse achado.
9. Camada cujo nome não está cadastrado em "Tecidos (peças tampa-buraco)…" → deve aparecer um
   Aviso; cadastre o nome lá e valide de novo → o aviso deve desaparecer.
10. "Copiar relatório" deve copiar um texto com o resumo e cada achado (severidade, categoria,
    onde, problema, sugestão).
11. Sem documento aberto no Corel → deve avisar isso na janela, sem travar.

### 4bt. "Configurações" — exportar/importar TODAS as configurações do PX Tool Box (dev.15x seguinte)

Pedido do usuário (2026-11-30): uma categoria nova no painel, acima de "Diagnóstico", pra
exportar/importar de uma vez TODAS as configurações das ferramentas do PX Tool Box nesta
máquina — sem precisar abrir o ListForge Integrado (diferente do par já existente lá,
"Exportar/Importar preferências…", que é mais estreito e fica fora deste roteiro).

Preparação: configure algo visível em cada ferramenta antes de exportar — pelo menos 1 perfil em
"Encaixar peças", 1 tecido em "Tecidos (peças tampa-buraco)", uma configuração de moldes
diferente do padrão, alguma categoria desmarcada no PX Validator, e reordene/oculte 1-2 seções do
painel (Personalizar painel…) e marque 1-2 favoritos.

1. Painel → Configurações → "Exportar configurações…" → salve o .json. Confira (abrindo o
   arquivo num editor de texto) que NENHUM caminho de pasta/arquivo aparece nele (nem o da
   reserva de peças tampa-buraco, nem a pasta de saída de "Exportar imagem").
2. Numa segunda máquina (ou mude tudo nesta mesma antes de importar: apague perfis, tecidos,
   troque as configurações de moldes, restaure o layout padrão do painel) → "Importar
   configurações…" → escolha o arquivo.
3. Confira o resumo que aparece antes de confirmar (campos reconhecidos; campos incompatíveis,
   se houver) → confirme.
4. Confira: um arquivo de backup novo apareceu na pasta de configuração do PX DEV
   (`%LocalAppData%\PXToolBox\Dev\config\`), com o estado de ANTES de importar.
5. Favoritos, layout e personalização do painel devem valer imediatamente, sem precisar reabrir
   nada. Abra "Encaixar peças", "Tecidos (peças tampa-buraco)…" e a janela de moldes → os perfis,
   tecidos e configurações de moldes devem vir do arquivo importado.
6. Clique em "Importar configurações…" com um arquivo de outro programa (ex.: um .json qualquer,
   ou o exportado por "ListForge Integrado › Configurações › Exportar preferências…") → deve
   recusar com mensagem clara ("não é um arquivo de configurações do PX Tool Box DEV"), sem
   alterar nada.
7. Exporte de novo sem ter configurado nada em alguma ferramenta (ex.: nunca usou "Exportar
   imagem") → importar esse arquivo noutra máquina não deve apagar as opções de "Exportar
   imagem" que já estavam lá (campo ausente nunca apaga o que já existe).

### 4bu. Janelas do PX aparecem na barra de tarefas (dev.15x seguinte)

Pedido do usuário (2026-11-30): ao clicar no Corel fora de uma janela do PX, ela ia pra trás do
Corel e só dava pra recuperar minimizando o Corel (sem aparecer na barra de tarefas/Alt+Tab).
Corrigido pra "Encaixar peças", "Dividir em partes (Slice)", "Validar molde", "Manual de uso" e
"Roteiro de capturas" (`ShowInTaskbar` ligado) — janelas MODAIS (confirmação de tampa-buraco,
Personalizar painel, Notas da versão) continuam de propósito fora da barra de tarefas, igual a
qualquer diálogo modal do Windows.

1. Abra "Encaixar peças…" → confira que aparece um ícone próprio na barra de tarefas do Windows
   (e no Alt+Tab), como qualquer outro programa (ex.: o "Revisão de Produção" do SISBolt).
2. Clique no Corel (fora da janela do PX) — a janela do PX fica atrás, como esperado (é normal,
   duas janelas se sobrepondo). Clique no ícone dela na barra de tarefas (ou Alt+Tab) → deve voltar
   pra frente, SEM precisar minimizar o Corel.
3. Repita com "Dividir em partes (Slice)…", "Cadastro de moldes → Validar molde", "Manual de uso"
   e "Diagnóstico → Roteiro de capturas".
4. Confira que a confirmação de "Tentar peças tampa-buraco…", "Personalizar painel…" e "Notas da
   versão" continuam SEM ícone na barra de tarefas (são diálogos modais — Fechar/Cancelar primeiro).

### 4bv. Prévia das peças tampa-buraco antes de confirmar (dev.17x seguinte)

Pedido do usuário (2026-12-01): antes de "Tentar peças tampa-buraco…", a única visualização era a
lista de checkboxes (nome + medida) na janela de confirmação — nenhum desenho de onde cada peça
ficaria. Agora, assim que o cálculo encontra candidatas que cabem (antes de abrir a confirmação), a
própria prévia da janela "Encaixar peças" (a mesma que já desenha as peças reais em azul/laranja)
ganha um retângulo verde tracejado por peça candidata, na posição exata onde ela entraria — nos 4
modos (página/rolo pela caixa, pelo contorno real, rolo em folhas pela caixa, rolo em folhas pelo
contorno). Cancelar/recusar todas tira o verde sem mexer nas peças reais; confirmar aplica no Corel
e a prévia passa a mostrar só as peças ACEITAS (nunca as recusadas), batendo com o que foi
importado de verdade.

Pedido do usuário (2026-12-01, mesmo dia): marcar/desmarcar um checkbox na janela de confirmação
atualiza a prévia NA HORA, sem esperar "Aplicar" — a candidata desmarcada fica vermelha/desbotada
(opacidade menor) em vez de desaparecer da tela, pra dar pra comparar visualmente o que entra e o
que sai só olhando a prévia, folha por folha quando houver mais de uma.

1. Calcule um encaixe (qualquer modo) com sobra suficiente pra alguma peça tampa-buraco caber, e
   clique em "Tentar peças tampa-buraco…".
2. Antes da janela de confirmação aparecer (ou atrás dela, já visível na prévia por baixo): confira
   que a prévia já mostra retângulos verdes tracejados nas posições das candidatas que couberam —
   tooltip com o nome da peça e "(tampa-buraco)".
3. Com a janela de confirmação aberta, desmarque um dos checkboxes → confira que a peça
   correspondente na prévia muda pra vermelho/desbotado NA HORA (sem fechar/clicar em nada),
   mantendo o tamanho e a posição; marque de novo → volta pro verde. Repita em mais de uma linha.
4. Clique em "Cancelar" (ou desmarque todas e aplique) → a prévia volta a mostrar só as peças reais,
   sem nenhum verde nem vermelho.
5. Repita, mas aceite só ALGUMAS das candidatas (desmarque outras) e clique em "Aplicar" → confira
   que a prévia, depois de aplicar, mostra só as aceitas em verde — as recusadas não aparecem mais.
6. Repita pelo menos uma vez no modo "rolo em folhas" (pela caixa ou contorno) — confira que cada
   peça verde/vermelha aparece na folha certa, na posição certa dentro dela (não deslocada pra outra
   folha), inclusive ao marcar/desmarcar candidatas de folhas diferentes em sequência.

### 4bw. "Converter texto em curvas" — mesmo em grupos e PowerClips (dev.18x seguinte)

Pedido do usuário (2026-12-07): converter todo texto da seleção em curvas de uma vez, sem precisar
achar/soltar cada um escondido dentro de grupo ou de PowerClip — Montagem, perto de "Resetar
ângulo" ("Converter texto em curvas"). Desce em `Shapes` (grupo) e em `PowerClip.Shapes` (conteúdo
recortado), em qualquer profundidade e combinação; não reconstrói grupo nem move nada na pilha —
`Shape.ConvertToCurves()` muda o mesmo objeto no lugar.

1. Selecione um texto solto (fora de grupo) → clique em "Converter texto em curvas" → o objeto
   passa a ser curva (confira clicando com a ferramenta de forma, ou olhando as propriedades);
   nome e marcações (Tamanho Padrão, Esticar…) continuam no objeto.
2. Monte um grupo com um texto e uma curva juntos, selecione o grupo → converta → o texto dentro
   vira curva, a curva não muda, e o grupo continua o MESMO objeto (não foi desfeito/refeito).
3. Coloque um texto dentro de um PowerClip (Efeitos > PowerClip) e selecione o contêiner →
   converta → o texto recortado vira curva; o contêiner do PowerClip não é alterado.
4. Combine os dois: grupo dentro do conteúdo de um PowerClip, com texto dentro do grupo → converta
   o PowerClip → o texto no fundo da pilha também é achado e convertido.
5. Selecione um texto e um objeto que já é curva juntos → converta → só o texto muda; a curva fica
   exatamente como estava (sem erro, sem alterar nada nela).
6. Selecione algo sem nenhum texto em lugar nenhum (nem dentro de grupos/PowerClips) → deve avisar
   "Nenhum texto encontrado na seleção…", sem alterar nada.
7. Confira Ctrl+Z: a seleção/aparência de antes volta (grupo, PowerClip e texto originais).
8. Atenção ao testar com NO/NU/AP/TS: depois de convertido, o objeto não segue mais a variável —
   use só numa montagem já definitiva (o tooltip do botão avisa isso).

### 5. Registrar o resultado

Depois de rodar este roteiro, atualize esta seção (ou abra uma issue) com:
- O que funcionou exatamente como esperado.
- O que precisou de ajuste (principalmente: como a instância de `Application` chegou ao
  `ControlUI` — ver seção 3 de `docs/ARCHITECTURE.md`).
- Qualquer mensagem de erro do painel (campo "Status" no rodapé).

**Não declare uma ferramenta como validada em produção só porque passou no teste automatizado
— só este roteiro manual, executado de fato no CorelDRAW, comprova isso.**
