# Modelo de dados

> **Status:** rascunho v0.1 · **Atualizado em:** 2026-11-08
> A **fonte da verdade** dos tipos serão os schemas zod em `pipeline/schema/`. Este documento os descreve em linguagem humana; quando o código existir, os dois devem mudar no mesmo PR.

## 1. Convenções

| Item | Regra |
|---|---|
| IDs | Slugs estáveis em minúsculas (`a-z0-9-`). Nunca reaproveitados. Detalhes em [ADR-0006](adr/0006-identidade-canonica.md) |
| Datas | ISO 8601 em UTC (`2026-11-08T14:30:00Z`) |
| Textos traduzíveis | Objeto `{ "pt-BR": "...", "en": "..." }`. Dados do jogo (nomes de carros, eventos, tunes) **não** são traduzidos |
| Share code | Armazenado como string de 9 dígitos sem espaços (`773309331`); exibido como `773 309 331` |
| Arquivos gerados | Cada JSON gerado começa com `{ "schemaVersion": N, "generatedAt": "...", ... }` |
| Valores desconhecidos | Um valor de enum não reconhecido vira `other`, e o valor original fica em `raw` com um alerta. Nunca é descartado em silêncio |

## 2. Enumerações

| Enum | Valores | Observação |
|---|---|---|
| `CarClass` | `D` (≤400), `C` (≤500), `B` (≤600), `A` (≤700), `S1` (≤800), `S2` (≤900), `R` (≤998), `X` (999) | Limite máximo de PI de cada classe |
| `Surface` | `road`, `dirt`, `cross-country` | Equivalências nas fontes: Dirt = Rally; Cross Country = Offroad = Dirt/CC |
| `Discipline` | `circuit`, `sprint`, `street`, `touge`, `drag`, `drift`, `speed-trap`, `speed-zone`, `danger-sign`, `trailblazer`, `time-attack`, `other` | Modalidade do evento, separada do piso |
| `Drivetrain` | `FWD`, `RWD`, `AWD` | |
| `TireCompound` | `stock`, `street`, `sport`, `semi-slick`, `slick`, `super-slick`, `rally`, `offroad`, `drift`, `drag`, `other` | Lista a confirmar com o jogo; valores vistos: Stock, Street, Semi-Slicks, Slicks, Super Slicks, Rally, Offroad, Drift |
| `BuildTag` | `purist`, `stock-look`, `full-aero`, `powerbuild`, `engine-swap`, `drivetrain-swap` | Vários por tune |
| `Tier` | `meta-plus`, `meta`, `t0.5`, `t1`, `t1.5`, `t2`, `t3` | Escala de Noa Miyako; cada valor tem um `rank` numérico para ordenação |
| `PlatformTier` | `meta-plus`, `meta`, `off-meta`, `niche`, `other` | Tier do Forza Paddock, o ranking principal do site ([ADR-0017](adr/0017-ranking-proprio-e-alternativas.md)) |
| `ListLevel` | `meta-plus`, `meta`, `strong`, `offmeta`, `pick` | Nível de um carro numa lista da comunidade (fhstats, LogikJ; `pick` = Attax Johnson, sem tier) |
| `TuneStyle` | `allround`, `power`, `handling` | Estilo da build citado por uma lista |
| `Difficulty` | `easy`, `normal`, `slightly-hard`, `hard`, `very-hard` | Rótulos em chinês mapeados em `data/manual/zh-labels.yaml` |
| `Category` | `meta`, `off-meta`, `purist`, `meme` | Categorias de curadoria ([CURATION.md](CURATION.md)) |
| `SourceKind` | `google-sheet`, `google-xlsx`, `qq-doc`, `forza-official`, `manual` | |
| `Permission` | `granted`, `public`, `pending`, `denied`, `not-required` | [ADR-0016](adr/0016-fontes-publicas-com-opcao-de-saida.md) |
| `SourceHealth` | `healthy`, `degraded`, `failing` | |

## 3. Entidades

