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
│  ├─ commands/                  # sync.ts, fixtures.ts, validate.ts, playlist-watch.ts, source-alerts.ts
│  ├─ fetchers/                  # index.ts (google-csv, google-xlsx, forza-net), qq-docs.ts e fhstats.ts
│  ├─ adapters/                  # um arquivo por fonte + types.ts (contrato) + index.ts (registro)
│  ├─ normalize/                 # fields.ts (classe, piso, pneus…), car-resolver.ts, tuners.ts
│  ├─ build/                     # dataset.ts (junta tudo), write.ts (gravação determinística), changelog.ts, playlist-backups.ts (semanas provisórias)
│  ├─ curate/                    # config.ts (schema do config.yaml), index.ts (notas, categorias, sugestões),
│  │                             # roles.ts (ranking do Forza Paddock, ADR-0017) e brain-afk.ts (ADR-0018)
│  ├─ telemetry/                 # pistas pela telemetria (ADR-0021): gravação UDP, leitura dos pacotes, medidas, reconhecimento da rota
│  ├─ tracks/                    # esboços de pista pelo mapa e traçados calculados (ADR-0023)
│  ├─ health/                    # alertas de fonte (§6): source-alerts.ts (regras e texto da issue) e github.ts (API de issues)
│  ├─ collab/                    # voltas de colaboradores: pnpm collab invite | invites | revoke | pull | delete (ADR-0021)
│  ├─ schema/                    # schemas zod: fonte única de verdade dos tipos
│  ├─ lib/                       # http, tabelas, markdown, texto, similaridade, JSON estável, protobuf, qq-sheet
│  ├─ testing.ts                 # roda os adaptadores sobre as fixtures (usado nos testes)
│  └─ __fixtures__/              # amostras reais das fontes (ver DATA_SOURCES.md)
├─ app/                          # app para Windows em C# (ADR-0025): Core (lógica), App (WinForms) e testes; ver app/README.md
├─ tools/sheet-writer/           # Apps Script que o app do dono usa para escrever na planilha do Forza Paddock (ADR-0033), com testes no vitest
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
   └─ scripts/sync.sh            # o sync agendado: passadas, commit, alertas de fonte (§6) e a vigia da virada da playlist (§5)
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
- **Espelhos das tabelas** (`build/mirrors.ts`, [ADR-0037](adr/0037-espelho-das-tabelas-das-fontes.md)): cada adaptador pode entregar as tabelas como o original as mostra (`AdapterOutput.mirror`, guardadas no snapshot como o resto); o build traduz (memória de tradução, com modelos `{nome}`), tira o opt-out, liga carros e tunadores e grava `mirrors/<fonte>.json`. A data da última leitura boa de cada fonte fica em `sources-status.json` (`lastReadOn`, um dia, para não gerar commits a cada sync).
- **Changelog de dados** (`build/changelog.ts`): antes de gravar, o sync compara o dataset novo com o que está em disco (tunes adicionados/removidos; meta adicionado/removido/subiu/caiu) e acrescenta as mudanças em `changelog/<AAAA-MM>.json`. Sem dados anteriores, não há base de comparação e nada é registrado.

## 4. Site

