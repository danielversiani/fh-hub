# Changelog

Mudanças relevantes do projeto (código, schema de dados, decisões). Mudanças de **dados** das fontes não entram aqui; ficam no histórico do Git e no changelog gerado pelo site.

Formato baseado em [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/).

## [Não lançado]

### Corrigido
- 2026-11-22: **Dados da tabela de Noa Miyako** (caso do Rallye Golf, apontado pelo dono):
  - **Dificuldade:** 中等 aparecia como "Fácil"; agora é "Médio" ([ADR-0020](docs/adr/0020-recomendacoes-do-forza-paddock.md)). Afeta 129 linhas.
  - **Células de texto formatado:** o leitor da planilha (QQ Docs) agora entende o texto formatado. Entram 268 observações que estavam de fora e 48 linhas do ranking cujo nome do carro estava formatado. As observações novas foram traduzidas ([ADR-0014](docs/adr/0014-traducao-dos-textos-das-fontes.md)), e as pistas Irokawa, Satta, Tateyama, Ito, Rurikoji, Nangan e Chiheisen passam a ser reconhecidas nos tempos.
  - **Versão nova de uma tune:** quando a aba de atualizações registra uma tune mais nova que a data do código mostrado, o cartão avisa que o código pode ser da versão anterior e indica o gamertag (6 tunes hoje, entre elas a do Golf).
  - **Datas das tunes** (dono, mesmo dia): a data da tune aparecia como "atualizada em" e se confundia com as atualizações das planilhas. Agora ela fica no campo "Publicada" do cartão. Nas novidades, a tune da atualização aparece em destaque com a data da mudança na planilha, inclusive quando o código vem de outra fonte (o Golf de CaiGou YYY). O aviso de versão nova também aparece nas listas de tunes, e uma tune publicada na semana anterior à atualização conta como a versão nova.
  - **Novidades só com as tunes da lista** (dono, mesmo dia): ao abrir a novidade de uma planilha, aparecem só as tunes que aquela planilha lista para o carro. As de outras fontes ficam na página do carro.
- 2026-11-22: **Traçado otimizado da Shirakawa na T4 e na T7**, a partir do desenho do dono ([ADR-0023](docs/adr/0023-esbocos-de-pista-pelo-mapa.md)): nas duas curvas, a linha vem encostada no lado de fora e vira só no começo da curva, em vez de cruzar cedo e colar no lado de dentro. A saída da T4 é a mesma do "curva a curva". Na T7, ela atravessa a T6 para a direita, segue o muro e faz o ápice na borda do asfalto. A dica da curva 4 no guia ganhou essa orientação.