```mermaid
erDiagram
  CAR ||--o{ TUNE : "tem"
  TUNER ||--o{ TUNE : "cria"
  TUNE ||--|{ OBSERVATION : "visto em"
  SOURCE ||--o{ OBSERVATION : "fornece"
  CAR ||--o{ META_RANKING : "classificado em"
  CAR ||--o{ LAP_TIME : "cronometrado em"
  PLAYLIST_SEASON ||--|{ PLAYLIST_EVENT : "contém"
  PLAYLIST_EVENT ||--o{ SUGGESTION : "recebe"
  TUNE ||--o{ SUGGESTION : "sugerido em"
  BASE_EVENT ||--o{ SUGGESTION : "recebe"
```

### Car (lista mestre)
```ts
{
  id: string                 // "1991-mazda-55-mazda-787b"
  year: number
  make: string               // "Mazda"
  model: string              // "#55 Mazda 787B"
  displayName: string        // "1991 Mazda #55 Mazda 787B"
  carTypes: string[]         // ["Classic Racers"]: categoria do jogo (pode ter mais de uma)
  country?: string
  stock?: { class: CarClass; pi: number }   // classe e PI de fábrica (ex.: "100 D")
  rarity?: Rarity            // Forza Wiki
  drivetrain?: Drivetrain    // tração de fábrica, Forza Wiki (provas "Total FWD")
  image?: string             // foto: miniatura da Forza Wiki (ADR-0013)
  acquisition?: { raw: string /* "Autoshow, Wheelspin" */; methods: string[] /* slugs: "autoshow", "wheelspin", "autoshow-dlc"… */ }
  addOns?: string            // pacote/DLC
  sourceIds: string[]        // ids das fontes de catálogo que listam o carro
}
```

### Tuner
```ts
{
  id: string                 // "k1z-gray"
  displayName: string        // "K1Z Gray"
  team?: string              // "K1Z"
  aliases: string[]          // variações vistas nas fontes
  links?: { xbox?: string; discord?: string; youtube?: string; sheet?: string }
}
```

### Source
```ts
{
  id: string                 // "gbr-ozzy"
  name: string
  kind: SourceKind
  url: string
  ownerTunerId?: string
  tabs: { id: string; gid?: string; role: "tunes"|"catalog"|"meta"|"laptimes"|"custom-event"|"playlist" }[]
  adapter: string            // nome do arquivo em pipeline/adapters/
  permission: Permission
  active: boolean
  weight: number             // peso de confiança da fonte na curadoria (0–1)
}
```

### Tune
```ts
{
  id: string                 // "sc-773309331" ou "nc-<hash>"
  shareCode?: string         // "773309331"
  carId: string
  tunerId: string
  name: string               // nome dado pelo tunador
  nameI18n?: Localized       // o nome traduzido, quando escrito em chinês (ADR-0014)
  class: CarClass
  pi?: number
  surface: Surface
  discipline?: Discipline
  drivetrain?: Drivetrain
  tires?: TireCompound
  engine?: string            // "4.7L V8"
  buildTags: BuildTag[]
  notes?: string
  createdAt?: string         // quando a fonte informa
  observations: Observation[]
  score?: Score              // calculado na curadoria
  categories: Category[]     // calculado na curadoria
  fromMeta?: boolean         // só existe como indicação da tabela de meta (sem código: buscar o gamertag)
  difficulty?: Difficulty    // colunas da tabela de meta, só na tune do tunador indicado
  brainAfk?: "auto" | "curator" // "Cérebro desligado" (ADR-0018): forte e fácil demais; automático ou por data/manual/brain-afk.yaml
  role?: "allround" | "power" | "handling"
  metaNotes?: string         // observação da tabela, no original (muitas vezes em chinês)
  metaNotesI18n?: Localized  // a observação traduzida, sem os tempos (que estão em lapRefs)
  lapRefs?: LapRef[]         // tempos citados na observação
}
```

### Localized
```ts
{ "pt-br": string; en: string }   // texto nas duas línguas do site; "" = nada a mostrar
```

### LapRef
```ts
{ track: string /* "Shirakawa" */; time: string /* "1:04.3" */; worldRecord?: boolean }
```

### Observation (proveniência)
```ts
{
  sourceId: string
  tab: string
  row: number
  raw: Record<string, string>  // valores originais da linha (para auditoria)
  firstSeenAt: string
  lastSeenAt: string
}
```

