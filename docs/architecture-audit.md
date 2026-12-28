# Auditoria de arquitetura — PX Tool Box (somente leitura)

> 2026-11-16, roadmap mestre §3. **Nada foi movido.** Levantamento feito lendo `PXToolBox.slnx`, os
> `.csproj`, os `using` de cada projeto, os scripts de build/teste, o instalador e o manifesto da dev.120.
> As propostas abaixo são um plano para aprovação, não um estado do repositório.

## 1. Mapa atual

```
                 ┌──────────────────────────────┐
                 │ PXToolBox.Core  (netstandard2.0) │  motores puros: Nesting, Slicing, Molds,
                 │ sem referências                  │  Measurement, Naming, Result
                 └──────────────▲───────────────┘
                                │
                 ┌──────────────┴───────────────┐
                 │ PXToolBox.Outputs (netstandard2.0)│  Abstractions/ (ICorelShape, ICorelDocument…)
                 │ → Core                           │  Tools/ (32 serviços: Nesting, Slice, Moldes, Grid…)
                 └──────────────▲───────────────┘
                                │
┌───────────────────────────────┴──────────────────────────────┐
│ PXToolBoxDev (host/PXToolBox.CorelHost.Dev, net48 + WPF)       │
│ → Core, Outputs, ListForge.Core (repositório irmão ..\ListForge) │
│ → Corel.Interop.VGCore / CorelDRAW (Private=false, do Corel)     │
│ Corel/ (adaptadores), ControlUI, Nesting/, Slicing/, Molds/,     │
│ ListForgeIntegrated/, Integrations/, Diagnostics/, Production/…  │
└───────────────────────────────────────────────────────────────┘

PXToolBox.Tests: net8.0 → Core + Outputs;  net48 → + host (+ Corel.Interop para compilar)
```

- **Direção correta e sem ciclos:** Core não conhece ninguém; Outputs só conhece Core; só o host conhece o
  Corel. Os 32 serviços de `Outputs/Tools` falam com o Corel apenas pelas interfaces de
  `Outputs/Abstractions`, o que permite testá-los com fakes no net8.0.
- **A separação "motor puro × adaptador Corel" já existe** (Core × Outputs × host/Corel). Extrair novos
  projetos não traz ganho hoje: não há segundo consumidor de nenhum motor (o roadmap pede extrair só
  quando houver).

## 2. O que encontrei

| # | Achado | Risco | Evidência |
|---|--------|-------|-----------|
| A1 | **O manifesto da build não diz se o código estava commitado.** A dev.120 registra `commit 8ad630b`, mas foi gerada com as Entregas A e B ainda não commitadas. | Alto para rastrear defeitos: duas builds com o mesmo commit podem ter código diferente. | `dist\dev\0.1.0-dev.120\release-manifest.json`; `scripts/Build-Release.ps1:162-187` |
| A2 | **A versão do ListForge.Core não é registrada.** O host compila o repositório irmão `..\ListForge` no estado em que estiver (hoje `f429381` com 84 arquivos alterados). | Alto: não dá para reconstruir uma build antiga nem saber qual ListForge foi junto. | `PXToolBox.CorelHost.Dev.csproj:34-50` |
| A3 | **Interop do Corel fora de `host/Corel`** (conversões: resolvido na dev.122). `ControlUI.xaml.cs` faz 20 conversões `ConvertUnits(…, cdrUnit.cdrMillimeter, …)` repetidas; Diagnostics (5 arquivos) e `ClassicWorkspaceWindow` usam VGCore direto. | Médio: lógica de unidade duplicada e não testável no net8.0; mudança de unidade exige editar 20 pontos. | `grep ConvertUnits ControlUI.xaml.cs` |
| A4 | **Arquivos grandes no host:** `ControlUI.xaml.cs` (2911 linhas), `ClassicWorkspaceWindow.xaml.cs` (2286), `NestingWindow.xaml.cs` (1132). | Médio: conflitos de merge e revisão difícil. Não é defeito. | `wc -l` |
| A5 | **`Integrations/` mistura responsabilidades:** armazenamento de configuração (ListForge, Nexor, Moldes, Encaixe, Saídas, preferências portáteis), lançadores, log, versão, pacote de suporte e o contrato de pedido do Nexor. | Baixo: só organização. | 21 arquivos em `host/…/Integrations` |
| A6 | **O contrato com o Nexor já existe e é versionado** (`schemaVersion: 1` em `docs/integrations/nexor-order-context.md` e `px-execution-result.md`), mas o código fica no host. | Baixo hoje; vira médio quando o Nexor ler/escrever mais coisas. | `OrderContextService`, `ExecutionResultService` |
| A7 | Os scripts da raiz (`build-release.ps1` etc.) são só atalhos de 15–19 linhas para `scripts/`. | Nenhum: está certo. | — |
| A8 | `docs/` tem 25 arquivos e `ARCHITECTURE.md` tem 5188 linhas (88 seções em ordem cronológica). | Baixo: difícil achar a decisão vigente de um assunto. | — |