### Alterado
- 2026-11-29: **Modelo 3D das pistas no visual escuro do app** (dono: "sem o verde e o azul"; [ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)): chão quase preto que some ao longe e céu do preto no horizonte ao cinza escuro no alto, no lugar do chão verde e do céu azul. A grama da beira da pista também ficou escura; a pista e o cenário mantêm as cores.
- 2026-11-25: **Abas por pulseira do "Comece aqui"**, revisadas pelo dono ([ADR-0024](docs/adr/0024-secao-de-guias-para-iniciantes.md)):
  - **corrida a corrida:** cada aba mostra o evento que vale a pulseira (o jogo define o carro) e as corridas que ela libera, pelo nome, com a restrição de cada uma (classe e grupo de carro) e um carro que entra nela. Depois vem uma caixa de tunes por carro, com as corridas em que ela serve;
  - os dados ficam em `data/guides/festival-races.yaml` (restrição e pulseira de 64 corridas, do guides4gamers), e a tabela sai de `<festival-races unlock="…">` (`src/lib/guide-races.ts`). Um teste confere se cada carro sugerido entra na restrição da corrida;
  - correções que isso trouxe: a verde libera corridas de classe B, não C e D; a azul já libera classe A; a amarela libera as primeiras corridas de classe B, uma para cada brinde; o Airfield Trail pede carro de rali (o Celica, não o Jimmy);
  - carros que o jogador já tem primeiro (iniciais, brindes, Ford GT, Beat, RS200); carro para comprar só quando nenhum dos seus entra. Escolhas do dono: Viper 2008, Audi R8 2013 ou Corvette 2020, Lancia Delta S4, Lexus LFA Forza Edition, Porsche 911 GT2 RS e Lotus Exige WTAC; City E-II com aviso; DLC só como menção; 787B e Tomica "mais tarde";
  - **caixas de tunes** (`src/lib/guide-picks.ts`): só tunes fáceis de guiar (powerbuilds e tunes marcados como difíceis ficam de fora). Vêm primeiro os tunes fixados (`pick`), depois as escolhas do Forza Paddock, os que mantêm a tração original e os fáceis; `skip` tira um tune da caixa. Cada tune diz se é escolha do Forza Paddock, se mantém ou troca a tração, qual pneu usa e se é fácil, quando a fonte informa;
  - nota sobre pneu de rali ou off-road nos dois pisos até a classe B, e o guia fala direto, sem "segundo as fontes";
  - 2026-11-26: o dono conferiu no jogo as corridas de asfalto (todas iguais à fonte). Entram o Nissan GT-R 2012 no Narai-Juku e no Satta Sprint, o Corvette Stingray 2020 como primeira opção no Ito Sprint e o Viper com o tune do LetzeLU no Hokubu Circuit; "Track Life" passa a ser só os tipos "Track"; o guia diz que corrida sem classe aceita qualquer classe, que as corridas de rua não têm restrição de carro e que os touge só travam a classe.

### Adicionado
- 2026-11-22: **Seção de Guias** ([ADR-0024](docs/adr/0024-secao-de-guias-para-iniciantes.md)):
  - páginas `/guides/` e `/en/guides/`, com guias em Markdown (`src/content/guides/`), selo "conferido no jogo em…" e lista de fontes;
  - "Guias" aparece no menu e no `llms.txt` quando houver um guia publicado;
  - primeiro guia, ainda rascunho: **"Comece aqui: as três trilhas do FH6"**, em PT-BR e EN, com camadas de detalhe que abrem e fecham (pulseiras, carimbos, os 15 celeiros, os 9 carros tesouro, os eventos de qualificação com o carro de cada um, carros baratos de classe C, bônus de créditos, casas e PS5);
  - caixas de tunes dentro do guia, puxadas do catálogo (`<tune-picks>`);
  - abas coloridas por pulseira, da amarela à dourada, com carros grátis ou baratos e tunes de cada classe; baralho de cartões para os 15 celeiros e os 9 carros tesouro (`<card-deck>`), pronto para receber os screenshots; revisão do dono (prioridade ao Discover Japan, ABS ligado, casas só depois, Horizon Stunt Party);
  - pesquisa em `reports/Guias para iniciantes no FH6.md`;
  - rascunhos num endereço não listado, `/guides/draft/<guia>/`, para revisão no celular (`noindex`, fora do menu e do sitemap).
- 2026-11-21: **Esboços de pista pelo mapa** ([ADR-0023](docs/adr/0023-esbocos-de-pista-pelo-mapa.md)):
  - `pnpm tracks:sketch -- --route=<id>` desenha uma pista ainda não gravada a partir da imagem da rota, com o tamanho tirado da distância da corrida.
  - A pista sai plana e de largura única, com dois traçados calculados: "Curva a curva" (o clássico de cada curva isolada) e "Otimizado" (a volta mais rápida para um carro típico, que sacrifica curvas quando compensa).
  - Notas automáticas onde os dois traçados diferem.
  - Primeiro protótipo: **Shirakawa Circuit**, publicado no Paddock Lab, já com os pontos de passagem do dono: cortes pela grama nos checkpoints da T1–T4 e da T7, preparação da T6 e da T7, e ápice tardio na T8. Ficam em `linePins` no cenário. As linhas e a pista saem lisas (direção suavizada, interpolação `spline`, preço por ondulação), e os checkpoints aparecem sem número enquanto nem todos estão posicionados (`checkpointNumbers`). No modo "Dirigir", o carro segue o traçado otimizado (`drive: true`).
  - **Correções de passagem:**
    - a lista do labsgg lia as voltas do cartão seguinte;
    - o chão do modelo 3D formava platôs com degraus longe da pista.