### MetaRanking
```ts
{ sourceId: string; tab: string; row: number; class: CarClass; surface: Surface; carId: string; tier: Tier;
  rank: number; drivetrain?: Drivetrain; difficulty?: Difficulty; tires?: TireCompound;
  role?: "allround" | "power" | "handling"; tunerIds: string[] /* tunadores recomendados */;
  shareCode?: string; notes?: string; lapRefs?: LapRef[] /* tempos citados nas notas */;
  notesI18n?: Localized /* notas traduzidas; ausente enquanto não houver tradução */ }
```

### RivalsPick
```ts
{ sourceId: string; track: string; surface: Surface; class: CarClass; choice: 1 | 2; carId: string }  // 1º/2º carro mais usado no topo do ranking de Rivais
```

### ListEntry (listas da comunidade)
```ts
{ sourceId: string; carId: string; class: CarClass; surface: Surface; level: ListLevel;
  label: string /* como a fonte escreve: "Meta", "Pure Handling"… */; style?: TuneStyle;
  extreme?: boolean /* build de handling ou velocidade pura */; online?: boolean; tunerIds: string[];
  date?: string /* AAAA-MM-DD, quando a fonte data a entrada */ }
```

### RivalsStat (estatísticas de Rivais, fhstats)
```ts
{ sourceId: string; carId: string; class: CarClass; surface: Surface; top10: number; top50: number; wins: number }
```

### CarRole (ranking do Forza Paddock, [ADR-0017](adr/0017-ranking-proprio-e-alternativas.md))
```ts
{ carId: string; class: CarClass; surface: Surface;
  role: "meta" | "alternative" | "niche" | "other"; tier: PlatformTier; rank: number /* dentro do papel */;
  sources: number; evidence: { sourceId: string; label: string }[];
  rivalsTop10?: number; rivalsWins?: number; rivalsPicks?: number;
  firstSeen?: string /* quando o site viu o carro pela primeira vez; mantido entre sincronizações */;
  since?: string; updated?: string /* datas citadas pelas fontes */; wellKnown?: boolean /* manjado */;
  tags?: ("recent" | "sleeper" | "featured" | "rivals")[]; note?: Localized /* comentário da plataforma */ }
```

### Arquivos manuais do ranking
```ts
FeaturedPick  { carId; class; surface; date; note?: Localized }        // data/manual/featured-picks.yaml
TierOverride  { carId; class; surface; tier: PlatformTier; note?: Localized }  // data/manual/tier-overrides.yaml
BrainAfkRule  { carId; class?; surface?; tuner?: string; brainAfk: boolean }   // data/manual/brain-afk.yaml
```

### LapTime
```ts
{ sourceId: string; track: string; class: CarClass; carId: string; timeMs: number; driver: string;
  tunerId?: string; tuneName?: string; tierLabel?: string; build?: string; difficulty?: Difficulty;
  tires?: TireCompound; drivetrain?: Drivetrain; engine?: string; aero?: string; notes?: string }
```

### PlaylistSeason e PlaylistEvent
```ts
PlaylistSeason { id: string /* "s07-summer" */; series: number; seriesName: string /* "City Life" */;
                 season: "spring"|"summer"|"autumn"|"winter"; startsOn?: string; endsOn?: string;
                 datesDerived: boolean;
                 // A semana ao vivo no momento do sync (liveSeason), não a frase do forza.net,
                 // que pode ficar dias na semana anterior. Só uma temporada tem current: true.
                 current: boolean;
                 // Semana que a tabela oficial ainda não tem, montada com fontes de reserva
                 // (ADR-0027): de onde vieram as datas (o artigo da série) e os eventos (a aba de
                 // LogikJ). Some quando o forza.net publica a semana.
                 backup?: { dates?: string /* "forza-series" */; events?: string /* "logikj-playlist" */ } }

PlaylistEvent {
  id: string                 // "<season-id>--<slug tipo + nome>"
  seasonId: string
  type: string               // "Championship", "Weekly Challenge", "PR Stunt - Speed Trap"...
  name: string
  reward?: string            // "Car: 1989 Toyota MR2 SC", "Credits: 25000"
  points?: number
  requirementRaw: string     // texto original de "Car / Requirement"
  requirement: {
    status: "parsed" | "unparsed" | "no-car"
    class?: CarClass
    carTypes?: string[]
    carId?: string           // quando o evento exige um carro específico
    target?: { kind: "speed"|"distance"|"time"|"score"; value: number; unit: string }
  }
  routes: { name: string; surface?: Surface; discipline?: Discipline }[]
}
```

