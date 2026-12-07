# Arquitetura

> **Status:** rascunho v0.1 · **Atualizado em:** 2026-11-07
> Este documento descreve *como* o sistema funciona. O *porquê* de cada escolha está nos [ADRs](adr/README.md).

## 1. Visão geral

O sistema tem quatro partes:

1. **Pipeline de dados** (`pipeline/`): lê as fontes externas, valida, normaliza, junta e calcula notas e sugestões. Gera arquivos JSON versionados no Git.
2. **Site** (`src/`): site estático em Astro que lê esses JSONs e o conteúdo editorial (Markdown) e gera as páginas em PT-BR e EN.
3. **Automação** (`.github/workflows/` + rotina do Claude): roda o pipeline de hora em hora, publica o site e, uma vez por semana, enriquece a curadoria da playlist via Pull Request.
4. **App para Windows** (`app/`): caixas por cima da tela do jogo, a partir da telemetria do próprio PC do jogador ([ADR-0025](adr/0025-app-de-overlays-no-jogo.md), [§4.1](#41-app-para-windows)).

Não há servidor nem banco de dados na v1 ([ADR-0002](adr/0002-site-estatico-sem-banco.md)). A única exceção é o recebimento das voltas de colaboradores (`worker/`, [ADR-0021](adr/0021-pistas-pela-telemetria.md), etapa 5): um Worker do Cloudflare que responde em `/api/collab/*` e guarda as voltas enviadas até o dono baixá-las. O mesmo Worker entrega os vídeos da página do app (`/app/clips/*`) em pedaços, como o Safari e o iPhone exigem para tocar vídeo; os arquivos continuam estáticos ([ADR-0012](adr/0012-hospedagem-cloudflare-pages.md), atualização de 2026-12-07).

```mermaid
flowchart LR
  subgraph Fontes externas
    GS[Google Sheets<br/>dos tunadores]
    QQ[QQ Docs<br/>Noa Miyako]
    FZ[forza.net<br/>Festival Playlist]
    MAN[Dados manuais<br/>data/manual/]
  end

  subgraph Pipeline ["Pipeline (GitHub Actions, de hora em hora)"]
    A[1. Ingest<br/>fetchers + adaptadores] --> B[2. Validate<br/>schemas zod]
    B --> C[3. Normalize<br/>carros, tunadores, classes]
    C --> D[4. Merge & diff<br/>deduplicação + changelog]
    D --> E[5. Curate<br/>notas, categorias, playlist]
  end

  GS --> A
  QQ --> A
  FZ --> A
  MAN --> A
  E --> G[(data/generated/<br/>commit no Git)]

  AI[Rotina semanal do Claude<br/>curadoria com IA] -- Pull Request --> CUR[(data/curation/weekly/)]
  CUR --> E

  G --> W[Build Astro<br/>PT-BR + EN]
  CONT[src/content/<br/>guias em Markdown] --> W
  W --> CF[Cloudflare Pages]
```

## 2. Estrutura de pastas

Itens marcados com ⏳ ainda não existem e entram nas fases seguintes.

```text
fh-hub/
├─ docs/                         # esta documentação
├─ data/                         # dados PÚBLICOS (commitados): só fontes autorizadas (ADR-0010)
│  ├─ sources.yaml               # registro de fontes (ver DATA_SOURCES.md)
│  ├─ manual/
│  │  ├─ car-aliases.yaml        # nome visto numa fonte → id canônico do carro
│  │  ├─ tuner-aliases.yaml      # variações de gamertag → nome canônico do tunador
│  │  ├─ track-aliases.yaml      # nome de pista nas notas (ex.: 白川) → nome em inglês (Shirakawa)
│  │  ├─ translations.yaml       # memória de tradução das notas e nomes em chinês (ADR-0014)
│  │  ├─ playlist-texts.yaml     # desafios da playlist em inglês → português (ADR-0014)
│  │  ├─ tuner-surfaces.yaml     # especialidade de piso de um tunador (ex.: SR1 Rain → terra)
│  │  ├─ base-events.yaml        # ⏳ eventos-base do mapa (levantamento manual)
│  │  └─ zh-labels.yaml          # ⏳ rótulos em chinês da planilha de Noa Miyako (hoje em normalize/fields.ts)
│  ├─ curation/config.yaml       # pesos e regras de curadoria (⏳ weekly/<season-id>.json da IA, via PR)
│  ├─ guides/festival-races.yaml # corridas do Festival: restrição, pulseira e carro sugerido pelo guia (ADR-0024)
│  ├─ generated/                 # SAÍDA do pipeline: nunca editar à mão
│  ├─ review/                    # filas de revisão humana (carros não reconhecidos, valores desconhecidos)
│  ├─ tracks/                    # pistas medidas pela telemetria (<rota>.json) e o modelo 3D: .scene.yaml (cenário), .lines.yaml (guia)
│  └─ snapshots/                 # último dado bom de cada fonte pública
├─ .cache/                       # git-ignored
│  ├─ raw/                       # última resposta bruta de cada fonte (depuração, --offline)
│  └─ preview/                   # generated/, review/ e snapshots/ com TODAS as fontes
├─ pipeline/
│  ├─ cli.ts                     # pnpm sync | fixtures:update | validate
│  ├─ commands/                  # sync.ts, fixtures.ts, validate.ts
│  ├─ fetchers/                  # index.ts (google-csv, google-xlsx, forza-net), qq-docs.ts e fhstats.ts
│  ├─ adapters/                  # um arquivo por fonte + types.ts (contrato) + index.ts (registro)
│  ├─ normalize/                 # fields.ts (classe, piso, pneus…), car-resolver.ts, tuners.ts
│  ├─ build/                     # dataset.ts (junta tudo), write.ts (gravação determinística), changelog.ts, playlist-backups.ts (semanas provisórias)
│  ├─ curate/                    # config.ts (schema do config.yaml), index.ts (notas, categorias, sugestões),
│  │                             # roles.ts (ranking do Forza Paddock, ADR-0017) e brain-afk.ts (ADR-0018)
│  ├─ telemetry/                 # pistas pela telemetria (ADR-0021): gravação UDP, leitura dos pacotes, medidas, reconhecimento da rota
│  ├─ tracks/                    # esboços de pista pelo mapa e traçados calculados (ADR-0023)
│  ├─ collab/                    # voltas de colaboradores: pnpm collab invite | invites | revoke | pull | delete (ADR-0021)
│  ├─ schema/                    # schemas zod: fonte única de verdade dos tipos
│  ├─ lib/                       # http, tabelas, markdown, texto, similaridade, JSON estável, protobuf, qq-sheet
│  ├─ testing.ts                 # roda os adaptadores sobre as fixtures (usado nos testes)
│  └─ __fixtures__/              # amostras reais das fontes (ver DATA_SOURCES.md)
├─ app/                          # app para Windows em C# (ADR-0025): Core (lógica), App (WinForms) e testes; ver app/README.md
├─ worker/                       # Worker do Cloudflare: /api/collab/* (convites e voltas de colaboradores, ADR-0021) e /app/clips/* (vídeos em pedaços, clips.ts); local.ts é um servidor de teste
├─ collab-inbox/                 # git-ignored: voltas baixadas dos colaboradores, por rota (o nome de quem enviou fica só aqui)
├─ src/                          # site Astro
│  ├─ pages/                     # rotas (PT-BR na raiz, EN em /en/)
│  ├─ components/                # páginas e componentes estáticos (.astro)
│  ├─ layouts/                   # Base.astro (cabeçalho, idioma, rodapé)
│  ├─ lib/data.ts                # leitura dos JSON gerados no build
│  ├─ i18n/                      # pt-br.json, en.json + helpers
│  ├─ islands/                   # componentes interativos (Preact): TuneSearch
│  ├─ world/                     # modo pista (ADR-0019): mundo 3D (three.js), rota da página inicial, imagens do modo normal
│  ├─ tracks/                    # modelo 3D das pistas (ADR-0021): scene3d.ts (pista, cenário, câmera) e guides.ts (checkpoints, linhas)
│  ├─ telemetry3d/               # análise 3D das voltas (ADR-0025): cortina de telemetria em three.js; `pnpm app:viewer` gera o script que o app embute
│  └─ content/guides/            # guias para iniciantes (ADR-0024): um .md por guia e idioma, cabeçalho validado em lib/guide-header.ts
└─ .github/
   ├─ workflows/                 # ci.yml, sync.yml, app.yml (⏳ deploy.yml, health.yml)
   └─ scripts/sync.sh            # o sync agendado: passadas, commit e a vigia da virada da playlist (§5)
```

**Um único pacote** (não monorepo): menos configuração e mais fácil para quem herdar. O pipeline e o site compartilham os schemas de `pipeline/schema/`.

## 3. Pipeline em detalhe

O pipeline é uma CLI TypeScript (`pnpm sync`). Cada etapa é, sempre que possível, uma **função pura** (entrada → saída); leitura de rede e escrita em disco ficam nas bordas. Isso torna cada etapa testável com fixtures.

### 3.1 Ingest

Cada fonte declarada em `data/sources.yaml` informa um **fetcher** (como baixar) e um **adaptador** (como interpretar). Detalhes de cada fonte em [DATA_SOURCES.md](DATA_SOURCES.md).

| Fetcher | Como funciona | Observações |
|---|---|---|
| `google-csv` | `GET https://docs.google.com/spreadsheets/d/{id}/export?format=csv&gid={gid}`; se o dono bloqueou a exportação (401/403), `.../gviz/tq?tqx=out:csv&headers=0&gid={gid}` | Funciona sem chave de API para planilhas públicas. O gviz é só plano B porque apaga células que não combinam com o tipo que ele adivinha para a coluna ([DATA_SOURCES](DATA_SOURCES.md#como-as-planilhas-do-google-são-lidas)) |
| `google-xlsx` | `GET .../export?format=xlsx` | Usado quando a **formatação** carrega informação (ex.: a classe na planilha do kleis é a cor da célula). Lido com ExcelJS |
| `qq-docs` | Página da planilha (cookies anônimos; `TOK` = xsrf) → `dop-api/opendoc` (abas e revisão) → `dop-api/get/sheet` por aba. Blobs em base64 → zlib → protobuf não documentado, decodificados em `lib/qq-sheet.ts` | **Fonte mais frágil.** Plano B: navegador headless (Playwright) |
| `forza-net` | `GET https://forza.net/<página>/_payload.json` (payload do Nuxt, serializado com *devalue*) | Roster oficial de carros (`fh6cars`, Fase 0), playlist (`fh6playlists`, Fase 1) e o artigo da série mais nova (`news/forza-horizon-6-series-{n}`: sobe a partir da última série vista até um 404, [ADR-0027](adr/0027-reservas-da-playlist.md)). Decodificado com `devalue.unflatten` e *revivers* para os tipos do Nuxt |
| `manual` | Lê YAML de `data/manual/` | Dados curados à mão (eventos-base, aliases) |

**Boas maneiras com as fontes:**
- `User-Agent` identificável (`fh-hub-sync/<versão> (+<url do site>)`).
- No máximo 1 requisição/s por host; no máximo uma sincronização completa por hora. Exceção: perto da virada da playlist, só a página da playlist do forza.net (um arquivo) é lida a cada 30 min; com a semana nova atrasada, também o artigo da série e a planilha de LogikJ (§5).
- Nunca enviar dados para as fontes, só leitura.

Saída do ingest: registros brutos tipados por fonte, convertidos para uma forma comum (`SourceObservation`) com **proveniência**: `sourceId`, aba, número da linha e `fetchedAt`.

### 3.2 Validate

- Cada adaptador declara os **cabeçalhos esperados**. Se não baterem, a fonte é marcada `degraded`, a etapa é abortada **só para aquela fonte** e os últimos dados bons continuam publicados ([ADR-0005](adr/0005-pipeline-adaptadores.md)).
- Todos os registros passam por schemas zod.
- **Freio de segurança:** se o número de linhas cair mais de 30% em relação à última sincronização boa, as remoções não são publicadas e um alerta é disparado.

### 3.3 Normalize

| Item | Regra |
|---|---|
| Carro | Resolução em cascata (`normalize/car-resolver.ts`): alias manual → nome exato → marca + modelo → subconjunto (todas as palavras do nome cabem em um único carro da mesma marca/ano) → *fuzzy* (mesma marca, similaridade ≥ 0,92 e vencedor claro) → fila de revisão. O ano é extraído de vários formatos: `1991 …`, `… (2023)`, `… '08`, `… 24'`. Ver [ADR-0006](adr/0006-identidade-canonica.md) |
| Tunador | Remove espaços, aplica `tuner-aliases.yaml`, gera slug |
| Classe | `S1`, `S1 800`, `Class S1` → enum `S1`; PI extraído quando presente |
| Piso | `road`, `dirt`, `cross-country`. Modalidades (street, touge, drag, drift) vão num campo separado `discipline` |
| Share code | Só dígitos, exatamente 9; exibido como `123 456 789` |
| Tags de build | `purist`, `stock-look`, `full-aero`, `powerbuild`, `engine-swap`, `drivetrain-swap`, a partir das colunas Build/Comment e de palavras-chave no nome do tune |
| Chinês (Noa) | Dicionário `data/manual/zh-labels.yaml` (ex.: 非常困难 → `very-hard`, 公路 → `road`) |

### 3.4 Merge & diff

- **Tunes com share code** são identificados pelo código. Se várias fontes listam o mesmo código, viram um único tune com várias **observações** (cada uma com sua proveniência).
- **Tunes sem código** (kleis, Letz) são identificados por `(carro, tunador, nome normalizado)` e ligados a um tune com código quando há correspondência.
- O resultado é comparado com o `data/generated/` anterior para gerar o **changelog**: adicionado, removido, tier subiu/desceu, código alterado.
- **Anti-oscilação:** uma remoção só é publicada depois de 2 sincronizações saudáveis seguidas da fonte.
- **Playlist provisória** (`build/playlist-backups.ts`, [ADR-0027](adr/0027-reservas-da-playlist.md)): uma semana depois da última da tabela oficial entra com o nome e as datas do artigo da série e os eventos de uma fonte de reserva só (hoje, a aba de LogikJ), marcada com `backup`. A tabela oficial sempre vence: quando ela tem a semana, a provisória some. Nas semanas que as duas têm, as diferenças vão para `data/review/playlist-backup-diff.json`.

### 3.5 Curate

Calcula a nota de cada tune, as categorias (Meta / Off-meta / Purista / Meme) e as sugestões por evento da playlist. O algoritmo e os pesos estão em [CURATION.md](CURATION.md) e em `data/curation/config.yaml`.
Se existir enriquecimento da IA válido para a semana (`data/curation/weekly/<season-id>.json`), ele é aplicado por cima do resultado das regras.

### 3.6 Publicação dos dados

- **Dois destinos** ([ADR-0010](adr/0010-politica-de-fontes.md)):
  - `data/` (**público**, commitado): o dataset é montado **só** com fontes `granted` ou `not-required`.
  - `.cache/preview/` (**prévia**, git-ignored): o mesmo dataset com **todas** as fontes ativas, para desenvolvimento local (`pnpm dev:preview`).
  - O workflow agendado roda com `--public-only` e nem baixa as fontes pendentes.
- **Último dado bom:** a saída de cada adaptador é salva como snapshot (`data/snapshots/` ou `.cache/preview/snapshots/`). Se a fonte falhar, o snapshot entra no lugar.
- A saída é **determinística** (chaves ordenadas, ordem estável, `generatedAt` só muda quando o conteúdo muda) para que os diffs do Git sejam legíveis e o histórico sirva de auditoria.
- Sem mudança → sem commit.
- Com mudança → commit do bot: `chore(data): sync <data> UTC`.
- **Changelog de dados** (`build/changelog.ts`): antes de gravar, o sync compara o dataset novo com o que está em disco (tunes adicionados/removidos; meta adicionado/removido/subiu/caiu) e acrescenta as mudanças em `changelog/<AAAA-MM>.json`. Sem dados anteriores, não há base de comparação e nada é registrado.

## 4. Site

- **Astro** gera HTML estático; interatividade só onde precisa (filtros, busca, botão de copiar) via *islands* em Preact ([ADR-0003](adr/0003-astro-typescript.md)).
- **Rotas:** PT-BR na raiz (`/carros/...`), EN em `/en/...` ([ADR-0007](adr/0007-i18n.md)).
- **Páginas geradas por dado:** uma por carro, tunador, evento da playlist e evento-base.
- **Busca:** índice JSON enxuto carregado sob demanda para os tunes; Pagefind para o conteúdo editorial.
- **Conteúdo editorial:** coleções do Astro em `src/content/` com frontmatter validado (título, categoria, `lastVerified`, fontes, status da tradução).

### 4.1 App para Windows

- **Código:** C#, num pacote à parte do site (`app/`), com o .NET SDK. O jogador recebe um único `.exe` que roda no .NET Framework 4.8, que já vem no Windows. Detalhes, comandos e estrutura em [app/README.md](../app/README.md).
- **Duas camadas:**
  - `ForzaPaddock.Core`: lógica pura e testável, com leitura do pacote, delta, escorregamento, gráfico de entradas, regras de quando cada caixa aparece e presets;
  - `ForzaPaddock.App`: recepção UDP, janelas transparentes por cima do jogo, janela principal (páginas em `Ui/`, no visual do site) e arquivos no `%APPDATA%`.
- **Entrada:** o Data Out do jogo, só em `127.0.0.1`. O app recusa uma porta que outro programa já usa, e pode repassar os pacotes para outra porta (SimHub).
- **Saída:** na versão pública, nada sai do PC. As referências de volta, as voltas gravadas, os presets e as opções ficam no `%APPDATA%\ForzaPaddock`.
- **Controle DualSense** ([ADR-0026](adr/0026-gatilhos-e-vibracao-do-dualsense.md)): o app escreve nos gatilhos adaptativos (relatório HID que muda só os gatilhos) e toca a vibração do corpo como som nos canais 3 e 4 da placa do controle (WASAPI).
  - **Botões de teste:** escrevem só quando o jogador aperta um.
  - **Efeitos ao vivo:** quando o jogador os liga, cada pacote do Data Out chega pelo `TelemetryHub.PacketSink`, com o aviso de troca do velocímetro, e vira efeito de gatilho e vibração. Os gatilhos ficam livres nos menus, nas pausas, sem telemetria por 2 s e ao fechar.
  - **Onde fica o código:** formatos, sons e a lógica dos efeitos ficam em `ForzaPaddock.Core/Pad`, testados sem o controle; a parte do Windows fica em `ForzaPaddock.App/Pad`.
- **Controle Xbox** ([ADR-0028](adr/0028-vibracao-do-controle-xbox.md), 2026-12-04): os quatro motores (dois nos cabos, um em cada gatilho) pelo Windows.Gaming.Input, que chega a eles com o jogo na frente. As regras ficam em `ForzaPaddock.Core/Pad/XboxFeel.cs` (`LiveXbox`, a partir das regras do DualSense, com pulsos no lugar da frequência), testadas sem o controle; a parte do Windows fica em `ForzaPaddock.App/Pad/XboxLab.cs`. O mesmo `TelemetryHub.PacketSink` alimenta o DualSense e o Xbox. Um comando acerta os quatro motores, então o jogador desliga a vibração do jogo.
- **Duas versões, um código:** `-p:Edition=Collaborator` faz o `ForzaPaddockColaborador.exe`, que tem a mais a pasta `Collab/`: o código de convite e o envio de uma volta escolhida para o `worker/`. A versão pública não compila essa pasta.
- **Idioma:** Automático (o do Windows), Português ou English, escolhido em Ajustes e aplicado quando o app abre.
- **Tela do jogo:** nos menus, o app lê a tela com o OCR do Windows, só na memória, e reconhece a lista de carros e a tela de tunes. A caixa de tunes usa o `/data/browse.json` do site, baixado quando o app abre e guardado para usar sem internet.
- **Próximas corridas** ([ADR-0030](adr/0030-overlay-de-proximas-corridas.md), 2026-12-04): cada tela lida pelo `ScreenWatcher` passa também pelo `RacesWatch`. O `RaceReader` (`ForzaPaddock.Core/Races`) reconhece a inscrição e a tela antes da largada pelas frações, pelos km, pelos nomes das rotas e pela posição das linhas, sem as palavras do jogo; o `RouteNames` compara os nomes com o `routes.json`. O `ChampionshipTracker` guarda o campeonato e usa os pacotes do Data Out para a chegada de cada corrida. Em segundo plano, o `RacesWatch` monta o `RacesBoard`: o desenho de cada rota, o melhor do jogador e o `CarPick`, que soma os melhores tempos de cada carro nas voltas guardadas. O botão "Só fora do meta" é a única área clicável de uma caixa sobre o jogo (`OverlayWindow.HotArea`).
- **Novidades:** o Início do app mostra o `/data/news.json`, o mesmo resumo das listas de referência da página inicial do site (`src/lib/news.ts`, gerado no build do site).
- **Versão nova:** ao abrir e a cada 6 horas, o app baixa o `/data/app.json` (`src/pages/data/app.json.ts`, com a versão de `app/Directory.Build.props`) e, se houver uma versão mais nova, avisa no Início e no rodapé. Ele não se atualiza sozinho: o jogador baixa o arquivo novo.
- **Save do jogo:** só leitura dos cabeçalhos dos tunes baixados (nome e criador por número de carro). O app aprende a ligar o número do carro ao carro do site e guarda as notas do jogador no `%APPDATA%\ForzaPaddock`.
- **Análise 3D:** a página de `src/telemetry3d/` roda dentro do app, no WebView2. O build do app roda `pnpm app:viewer`, e o script gerado vai dentro do `.exe`, junto com as DLLs do WebView2. A página pede ao app a lista de voltas e cada arquivo por mensagens, e nada vem da internet.
  - **Dentro da janela, desde 2026-12-03:** fica na aba LABS › Análise 3D.
  - **O que o app manda à página:** as cores da aparência e as escolhas da página, que o app guarda em `AnalysisPrefs` nos ajustes.
  - **Nome das pistas:** `pnpm app:routes` gera `app/src/ForzaPaddock.App/Data/routes.json` (os formatos das rotas, [ADR-0021](adr/0021-pistas-pela-telemetria.md): das imagens do labsgg, dos traçados medidos e das linhas de `data/manual/route-lines/`), que vai dentro do `.exe`. O `RouteMatcher` compara cada volta com esses formatos, e o resultado fica guardado em `%LOCALAPPDATA%\ForzaPaddock\lap-routes.json`, junto com uma assinatura dos formatos: quando uma versão nova do app traz outras rotas (como o Edo Circuit, em 2026-12-04), as voltas são comparadas de novo.
  - **Minimapa e setores (2026-12-04, [ADR-0029](adr/0029-fantasma-minimapa-e-setores.md)):** o `LapTracker` corta cada rota em três setores iguais do DistanceTraveled e julga cada um quando o carro sai dele (`Telemetry/Sectors.cs`), só na memória, por carro e rota. O `DeltaState` leva os setores, uma volta da rota para o desenho do mapa e, numa rota nova, o caminho feito até agora. O `MinimapReading` (`Delta/Minimap.cs`) junta isso para a caixa, que o `BoxPainter.Minimap.cs` desenha.
  - **O fantasma nos velocímetros e pedais (2026-12-04, ADR-0029, etapa 2):** cada `LapSample` leva também velocidade, giro, marcha, pedais, potência e turbo. A cada pacote, a `TelemetrySession` pega a referência do radar (`GhostKind`, que o `OverlayManager` mantém) e pergunta a ela o que fez no mesmo lugar (`GhostMarks.At` → `LapReference.GhostAt`). O resultado vai no `SpeedoReading.Ghost` e nos pedais do `InputTrace` (`GhostThrottle`, `GhostBrake`; NaN sem fantasma), e o `SpeedoPainter` e o `BoxPainter` desenham em roxo. As melhores voltas de antes ganham esses valores da gravação da mesma volta (`FillingReferenceStore`, em volta do `FileReferenceStore`).
  - **Fantasmas escolhidos por pista (2026-12-04, ADR-0029, etapa 3):** a lista fica nas configurações (`GhostPick`: o arquivo da volta e a pista, pela regra de `LapLibrary.SameTrack`). O `MainForm` lê as voltas escolhidas em segundo plano, faz de cada uma uma `LapReference` (`SharedLap.Reference`) e passa ao `LapTracker` (`SetChosen`). A cada pacote, o tracker põe em `DeltaState.Chosen` as que estão no caminho do carro, na ordem escolhida. `Ghosts.Of` decide quais aparecem (as escolhidas, ou a referência do radar, ou as duas) e `Ghosts.First` dá o fantasma dos velocímetros, dos pedais e do radar "De perto".
  - **Voltas de outros jogadores (2026-12-04):** o jogador exporta uma volta num arquivo `.fplap` (`SharedLap` no Core: a volta gravada e um nome opcional) e passa para quem quiser; o app não envia nada. Ao importar, o arquivo é conferido como dado de fora e vai para `%APPDATA%\ForzaPaddock\imported\`, separado das voltas do jogador (`ImportedLaps`). Essas voltas aparecem na análise 3D e viram a referência "Volta importada" da barra de delta e do radar (`LapTracker.SetImported`).
- **CI:** `app.yml` roda os testes e monta as duas versões (`ForzaPaddock.exe` e `ForzaPaddockColaborador.exe`) em `windows-latest` a cada mudança em `app/`.
- **Distribuição:** uma marca `app-v<versão>` faz o `app.yml` publicar uma release do GitHub com os dois `.exe`. A página `/app/` do site e a página dos colaboradores apontam para a release mais nova (`src/lib/site.ts`), e a versão mostrada vem de `app/Directory.Build.props` (`src/lib/app.ts`). A página `/app/` mostra vídeos curtos de gravações do jogo e da janela do app feitas pelo dono (`public/app/clips/`, mp4 com uma capa webp, iguais nos dois idiomas) e, para o resto do que acontece fora do jogo, recortes das imagens do `--preview` do app, em webp, uma pasta por idioma (`public/app/shots/<idioma>/`). A lista dos vídeos e os tamanhos das imagens ficam em `src/lib/app-shots.ts`. Os vídeos só carregam e tocam quando aparecem na tela. O [README do app](../app/README.md#imagens-da-página-do-app) diz de onde sai cada uma.

## 5. Agendamentos

| Job | Quando | O que faz |
|---|---|---|
| `sync.yml` | Pedido de hora em hora, no minuto 17 (fora do pico do minuto 0). **Na prática o GitHub começa só umas 3 execuções por dia:** de 2026-11-08 a 2026-12-03, 8 h entre elas em média, às vezes mais de 20 h | Sync de todas as fontes públicas e commit em `data/` quando algo muda (`.github/scripts/sync.sh`) |
| `sync.yml`: virada da playlist | De 48 h antes do fim da semana ao vivo até a **tabela oficial** do forza.net ter a semana nova (no máximo 7 dias depois do fim); uma semana provisória não encerra a vigia | A execução não termina depois do sync: lê a playlist do forza.net a cada 30 min (`watch`) e repete o sync completo a cada 2 h. Depois da virada, se a semana nova não saiu (`late`), cada leitura de 30 min também lê as reservas `forza-series` e `logikj-playlist` ([ADR-0027](adr/0027-reservas-da-playlist.md)). Perto do limite de 6 h de um job, ela mesma começa a próxima execução. A virada é às quintas, por volta de 14:30 UTC (`WEEKLY_RESET_UTC`, a confirmar). Regra em `playlistWatch` (`pipeline/normalize/playlist.ts`); `pnpm playlist:watch` responde `idle`, `watch` ou `late` |
| `ci.yml` | A cada PR e push na `main` | Lint, tipos, testes, `validate`, sync sobre fixtures e build |
| `app.yml` | A cada PR e push na `main` que muda `app/` ou `src/telemetry3d/`, e a cada marca `app-v*` | Testes do app e os dois `.exe` como artefato; com a marca, a release do GitHub ([ADR-0025](adr/0025-app-de-overlays-no-jogo.md)) |
| Deploy no Cloudflare (Workers Builds, ligado ao repositório) | A cada push na `main`, inclusive os commits de dados do sync | Build do Astro e publicação; o resultado aparece como a verificação "Workers Builds: forzapaddock" do commit. O `deploy.yml` com o limite de 1 deploy de dados a cada 2 h ([ADR-0012](adr/0012-hospedagem-cloudflare-pages.md)) ainda não existe ⏳ |
| Rotina semanal do Claude | Quinta-feira, depois que a nova season for detectada | Lê as sugestões por regras e abre um PR com o enriquecimento ([ADR-0008](adr/0008-curadoria-regras-e-ia.md)) |
| `health.yml` | Diário | Resume a saúde das fontes e alerta no Discord |

O limite de 1 deploy a cada 2 h existe porque o plano gratuito do Cloudflare Pages limita o número de builds por mês ([ADR-0012](adr/0012-hospedagem-cloudflare-pages.md)).

## 6. Observabilidade

- `data/generated/sources-status.json`: por fonte, última tentativa, último sucesso, número de linhas, status (`healthy` / `degraded` / `failing`) e erro.
- Página pública `/status` com esses dados (transparência para a comunidade e os tunadores).
- **Alertas no Discord** (webhook): fonte falhando por mais de 2 execuções, mudança de formato, queda brusca de linhas, carros não reconhecidos acima de um limite e PR da IA aberto.

## 7. Segurança

- Ler as fontes públicas não exige segredo.
- Segredos do GitHub Actions: `CLOUDFLARE_API_TOKEN`, `CLOUDFLARE_ACCOUNT_ID`, `DISCORD_WEBHOOK_URL`.
- A rotina do Claude roda na nuvem com acesso ao repositório para abrir PRs. Nenhuma chave de API fica no repositório.
- **Todo conteúdo vindo das fontes é texto não confiável:** é escapado na renderização, links só são aceitos com `http(s)` e nada é executado.

## 8. Riscos técnicos conhecidos

| Risco | Mitigação |
|---|---|
| QQ Docs muda o formato interno | Último dado bom + alerta; plano B com Playwright; módulo de meta degrada com aviso na página |
| Tunador reorganiza colunas ou abas | Validação de cabeçalho + fixtures + [RUNBOOK](RUNBOOK.md) |
| Erro de identificação de carro (tune no carro errado) | Fuzzy só com limiar alto e restrição por marca; o resto vai para revisão humana |
| Limite de builds do Cloudflare | Deploy limitado a 1 a cada 2 h para mudanças só de dados |
| GitHub desativa workflows agendados após 60 dias sem atividade (repositórios públicos) | Os commits do bot contam como atividade; `health.yml` alerta se o sync parar |
| GitHub atrasa ou pula execuções agendadas: o `sync` de hora em hora roda umas 3 vezes por dia | Na virada da playlist, a execução fica de vigia e começa a próxima sozinha (§5). As fontes de tunes seguem com cerca de 8 h de atraso médio. Resolveria um gatilho de fora do GitHub (ex.: um Cron Trigger do Cloudflare chamando o `workflow_dispatch`), mas ele exige um token do GitHub guardado no Cloudflare e um ADR |
| Crescimento do repositório com commits de dados | Dados gerados têm poucos MB e diffs pequenos; reavaliar armazenamento externo (ex.: R2) se o repositório passar de 1 GB |

## 9. Índice de decisões

Ver [docs/adr/README.md](adr/README.md).