- 2026-11-21: **Busca e assistentes de IA** ([ADR-0022](docs/adr/0022-busca-e-assistentes-de-ia.md)):
  - `sitemap.xml` gerado no build, com os pares PT/EN; `robots.txt` aberto a todos os robôs.
  - `/llms.txt` com o resumo do site para assistentes de IA.
  - Descrições próprias para carros, tunadores, pistas e seções.
  - Prévia de compartilhamento (Open Graph) com imagem e ícone do site.
  - hreflang com endereços completos e dados estruturados na home.
  - Página de status fora das buscas.
  - Passo a passo do Search Console e do Web Analytics no RUNBOOK §10c.
- 2026-11-21: **Página sem "pulos" (CLS):** os painéis da home no modo pista andam por `transform`, e a lista de tunes reserva o espaço enquanto carrega ([ADR-0022](docs/adr/0022-busca-e-assistentes-de-ia.md)).
- 2026-11-15: **"Comparar com o vídeo"** na página da pista: a volta medida, recortada em vídeo curto servido pelo site, toca em loop ao lado do modelo. Um só play/pausa e a barra da volta movem os dois juntos. Novo campo `lapVideo` no cenário; recorte da Irokawa em `public/tracks/irokawa-circuit-road-race/volta.mp4` ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)).
- 2026-11-15: **Irokawa conferida com um vídeo de cenário e telemetria sincronizados:** túnel coberto no lugar do viaduto curto, muro alto do grampo, placas de seta maiores, chão que acompanha a pista sem deixá-la "flutuando", passagens pela grama visíveis (suavização menor) e, pelas vistas de lado, muro de concreto na saída da T1, esferas de gás em fila antes do CP6 e arquibancadas antes do grampo. Ferramenta de desenvolvimento para renderizar o modelo a partir de uma pose da telemetria ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)).
- 2026-11-15: **Irokawa medida contra o vídeo:** a câmera da visão "Dirigir" ficou igual à do jogo (o carro aparece do mesmo tamanho e na mesma altura) e as larguras da pista subiram cerca de 8%. Nas retas, as bordas do modelo ficam a até 0,6 m das do vídeo. A T1 ficou com a largura real (15–17 m), e a volta de referência passa pela grama junto ao muro no ápice, como no jogo: a posição na pista (gravada e nas linhas do guia) agora aceita valores fora do asfalto. O alargamento antes do CP6 e as esferas de gás desse trecho também entraram. Ferramenta de desenvolvimento para renderizar o modelo em qualquer metro e sobrepor ao vídeo (RUNBOOK §3e, [ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)).
- 2026-11-14: **Pistas em 3D, navegação:** o carro da visão "Dirigir" não treme mais (desliza entre os pontos, em velocidade constante, e inclina nas subidas). A vista livre funciona como um mapa: arrastar move, botão direito ou Ctrl gira, a roda aproxima em direção ao cursor e o duplo clique foca; há uma dica na tela. Na página da pista, o fundo animado do site fica parado ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)).
- 2026-11-14: **Paddock Lab** ([PRODUCT §5.6](docs/PRODUCT.md)): seção nova de protótipos ("Lab" no menu, `/lab/`), com aviso de trabalho em andamento e botão "Dar opinião" (issue no GitHub com o título começado). Primeiro projeto: as pistas em 3D; a **Irokawa Circuit** vai ao ar como protótipo. A página da pista mostra o aviso e libera o modelo 3D ao sair dela ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)).
- 2026-11-14: **Irokawa revisada pelo vídeo** (protótipo, não publicado):
  - a visão "Dirigir" usa a câmera do jogo (2 m de altura, 8,6 m atrás, 67°) e mostra um carro de referência;
  - a pista fica no lugar certo: a posição do carro, lida em 38 quadros, entra em `drivenLine`;
  - a cambagem fica nivelada até haver medida confiável;
  - saiu o "caroço" entre o CP7 e o CP8, que era do terreno e não da telemetria;
  - os checkpoints estão nas posições exatas;
  - entraram pintura na pista, cones, área asfaltada, guard-rail, muros de grade e de concreto, e a linha "Volta gravada" (desligada ao abrir).

  No formato de cenário, entram `drivenLine`, `camber`, `markings`, `edgeWidth`, acostamento `paved` e os tipos `cones` e `concrete-wall`. A largura de um trecho vale até outro trecho mudá-la ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)).
