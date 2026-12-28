# Roadmap mestre priorizado — PXToolBox e PX Ecosystem

**Atualização:** 2026-11-13 · **Natureza:** planejamento consolidado e ordem de execução.  
**Fonte de status:** [ROADMAP.md](../ROADMAP.md), [CHANGELOG.md](../CHANGELOG.md), [reference-feature-roadmap.md](reference-feature-roadmap.md), [px-ecosystem-engines-roadmap.md](px-ecosystem-engines-roadmap.md) e [ecosystem-evolution-proposals.md](ecosystem-evolution-proposals.md).

> Este documento **não substitui o histórico** do ROADMAP nem o CHANGELOG. Estado inferido dos documentos do repositório; não houve compilação, execução de testes ou auditoria integral de código nesta atualização. **[x] = implementação documentada; [~] = parcial/pendente de aceitação; [ ] = pendente.** A existência de código não comprova aprovação no Corel real.

## Visão executiva — ordem recomendada

| Ordem | Prioridade | Entrega | Condição de saída |
|---|---|---|---|
| 0 | P0 | Congelar baseline, compatibilidade CorelDRAW 2026 (v27), testes e smoke | Build/instalador íntegros; fluxos críticos e Undo aprovados |
| 1 | P0 | Consolidar Nesting e Slice existentes | Prévia e aplicação corretas em casos reais, sem regressão |
| 2 | P1 | Rotação persistente por objeto e montagem mista | Objetos 0°, 180° e 90° no mesmo mapa; herança e persistência comprovadas |
| 3 | P1 | Arquitetura modular incremental | Dependências mapeadas, extrações justificadas, build e testes preservados |
| 4 | P1 | Contratos de produção e PX Validator MVP | Contratos versionados e erros/avisos verificáveis |
| 5 | P1 | Montagem/personalização ponta a ponta | Lista → moldes → peças → prévia, com intervenção humana |
| 6 | P1 | Nexor: tecidos, retalhos e feedback | Mapas com materiais reais e rastreio planejado × impresso |
| 7 | P2 | UX, perfis, SISBolt complementar e produtividade | Fluxos e perfis aprovados por usuários |
| 8 | P2 | Licenciamento, edições e release comercial | DEV/produção coexistentes, instalador e licenças validados |
| 9 | P3 | PX Ecosystem Manager | Instalar/atualizar/reparar/remover sem afetar apps independentes |
| 10 | P3 | Nuvem opcional, OCR, otimização avançada | Valor e custo demonstrados antes de iniciar |

## 0 — P0: baseline e compatibilidade

- [x] Núcleo Core/Outputs desacoplado de COM e host WPF/COM DEV documentados.
- [x] Instalador DEV e scripts de build/release/Stream Deck documentados.
- [x] Ferramentas de Saídas migradas e infraestrutura de testes automatizados documentadas.
- [x] Verificar matriz de compatibilidade CorelDRAW. **Levantada em 2026-11-16** (registro, `CorelDRW.exe` e `Application.Version`): o Corel em uso é o **CorelDRAW Graphics Suite 2026 = v27.1.0.129**, alvo de todo o código, instalador e testes; também há o 2024 (v25) instalado, sem o PX. O "v28" citado antes neste plano era engano — **o alvo confirmado pelo usuário é o v27**. Ver `docs/ARCHITECTURE.md`, 87.
- [~] Executar build limpo, testes net8/net48, pacote DEV, instalação, inicialização e regressão no CorelDRAW 2026 (v27).
- [~] Revisar travamentos intermitentes net48, repaint/Optimization de dockers e erros de COM.
- [~] Completar smoke tests reais de Saídas, Moldes, Grids, propriedades, ListForge, Nesting e Slice; registrar evidência por versão.
- [~] Automatizar validação de referências, caminhos relativos, GUIDs, dependências do host e artefatos do instalador — `PackagingIntegrityTests` (fontes) e `test-release` (conteúdo publicado) desde 2026-11-16; manifesto com código não commitado e versão do ListForge desde a dev.121; falta inspecionar o `.exe` e instalar/desinstalar automaticamente. Ver `docs/ARCHITECTURE.md`, 87.
- [ ] Estabelecer backup/rollback, Undo seguro e arquivos de teste representativos antes de refatorações estruturais.

**Gate:** nenhuma refatoração grande antes de existir baseline reproduzível.

## 1 — P0: fechar Nesting e Slice existentes

### Nesting — entregas já documentadas