### Suggestion
```ts
{
  eventId: string            // PlaylistEvent.id ou BaseEvent.id
  category: Category
  tuneId: string
  carId: string
  score: number
  reasons: { key: string; params?: Record<string, string|number> }[]  // chaves i18n que explicam a escolha
  origin: "rules" | "ai"
  commentary?: { "pt-BR": string; en: string }                         // só origin "ai"
}
```

### BaseEvent (manual)
```ts
{ id: string; name: string; discipline: Discipline; surface: Surface; format: "circuit"|"sprint";
  restriction: { class: CarClass; carTypes: string[] }; unlock?: string /* wristband */;
  region?: string; lengthKm?: number; laps?: number; verifiedInGameAt?: string }
```

### CustomEvent (comunidade)
```ts
{ id: string; kind?: "tracks" /* lista de pistas, não um campeonato */;
  sourceId: string; organizer: string; name: string;
  groups: { name: string /* ex.: "Tier 1 car pack (NFS Legends)" */; entries: {
    row: number; kind: "car" | "route"; label: string; carText: string; carId: string | null;
    tuneCode?: string /* tune (car) ou evento (route) */; liveryCode?: string; liveryNote?: string;
    pi?: number; adjustableAero?: boolean; drivetrain?: Drivetrain; tunedBy?: string /* tunador ou criador da rota */
    role?: "cop" /* carro da polícia */; tires?: TireCompound;
    times?: { track: string; timeMs: number }[] /* medidos pelo organizador */;
    laps?: number; km?: number /* rotas */
  }[] }[] }
```

### Championship (data/manual/championships.yaml)
Os textos escritos à mão da página de um campeonato ([ADR-0044](adr/0044-campeonatos-da-comunidade.md)), ligados ao `CustomEvent` de mesmo `id`:
```ts
{ organizers: { name: string; alsoKnownAs: string[] /* outros nomes nas planilhas */; about: Localized; links: { label: string; url: string }[] }[];
  championships: { id: string; name: string; tagline: Localized; summary: Localized; rules: Localized[]; copRules: Localized[] /* regras da polícia, junto dos carros dela */;
    featured: boolean /* primeiro da página, separado dos outros */;
    fromSheet: boolean /* false: só regras, sem carros na planilha */; coverCarId?: string; surface?: Surface;
    notes: Record<carId, Localized> /* o ponto forte do carro, em uma linha */;
    routes: Record<codigoDoEvento, { difficulty?: "easy"|"medium"|"hard"; minutes?: number }>;
    latest: boolean; class?: CarClass; drivetrain?: Drivetrain; tires?: TireCompound;
    cars: { car: string; tune?: string; kits: { name: string; tune: string }[] /* uma tune por kit de carroceria */; livery?: string; by?: string; group?: string; pi?: number; tires?: TireCompound;
      times?: Record<pista, "1:20.126"> }[] /* fora das planilhas; o que a planilha já tem, pelo código, não repete */;
    tracks: { name: string; code: string; laps?: number; km?: number; by?: string }[];
    tuners: Record<codigoDaTune, string> /* autor, quando a planilha da copa não diz */ }[];
  groups: Record<string /* título na planilha */, Localized> }
```

### ChangeLogEntry
```ts
{ at: string; sourceId: string; kind: "added"|"removed"|"tier-up"|"tier-down"|"code-changed"|"moved";
  entity: { type: "tune"|"meta-ranking"|"list-entry"|"car"; id: string }; before?: unknown; after?: unknown }
```
Só entram mudanças de fontes cujos dados realmente mudaram naquela sincronização (e que já existiam antes). O que muda só por causa do nosso processamento (fonte nova, correção de apelido, autor que saiu) fica de fora ([ADR-0017](adr/0017-ranking-proprio-e-alternativas.md)). `before`/`after` usam as palavras da fonte (tier de Noa Miyako, nível da lista, nome da tune).

### ReviewItem
```ts
{ kind: "unmatched-car"|"unmatched-tuner"|"unparsed-requirement"|"unknown-enum";
  sourceId: string; raw: string; candidates?: { id: string; similarity: number }[]; firstSeenAt: string; count: number }
```