- 2026-11-14: **Checkpoints e guia de traçado no modelo 3D** (protótipo, não publicado): bandeiras de checkpoint nas posições lidas do HUD do vídeo; linhas pintadas na pista com setas ✓/✗ e textos por sequência de curvas; primeiro rascunho na Irokawa (T4 → T5 → reta) ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)).
- 2026-11-14: **Modelo 3D realista das pistas (protótipo, não publicado):** página `/tracks/<rota>/` com o modelo em three.js (traçado medido, elevação, cambagem e cenário anotado a partir de vídeo), modos "Vista livre" e "Dirigir", perfil de elevação e lista de curvas. Primeiro rascunho: Irokawa Circuit. Só vai ao ar com `published: true` ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)).
- 2026-11-14: **Pistas pela telemetria** ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)): `pnpm telemetry:record` grava o Data Out do jogo (repassado pelo SimHub) e `pnpm telemetry:process` reconhece a rota pelo formato, mede traçado, elevação, inclinação, cambagem, curvas, retas, saltos e lombadas, e grava `data/tracks/<rota>.json`. As 8 primeiras pistas foram medidas; a página do site vem depois.
- 2026-11-14: **Recomendações do Forza Paddock** (planilha do dono): selo "Recomendada pelo Forza Paddock" e primeira posição na classe × piso; linhas sem data ficam de fora ([ADR-0020](docs/adr/0020-recomendacoes-do-forza-paddock.md)).
- 2026-11-14: **Escala de dificuldade de 6 níveis** no site todo (Cérebro desligado, Muito fácil, Fácil, Médio, Difícil, Muito difícil); a de Noa Miyako sobe um degrau.
- 2026-11-14: **Recomendações por evento na Playlist**, de LogikJ e de Noa Miyako, com o nome de quem recomendou, antes das sugestões automáticas do site.
- 2026-11-14: **Playlist na temporada certa:** as estações seguem a ordem Verão → Outono → Inverno → Primavera (as datas das outras semanas estavam trocadas), e o site usa a temporada cujas datas cobrem o dia se o forza.net demorar a virar.
- 2026-11-14: **Novidades que abrem no lugar:** clicar numa novidade mostra a tune atualizada e as outras tunes do carro na classe, sem sair da página inicial. Torre do modo pista mais larga, com foto e textos maiores ([ADR-0019](docs/adr/0019-mundo-animado-e-modo-pista.md)).
- 2026-11-14: **Filtros por tipo de carro, tração original e raridade** na aba Tunes (também nas alternativas). O tipo "Electic Domestics" da lista oficial passa a ser lido como "Eclectic Domestics".
- 2026-11-14: **Tunadores a bordo** na página "Uso de dados": LogikJ e K1Z Bard.
- 2026-11-10: **LogikJ** passou a `granted` (autorização expressa do autor); K1Z Bard também está a bordo.
- 2026-11-10: **Lançamento:** saiu o aviso de pré-lançamento e o `noindex` (o site pode ser indexado). O pedido de remoção, correção ou crédito fica só na página "Uso de dados".
- 2026-11-10: **Domínio próprio:** forzapaddock.racing (e www) no Cloudflare, declarado no `wrangler.jsonc`; todas as páginas apontam o endereço novo como canônico; o `workers.dev` continua funcionando ([ADR-0012](docs/adr/0012-hospedagem-cloudflare-pages.md), RUNBOOK §10b).
- 2026-11-10: **Modo pista, acabamento:** sombras, grama em faixas, linhas e marcas na pista, alambrados, carros detalhados que freiam, inclinam e soltam fumaça, equipes de box, fiscais, arquibancada com "ola" atrás da reta oposta, balão ([ADR-0019](docs/adr/0019-mundo-animado-e-modo-pista.md), Atualizações).
- 2026-11-10: **Modo pista** ([ADR-0019](docs/adr/0019-mundo-animado-e-modo-pista.md)):
  - mundo animado de blocos (paddock, circuito, pessoas, carros com pit stop) atrás de todo o site;
  - página inicial com logo 3D, manifesto fixo e uma volta completa no circuito ao rolar;
  - novidades e playlist numa torre de cronometragem fixa;
  - a câmera voa entre páginas;
  - **modo normal** no menu: mesmo site sobre uma imagem parada, sem animação.