- **Astro** gera HTML estático; interatividade só onde precisa (filtros, busca, botão de copiar) via *islands* em Preact ([ADR-0003](adr/0003-astro-typescript.md)).
- **Rotas:** PT-BR na raiz (`/carros/...`), EN em `/en/...` ([ADR-0007](adr/0007-i18n.md)).
- **Páginas geradas por dado:** uma por carro, tunador, evento da playlist e evento-base, e um espelho por tabela de fonte (`/meta/<fonte>/`, com o submenu "Tabelas" na Meta).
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
- **Controle Xbox** ([ADR-0028](adr/0028-vibracao-do-controle-xbox.md), 2026-12-04; caminho do [ADR-0034](adr/0034-vibracao-xbox-pelo-relatorio-do-controle.md), 2026-12-12): os quatro motores (dois nos cabos, um em cada gatilho).
  - **Core:** as regras ficam em `ForzaPaddock.Core/Pad/XboxFeel.cs` (`LiveXbox`, a partir das regras do DualSense, com pulsos no lugar da frequência). Desde o [ADR-0035](adr/0035-ajustes-da-vibracao-xbox-pedidos-pelo-dono.md) (2026-12-12), cada efeito tem intensidade e frequência (ritmo). O ritmo de cada motor passa de um pacote para o outro, dentro do `LiveXbox`, e o tempo entra de fora. Saindo de frente e de traseira usam os limites do `SlipJudge` (`Telemetry/Slip.cs`), multiplicados pela sensibilidade da caixa, no ângulo de deriva dos pneus (não no escorregamento combinado, que inclui a patinagem e a travada) e sem a espera do aviso. O aviso de troca nos cabos é um tranco por ponto de troca; no gatilho, dura enquanto o velocímetro mandar trocar. A intensidade no começo dos escorregamentos fica no `FeelSetting` compartilhado (`strengthStart`), que o DualSense ignora e nunca grava. O relatório de vibração, a ligação pelo nome do aparelho, a ordem dos caminhos e o ritmo de reenvio (`XboxPacer`) ficam em `XboxReport.cs`. Tudo testado sem o controle.
  - **App:** o `XboxLab` recebe cada pacote pelo mesmo `TelemetryHub.PacketSink` do DualSense, com a sensibilidade da caixa de escorregamento (`BalanceSensitivity`, que a janela passa em `MainForm.ApplyBoxOptions`), e só deixa o pedido mais novo na `XboxPump`. A pump é a única linha que fala com o controle: acha os controles e escreve o relatório no aparelho que o XInput abre (`XboxDevices.cs`), reenviando a cada 1 ms (adaptador e cabo) ou 3 ms (Bluetooth) enquanto algo vibra, porque o jogo escreve por cima. Se o controle recusar, vai o HID comum; se nenhum aceitar, o XInput, só nos cabos. O Windows.Gaming.Input fica só para a lista de controles.
  - Um comando acerta os quatro motores, então o jogador desliga a vibração do jogo.
- **Leitura do controle para as caixas de controle** (pedido do dono, 2026-12-12): o app lê os botões, os gatilhos e os analógicos do controle do jogador. Só lê: nada é escrito no controle por aqui, não precisa de administrador e funciona com o jogo na frente.
  - **App:** o `PadReader` (`ForzaPaddock.App/Pad/PadReader.cs`, um só para o app) roda numa linha própria só enquanto alguém o usa (`Use`/`Release`). O DualSense é lido pelos relatórios de entrada do HID, num segundo aparelho aberto só para leitura (o Windows dá a cada um a sua cópia dos relatórios, então nada é tirado do jogo, do Steam ou do DSX); os outros controles, pelo XInput, cerca de 125 vezes por segundo. O DualSense ganha, porque o Steam Input e o DSX também o mostram como controle XInput; com outro controle de verdade ao lado, vale o que se mexeu por último. Sem controle, procura de novo a cada 2 s.
  - **Core:** a leitura dos relatórios e do XInput (`Pad/PadReports.cs`) e o que as caixas desenham (`Pad/PadInputs.cs`): o mesmo formato para o controle, para o que o jogo recebe e para o fantasma. Tudo testado com bytes montados, sem o controle.
  - **No quadro:** a `TelemetrySession` põe em `Frame.Pad` o que o jogo recebe, pelo Data Out; o `TelemetryHub.Snapshot` troca pelo controle quando a fonte da caixa é o controle (`TelemetryHub.PadSource`, posto pelo `MainForm.ApplyBoxOptions` a partir de `BoxOptions.PadSource`) e o leitor tem um.
  - **As caixas** (2026-12-12): `BoxKind.Pad` (dirigindo) e `BoxKind.GhostPad` (num evento, pelo `Delta.InEvent`, como a barra de delta), fora do preset padrão, cada uma no seu `Preset.Placement`. As opções ficam no `BoxOptions` (`padLook`, `ghostPadLook`, `padSource`, `padHighlight`, `padFace`, `padGlow`, `padBackground`, `ghostPadBackground`; o "Automático" se resolve em `ResolvePadLook`/`ResolveGhostPadLook` pela família do controle lido). O `BoxPainter.PadMinimal.cs` escolhe o visual e desenha o Minimalista; o DualSense e o Xbox ficam em `BoxPainter.PadLooks.cs`. Quem segura o leitor (`PadReaderHold`, em `Overlay/PadBoxes.cs`), pela mesma regra (`PadBoxes.ReadsController`: a fonte "controle" e o Controle, ou o do fantasma com os dois visuais no Automático, que tira o desenho da família lida): o `OverlayManager` (`PadWanted`), com o preset carregado e só enquanto a caixa pode ser desenhada (ao posicionar, ou com o jogo mandando dados e a caixa na tela, com o jogo na frente quando pedido, ou vista no OBS), mais 5 s depois (`PadLingerMs`), e a aba Overlays › Comandos (`Ui/CommandsPage.cs`), enquanto mostra o exemplo de um dos dois na tela. O exemplo da aba e o do modo de edição usam o `PadDemo` quando não há comandos ao vivo (`PadBoxes.Fill`). As opções da aba ficam em `Ui/BoxPanel.Pad.cs`. O `--preview-pads <pasta>` desenha os visuais sem abrir a janela.
  - **Os desenhos DualSense e Xbox** (`BoxPainter.PadLooks.cs`, 2026-12-12): controles desenhados com caminhos (curvas de Bézier), sem foto, logotipo nem nome de marca, nas unidades de um controle de 1000 de largura, cada um centrado na caixa na própria proporção. A parte parada (sombra, corpo, botões apagados, os trilhos dos arcos de pressão) fica numa imagem guardada por tamanho (`DrawKept`, como o Painel do velocímetro); o fantasma e o estado sem entrada (escurecido, com o aviso) também saem dessa imagem. A cada quadro só os gatilhos, os bumpers, os analógicos e o que está aceso são desenhados. As partes que acendem sem mudar de forma (botões, direcional, touchpad, bumpers) têm o brilho desenhado uma vez por tamanho, cor e estilo de brilho, e copiado enquanto apertadas. No `--preview-pads`, a 480 × 270: de 0,5 a 1,4 ms por quadro (parado até tudo apertado), no PC de desenvolvimento.