- [x] Encaixe retangular inicial e por contorno real; quantidade por item.
- [x] Múltiplas áreas digitadas; tentativa de melhor ordem; tempo limite/cancelamento.
- [x] Perfis, exportação/importação, ordem de preenchimento, canto inicial e comparação com arranjo original.
- [x] Modo rolo/folhas, organização por linhas, blocos e camadas.
- [~] Distância entre blocos e legendas (dev.119): smoke real pendente.
- [~] Verificar casos extremos: grupos, camadas ocultas, objetos complexos, rotação, sobreposição, margem, contorno e Undo.
      **Grupos/objetos complexos (automatizado, 2026-11-17)**: `NestingService.ReadContours`/`Collect` já somava
      grupo dentro de grupo e caía pela caixa em grupo vazio ou maior que `MaximumOutlineObjects` (400 objetos)
      — comportamento certo, mas **nenhum teste cobria isso** até agora; 3 testes novos em
      `ContourNestingServiceTests` confirmam (nenhuma mudança de comportamento). Rotação/sobreposição/margem/
      contorno: já bem cobertos (`ContourNesterTests`/`RectangleNesterTests`/`NestRotationTests`). **Camadas
      ocultas e Undo real: sem teste, precisam de Corel** — ver `docs/ARCHITECTURE.md`, 98.
- [x] Distância entre peças a partir do contorno aplicado (Shape.Outline), não só do caminho interno —
      relato do usuário (2026-11-18): peça com contorno "Fora"/"Centralizado" (ex.: linha de corte a
      laser) podia ficar com a borda real mais perto do pedido, ou colada. `NestingService.ReadOutwardMarginMm`
      soma automaticamente a maior extensão encontrada à distância, nos dois encaixes — ver
      `docs/ARCHITECTURE.md`, 101. Testes automatizados; smoke real no Corel ainda pendente.
- [x] Métricas repetíveis de aproveitamento, tempo de cálculo e viabilidade da montagem — já implementadas e exibidas no relatório (`NestingWindow`), não apenas disponíveis internamente: aproveitamento (`ContourNestResult.Utilization`/`RectangleNestResult.Utilization`, determinístico — ver `ManyPieces_NeverOverlap_StayInside_AndRepeatTheSameResult`/equivalente pelo contorno), tempo de busca (`NestSearchResult.Seconds`, linha "Busca: X de Y ordem(ns) testada(s) em Z,Z s"), e viabilidade (lista "Não couberam"/"Unplaced", mensagem com o tamanho da maior peça quando nada cabe). Item estava marcado `[ ]` por engano — corrigido em 2026-11-17 após conferência direta no código (sem Corel, sem mudança de comportamento).

### Slice — entregas já documentadas

- [x] Planejamento/prévia e divisão real via PowerClip; guias, guias inclinadas e linhas desenhadas.
- [x] Prévia colorida documentada; testes reais de cortes desenhados e cores aprovados na dev.118.
- [~] Validar furos, contornos complexos, imagens grandes, curvas, preservação da arte e Undo em documentos reais.
- [ ] Medir desempenho com arquivos pesados e definir limites/erros recuperáveis.

**Gate:** smoke real registrado; prévia fiel à execução; nenhuma alteração inesperada de objetos originais.

## 2 — P1: Nesting com propriedades persistentes por objeto

> **dev.120 (2026-11-16)** — implementado e testado automaticamente; **smoke no Corel pendente (4bb)**. Ver `docs/ARCHITECTURE.md`, 88.