- 2026-11-10: **Visual em blocos:** cantos retos, sombras duras, menu fixo translúcido, filtros fixos e a foto do carro esmaecida atrás do nome.
- 2026-11-09: **Novidades da página inicial com o mesmo visual para todas as fontes** (`SourceNews.astro`): card grande com foto para o maior destaque e cards menores com foto, com as mesmas regras de ordem para todas. Toda atualização aparece, para melhor ou para pior (quedas e saídas incluídas), sem limite de cards por fonte. Mudanças anteriores do mesmo carro ficam num histórico em linhas finas.
- 2026-11-09: **T0.5 de Noa Miyako conta como voto de Meta** no ranking do Forza Paddock (dono): 34 carros passam de Off-meta para Meta (ex.: S1 asfalto: Viper ACR, Centenario, AG 961, Aventador SVJ, Huracán STO, R8 LMS). As escolhas do Forza Paddock aparecem nos Destaques qualquer que seja o tier.
- 2026-11-09: **Foco em alternativas ao meta** ([ADR-0017](docs/adr/0017-ranking-proprio-e-alternativas.md)).
  - **Fontes novas:** `fhstats` (lista de meta online e estatísticas de Rivais), `logikj` (escolhas online) e `attax-johnson` (lista por classe). Os nomes abreviados dessas fontes ficam em `data/manual/car-aliases.yaml`.
  - **Ranking do Forza Paddock** (Meta+, Meta, Off-meta, Nicho, Outros), calculado a partir de todas as fontes em `data/generated/roles.json`. Ele substitui o tier de Noa Miyako como ranking principal na lista de tunes, na página do carro e nas sugestões da playlist. Cada carro mostra as evidências.
  - **"Alternativas competitivas ao meta atual"** na aba Tunes: a lista completa, da mais forte para a menos forte. Em cima, a caixa **Destaques**: escolha do Forza Paddock (`data/manual/featured-picks.yaml`), achados recentes (o site agora guarda quando viu cada carro pela primeira vez) e sleepers.
  - **Etiquetas:** Rivais, Achado recente, Sleeper e Escolha do Forza Paddock. **Nicho** e correções de tier à mão (`data/manual/tier-overrides.yaml`).
  - **Datas** nas tunes e nas sugestões da playlist.
- 2026-11-09: **"Cérebro desligado"** ([ADR-0018](docs/adr/0018-cerebro-desligado.md)): selo automático para a tune fácil e recomendada de carros Meta+, e marcação manual em `data/manual/brain-afk.yaml`.
- 2026-11-09: **Página inicial:**
  - manifesto no topo, com botão para as alternativas;
  - novidades separadas por fonte (tabela de Noa Miyako, listas e planilhas de tunes), só quando há atualização detectada, com as palavras da própria fonte;
  - o registro de mudanças ignora o que vem do nosso processamento.