## 4. Arquivos gerados (`data/generated/`)

O mesmo conjunto de arquivos existe em dois lugares: `data/generated/` (público, só fontes autorizadas) e `.cache/preview/generated/` (todas as fontes). Ver [ARCHITECTURE §3.6](ARCHITECTURE.md#36-publicação-dos-dados).

| Arquivo | Conteúdo | Consumido por | Estado |
|---|---|---|---|
| `cars.json` | Lista mestre de carros | Todas as páginas | ✅ |
| `tuners.json` | Tunadores | Páginas de tunador, créditos | ✅ |
| `tunes/index.json` | Versão enxuta de todos os tunes (id, carro, tunador, classe, piso, tags, código, fontes) | Busca global | ✅ |
| `tunes/by-car/<carId>.json` | Tunes completos de um carro, com observações | Página de carro | ✅ |
| `laptimes.json` | Tempos de volta | Curadoria, páginas de carro | ✅ |
| `custom-events.json` | Campeonatos da comunidade e listas de pistas | Páginas de campeonatos (M13) | ✅ |
| `highlights.json` | Novidades do início: tunes atualizadas, carros novos e mudanças de tier, com `magnitude` (quanto maior o salto, maior o destaque) | Página inicial | ✅ |
| `sources-status.json` | Saúde de cada fonte, com `unhealthySince` (desde quando está com problema) | Página `/status`, alertas de fonte (issues, [ARCHITECTURE §6](ARCHITECTURE.md#6-observabilidade)) | ✅ |
| `meta/<source-id>.json` | Rankings de meta por fonte | Tabela de meta, curadoria | ✅ |
| `playlist/seasons.json` | Temporadas (ordem, datas, qual está ao vivo) | Página da playlist | ✅ |
| `playlist/events/<season-id>.json` | Eventos de uma temporada (ou `s07.json` para linhas de série inteira) | Página da playlist | ✅ |
| `playlist/suggestions/<season-id>.json` | Sugestões por evento (hoje só por regras) | Página da playlist | ✅ |
| `base-events.json` | Eventos-base com sugestões | Módulo M11 | ⏳ Fase 2 |
| `changelog/<AAAA-MM>.json` | Mudanças do mês | Início (novidades por fonte) | ✅ |
| `roles.json` | Ranking do Forza Paddock (`CarRole`) por carro × classe × piso | Lista de tunes, página do carro, playlist, alternativas | ✅ |
| `lists/<source-id>.json` | Entradas das listas da comunidade (`ListEntry`) | Ranking, novidades do início | ✅ |
| `rivals-stats.json` | Estatísticas de Rivais (`RivalsStat`) | Ranking | ✅ |
| `rivals.json` | Carros do topo da planilha de Rivais (`RivalsPick`) | Ranking | ✅ |

Filas de revisão (`data/review/` e `.cache/preview/review/`):
- `unmatched-cars.json`: nomes de carro que não casaram com a lista mestre;
- `unparsed-requirements.json`: restrições da playlist que o interpretador não entendeu;
- `playlist-backup-diff.json`: onde uma fonte de reserva da playlist discorda da tabela oficial, nas semanas que as duas têm: nome, restrição, datas, evento a mais ou a menos ([ADR-0027](adr/0027-reservas-da-playlist.md));
- `unknown-values.json`: pneus desconhecidos, tempos ilegíveis, share code ligado a dois carros diferentes.

Snapshots ("último dado bom", um por fonte): `data/snapshots/<source-id>.json` (fontes públicas) e `.cache/preview/snapshots/` (demais).

## 5. Regras de determinismo

- Arrays ordenados por chave estável (ex.: `id`); objetos com chaves em ordem alfabética.
- `generatedAt` só muda quando o conteúdo do arquivo muda, para não gerar commit vazio a cada execução.
- Mesmas entradas → mesmos bytes de saída. Há um teste que roda o pipeline duas vezes sobre as fixtures e compara.

## 6. Versionamento do schema

- `schemaVersion` sobe a cada mudança incompatível (campo removido ou renomeado, mudança de tipo).
- Mudanças compatíveis (campo opcional novo) não sobem a versão.
- Toda mudança incompatível é registrada em `CHANGELOG.md`, com a nota de migração.