- [~] Com objetos selecionados, definir **Não girar**, **Girar 180°**, **Girar 90°**, **Não travar ângulo** — Montagem › "Giro no encaixe" ("Herdar do tecido" removido a pedido do usuário, dev.123). Ângulos personalizados: **sim**, desde dev.124 — "Não travar ângulo" testa 15° em 15° (24 ângulos) pelo contorno; pela caixa, degrada para o mesmo que "Girar 90°" (giro contínuo não ajuda bounding box). Smoke real pendente (`docs/mvp-smoke-test.md`, 4bf).
- [~] Aplicar a múltiplos objetos; consultar seleção com valores mistos (botão ativo/borda). Botão "Herdar do tecido" removido a pedido do usuário (dev.123) — hoje não há botão que volte uma peça marcada a herdar do tecido pelo painel (o serviço ainda aceita `null`, só não é mais chamado por nenhum botão).
- [~] Gravar em propriedade persistente **namespaced** (`PXTOOLBOX_NEST_ROTATION`), pela mesma infraestrutura do Tamanho Padrão, sem tocar nas outras entradas (teste automatizado).
- [~] Manter Tamanho Padrão, Mão Livre e rotação independentes e simultâneos (teste automatizado; Corel: sonda COM).
- [~] Regra: **peça → padrão do tecido**, sempre cortada pelo **máximo que o tecido aceita**. Decisão do usuário: o tecido é o perfil salvo do encaixe (tecidos não se misturam), então o "padrão geral" são os campos da janela. Os giros são aninhados: a interseção nunca fica vazia.
- [x] Referencial dos ângulos: **0° = a peça como está desenhada** (decisão do usuário, 2026-11-16); girar nunca espelha.
- [~] Processar **todas as peças no mesmo mapa** com giros diferentes, quantidades e grupos (testes pela caixa e pelo contorno).
- [~] Preservar metadados ao salvar/reabrir: **conferido por COM** num documento de teste (Duplicate e salvar/reabrir). Copiar/colar entre arquivos: **não verificado** (smoke 4bb).
- [x] Perfis opcionais por tipo de peça: fechado em 2026-11-17. Motor (`NestRotations.Effective`/`Resolve`
      com 3ª camada peça → tipo → tecido, `PieceTypeRotationProfile`), marcação por PROPRIEDADE
      (`PieceTypeMarkingService`, `PXTOOLBOX_PIECE_TYPE` — nunca pelo nome, resolvendo a frase do roadmap),
      tela (`NestingWindow`, Expander "Giro por tipo de peça (opcional)", 6 combos), persistência
      (`NestingProfile.PieceTypeRotations`, `NestingProfileStore`) e o fio completo até os 2 call sites de
      `NestRotations.Resolve` em `NestingWindow.xaml.cs`. 100% testado (unitário + janela real em thread STA).
      **Nenhum smoke test real no Corel** — ver `docs/ARCHITECTURE.md`, 95/96/97, e `docs/mvp-smoke-test.md`,
      §4bg.
- [x] Indicação não imprimível da configuração e orientação escolhida na prévia — já implementada (`NestingWindow`, prévia do encaixe pelo contorno): peça girada (qualquer ângulo, inclusive os 15° em 15° do giro livre) aparece em laranja na prévia; a dica (tooltip) de cada peça mostra o ângulo exato ("girada 37°"); o relatório em texto lista as peças com giro próprio e avisa quais o tecido limitou. Tudo só na prévia dentro do painel (não desenha nada no documento do Corel — não imprime). Item estava marcado `[ ]` por engano, igual ao das métricas — corrigido em 2026-11-17 após conferência direta no código.
- [~] Testar combinações válidas/inválidas e limite do tecido (automatizado); Undo e cancelamento no Corel: smoke 4bb.

**Gate:** uma montagem mista real otimizada corretamente, sem orientação proibida, com metadados preservados.

## 3 — P1: arquitetura e organização do repositório

- [x] Fazer **auditoria somente leitura** de soluções/projetos, referências, COM, WPF, net48/net8, testes, scripts, instalador, ListForge e Nexor — [architecture-audit.md](architecture-audit.md) (2026-11-16).
- [x] Produzir mapa de dependências atual × proposto e plano de migração com riscos e rollback — plano C1–C5 em [architecture-audit.md](architecture-audit.md), **executado**: C1 (dev.121), C2 (dev.122), C3 e C4 (sem versão dev numerada, só reorganização de arquivos), C5 (índice em `ARCHITECTURE.md`). Smoke real no Corel de C3 (abrir o painel e um botão de cada seção) e C4 (configurações do ListForge e do Nexor) ainda **pendente** — ver `architecture-audit.md` tabela da seção 4.
- [ ] Reorganizar **primeiro** documentação e arquivos auxiliares; **depois** projetos, em mudanças pequenas. (`Integrations/` já reorganizado em `Config/`/`Contracts/` por C4; reorganização de `docs/` ainda não iniciada além do índice C5.)
- [x] Separar motores puros de adaptadores Corel quando o acoplamento real justificar a extração — já existe hoje (Core × Outputs × host/Corel, sem ciclos); auditoria confirmou que extrair novos projetos não traz ganho sem um segundo consumidor real.
- [x] Não criar projetos/repositórios vazios para simular arquitetura; evitar dependências circulares e duplicação de regras — auditoria não achou projetos vazios nem ciclos.
- [x] Preservar GUIDs, identidades DEV/comercial, paths críticos, carregamento COM, referências e instaladores — cobertos por `PackagingIntegrityTests`; nenhum achado da auditoria.
- [x] Manter PXToolBox, ListForge, Nexor e MoldMotor independentes; MoldMotor e PX Moldes evoluem separadamente — auditoria não achou nenhuma referência ao MoldMotor no código do PX.
- [~] Exigir build/testes/smoke por etapa e aprovação antes de mover projetos sensíveis — C1/C2 com build+testes reais; C3/C4 com build+testes reais mas **sem smoke no Corel** (pendente, ver acima).