- 2026-11-09: **Navegação:** menu fixo e translúcido ao rolar; filtros da aba Tunes e atalhos da página Meta fixos abaixo dele. **Página do carro** com a foto atrás do nome, em degradê.
- 2026-11-09: **Limpeza:** saíram textos, estilos e funções que sobraram de versões anteriores das páginas (cerca de 50 chaves de tradução sem uso, selos de papel antigos e a ordem pelo tier de Noa Miyako). As amostras de teste do fhstats foram reduzidas ao corte padrão.
- 2026-11-08: **Nova regra de fontes** ([ADR-0016](docs/adr/0016-fontes-publicas-com-opcao-de-saida.md)): fontes públicas da comunidade entram com crédito (`permission: public`, no lugar de `prelaunch`), e quem pede para sair vai para `data/manual/opt-out.yaml` (tunador) ou `denied` (planilha inteira). Página "Uso de dados" e aviso do topo atualizados.
- 2026-11-08: **Rivais** (fonte `rivals-meta`): o 1º e o 2º carro mais usados no topo de cada ranking de Rivais, por pista, classe e piso, em `data/generated/rivals.json` (uso no site em discussão). **Raridade manual** (`data/manual/car-rarity.yaml`): os 25 carros de tesouro/celeiro como Lendário e o BRZ Forza Edition, confirmados no jogo pelo dono.
- 2026-11-08: **Página "Uso de dados"** (`/legal/`, link no rodapé): não reivindicamos a posse de nada, o site compila informações públicas, como pedir remoção ou correção, e a situação da autorização de cada fonte. **GBR Ozzy saiu do projeto a pedido do autor**; kleis passou a `granted` (autorização expressa).
- 2026-11-08: **Pré-lançamento** ([ADR-0015](docs/adr/0015-pre-lancamento-com-todas-as-fontes.md)): o site público passa a mostrar as fontes dos tunadores (`permission: prelaunch`) enquanto as autorizações são pedidas, com aviso em todas as páginas, link para pedir remoção e sem indexação em buscadores. Nome do site: **Forza Paddock**.
- 2026-11-08: **Fase 1 (parte 4): terceira revisão do dono.**
  - **Observações traduzidas** ([ADR-0014](docs/adr/0014-traducao-dos-textos-das-fontes.md)): as 170 observações em chinês de Noa Miyako com texto (as outras 119 eram só tempos) e 10 nomes de tune, em português e inglês, sem o link "Traduzir". Texto novo sem tradução fica escondido e listado em `data/review/untranslated-texts.json`.
  - **Português em todo o site:** tipos de evento ("Acrobacia de RP · Radar"), tipos de carro ("Hot hatch retrô"), recompensas ("Superroleta", "Buzina"), pneus, "Playlist do Festival", metas em km/h e metros, e os desafios da série ao vivo (`data/manual/playlist-texts.yaml`).
  - **Fotos dos carros** (fonte `fandom-images`, [ADR-0013](docs/adr/0013-miniaturas-dos-carros.md) aceita): 666 de 667 carros, com o aviso da Microsoft no rodapé.
  - **Bloco de doação** ("Projeto feito por fãs") no início e "♥ Apoie" no menu.
  - **Celular:** menu com linha própria de seções e linhas da lista de tunes em duas linhas; nenhuma página rola para o lado em 375 px.
  - **Noa Miyako** com o nome completo e no masculino/neutro em todos os textos.
  - **Piso das tunes:** pneu de rali indica terra; especialidade de tunador (`data/manual/tuner-surfaces.yaml`, SR1 Rain = terra) para tunes sem nenhuma pista de piso.
- 2026-11-08: **Fase 1 (parte 3): segunda revisão do dono.**
  - **Tração de fábrica** (fonte `fandom-drivetrain`, Forza Wiki): 666 de 667 carros. Provas "Total FWD/RWD/AWD" passam a ter sugestões.
  - **Indicações de Noa Miyako viram tunes**: tunador recomendado sem código aparece como tune ("busque o gamertag no jogo"), em vez de "ainda não há tune". Corrige a contradição do Peel P50.
  - **Colunas da tabela de Noa Miyako na tune**: tração, pneu, estilo, dificuldade, observações (com link para traduzir) e tempos citados nas observações, com o nome da pista em inglês (`data/manual/track-aliases.yaml`).
  - **Sugestões da playlist**: até 4 Meta, 3 Off-meta, 2 Purista e 2 Meme por evento; Meme só em campeonatos; dificuldade e estilo em cada sugestão; eventos agrupados por tipo, com linha divisória.
  - **Lista de tunes**: como obter o carro em português (com aviso de Leilão), tunes separadas por piso, tunador em destaque, classe/PI de fábrica no rodapé, sem filtro Meme.
  - **Página do tunador** no mesmo formato da lista de tunes (a "Nota" saiu de vez).
  - **Visual** inspirado no forza.net (preto, grafite e verde-limão), com títulos menores.
  - Proposta de miniaturas dos carros ([ADR-0013](docs/adr/0013-miniaturas-dos-carros.md)).
