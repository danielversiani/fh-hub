# Produto: visão, escopo e roadmap

> **Status:** rascunho v0.1 · **Atualizado em:** 2026-11-07 · **Dono do produto:** Daniel Versiani
> Nome do projeto: **Forza Paddock** (escolhido pelo dono em 2026-11-08; codinome do repositório: `fh-hub`). Ver [§8](#8-nome-e-identidade).

## 1. Visão

Um portal para a comunidade de Forza Horizon 6 que reúne, em **português e inglês**, o que o jogador precisa e hoje está espalhado:
os melhores tunes para **qualquer** carro, o meta atual, a Festival Playlist da semana com sugestões de carro e tune por evento,
e os guias que o próprio jogo não oferece.

## 2. Problema

1. **Informação fragmentada.** Os tunes e rankings estão em dezenas de planilhas (Google Sheets, QQ Docs), Discords e vídeos, cada um com formato próprio e atualizado em ritmo próprio.
2. **O site de referência atual tem lacunas.** O [fh6meta.com](https://fh6meta.com) agrega bem, mas:
   - o meta (tiers) vem de uma única fonte (planilha de Noa Miyako);
   - a cobertura de tunes se limita a três planilhas (GBR Ozzy, LogikJ, Johnson Racing);
   - a playlist semanal reaproveita as escolhas de um único tunador (LogikJ);
   - não existe versão em português;
   - não cobre progressão, acessórios nem eventos organizados pela comunidade.
3. **O jogo explica mal a progressão:** wristbands, celeiros (barn finds), tesouros, como obter cada carro e qual carro/tune usar em cada evento.

## 3. Público

| Público | Necessidade principal |
|---|---|
| Jogadores brasileiros (iniciantes a competitivos) | Tudo em PT-BR. Hoje não existe hub em português |
| Comunidade global | Agregador mais completo que os atuais |
| Tunadores | Crédito, visibilidade e tráfego para suas planilhas e canais |

## 4. Princípios de produto

1. **Automático por padrão.** Se um dado existe numa fonte, o site se atualiza sozinho. Trabalho manual fica restrito a conteúdo editorial (guias).
2. **Crédito sempre.** Todo tune mostra o autor e o link para a fonte original. Tunadores podem pedir remoção ([ADR-0010](adr/0010-politica-de-fontes.md)).
3. **Transparência.** Toda nota ou sugestão mostra *por que* foi dada (quais sinais pesaram).
4. **Nunca quebrar em silêncio.** Se uma fonte mudar de formato, o site mantém os últimos dados válidos e o mantenedor é alertado.
5. **Barato de manter.** Infraestrutura com custo zero na v1, exceto o domínio.
6. **Feito para ser herdado.** Um dev que nunca viu o projeto deve entendê-lo lendo `docs/`.

## 5. Módulos

### 5.1 Paridade com o fh6meta (com ajustes de estilo)

| ID | Módulo | O que entrega | Fonte | Automação |
|---|---|---|---|---|
| M1 | Início | Mudanças recentes, playlist da semana, busca, números de cobertura | Derivado | Total |
| M2 | Busca de tunes | Busca global com filtros: tunador, fonte, classe, piso, marca, país, tipo de carro, forma de obter | Todas as fontes de tunes | Total |
| M4 | Tabela de meta | Tiers por classe × piso, resumo (mix de tiers, pneus, tunadores), log de mudanças | QQ Docs (Noa Miyako) | Total (fonte frágil) |
| M5 | Meta de Rivals | Mapa de calor classe × piso, ranking por aparições, escolhas por pista | Planilha de Rivals (candidata) | Total |
| M6 | Lista de carros | Todos os carros com tipo, país e forma de obter | Lista mestre ([ADR-0006](adr/0006-identidade-canonica.md)) | Total |
| M7 | Guias de tuning e PI | Conteúdo editorial equivalente | Editorial | Manual |

### 5.2 Novos

| ID | Módulo | O que entrega | Fonte | Automação |
|---|---|---|---|---|
| M3 | **Página de carro** | Para *cada* carro do jogo: todos os tunes conhecidos por classe e piso, tier quando houver, nota, código copiável, crédito | Todas | Total |
| M8 | **Festival Playlist da semana** | Todos os eventos da semana numa diagramação própria, com sugestões por evento em 4 categorias: **Meta, Off-meta, Purista, Meme** | forza.net (oficial) + banco de tunes + curadoria própria ([ADR-0009](adr/0009-playlist-fonte-oficial.md)) | Total por regras; IA opcional ([ADR-0008](adr/0008-curadoria-regras-e-ia.md)) |
| M9 | Página de tunador | Todos os tunes de um tunador, links para os canais dele | Todas | Total |
| M10 | Guias e tutoriais | Progressão (wristbands, Legend Island), celeiros, tesouros, como obter carros da história | Editorial, com fontes citadas | Manual |
| M11 | Eventos-base | Catálogo das corridas fixas do mapa com restrição e combos sugeridos | Levantamento próprio, validado no jogo | Dados manuais + sugestões automáticas |
| M12 | Acessórios | SimHub, RaceElement, overlays de controle para OBS, com guias passo a passo | Editorial (testado em máquina real) | Manual |
| M13 | Campeonatos da comunidade | Seção Campeonatos ([ADR-0044](adr/0044-campeonatos-da-comunidade.md)): as séries do Wrong Hand Drive (Underground Racing League, 90's GT1, JDM Classics, STI vs Evo, Hot Potato), com regras, carros, códigos de tune e pintura e pistas | Planilhas dos organizadores + curadoria | Semiautomática |
| M14 | Team Wars | Combos populares de pista + carro + tune | **A definir** ([§10](#10-questões-em-aberto)) | A definir |
| M15 | Comunidade | Contas, votos, favoritos, envio de tunes, bot de Discord | Usuários | Exige banco de dados |
| M16 | **App para Windows** | Caixas sobre a tela do jogo: telemetria (delta da volta, pedais e volante, pneus, escorregamento) e, depois, tunes e dicas conforme a tela do jogo ([§5.7](#57-app-forza-paddock-para-windows-2026-11-26)) | Data Out, tela e save do jogo no PC do jogador + dados do site | Total |

### 5.3 Ajustes de produto (2026-11-08, revisão visual do dono)

- **Carros + Tunes viraram uma aba só ("Tunes")**: lista de carros que se expande mostrando as tunes; a página própria de cada carro continua existindo para links diretos.
- **Página inicial = novidades** (carros com tunes atualizadas e que subiram de tier; quanto maior o salto, mais no começo) e a playlist da semana. Os números do catálogo saíram do destaque e foram para o rodapé.
- **Visual** (revisto em 2026-11-08): segue as páginas do FH6 em forza.net (fundo preto e grafite, verde-limão como cor de destaque, linhas com uma faixa verde à esquerda, títulos em maiúsculas), mas mais discreto: títulos e rótulos menores, bordas finas. A cor de detalhe muda com a estação ao vivo da playlist.
- **Lista de tunes** (2026-11-08):
  - cada linha mostra tier, modelo, raridade, marca, ano e **como obter o carro** em português (Concessionária, Roleta, Exclusivo da playlist, Diário de coleção, Tesouro…). Carro de Roleta ou da playlist que não está na concessionária ganha "também no Leilão";
  - ao abrir um carro, as tunes ficam **separadas por piso** (Asfalto, Terra, Cross country), com uma linha divisória;
  - cada tune mostra as colunas da tabela de Noa Miyako: tração, pneu, estilo, dificuldade, tempos de referência ("1:04.3 · Shirakawa") e a observação, **já traduzida** ([ADR-0014](adr/0014-traducao-dos-textos-das-fontes.md));
  - o **tunador** ganha destaque (nome grande, com link para a página dele);
  - classe e PI **de fábrica** saíram da linha e viraram nota de rodapé dentro da caixa, porque a tune muda os dois;
  - Meme saiu dos filtros: é só uma categoria das sugestões de campeonato;
  - **filtros do próprio carro** (2026-11-14): tipo do jogo (Brinquedos de pista, Muscle moderno… numa lista suspensa), tração original (RWD, FWD, AWD) e raridade (Comum a Forza Edition). Eles também filtram as "Alternativas competitivas".
- **Página do tunador** usa a mesma lista e os mesmos filtros da aba Tunes.
- **Playlist** (2026-11-08): eventos separados por tipo (Campeonatos, The Trial, Desafio semanal, Rivals, PR Stunts, Horizon Life, outros), com título e linha entre os grupos. Cada sugestão mostra tração, pneu, estilo e dificuldade.
  - **Recomendações por evento** (2026-11-14, [ADR-0020](adr/0020-recomendacoes-do-forza-paddock.md)): ao abrir um evento, primeiro "Recomendado por LogikJ" e "Recomendado por Noa Miyako" (carro, código e tunador, das planilhas deles), depois as sugestões automáticas do Forza Paddock. O card fechado já diz quem recomendou.
  - **Cards no formato do jogo** (pedido do dono, 2026-12-23: *"o formato igual do jogo, com o mesmo "card" de evento, pra ficar fácil de reconhecer"*): moldura branca, tipo do evento em verde no alto, nome em branco, o carro no meio e a faixa branca embaixo com a classe e o prêmio; o The Trial é o card alto, com as pistas numeradas; os desafios diários ficam juntos num card; os carros que os pontos liberam abrem a página. O contorno verde marca o card aberto, que ocupa a linha inteira com as recomendações. O carro da foto é o exigido pelo evento ou, quando há escolha, o primeiro recomendado (o card diz "Recomendado"), e só se o evento aceitar esse carro; sem um carro assim, o card mostra o símbolo do evento. A arte do jogo muitas vezes traz um carro que não pode ser usado; a nossa não pode (correção do dono, 2026-12-23). Sugestões do agente: uma cor por tipo de evento e a ordem (tipos com um evento só ficam ao lado do The Trial). Os **pontos de cada evento** não aparecem: nenhuma fonte autorizada os traz; só os das recompensas. A **página inicial** usa os mesmos cards para os campeonatos, o The Trial e o desafio semanal da semana (pedido do dono, 2026-12-23); o clique leva à playlist com aquele card já aberto (sugestão do agente).
  - **Abre na temporada atual** (2026-11-14), com as estações na ordem do jogo: Verão, Outono, Inverno, Primavera.
- **Recomendadas pelo Forza Paddock** (2026-11-14, [ADR-0020](adr/0020-recomendacoes-do-forza-paddock.md)): as tunes da planilha do dono ganham o selo "★ Recomendada pelo Forza Paddock" e aparecem em primeiro na classe × piso do carro. O selo aparece também na linha do carro na lista de tunes, sem precisar abrir. Ao escolher uma classe, todos os carros recomendados naquela classe × piso entram na caixa **Destaques**, junto com as escolhas manuais (como a SVJ), com a etiqueta "Escolha do Forza Paddock", o tunador e a dificuldade. A planilha não entra nas novidades da página inicial, que mostram só as planilhas externas.
- **Dificuldade em 6 níveis** (2026-11-14): Cérebro desligado, Muito fácil, Fácil, Médio, Difícil, Muito difícil (níveis da planilha do dono). As descrições de cada nível ainda serão ajustadas pelo dono.
- **Fotos dos carros** ([ADR-0013](adr/0013-miniaturas-dos-carros.md)): na caixa do carro, na página do carro e nas novidades do início.
- **Celular primeiro** (2026-11-08): a maioria do público vai abrir no celular. Toda página precisa funcionar a partir de 375 px de largura, sem rolagem para o lado. No celular, o menu de seções ganha uma linha própria e cada carro da lista mostra o nome numa linha e os detalhes embaixo.
- **Português de verdade** (2026-11-08): na versão PT, tudo o que é do site aparece em português (tipos de evento, tipos de carro, recompensas, pneus, "Playlist do Festival"), com mph e pés convertidos para km/h e metros. Termos que a comunidade usa como estão (tune, meta, off-meta, drift, slick) continuam. Os **nomes dos eventos** ficam como o forza.net escreve até confirmarmos como o jogo em português os chama.
- **Sem anúncios, com doação** (2026-11-08; revisto em 2026-11-09): o bloco "Projeto feito por fãs" fica numa página própria (`/apoie/`), aberta pelo "♥ Apoie" do menu e por um link discreto no rodapé. Saiu da página inicial para não parecer que pedir dinheiro é a prioridade do site. Os links ficam em `src/lib/site.ts` (`DONATE_LINKS`): Livepix (Pix avulso e assinatura mensal) e Ko-fi (cartão/PayPal, para o público de fora).
- **Menções a Noa Miyako:** sempre o nome completo e, em português, no masculino ou neutro ("tabela de Noa Miyako").
- **Sem estatísticas de carro** (velocidade, aceleração etc.): o sistema do jogo que as calcula não é confiável.

### 5.4 Foco em alternativas ao meta (2026-11-09)

- **Missão do site** (manifesto no topo da página inicial): _"O online do FH6 está cheio de meta-abusers. Você não precisa ser mais um."_ (o fim é do dono, 2026-12-23: menos agressivo que "Não seja mais um", com a mesma mensagem). O site existe para mostrar **alternativas competitivas ao meta atual** e sugestões divertidas da comunidade e da equipe do Forza Paddock, e para aproveitar a enorme lista de carros do jogo.
- **Ranking próprio** ([ADR-0017](adr/0017-ranking-proprio-e-alternativas.md)): Meta+, Meta, Off-meta, Nicho e Outros, calculados a partir de todas as fontes, com as evidências de cada carro ("Noa Miyako: T0.5 · fhstats: Meta"). A tabela de Noa Miyako continua como referência creditada, mas não é mais o ranking do site.
- **"Alternativas competitivas ao meta atual"** na aba Tunes, ao escolher uma classe:
  - a lista completa, numerada da mais forte para a menos forte (10 primeiras e "Ver todas");
  - em cima, a caixa **Destaques**: escolha do Forza Paddock, achados recentes e sleepers.
- **Etiquetas:** Rivais (tem build de handling ou velocidade pura), Achado recente, Sleeper, Escolha do Forza Paddock.
- **"Cérebro desligado"** ([ADR-0018](adr/0018-cerebro-desligado.md)): selo para tunes fortes e fáceis demais, um empurrão para escolher algo mais desafiador.
- **Datas** (dono, 2026-11-22):
  - a data da tune é a de publicação e fica num campo próprio do cartão ("Publicada"), quando a fonte informa;
  - "atualizada" é só o que mudou nas planilhas (subiu, caiu, entrou, tune atualizada), com a data da mudança, nas novidades da página inicial;
  - quando uma planilha registra uma versão nova depois da data do código, o cartão e as listas avisam que o código pode ser da versão anterior.
- **Novidades por fonte** na página inicial:
  - cada fonte tem o seu bloco, só quando há atualização detectada;
  - **todas as fontes têm o mesmo visual** (2026-11-09): cards com a foto do carro. Desde 2026-12-23 todos têm o mesmo tamanho, com a maior mudança primeiro (o dono pediu para tirar o card grande);
  - **as mesmas regras de ordem para todas:** últimos 14 dias da fonte; **toda atualização entra, para melhor ou para pior** (subiu, caiu, entrou, saiu, tune nova ou removida); maiores mudanças primeiro (mudança de nível > entrada ou saída da lista > tune atualizada > tune nova ou removida); um card por carro × classe × piso, com a mudança mais recente; as anteriores do mesmo carro ficam num **histórico** em linhas finas, embaixo dos cards da fonte; **sem limite por fonte**, mas a página mostra só as 30 primeiras novidades e a capa de cada fonte; as outras ficam atrás de um botão "Mostrar mais novidades" por fonte (2026-12-18, sugestão do agente); as fontes vêm da atualização mais recente para a mais antiga;
  - as mudanças usam a escala e as palavras da própria fonte (tier de Noa Miyako colorido; nível ou nome da tune das outras fontes num selo neutro);
  - **clicar numa novidade abre as tunes ali mesmo** (2026-11-14), em vez de ir para a página do carro: primeiro a tune da atualização, depois as outras tunes **daquela mesma lista** para o mesmo carro e classe (o mesmo piso primeiro). Assim dá para seguir pelas novidades sem recomeçar. O link para a página do carro fica no fim.
    - **só as tunes da lista** (dono, 2026-11-22): a novidade da planilha da Noa mostra só as tunes que a Noa lista; a do kleis, só as do kleis; e assim por diante. As tunes de outras fontes aparecem na página do carro e no catálogo. Como a tabela da Noa cita tunadores e não tunes, as tunes dela são as que ela credita, mesmo quando o código vem de outra fonte.
- **Navegação:** o menu fica fixo no topo, e o conteúdo rola por dentro do painel. Os filtros da aba Tunes e os atalhos de classe da página Meta ficam fixos logo abaixo dele, como no fhstats.
- **Página do carro:** a foto fica atrás do nome, esmaecendo em degradê para a esquerda e para baixo.

### 5.5 Identidade visual (2026-12-22)

Ver [ADR-0041](adr/0041-vidro-e-luz-por-baixo.md).
- **Menu e página numa peça de vidro:** a aba aberta faz parte do painel e desliza até a próxima, com o conteúdo entrando pelo mesmo lado.
- **Fundo cinza-esverdeado** com uma pista discreta; dados em blocos escuros; luz por baixo só no que está escolhido e na ação principal.
- **Página inicial:** uma página comum. O mundo de blocos, o modo pista e a torre de cronometragem saíram.

### 5.6 Paddock Lab (2026-11-14)

Seção de protótipos (`/lab/`, "Lab" no menu), pedida pelo dono para mostrar ideias em construção e colher opiniões antes de elas ficarem prontas.
- **Aviso de WIP:** a página do Lab e cada página de protótipo dizem que é trabalho em andamento, com medidas aproximadas e possíveis erros.
- **Opinião:** o botão "Dar opinião" abre uma issue no GitHub com o título já começado (`[Lab] …`); o canal é o mesmo dos pedidos de remoção (`FEEDBACK_URL` em `src/lib/site.ts`) e exige uma conta gratuita.
- **App para Windows (beta, 2026-11-30):** a página `/app/` com o download contava como parte do Lab no menu. Desde 2026-12-05 ela tem aba própria, "App", e o Lab continua com um cartão que leva a ela ([§5.7](#57-app-forza-paddock-para-windows-2026-11-26)).
- **Primeiro projeto: pistas em 3D** ([ADR-0021](adr/0021-pistas-pela-telemetria.md)). Cada pista entra no Lab quando o dono a libera (`published: true`); a primeira foi a Irokawa Circuit. As páginas das pistas ficam em `/tracks/<rota>/` e contam como parte do Lab no menu.
- **Saída do Lab:** quando um protótipo amadurece, ele ganha lugar próprio no site e perde o aviso.

### 5.7 App Forza Paddock para Windows (2026-11-26)

Ver [ADR-0025](adr/0025-app-de-overlays-no-jogo.md). É uma funcionalidade nova: o site continua sendo o centro do projeto.
- **Caixas em presets:** o jogador monta as caixas que quer, onde e de que tamanho, e guarda num preset. Depois de "Carregar preset", o app mostra e esconde cada caixa sozinho, conforme a situação do jogo. Ele pode abrir com o Windows e carregar o preset.
- **Caixas de telemetria (protótipo):** delta da volta, gráfico de pedais e volante, pneus, escorregamento e o carro atual.
- **Caixas de contexto (depois):**
  - na escolha do carro, o tune aplicado e as notas do jogador;
  - na escolha do tune, tunes e tunadores recomendados;
  - no carregamento da corrida, dicas de pilotagem daquela corrida.

  O coach por voz virou a parte **Treino** do app ([ADR-0036](adr/0036-aba-de-treino-com-avisos-em-audio.md), aceito em 2026-12-13): avisos em áudio quando um gesto no pedal causa um problema, o tom do setor e a contagem até a frenagem do fantasma, dicas da pista, recordes de volta com uma comemoração e o resumo de cada volta. A etapa 0 (2026-12-13) trouxe a saída de som, os sons do app, os do jogador e a voz do Windows com botões de teste, e a lista de recordes montada das voltas do jogador; os avisos durante a volta vêm nas próximas etapas.
- **Duas versões, as duas com gravador:** na pública, voltas e notas ficam só no PC do jogador; a dos colaboradores manda uma volta ou uma nota escolhida para o dono.
- **Condição da pista e tunagem em cada volta** (2026-12-22, [ADR-0042](adr/0042-condicao-da-pista-e-tunagem-em-cada-volta.md)): seco, chuva e neve têm recordes separados, o app sempre compara e avisa com um "!" quando a condição não é a mesma ou não é conhecida, e cada tunagem tem a sua curva de motor e as suas notas.
- **Análise 3D das voltas** (2026-11-26): a pista em 3D com uma "cortina" de telemetria ao longo dela, nos canais pedais, equilíbrio, giro, guinada, pneus dianteiros, pneus traseiros e velocidade (teclas 1 a 7). Compara duas voltas, A em azul e B em laranja, com um cursor que mostra os valores e a diferença de tempo em cada ponto. Primeiro no app; o site pode usar a mesma página depois.
  - **Desde 2026-12-03:**
    - fica dentro da janela do app, em LABS;
    - escolhe as voltas numa caixa que aparece por cima;
    - dá nome ao circuito pelo formato, com "custom" para as rotas do EventLab;
    - tem um canal de deslize com limite ajustável;
    - mostra a telemetria 2D tocando junto, só os últimos segundos, com 30 leituras do Data Out à escolha;
    - a linha entre o 3D e o 2D se arrasta.
  - **Desde 2026-12-04:** equilíbrio e pneus ganham um limite como o do deslize, e as batidas aparecem como um ícone laranja no mapa e marcas na linha do tempo.
  - **Também desde 2026-12-04:** o jogador exporta uma volta num arquivo e outro jogador importa, para comparar na análise 3D e usar como referência da barra de delta. O app não envia nada: o arquivo vai como o jogador quiser.
- **Minimapa do fantasma (2026-12-04, [ADR-0029](adr/0029-fantasma-minimapa-e-setores.md)):** a pista inteira vista de cima, com o fantasma em roxo, os três setores pintados conforme o jogador anda (verde, vermelho e magenta para o melhor da sessão), os tempos e o possível melhor. O radar de antes continua como o modelo "De perto".
- **Linguagem dos cartões (2026-12-19, [ADR-0025](adr/0025-app-de-overlays-no-jogo.md), Atualizações):** depois de uma demo no visual dos cartões em pixel-art de que o dono gostou, o visual novo entrou como **mais uma opção** das caixas (o clássico continua o padrão), com os presets no alto da janela, um velocímetro "Painel largo" (rotação em barrinhas ou bolinhas sob as luzes de troca) e o radar de perto desenhado em pontos. Na segunda leva, do mesmo dia, entraram todos os overlays da demo, a janela do app em cartões (com as proporções de antes e a lista de tunes do Início legível, pedido do dono), a fonte pontilhada em qualquer caixa, a HUD numa faixa, o velocímetro Compacto, e o desenho da pista com estação, clima e horário nas próximas corridas. Nada visto no jogo.
- **Controles (2026-12-03 e 2026-12-04):** o app sente a pista no controle pela telemetria: nos gatilhos adaptativos e na vibração do DualSense ([ADR-0026](adr/0026-gatilhos-e-vibracao-do-dualsense.md)) e nos quatro motores do controle Xbox e do Elite Série 2 ([ADR-0028](adr/0028-vibracao-do-controle-xbox.md)): travada e ABS, patinagem, aviso de troca no ponto ideal, zebras do lado certo e batidas.
- **Página do app no site (2026-12-05):** `/app/` (e `/en/app/`), com aba própria no menu. Pedido do dono: uma apresentação "no estilo" da página do FH Companion, com a identidade do site e uma pegada mais editorial, explicando cada funcionalidade com exemplos. A página abre com um layout de exemplo e quatro destaques (grátis, no PC, só dados oficiais, sem instalar). Depois vêm quatro capítulos: na pista, nos menus, depois da corrida e além da tela. Cada funcionalidade diz o problema que resolve e o que o app faz, com uma imagem e uma legenda. A página termina com como ligar, o que o app lê, as perguntas mais comuns e o download. Desde 2026-12-05, a pedido do dono, a abertura e as funcionalidades que acontecem no jogo mostram vídeos curtos das gravações dele, com cortes e zoom, no lugar das imagens de exemplo.
  - **Para quem e em que tom (decisão do dono, 2026-12-06):** a página fala primeiro, mas não só, com quem é leigo em telemetria e quer evoluir como piloto; quem já entende de telemetria reconhece o valor sozinho. O tom é de venda, *"sem falsas promessas nem exageros, mas com foco no potencial"*: cada funcionalidade diz o que o jogador ganha, e não só o que ela mostra. Os termos são os do público: "overlays" (não "caixas", que é como chamamos aqui dentro) e "barra de delta". A página evita citar outros programas pelo nome. "Sinta o limite" (a resposta tátil no controle; desde 2026-12-23 a página diz que funciona com DualSense e Xbox, que o dono testou) é uma funcionalidade inteira do capítulo "Na pista", apresentada pelo que o jogador sente, e não pelo controle, porque a ideia é levá-la a todo tipo de controle. O último capítulo passou a se chamar "Do seu jeito".
  - **As imagens** que sobraram (voltas, vibração, OBS e Início) são do próprio app, tiradas com o `--preview` e o `--preview-window`, com o selo "No app". As voltas da lista são voltas reais do dono, só de carros que o app sabe nomear. Os vídeos são do jogo, das gravações do dono, sem gamertags ([ADR-0010](adr/0010-politica-de-fontes.md)). A análise 3D ganhou em 2026-12-07 um vídeo da janela do app, gravado pelo dono com duas voltas reais dele, também com o selo "No app".
- **Só PC por enquanto,** com o jogo em janela sem bordas. Para quem joga no PC e transmite para um tablet Android (Sunshine e Moonlight), há desde 2026-12-14 um app pequeno no tablet (ainda não publicado) que vibra o controle pareado nele, com os efeitos calculados pelo app do PC ([ADR-0038](adr/0038-vibracao-no-tablet-durante-o-streaming.md)). Uma segunda tela para o console fica para depois.

## 6. Fases

| Fase | Entrega | Critério de pronto |
|---|---|---|
| **0. Fundação** | Repositório, CI, schemas, lista mestre de carros, adaptadores das fontes Google, i18n base | `pnpm sync` gera dados válidos de todas as fontes Google; CI verde |
| **1. Lançamento** | M1–M9 (M8 com curadoria só por regras); M10, M12 e M13 no ar com o primeiro conteúdo; PT-BR + EN | Site público, sincronização de hora em hora sem intervenção por 2 semanas |
| **1.5. Curadoria com IA** | Rotina semanal que enriquece as sugestões da playlist via Pull Request | 4 semanas seguidas de PRs válidos |
| **2. Expansão** | M11 completo, M14 (se houver fonte), mais guias, acessórios e fontes de tunadores | — |
| **3. Comunidade** | M15 | Ver [ADR-0002](adr/0002-site-estatico-sem-banco.md) (reavaliar banco) |

**Por que o lançamento é definido pelo núcleo automático:** conteúdo editorial nunca "fica pronto" e cresce continuamente.
O que faz o jogador voltar toda semana são os dados vivos: tunes, meta e playlist.

## 7. Requisitos não funcionais

| Requisito | Meta |
|---|---|
| Frescor dos dados | Fontes de tunes sincronizadas a cada 1 h; playlist a cada 6 h, com checagem reforçada na virada semanal (quinta-feira) |
| Desempenho | Páginas estáticas; LCP < 2,5 s em 4G |
| Mobile-first | Uso típico: celular ao lado do console/PC |
| Acessibilidade | WCAG 2.1 AA básico: contraste, navegação por teclado, rótulos |
| SEO | Uma URL por carro, tunador e evento; `hreflang` PT/EN; sitemap |
| Custo | R$ 0 de infraestrutura na v1 (exceto domínio) |
| Privacidade | Sem login na v1; analytics sem cookies (ex.: Cloudflare Web Analytics) |
| Direitos | Nada de artes, logos ou textos de terceiros; fatos (nomes de eventos, restrições) apresentados em diagramação própria, com link para a fonte ([ADR-0010](adr/0010-politica-de-fontes.md)) |
| Licença | Código sob a PolyForm Noncommercial 1.0.0 (uso não comercial), em nome de danielversiani; textos, guias e imagens próprios com todos os direitos reservados; o que é de terceiros fica com os donos ([ADR-0032](adr/0032-licenca-polyform-noncommercial.md)) |

## 8. Nome e identidade

- **Nome:** Forza Paddock (2026-11-08). Não fica preso a um jogo da série. Usa "Forza" de forma referencial: risco pequeno de a Microsoft pedir troca de nome ou do domínio, aceito pelo dono. Domínio ainda não comprado (opções: `.com.br`, `.com`, `.gg`). Nomes anteriores: FH6 Hub (provisório), `everythingforza.gg`.
- **Risco de marca:** "Forza" é marca registrada da Microsoft. Muitos sites de fãs usam o termo, mas um domínio com a marca tem mais risco de contestação do que um nome genérico. Não é parecer jurídico; vale considerar na escolha.
- **Candidatos sem a marca** (sem registro DNS em 2026-11-07, o que *sugere* que estão livres; confirmar no registrador):
  `sharecode.gg`, `sharecodes.gg`, `tunehub.gg`, `tunecodes.gg`, `tuneboard.gg`, `metagarage.gg`, `wristband.gg`, `festivalhq.gg`, `garage998.gg`.
  Já registrados: `horizonhub.gg`, `metagarage.com`, `pitcrew.gg`.
- **Identidade visual:** a definir. Referência funcional: fh6meta, com ajustes de estilo.

## 9. Métricas de sucesso (indicativas)

| Métrica | Meta |
|---|---|
| Cobertura | > 90% dos carros do jogo com pelo menos 1 tune com share code |
| Frescor | Atraso médio entre mudança na fonte e no site < 2 h |
| Saúde | Nenhuma fonte com falha por mais de 24 h |
| Uso | Visitantes semanais; pico de retorno às quintas (virada da playlist) |

## 10. Questões em aberto

| # | Questão | Impacto | Dono |
|---|---|---|---|
| Q1 | **Team Wars:** o que é exatamente (modo do jogo? evento da comunidade?) e onde os combos são registrados? Não foi encontrada referência a um modo com esse nome no FH6. Os modos online documentados são Eliminator, Hide & Seek, Touge Showdown e Horizon Drift | Define se M14 é viável | Daniel |
| Q2 | Nome e domínio | Branding, SEO | Daniel |
| Q3 | Repositório público ou privado | Custo de GitHub Actions ([ADR-0004](adr/0004-github-como-fonte-da-verdade.md)) | Daniel |
| Q4 | ~~Autorização dos tunadores~~ Resolvida pelo [ADR-0016](adr/0016-fontes-publicas-com-opcao-de-saida.md): fontes públicas com crédito e saída a pedido | — | — |
| Q5 | Definição exata da categoria **Meme** | Curadoria ([CURATION.md](CURATION.md)) | Daniel |
| Q6 | Identidade visual | Front-end | Daniel |