- **Três versões, um código:** `-p:Edition=Collaborator` faz o `ForzaPaddockColaborador.exe`, que tem a mais a pasta `Collab/`: o código de convite e o envio de uma volta escolhida para o `worker/`. A versão pública não compila essa pasta. `-p:Edition=Owner` faz o `ForzaPaddockDono.exe`, só para o PC do dono e nunca publicado: a de colaborador mais a pasta `Sheet/`, o modo que preenche a planilha do Forza Paddock pela tela de tunes ([ADR-0033](adr/0033-preencher-a-planilha-pelo-app.md)). As regras de leitura da tela de detalhes ficam no núcleo (`ForzaPaddock.Core/Sheet/`), cobertas pelos testes; quem escreve na planilha é um Apps Script colado nela (`tools/sheet-writer/`), com os próprios testes no `vitest`.
- **Idioma:** Automático (o do Windows), Português ou English, escolhido em Ajustes e aplicado quando o app abre.
- **Tela do jogo:** nos menus, o app lê a tela com o OCR do Windows, só na memória, e reconhece a lista de carros e a tela de tunes. A caixa de tunes usa o `/data/browse.json` do site, baixado quando o app abre e guardado para usar sem internet.
- **Próximas corridas** ([ADR-0030](adr/0030-overlay-de-proximas-corridas.md), 2026-12-04): cada tela lida pelo `ScreenWatcher` passa também pelo `RacesWatch`. O `RaceReader` (`ForzaPaddock.Core/Races`) reconhece a inscrição e a tela antes da largada pelas frações, pelos km, pelos nomes das rotas e pela posição das linhas, sem as palavras do jogo; o `RouteNames` compara os nomes com o `routes.json`. O `ChampionshipTracker` guarda o campeonato e usa os pacotes do Data Out para a chegada de cada corrida. Ele guarda à parte a última inscrição lida, para a tela antes da largada pegar as rotas dela quando o campeonato da caixa não bate (2026-12-09). Cada decisão vai, em uma linha só com ids de rota e números, para o `RacesLog` (`diagnostics/races-<data>.txt`), e uma tela de campeonato lida pela metade faz o `ScreenWatcher` ler de novo mais rápido. Em segundo plano, o `RacesWatch` monta o `RacesBoard`: o desenho de cada rota, o melhor do jogador e o `CarPick`, que soma os melhores tempos de cada carro nas voltas guardadas. O botão "Só fora do meta" é a única área clicável de uma caixa sobre o jogo (`OverlayWindow.HotArea`).
- **HUD completa** (2026-12-10, [ADR-0025](adr/0025-app-de-overlays-no-jogo.md)): quatro caixas (voltas, tempos, posição e bússola) fazem o papel de partes da HUD do jogo. A lista dos outros carros com as posições e as diferenças ("Time Splits" no jogo) e os outros carros no minimapa ficam com o jogo: o Data Out manda só o carro do jogador e a posição dele.
  - **Core:** o `HudTracker` (`ForzaPaddock.Core/Hud`) recebe cada pacote na `TelemetrySession.Update`, depois do `LapTracker`, com o `DeltaState` dele. Ele guarda as voltas terminadas do evento, onde cada volta começou (DistanceTraveled), o comprimento da volta medido no evento e a posição. A `Snapshot` pede a ele o `HudReading`, que vai no `Frame.Hud`, e o `BoxRules` decide pela leitura: Voltas e Tempos pelo `Hud.InEvent`, Posição também pelo `Hud.Position`.
  - **Na linha:** o jogo manda ali um pacote com o carro e sem o relógio da volta, e o `DeltaState` fica sem evento nele. Até `HudTracker.HoldMs` (300 ms) depois do último pacote com o relógio, no mesmo evento, com o mesmo carro e sem o relógio da corrida voltar, o `Read` devolve uma cópia da última leitura com o relógio (`HudReading.Clone`), só com o rumo novo. Por isso o `BoxRules` usa o `Hud.InEvent` nas três caixas, e não o `Delta.InEvent`, que a barra de delta e o radar continuam usando.
  - **Circuito ou sprint:** vale o que o campeonato diz (`HudRace.Circuit`), corrigido pelo próprio jogo nos dois sentidos: voltas contadas, ou o relógio da volta mais de `ClockSplit` (0,5 s) atrás do da corrida, é circuito; mais de `MinLapUnits` (100) depois da linha, sem voltas contadas e com os dois relógios a menos de `SameClock` (0,05 s), é sprint. A segunda regra não vale para a corrida inventada (`HudRace.LapUnits`), que não tem grid atrás da linha. Sem campeonato nem esses sinais, decide uma volta ou um sprint inteiro guardado desta rota (`WholeRoute`).
  - **Do `LapTracker`:** o `DeltaState` passou a levar o rewind da volta atual e da última (`LapRewound`, `LastRewound`) e uma volta ou um sprint inteiro desta rota (`WholeRoute`, com `RouteLength` e `RouteMetres`), para o progresso e quanto falta.
  - **De fora do Data Out:** o jogo não manda quantas voltas a corrida tem. Só com a caixa de corridas no layout (item 7 do [ADR-0030](adr/0030-overlay-de-proximas-corridas.md): a tela só é lida com ela), o `OverlayManager` liga o `RacesWatch` (os pacotes para o `ChampionshipTracker`, a leitura da tela com o carro parado e o `RacesLog`) e passa a corrida "agora" do campeonato (`HudRaceOf`) como `HudRace` (total de voltas e se é circuito) para o `TelemetryHub` e dali para a `TelemetrySession.HudRace`. Sem a caixa, a `HudRace` é nula e a contagem fica "2/–"; por isso o `Preset.Hud` traz a caixa de corridas. O `HudRaceOf` toma a corrida "agora" quando uma corrida começa (o relógio da volta correndo com o da corrida abaixo de `LapTracker.RestartClock`) ou quando não tem uma, e a segura até a próxima largada: o campeonato passa para a corrida seguinte um pouco antes da chegada, e pode passar também depois de 20 s de pausa pelos menus (`ChampionshipTracker.StoppedEnds`). O alvo da caixa de tempos (`BoxOptions.TimesTarget`) vai para a `TelemetrySession.HudTarget` no `ApplyBoxOptions`. O "Testar sem o jogo" usa a própria `HudRace` (3 voltas, em metros).
  - **App:** os desenhos ficam em `Overlay/BoxPainter.{Hud,Laps,Times,Position,Compass}.cs`, e a aba Overlays › HUD (`Ui/HudPage.cs`) reúne as quatro e cria o preset `Preset.Hud` (com um nome que nenhum preset nem arquivo de preset tem, `PresetStore.FileTaken`). Ligada num preset do jogador, cada caixa vai para o lugar do `Preset.Placement`, longe das caixas do preset padrão e do radar, e não para o do `Preset.Hud`.