**Gate:** nenhuma mudança funcional ou regressão de instalação; arquitetura testável sem Corel quando aplicável.

## 4 — P1: contratos de produção e PX Validator

### Contratos e rastreabilidade

- [ ] Contratos versionados: referência de pedido, cliente, peças, tamanhos, quantidades, tecido, arte, revisão, mapa, origem e identificadores idempotentes. **Adiado nesta entrega**: o Nexor não tem hoje conceito de pedido/cliente formal (só texto livre do nome do arquivo — `docs/integrations/nexor-order-context.md`); `AGENTS.md` proíbe infraestrutura de integração genérica antes de necessidade concreta. Decisão do usuário: escopar só o PX Validator agora.
- [ ] ListForge interpreta lista; Assembly monta; Nesting posiciona; Nexor controla execução/consumo. Sem acesso cruzado direto aos bancos.
- [ ] Interface local-first para troca e recuperação de falhas, compatível com versões diferentes.

### PX Validator MVP

- [x] Conferir peças/tamanhos ausentes, quantidades divergentes, nomes/números fora da área, fontes, PowerClips vazios, elementos fora do mapa, duplicatas e tecido incompatível — `PxValidatorService` (`src/PXToolBox.Outputs/Tools`), 8 checks. Implementado e testado automaticamente (net48 1049/1049, net8.0 533/533); **smoke real no Corel ainda pendente** (`docs/mvp-smoke-test.md` §4bs).
- [x] Separar erro impeditivo, aviso e informação; perfis configuráveis por processo — `FindingSeverity` (Blocking/Warning/Info); perfil único implícito por máquina (`PxValidatorSettingsStore`), não múltiplos perfis nomeados (sem necessidade concreta ainda).
- [x] Relatório navegável por objeto com justificativa e correção sugerida — `PxValidatorWindow`: grid + filtro + Anterior/Próximo, clique seleciona o objeto no Corel, cada achado tem mensagem e sugestão.
- [~] Validar antes da montagem/exportação; permitir revisão do operador e registrar exceções — revisão do operador sim (edita quantidade esperada, corrige e roda de novo); **registrar exceções não implementado** (fora do escopo do MVP aprovado; promover se aparecer necessidade concreta).

**Gate:** erros reais detectados antes de gerar material, com falsos positivos controlados.

## 5 — P1: produção de artes, Grids, Moldes e personalização

### Base existente (confirmar aceitação conforme roadmap histórico)

- [x] Macros Saídas: Preparar Grid/Grid Novo/Molde, escudo, bandeira, faixa, NO/NU/AP/TS, renomeação, visibilidade MA/FE/C, medidas, agrupamento e tipos de peça — implementações documentadas.
- [x] Propriedades de objeto e inspeção Shape.Properties; recursos de Tamanho Padrão e Mão Livre documentados.
- [x] ListForge standalone/integrado Classic/PX, importações TXT/PDF/DOCX/XLSX, comparação, histórico, backups e perfis documentados.
- [~] Catálogo de Moldes: camadas, TAG/laser, identificação, duplicação/espelhamento, logos, contornos, salvar e validar — validar cada operação no Corel real.
- [~] Conferir paridade funcional ListForge integrado × standalone e lacunas SISBolt por impacto operacional.

### Evolução

- [ ] Consolidar navegação **Preparação → Personalização → Montagem → Validação → Otimização → Exportação** sem eliminar botões individuais.
- [ ] Biblioteca de moldes com identificadores e resolução por peça, gênero e tamanho; tratar exceções e tamanhos faltantes.
- [ ] Motor Assembly: lista interpretada → seleção de molde → propriedades/metrificação → nomes/números/logos → prévia → geração controlada.
- [ ] Completar propriedades SISBolt relevantes: alinhamentos, replicação de arte/PowerClip, troca de posições, regras de tamanho e seleção, após inventário e testes.
- [ ] Preservar regras de fonte vetorial, acentuação, número com zero à esquerda, medidas, identidade e agrupamento.
- [ ] Gerar arquivos e mapas com validação e possibilidade de intervenção/Undo.

**Gate:** pedido representativo processado de ponta a ponta com conferência de quantidades, arte e moldes.

## 6 — P1: integração Nexor e otimização têxtil