Sem achados em: GUIDs/identidade DEV (já cobertos por `PackagingIntegrityTests`), referências circulares,
projetos vazios, código do MoldMotor (nenhuma referência).

## 3. Mapa proposto

O mesmo grafo de projetos. Muda só **onde fica o código dentro do host** e **o que a build registra**:

```
Core  ←  Outputs  ←  host
                      ├─ Corel/          único lugar com VGCore (inclui conversão de unidade)
                      ├─ Integrations/
                      │    ├─ Config/    *Store, PortablePreferences, AtomicFileWriter
                      │    ├─ Contracts/ OrderContext*, ExecutionResult (contratos Nexor v1)
                      │    └─ (resto)    Launchers, Logger, VersionInfo, SupportPackage
                      └─ ControlUI       dividido em arquivos parciais por seção do painel
```

Novo projeto **somente** quando houver um segundo consumidor real (ex.: o Nexor passar a ler os contratos
por uma biblioteca, e não pelo JSON).

## 4. Plano de migração (pequenas etapas, cada uma com build + testes + smoke)

| Etapa | O que muda | Risco | Como desfazer | Precisa de smoke no Corel? |
|-------|-----------|-------|---------------|-----------------------------|
| **C1** ✔ dev.121 | Manifesto registra `dirty` (código não commitado) e o commit/estado do ListForge; `test-release` confere os campos. | Baixo (só script). | Reverter o commit. | Não |
| **C2** ✔ dev.122 | Conversão de unidade num só lugar (`Corel/CorelUnits`); `ControlUI` chama esse helper. Teste automatizado só da fronteira (sem `ConvertUnits` fora de `Corel/`): a conversão em si é COM do Corel. | Baixo–médio: mexe em 20 pontos de medida (Grid, régua, distâncias). | Reverter o commit. | Sim: medidas da Régua, Grid e distâncias do encaixe |
| **C3** ✔ (sem versão dev numerada) | Dividir `ControlUI.xaml.cs` em `partial class` por seção (Saídas, Montagem, Moldes, Grid, Diagnóstico). Só move código, sem mudar lógica. | Baixo, mas o diff é grande. | Reverter o commit. | Sim: abrir o painel e um botão de cada seção — **pendente** |
| **C4** ✔ (sem versão dev numerada) | Organizar `Integrations/` em subpastas, **mantendo namespaces**, para não mudar tipos nem chaves de config. | Baixo. | Reverter o commit. | Sim: abrir as configurações do ListForge e do Nexor — **pendente** |
| **C5** ✔ | Índice "decisão vigente por assunto" no topo de `ARCHITECTURE.md`, apontando para as seções. As seções continuam como estão. | Nenhum. | — | Não |

**Fora do plano, de propósito:** separar o host em vários projetos; criar projeto "Contracts" ou
"Integration" sem um consumidor; mover arquivos de `Outputs/Tools`; trocar `ListForge.Core` de
ProjectReference para pacote (decisão do ListForge, não do PX); mudar GUIDs, nomes de assembly, pastas de
instalação ou chaves de configuração.

## 5. Decisões pedidas ao usuário

1. Aprovar C1 (rastreabilidade da build) como próxima entrega — recomendada, pois é a que mais protege.
2. Aprovar C2–C4 (organização interna do host), na ordem, cada uma numa versão dev separada.
3. ListForge: aceitar que a build **registre e avise** quando o ListForge não estiver commitado, sem
   bloquear (bloquear impediria builds de teste com o ListForge em desenvolvimento).