- 2026-11-08: **Raridade dos carros** (fonte `fandom-rarity`, Forza Wiki, CC BY-SA): 641 de 667 carros. Provas com restrição de raridade passam a ter sugestões, só com carros de raridade conhecida. Selo de raridade nas listas e na página do carro; crédito à wiki no rodapé. Correção: um número no fim do nome ("Peugeot 207 Super 2000") não é mais confundido com o ano.
- 2026-11-08: **Fase 1 (parte 2): revisão visual e regras do dono.**
  - Tier de Noa Miyako em tudo (T3 para quem não está na tabela); Meta/Off-meta só pelo tier; Meme por lista de carros; nenhuma sugestão quando a elegibilidade não pode ser verificada; nota numérica fora do site.
  - Novidades na página inicial (abas de atualização e de carros novos de Noa Miyako + mudanças de tier detectadas pelo sync).
  - Aba única "Tunes" com carros que se expandem em cartões por classe × piso; ordem do meta ao filtrar por classe.
  - Playlist em blocos no estilo do jogo, com abas por estação, contagem regressiva e sugestões ao tocar no bloco.
  - Visual novo: fontes Barlow/Barlow Condensed e cor de detalhe que muda com a estação ao vivo.
- 2026-11-08: **Fase 1 (parte 1).**
  - Fonte `forza-playlist` (Festival Playlist oficial) e interpretador de restrições: 597 de 604 linhas entendidas.
  - Fonte `noa-miyako`: leitura da API interna do QQ Docs (protobuf, sem login), com 684 posições de meta por classe × piso.
  - Curadoria por regras (`pipeline/curate/`, `data/curation/config.yaml`): nota, confiança e categorias (Meta, Off-meta, Purista, Meme) por tune, e sugestões por evento da playlist.
  - Changelog de dados entre sincronizações (`changelog/<AAAA-MM>.json`).
  - Páginas em PT-BR e EN: playlist por temporada, página de cada carro, lista de carros com filtros, tunadores, busca de tunes (island Preact) e meta por classe × piso; o início mostra a playlist da semana e as mudanças recentes.
  - Testes: interpretador de restrições, temporadas, curadoria e adaptadores novos (89 no total).
- 2026-11-08: **Fase 0 (fundação).**
  - Pipeline de dados em TypeScript (`pnpm sync`): fetchers `google-csv`, `google-xlsx` e `forza-net`, mais adaptadores para forza-cars (roster oficial, lista mestre), gbr-ozzy, kleis, k1z-gray, letzelu-shirakawa e whd-url.
  - Normalização (classe, piso, tração, pneus, tags de build, share code) e identificação de carros em cascata: alias → exato → marca+modelo → subconjunto → fuzzy.
  - Saídas separadas: `data/` (público, só fontes autorizadas) e `.cache/preview/` (todas), além de snapshots de "último dado bom" e freio contra queda de linhas.
  - Testes (Vitest) sobre amostras reais das fontes; `pnpm validate`; workflows `ci.yml` e `sync.yml` (de hora em hora, `--public-only`).
  - Site base Astro em PT-BR (raiz) e EN (`/en/`): início com números de cobertura e página de status das fontes.
- 2026-11-08: documentação inicial: produto, arquitetura, 12 ADRs, fontes de dados, modelo de dados, curadoria, runbook, glossário, guia de contribuição e instruções para agentes de IA.