- **Dinâmica do carro** (2026-12-11, [ADR-0025](adr/0025-app-de-overlays-no-jogo.md)): três caixas, o ângulo de drift, a força G e a suspensão, pedidas pelo dono.
  - **Core:** em `ForzaPaddock.Core/Dynamics`, o `DriftTracker`, o `GForceTracker` e o `SuspensionTracker` recebem cada pacote na `TelemetrySession.Update`, e a `Snapshot` põe as leituras deles no `Frame.Drift`, no `Frame.GForce` e no `Frame.Suspension`. O `BoxRules` mostra o drift durante um drift (`DriftReading.Recently`) ou sempre (`DriftShow.Always`), e as outras duas dirigindo. As opções que mudam a leitura (o ângulo mínimo, quando o drift aparece e a suavização da força G) vão para a sessão por `BoxOptions.ApplyDynamicsTo`.
  - **Pacote:** o `Packet` lê também o `SuspensionTravelMeters` (bytes 196–211 do formato Dash), de onde sai o curso de cada roda em milímetros.
  - **Recordes da força G:** o `GForceTracker` guarda, por carro, o máximo segurado em 36 direções, os picos e o tempo dirigido (`GForceRecords`), pelo `IGForceStore`. No app, o `FileGForceStore` (`Storage.cs`) grava `%APPDATA%\ForzaPaddock\gforce.json` a cada 30 s, ao trocar de carro e ao fechar (`TelemetryHub.Dispose`); no `--preview`, não grava.
  - **App:** os desenhos ficam em `Overlay/BoxPainter.{Drift,GForce,Suspension}.cs`. A força G desenha a própria placa redonda, antes do `BoxBackground`, na cor e na opacidade do fundo da caixa, e guarda a parte parada (`DrawKept`). A aba Overlays › Dinâmica (`Ui/DynamicsPage.cs`) reúne as três e o botão que zera os recordes do carro nomeado na pergunta (`TelemetryHub.ResetGForceCar(car)`). No modo de edição e no exemplo da aba, o drift aparece sempre, com o ângulo mínimo das opções (`OverlayManager.ShownAlways`). O carro do "Testar sem o jogo" (`SyntheticDrive.DemoCar`) aprende recordes só na memória: o `GForceTracker` nunca o grava nem o importa.