- [x] Integrações iniciais/launcher e intercâmbio de contexto documentados; não confundir com integração completa.
- [ ] Ler larguras de tecido e retalhos disponíveis (incluindo dimensões e, futuramente, formatos irregulares) via contrato versionado Nexor.
- [ ] Usar retalhos e rolos no mesmo planejamento, com limites físicos, margens, orientação da malha e restrições por peça.
- [ ] Gerar mapa e registrar previsão de uso sem alterar estado do Nexor diretamente.
- [ ] Receber execução real/reimpressões/consumo do Nexor e comparar planejado × impresso.
- [ ] Registrar revisões, perdas, suspeitas de divergência e histórico auditável.
- [ ] Benchmark de estratégias por aproveitamento, desperdício, duração e respeito às restrições; não prometer ótimo global.

**Gate:** ciclo de produção rastreável com uma ordem e um mapa real.

## 7 — P2: interface, perfis e produtividade

- [x] Docker WPF DEV, temas, favoritos, seções personalizadas, busca e preferências portáteis documentados.
- [~] Confirmar UX real de personalização: ordenar/ocultar/renomear seções, atalhos, contraste, textos, layout e persistência.
- [ ] Segundo estilo de docker (ícones/pastas) sem duplicar lógica de comandos.
- [ ] Exportação/importação completa de perfil e migração segura entre versões.
- [ ] Sincronização entre PCs **opcional**, apenas após contrato de perfil e política de conflitos.
- [ ] Completar comandos auxiliares de alto uso (SISBolt/eCut) por demanda medida, sem perseguir paridade universal.
- [ ] Manual e diagnósticos por versão, telemetria somente opt-in quando aplicável.

## 8 — P2: produto comercial e distribuição

- [x] Build e instalador DEV documentados.
- [ ] Instalador comercial único com edições **Saídas, Moldes e Full** determinadas por licença; componentes opcionais conforme produto.
- [ ] Licenciamento por produto/edição, com modo offline seguro e regras claras de atualização/expiração.
- [ ] DEV e comercial coexistem sem colisão de instalação, configurações ou plugins.
- [ ] Testes de upgrade/downgrade, reparação, desinstalação, rollback e preservação de dados.
- [ ] Assinatura/integridade de distribuição e pipeline reprodutível de release.
- [ ] Validar dependências reais e versões Corel suportadas, sem detecção presumida.

## 9 — P3: PX Ecosystem Manager

- [ ] Instalador modular com seleção de **PXToolBox, ListForge, Nexor e ferramentas auxiliares**.
- [ ] Manter instaladores individuais e operação dos aplicativos sem o Manager.
- [ ] Detectar instalações; adicionar/remover componentes; atualizar, reparar, verificar integridade e desinstalar individualmente.
- [ ] Preservar perfis e dados; suportar DEV/comercial em paralelo.
- [ ] Centralizar distribuição/atualizações, mas manter verificação de licença em cada aplicativo.
- [ ] Posteriormente: visão de licenças, canais, notas de versão, diagnósticos e perfis sincronizados.
- [ ] Não exigir conta, nuvem ou serviço residente na primeira versão.

## 10 — P3 / backlog condicionado a valor

- [ ] OCR/importação de imagem para listas, com dependências nativas e testes de qualidade.
- [ ] Nesting em lote, múltiplos pedidos, retalhos irregulares, defeitos de tecido, históricos e estratégias avançadas.
- [ ] Recursos amplos de eCut (plotter, CNC, CAD e efeitos) **fora do escopo inicial**.
- [ ] Serviços compartilhados/licenciamento remoto e nuvem somente quando houver caso de uso, segurança e custos definidos.
- [ ] Evoluções do Nexor (métricas de eficiência, consumo, logs Neo/JetPrime) no **roadmap próprio do Nexor**, integradas por contrato.

## Regras de governança

1. Cada entrega deve declarar **implementado**, **testado automaticamente** e **validado no Corel real** separadamente.
2. Nunca marcar um item como concluído só por aparecer em changelog, interface ou documentação.
3. Priorizar regressões e fluxo operacional antes de novas funcionalidades cosméticas.
4. Não remover ferramentas existentes sem substituto equivalente e migração de perfil.
5. Commits em inglês; branches por escopo; não fazer releases sem smoke test e autorização.
6. Atualizar este plano quando houver nova evidência; o [ROADMAP.md](../ROADMAP.md) permanece como histórico detalhado de entregas.

## Próximas três entregas executáveis

**Entrega A — Estabilização:** auditar CorelDRAW 2026 (v27) — feito em 2026-11-16, fechar smoke de dev.119, regressão Nesting/Slice, build/testes/instalador.  
**Entrega B — Rotação por objeto:** metadados persistentes, herança do tecido, montagem mista e testes reais.  
**Entrega C — Modularização segura:** mapa de dependências, plano de migração e primeira extração pequena somente após aprovação.