- **Novidades:** o Início do app mostra o `/data/news.json`, o mesmo resumo das listas de referência da página inicial do site (`src/lib/news.ts`, gerado no build do site).
- **Apoio (2026-12-12):** a parte "Apoie o projeto" do app (`Ui/CreatorPage.cs`, aberta também pelo coração no alto da janela) abre no navegador os mesmos links de doação do site. Eles ficam em `Creator.cs`, uma cópia dos `DONATE_LINKS` de `src/lib/site.ts`: ao mudar um, mude o outro. O app não manda nada; só abre a página.
- **Versão nova:** ao abrir e a cada 6 horas, o app baixa o `/data/app.json` (`src/pages/data/app.json.ts`, com a versão de `app/Directory.Build.props`) e, se houver uma versão mais nova, avisa no Início e no rodapé. Ele não se atualiza sozinho: o jogador baixa o arquivo novo.
- **Save do jogo:** só leitura dos cabeçalhos dos tunes baixados (nome e criador por número de carro). O app aprende a ligar o número do carro ao carro do site, guardando de onde veio cada ligação (o jogador pode corrigi-la na aba Carro), e guarda as notas do jogador no `%APPDATA%\ForzaPaddock`. Desde 2026-12-12 a principal fonte é o carro escolhido numa lista de carros: a leitura da tela acompanha o cartão marcado (só uma faixa da tela em volta dele) e, quando o Data Out manda um número novo logo depois, liga os dois (`Core/Garage/CarChoice.cs`), nunca ao carro do número de antes. Com a barra de cima concordando é uma prova; só com o cartão é um palpite (`CarLinkSource.Card`), porque a olhada é a cada 0,4 s. As voltas do próprio jogador (só os nomes dos arquivos, com número e classe) desmentem palpites de carro em classe impossível na maioria das voltas (`Core/Garage/LinkCheck.cs`), usando a classe de fábrica que o `browse.json` já traz. Cada decisão vai para `diagnostics\cars-<data>.txt`, só com ids e números.
- **Análise 3D:** a página de `src/telemetry3d/` roda dentro do app, no WebView2. O build do app roda `pnpm app:viewer`, e o script gerado vai dentro do `.exe`, junto com as DLLs do WebView2. A página pede ao app a lista de voltas e cada arquivo por mensagens, e nada vem da internet.
  - **Dentro da janela, desde 2026-12-03:** fica na aba LABS › Análise 3D.
  - **O que o app manda à página:** as cores da aparência e as escolhas da página, que o app guarda em `AnalysisPrefs` nos ajustes.
  - **Nome das pistas:** `pnpm app:routes` gera `app/src/ForzaPaddock.App/Data/routes.json` (os formatos das rotas, [ADR-0021](adr/0021-pistas-pela-telemetria.md): das imagens do labsgg, dos traçados medidos e das linhas de `data/manual/route-lines/`), que vai dentro do `.exe`. O `RouteMatcher` compara cada volta com esses formatos, e o resultado fica guardado em `%LOCALAPPDATA%\ForzaPaddock\lap-routes.json`, junto com uma assinatura dos formatos: quando uma versão nova do app traz outras rotas (como o Edo Circuit, em 2026-12-04), as voltas são comparadas de novo.
  - **Minimapa e setores (2026-12-04, [ADR-0029](adr/0029-fantasma-minimapa-e-setores.md)):** o `LapTracker` corta cada rota em três setores iguais do DistanceTraveled e julga cada um quando o carro sai dele (`Telemetry/Sectors.cs`), só na memória, por carro e rota. O `DeltaState` leva os setores, uma volta da rota para o desenho do mapa e, numa rota nova, o caminho feito até agora. O `MinimapReading` (`Delta/Minimap.cs`) junta isso para a caixa, que o `BoxPainter.Minimap.cs` desenha.
  - **O fantasma nos velocímetros e pedais (2026-12-04, ADR-0029, etapa 2):** cada `LapSample` leva também velocidade, giro, marcha, pedais, potência e turbo. A cada pacote, a `TelemetrySession` pega a referência do radar (`GhostKind`, que o `OverlayManager` mantém) e pergunta a ela o que fez no mesmo lugar (`GhostMarks.At` → `LapReference.GhostAt`). O resultado vai no `SpeedoReading.Ghost` e nos pedais do `InputTrace` (`GhostThrottle`, `GhostBrake`; NaN sem fantasma), e o `SpeedoPainter` e o `BoxPainter` desenham em roxo. As melhores voltas de antes ganham esses valores da gravação da mesma volta (`FillingReferenceStore`, em volta do `FileReferenceStore`).
  - **O fantasma na caixa de controle (2026-12-12):** cada `LapSample` leva também o volante, a embreagem e o freio de mão. O volante é anulável (fora do arquivo nos pontos de antes, para separar "não gravado" de "reto"); a embreagem e o freio de mão só são escritos quando não são 0. O `GhostAt` dá esses três com `HasInputs`, e a `TelemetrySession` faz do mesmo fantasma das marcas o `Frame.GhostPad` (`PadInputs.FromGhost`, com um `GearFlash` só dele). As voltas importadas os tiram das colunas `steer`, `clutch` e `handbrake` da volta gravada (`SharedLap.Reference`), e o `FillingReferenceStore` completa as melhores voltas de antes da mesma forma. O arquivo da volta gravada (`RecordedLap`, o que os colaboradores enviam) não mudou.
  - **Fantasmas escolhidos por pista (2026-12-04, ADR-0029, etapa 3):** a lista fica nas configurações (`GhostPick`: o arquivo da volta e a pista, pela regra de `LapLibrary.SameTrack`). O `MainForm` lê as voltas escolhidas em segundo plano, faz de cada uma uma `LapReference` (`SharedLap.Reference`) e passa ao `LapTracker` (`SetChosen`). A cada pacote, o tracker põe em `DeltaState.Chosen` as que estão no caminho do carro, na ordem escolhida. `Ghosts.Of` decide quais aparecem (as escolhidas, ou a referência do radar, ou as duas) e `Ghosts.First` dá o fantasma dos velocímetros, dos pedais e do radar "De perto".
  - **Voltas de outros jogadores (2026-12-04):** o jogador exporta uma volta num arquivo `.fplap` (`SharedLap` no Core: a volta gravada e um nome opcional) e passa para quem quiser; o app não envia nada. Ao importar, o arquivo é conferido como dado de fora e vai para `%APPDATA%\ForzaPaddock\imported\`, separado das voltas do jogador (`ImportedLaps`). Essas voltas aparecem na análise 3D e viram a referência "Volta importada" da barra de delta e do radar (`LapTracker.SetImported`).
- **CI:** `app.yml` roda os testes e monta as duas versões (`ForzaPaddock.exe` e `ForzaPaddockColaborador.exe`) em `windows-latest` a cada mudança em `app/`.
- **Distribuição:** uma marca `app-v<versão>` faz o `app.yml` publicar uma release do GitHub com os dois `.exe`. A página `/app/` do site e a página dos colaboradores apontam para a release mais nova (`src/lib/site.ts`), e a versão mostrada vem de `app/Directory.Build.props` (`src/lib/app.ts`). A página `/app/` mostra vídeos curtos de gravações do jogo e da janela do app feitas pelo dono (`public/app/clips/`, mp4 com uma capa webp, iguais nos dois idiomas) e, para o resto do que acontece fora do jogo, recortes das imagens do `--preview` do app, em webp, uma pasta por idioma (`public/app/shots/<idioma>/`). A lista dos vídeos e os tamanhos das imagens ficam em `src/lib/app-shots.ts`. Os vídeos só carregam e tocam quando aparecem na tela. O [README do app](../app/README.md#imagens-da-página-do-app) diz de onde sai cada uma.

## 5. Agendamentos

| Job | Quando | O que faz |
|---|---|---|
| `sync.yml` | Pedido de hora em hora, no minuto 17 (fora do pico do minuto 0). **Na prática o GitHub começa só umas 3 execuções por dia:** de 2026-11-08 a 2026-12-03, 8 h entre elas em média, às vezes mais de 20 h | Sync de todas as fontes públicas e commit em `data/` quando algo muda (`.github/scripts/sync.sh`). Depois de cada passada, abre, atualiza ou fecha as issues de alerta das fontes (§6) |
| `sync.yml`: virada da playlist | De 48 h antes do fim da semana ao vivo até a **tabela oficial** do forza.net ter a semana nova (no máximo 7 dias depois do fim); uma semana provisória não encerra a vigia | A execução não termina depois do sync: lê a playlist do forza.net a cada 30 min (`watch`) e repete o sync completo a cada 2 h. Depois da virada, se a semana nova não saiu (`late`), cada leitura de 30 min também lê as reservas `forza-series` e `logikj-playlist` ([ADR-0027](adr/0027-reservas-da-playlist.md)). Perto do limite de 6 h de um job, ela mesma começa a próxima execução. A virada é às quintas, por volta de 14:30 UTC (`WEEKLY_RESET_UTC`, a confirmar). Todo sync grava como `current` a semana ao vivo naquele momento (`withLiveSeason`), então o primeiro sync de hora em hora depois da virada já muda os dados e publica o site na semana nova, mesmo com o forza.net atrasado. Regra em `playlistWatch` (`pipeline/normalize/playlist.ts`); `pnpm playlist:watch` responde `idle`, `watch` ou `late` |
| `ci.yml` | A cada PR e push na `main` | Lint, tipos, testes, `validate`, sync sobre fixtures e build |
| `app.yml` | A cada PR e push na `main` que muda `app/` ou `src/telemetry3d/`, e a cada marca `app-v*` | Testes do app e os dois `.exe` como artefato; com a marca, a release do GitHub ([ADR-0025](adr/0025-app-de-overlays-no-jogo.md)) |
| Deploy no Cloudflare (Workers Builds, ligado ao repositório) | A cada push na `main`, inclusive os commits de dados do sync | Build do Astro e publicação; o resultado aparece como a verificação "Workers Builds: forzapaddock" do commit. O `deploy.yml` com o limite de 1 deploy de dados a cada 2 h ([ADR-0012](adr/0012-hospedagem-cloudflare-pages.md)) ainda não existe ⏳ |
| Rotina semanal do Claude | Quinta-feira, depois que a nova season for detectada | Lê as sugestões por regras e abre um PR com o enriquecimento ([ADR-0008](adr/0008-curadoria-regras-e-ia.md)) |
| `health.yml` ⏳ (ainda não existe) | Diário | Avisar se o próprio sync parar de rodar e se a rotina semanal do Claude falhar. Os alertas de fonte com problema já saem do `sync.yml` (§6) |

O limite de 1 deploy a cada 2 h existe porque o plano gratuito do Cloudflare Pages limita o número de builds por mês ([ADR-0012](adr/0012-hospedagem-cloudflare-pages.md)).

## 6. Observabilidade

- `data/generated/sources-status.json`: por fonte, status (`healthy` / `degraded` / `failing`), número de linhas, se o site está com o último dado bom, erro, a última mudança (`lastChangedAt`), o dia da última leitura boa (`lastReadOn`) e, enquanto a fonte está com problema, desde quando (`unhealthySince`: o primeiro sync que a viu `degraded` ou `failing`; some quando ela volta a `healthy`). Esses campos só mudam junto com o status, então não geram commits a mais.
- Página pública `/status` com esses dados (transparência para a comunidade e os tunadores).
- **Alertas de fonte (issues do GitHub, desde 2026-12-15):** depois de cada passada do sync agendado na `main`, `pnpm source-alerts` (`pipeline/health/`) compara o `sources-status.json` com as issues abertas do rótulo `alerta de fonte`:
  - uma fonte `degraded` ou `failing` há mais de 24 h ([PRODUCT §9](PRODUCT.md#9-métricas-de-sucesso-indicativas)) ganha uma issue, atribuída ao dono do repositório; o GitHub avisa por e-mail e pelo app;
  - enquanto o problema dura, a mesma issue é editada quando o texto muda (outro status ou outro erro), o que não gera aviso novo. O texto não tem hora de conferência, então nada muda enquanto o problema é o mesmo;
  - quando a fonte volta a `healthy`, ou sai do sync (desligada em `sources.yaml`), o sync comenta e fecha a issue, e o comentário avisa o dono;
  - cada issue leva o id da fonte num comentário HTML escondido (`<!-- fh-hub:source-alert:<id> -->`), que é como o sync a reconhece. O erro vai dentro de um bloco de código, porque é texto da fonte (títulos de coluna) e não pode virar menção nem link;
  - a issue é em PT-BR, porque é para o dono;
  - **por que issues e não Discord:** custo zero e nenhum segredo novo (usa o token do próprio workflow, com `issues: write`), e o aviso chega ao celular do dono pelo app do GitHub;
  - **limites:** o sync roda umas 3 vezes por dia (§5), então a issue abre no primeiro sync depois das 24 h (entre 24 h e cerca de 1,5 dia). Se o sync parar de rodar, os alertas param junto (é o papel do `health.yml` ⏳). Uma falha ao falar com o GitHub deixa a execução vermelha, e o GitHub avisa o dono da falha.
- ⏳ **Outros alertas planejados:** carros não reconhecidos acima de um limite, PR da IA aberto e sync parado. O plano era um webhook do Discord; sugestão: usar o mesmo caminho das issues, sem segredo novo. A mudança de formato e a queda brusca de linhas já viram alerta de fonte (as duas deixam a fonte `degraded`).

## 7. Segurança

- Ler as fontes públicas não exige segredo.
- Segredos do GitHub Actions: `CLOUDFLARE_API_TOKEN`, `CLOUDFLARE_ACCOUNT_ID` e, se os alertas forem para o Discord, `DISCORD_WEBHOOK_URL` ⏳. Os alertas de fonte usam o token do próprio workflow (`GITHUB_TOKEN`), sem segredo.
- A rotina do Claude roda na nuvem com acesso ao repositório para abrir PRs. Nenhuma chave de API fica no repositório.
- **Todo conteúdo vindo das fontes é texto não confiável:** é escapado na renderização, links só são aceitos com `http(s)` e nada é executado.

## 8. Riscos técnicos conhecidos

| Risco | Mitigação |
|---|---|
| QQ Docs muda o formato interno | Último dado bom + alerta; plano B com Playwright; módulo de meta degrada com aviso na página |
| Tunador reorganiza colunas ou abas | Validação de cabeçalho + fixtures + [RUNBOOK](RUNBOOK.md) |
| Erro de identificação de carro (tune no carro errado) | Fuzzy só com limiar alto e restrição por marca; o resto vai para revisão humana |
| Limite de builds do Cloudflare | Deploy limitado a 1 a cada 2 h para mudanças só de dados |
| GitHub desativa workflows agendados após 60 dias sem atividade (repositórios públicos) | Os commits do bot contam como atividade; `health.yml` ⏳ alerta se o sync parar |
| GitHub atrasa ou pula execuções agendadas: o `sync` de hora em hora roda umas 3 vezes por dia | Na virada da playlist, a execução fica de vigia e começa a próxima sozinha (§5). As fontes de tunes seguem com cerca de 8 h de atraso médio. Resolveria um gatilho de fora do GitHub (ex.: um Cron Trigger do Cloudflare chamando o `workflow_dispatch`), mas ele exige um token do GitHub guardado no Cloudflare e um ADR |
| Crescimento do repositório com commits de dados | Dados gerados têm poucos MB e diffs pequenos; reavaliar armazenamento externo (ex.: R2) se o repositório passar de 1 GB |

## 9. Índice de decisões

Ver [docs/adr/README.md](adr/README.md).
