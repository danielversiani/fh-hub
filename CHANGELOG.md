# Changelog

Mudanças relevantes do projeto (código, schema de dados, decisões). Mudanças de **dados** das fontes não entram aqui; ficam no histórico do Git e no changelog gerado pelo site.

Formato baseado em [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/).

## [Não lançado]

### Corrigido
- 2026-12-03: **Playlist nova sem entrar no site** (avisado pelo dono, na estreia da Série 8 "Horizon Holidays"). Eram dois atrasos somados:
  - o forza.net ainda não tinha publicado a semana nova na tabela oficial (às 17:07 UTC, 2 h 37 min depois da virada, a página dizia "City Life - Spring … through December 3");
  - o `sync` agendado "de hora em hora" roda só umas 3 vezes por dia no GitHub (8 h entre execuções em média) e estava havia 25 h sem rodar. Mesmo com o forza.net em dia, a semana nova podia levar um dia para chegar.

  Agora, de 48 h antes do fim da semana até a semana nova aparecer, a execução do `sync` fica de vigia: lê a playlist do forza.net a cada 30 min, repete o sync completo a cada 2 h e começa sozinha a execução seguinte (`.github/scripts/sync.sh`, `pnpm playlist:watch`). No dia da virada, o site também passa para a semana nova às 14:30 UTC em vez de só no dia seguinte, quando a tabela já tem as datas dela. Ver [RUNBOOK §1b](docs/RUNBOOK.md#1b-a-playlist-nova-não-apareceu-no-site).
- 2026-12-01: **App: caixas de tunes e de notas piscando nos menus** (apontado pelo dono; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)): uma caixa em cima do nome do carro ou do tune escondia o que o app precisa ler. Agora o app lê o jogo por trás das próprias caixas. Também lê menos vezes quando nada muda e só esconde a caixa depois de duas leituras ruins seguidas. Falta conferir no jogo.
- 2026-11-30: **App: voltas antigas apagadas sem avisar** ([ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)): a cada volta gravada, o app apagava as mais antigas e guardava só as 200 mais recentes. Agora ele guarda todas, e só o jogador apaga. A 0.1.0-beta.1 ainda tem esse limite.
- 2026-11-30: **App: caixas distorcidas no OBS em cenas 21:9** (apontado pelo dono, com uma cena de 3440 × 1440):
  - **tamanhos novos** em "Tamanho da cena do OBS": 2560 × 1080, 3440 × 1440 e 3840 × 1600 (21:9), e 3840 × 1080 e 5120 × 1440 (32:9), além dos 16:9;
  - **a página do OBS nunca estica uma caixa:** com o tamanho errado no app, ela mantém a forma e continua do mesmo lado da tela. Antes, a barra de delta e o velocímetro ficavam 34% mais largos numa cena 21:9 com um tamanho 16:9;
  - **a imagem da tela** só vai para o OBS quando tem a mesma proporção; senão, a caixa é desenhada de novo.
- 2026-11-28: **App: caixas travando no OBS** (o dono viu as caixas "a uns 6 quadros por segundo" nas gravações):
  - o PNG de cada caixa é feito numa linha própria, com um codificador rápido, e a tela do app só copia a imagem;
  - cada página do OBS recebe todas as caixas por uma conexão só. O navegador abre no máximo 6 por endereço, e um preset com mais caixas deixava algumas paradas;
  - a imagem da tela vai direto para o OBS quando é pelo menos do mesmo tamanho, sem desenhar a caixa duas vezes;
  - as caixas comuns passaram de 21 para cerca de 32 imagens por segundo;
  - o app pede ao Windows para não deixá-lo mais lento em segundo plano;
  - o cartão do OBS mostra as imagens por segundo de cada caixa.

  Medido sem o jogo (`--obs-bench`); ainda falta conferir com o jogo e o OBS gravando.
- 2026-11-28: **App: tamanhos da cena do OBS ilegíveis** (dono): os botões "1280 × 720", "1920 × 1080" e "2560 × 1440" cortavam o texto. Cada opção agora tem a largura do próprio texto.
- 2026-11-27: **App: sprints e a última volta dos circuitos entram na hora** (apontado pelo dono): na chegada, o jogo só manda "corrida parada", sem mudar o número da volta. O app tratava isso como pausa e só gravava quando você saía do evento ou começava outro. A última volta de um circuito às vezes se perdia. Agora a rota completa (cerca de 5.950 unidades) mais 3 s de "corrida parada" contam como a chegada. A aproximação antes do "GO" não vira mais um registro de 40 m.
- 2026-11-27: **App: caixa de tunes presa no carro anterior** (apontado pelo dono): a captura da tela pegava a própria caixa, e a faixa verde-limão dela passava pela moldura do cartão marcado. Agora o app apaga as próprias caixas da captura, e a moldura precisa ser um retângulo vazado de verdade.
- 2026-11-27: **Análise 3D: pedais em duas cortinas** (dono): o acelerador e o freio têm cada um a sua cortina, verde e vermelha, que se sobrepõem quando os dois são usados juntos. Antes, uma cortina só mostrava o maior dos dois.
- 2026-11-27: **App: delta, presets e análise 3D**, apontados pelo dono nos primeiros testes no jogo ([ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **Corrida ou mundo aberto:** o app passa a usar o relógio da volta, que só corre num evento. Antes usava o tempo de corrida, que também corre no mundo aberto, e por isso a caixa de delta continuava correndo fora do evento.
  - **"Distância percorrida" do jogo:** não está em metros. Toda volta dá cerca de 5.950 em qualquer circuito, como o FH Companion já tinha medido e as voltas do dono confirmaram. O app passa a usá-la só como "onde" na volta, e os metros saem das posições.
  - **Pausa e rewind:** a volta fica esperando na pausa. No rewind, o app acha o ponto da volta em que o relógio marcava o mesmo tempo e continua dali, inclusive num rewind para antes da linha. Antes, o rewind descartava a volta.
  - **Quando o delta some:** reinício ou próxima corrida (o relógio volta a zero), 150 m dirigindo no mundo aberto, uma viagem rápida (o carro aparece longe) ou troca de carro.
  - **App aberto no meio da volta:** o delta aparece assim que o carro está no caminho de uma volta sua já gravada.
  - **Fim da volta:** o delta não some mais nos últimos metros antes da linha.
  - **Posição das caixas:** cada mudança no modo de edição é salva na hora. O botão "Salvar", que era fácil de esquecer, saiu.
  - **Análise 3D:**
    - a altura da cortina acompanha o tamanho da pista no mapa. Antes ela era calculada pela "distância" do jogo, igual em todas as pistas, e ficava enorme numa pista curta;
    - a lista de voltas fica agrupada por pista e carro, e a volta B só oferece voltas da mesma pista;
    - ao trocar de pista, a câmera vai até ela;
    - cada volta nova guarda também o comprimento em metros.
  - **Gravar diagnóstico:** uma opção nova grava os pacotes do jogo como chegam, só no PC, para conferir o que o jogo manda numa pausa, num rewind e no mundo aberto.

- 2026-11-22: **Dados da tabela de Noa Miyako** (caso do Rallye Golf, apontado pelo dono):
  - **Dificuldade:** 中等 aparecia como "Fácil"; agora é "Médio" ([ADR-0020](docs/adr/0020-recomendacoes-do-forza-paddock.md)). Afeta 129 linhas.
  - **Células de texto formatado:** o leitor da planilha (QQ Docs) agora entende o texto formatado. Entram 268 observações que estavam de fora e 48 linhas do ranking cujo nome do carro estava formatado. As observações novas foram traduzidas ([ADR-0014](docs/adr/0014-traducao-dos-textos-das-fontes.md)), e as pistas Irokawa, Satta, Tateyama, Ito, Rurikoji, Nangan e Chiheisen passam a ser reconhecidas nos tempos.
  - **Versão nova de uma tune:** quando a aba de atualizações registra uma tune mais nova que a data do código mostrado, o cartão avisa que o código pode ser da versão anterior e indica o gamertag (6 tunes hoje, entre elas a do Golf).
  - **Datas das tunes** (dono, mesmo dia): a data da tune aparecia como "atualizada em" e se confundia com as atualizações das planilhas. Agora ela fica no campo "Publicada" do cartão. Nas novidades, a tune da atualização aparece em destaque com a data da mudança na planilha, inclusive quando o código vem de outra fonte (o Golf de CaiGou YYY). O aviso de versão nova também aparece nas listas de tunes, e uma tune publicada na semana anterior à atualização conta como a versão nova.
  - **Novidades só com as tunes da lista** (dono, mesmo dia): ao abrir a novidade de uma planilha, aparecem só as tunes que aquela planilha lista para o carro. As de outras fontes ficam na página do carro.
- 2026-11-22: **Traçado otimizado da Shirakawa na T4 e na T7**, a partir do desenho do dono ([ADR-0023](docs/adr/0023-esbocos-de-pista-pelo-mapa.md)): nas duas curvas, a linha vem encostada no lado de fora e vira só no começo da curva, em vez de cruzar cedo e colar no lado de dentro. A saída da T4 é a mesma do "curva a curva". Na T7, ela atravessa a T6 para a direita, segue o muro e faz o ápice na borda do asfalto. A dica da curva 4 no guia ganhou essa orientação.

### Alterado
- 2026-11-29: **Modelo 3D das pistas no visual escuro do app** (dono: "sem o verde e o azul"; [ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)): chão quase preto que some ao longe e céu do preto no horizonte ao cinza escuro no alto, no lugar do chão verde e do céu azul. A grama da beira da pista também ficou escura; a pista e o cenário mantêm as cores.
- 2026-11-29: **App mais leve no jogo** (dono: perdia 15 a 20 fps com o app ligado; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **OBS aberto sem gravar:** a página `/layout` (ou `/box/…`) só pede a velocidade total quando o OBS grava, transmite ou está com o replay buffer ou a câmera virtual ligados. Fora disso, 2 imagens por segundo por caixa, o bastante para posicionar. Antes, com o OBS só aberto, o app fazia mais de 200 PNGs por segundo e o navegador do OBS desenhava todos;
  - **cada caixa** é desenhada direto na imagem da própria janela, e um quadro igual ao da tela não é mandado de novo;
  - **caixas que mudam pouco** (carro, tunes, notas, pneus, escorregamento) são desenhadas menos vezes por segundo;
  - **barra de delta e radar:** o que não se mexe é desenhado uma vez e guardado (a imagem continua idêntica, conferido pixel por pixel);
  - **prévias da janela** param quando o jogo está na frente;
  - medido na tela do dono: desenhar as caixas dirigindo caiu de cerca de 570 a 770 ms de processador por segundo para 160 a 380 ms. O fps no jogo não foi medido;
  - `--perf-bench` mede o custo de cada caixa do preset na tela do jogador.
- 2026-11-29: **App: a lista "pra fazer depois" do dono** ([ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **modelos da barra de delta:** a régua espelhada continua o padrão; entram as duas réguas e a régua com marcador (os mockups "B" e "C"), a barra cheia e a compacta;
  - **radar do fantasma:** uma caixa nova com a referência da barra vista de cima, sozinha ou junto com a barra, configurada na página Delta. O fantasma 3D dentro do jogo ficou de fora (câmera de perseguição);
  - **modelos da caixa de pedais:** telemetria (o padrão), clássico (a primeira caixa) e volante e pedais;
  - **pneus:** em volta do carro visto de cima, com o contorno da aderência, ou a grade de antes;
  - **escorregamento:** só avisa quando o escorregão vale (custa velocidade fora do freio, passa bem do limite ou dura), mostra quanto custou e as rodas que escorregam, com sensibilidade e tipos à escolha;
  - **subidas e descidas na troca de marcha:** as luzes se antecipam pela subida da rotação, e numa subida que tira velocidade a seta de reduzir vem mais cedo. O ponto de troca continua o da curva do motor.
- 2026-11-29: **Análise 3D: linha do topo das cortinas fina** (dono: "muito grossas"): virou uma linha de 1,6 px na tela, firme e um pouco mais clara que a cortina, em qualquer zoom.
- 2026-11-28: **App: Início com as novidades das tabelas de tunes** (pedido do dono): no lugar da leitura ao vivo, a página mostra o mesmo resumo da página inicial do site, como uma lista no estilo do fh6meta: data, o que mudou, carro, classe e piso, antes → depois e tunadores. Clicar numa linha abre o carro no site. Para isso:
  - o resumo saiu da página inicial para `src/lib/news.ts`, usado pela página e por um arquivo novo, `/data/news.json`;
  - o app baixa esse arquivo ao abrir e guarda a última cópia.

  **Só funciona depois que o site for publicado com esse arquivo**; antes disso, o Início diz que ainda não tem as novidades.
- 2026-11-28: **App: caixa "Carro atual" com o nome e o tune** (pedido do dono): mostra o nome do carro com o ano (quando o app já aprendeu o número dele) e, embaixo, o tune provável, que é o último gravado no save para aquele carro, com o tunador e, se o site o lista, o código.
- 2026-11-28: **Análise 3D, pedidos do dono:**
  - **os carros:** uma seta para cada volta, A e B, onde cada uma estava no mesmo instante;
  - **linha do tempo:** comprida, com "Tocar", que repete até pausar, e velocidade de 0,25× a 4×;
  - **vários gráficos ao mesmo tempo:** cada cortina tem em cima uma linha sólida na própria cor, e a volta B vira uma linha tracejada;
  - **gráficos 2D** embaixo da pista, com a diferença de tempo, ao lado dos valores no ponto;
  - **lado a lado:** a volta A e a volta B em duas vistas que giram e aproximam juntas.
- 2026-11-28: **App: a caixa de pedais e volante ganhou o visual de uma referência do dono:**
  - o rótulo "TELEMETRIA" em pé;
  - o gráfico de acelerador e freio;
  - barras de embreagem, freio e acelerador;
  - um mostrador redondo com a marcha, a velocidade e o volante na borda.

  No preset padrão ela fica mais larga e mais baixa.
- 2026-11-28: **App: barra de delta mais fina e mais larga,** a partir de uma referência do dono:
  - traços finos com os segundos entre as fileiras;
  - nomes e tempos numa linha embaixo;
  - a letra Bahnschrift na largura normal;
  - uma sombra suave no lugar do contorno grosso.

  Ela vem com 40% da largura da tela.
- 2026-11-28: **App:** as voltas para a análise 3D não são mais guardadas sozinhas; agora é preciso gravar.
- 2026-11-28: **App:** a caixa "Delta da volta" virou a barra de delta. No preset padrão ela fica no alto, no meio, com 30% da largura da tela, e nunca fica menor que um quinto da largura.
- 2026-11-27: **App: janela nova, com cara de produto** (pedido do dono, com o Wisp como inspiração; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **organização do Wisp:** cabeçalho com o nome da página, uma pílula com o que o app está recebendo e o logo; páginas de cartões com um rótulo verde-limão, título e uma linha de explicação; chaves liga-desliga; e uma barra flutuante embaixo para trocar de página. Sugestão do agente, a confirmar com o dono;
  - **cantos retos, como no site** (escolha do dono, no lugar dos cantos redondos do Wisp): 2 px, com a sombra dura do site nos cartões e no botão verde-limão, a barra verde-limão à esquerda e títulos em maiúsculas. As caixas sobre o jogo e a análise 3D também ficaram com cantos retos;
  - **cores e letras do site:** fundo #0d0f10, cartões #16191b, destaque #caff02; títulos em Bahnschrift condensada (vem no Windows) e textos em Segoe UI. Barra de título e barras de rolagem escuras;
  - **seis páginas:** Início (velocidade, marcha, giro e pedais ao vivo, o carro, a situação e o delta; e cartões de overlays, última volta e conexão), Overlays (preset em uso, cada caixa com o que mostra, e os presets), Voltas (a análise 3D e as últimas voltas, cada uma com "Abrir", que abre a análise nessa volta), Notas (a antiga janela "Notas dos carros", agora uma página), Conexão (estado do Data Out, portas, como ligar no jogo, SimHub e diagnóstico) e Ajustes;
  - a análise 3D ganhou as mesmas cores, abas em pílula e a barra de título escura;
  - `--preview` grava uma imagem por página (`main-<página>.png`).
- 2026-11-25: **Abas por pulseira do "Comece aqui"**, revisadas pelo dono ([ADR-0024](docs/adr/0024-secao-de-guias-para-iniciantes.md)):
  - **corrida a corrida:** cada aba mostra o evento que vale a pulseira (o jogo define o carro) e as corridas que ela libera, pelo nome, com a restrição de cada uma (classe e grupo de carro) e um carro que entra nela. Depois vem uma caixa de tunes por carro, com as corridas em que ela serve;
  - os dados ficam em `data/guides/festival-races.yaml` (restrição e pulseira de 64 corridas, do guides4gamers), e a tabela sai de `<festival-races unlock="…">` (`src/lib/guide-races.ts`). Um teste confere se cada carro sugerido entra na restrição da corrida;
  - correções que isso trouxe: a verde libera corridas de classe B, não C e D; a azul já libera classe A; a amarela libera as primeiras corridas de classe B, uma para cada brinde; o Airfield Trail pede carro de rali (o Celica, não o Jimmy);
  - carros que o jogador já tem primeiro (iniciais, brindes, Ford GT, Beat, RS200); carro para comprar só quando nenhum dos seus entra. Escolhas do dono: Viper 2008, Audi R8 2013 ou Corvette 2020, Lancia Delta S4, Lexus LFA Forza Edition, Porsche 911 GT2 RS e Lotus Exige WTAC; City E-II com aviso; DLC só como menção; 787B e Tomica "mais tarde";
  - **caixas de tunes** (`src/lib/guide-picks.ts`): só tunes fáceis de guiar (powerbuilds e tunes marcados como difíceis ficam de fora). Vêm primeiro os tunes fixados (`pick`), depois as escolhas do Forza Paddock, os que mantêm a tração original e os fáceis; `skip` tira um tune da caixa. Cada tune diz se é escolha do Forza Paddock, se mantém ou troca a tração, qual pneu usa e se é fácil, quando a fonte informa;
  - nota sobre pneu de rali ou off-road nos dois pisos até a classe B, e o guia fala direto, sem "segundo as fontes";
  - 2026-11-26: o dono conferiu no jogo as corridas de asfalto (todas iguais à fonte). Entram o Nissan GT-R 2012 no Narai-Juku e no Satta Sprint, o Corvette Stingray 2020 como primeira opção no Ito Sprint e o Viper com o tune do LetzeLU no Hokubu Circuit; "Track Life" passa a ser só os tipos "Track"; o guia diz que corrida sem classe aceita qualquer classe, que as corridas de rua não têm restrição de carro e que os touge só travam a classe.

### Adicionado
- 2026-12-03: **Playlist provisória quando o forza.net atrasa** ([ADR-0027](docs/adr/0027-reservas-da-playlist.md), pedido do dono depois da estreia da Série 8). Se a tabela oficial ainda não tem a semana nova, o site a monta com reservas:
  - nome da série e datas do artigo oficial da série no forza.net (fonte nova `forza-series`);
  - os eventos com carro da aba da semana na planilha de LogikJ (`logikj-playlist`), com tipo, piso, nome e restrição, e as mesmas sugestões do Forza Paddock.

  A playlist e o início mostram o aviso "Eventos provisórios". A vigia da virada continua até a tabela oficial ter a semana, e ela substitui a provisória inteira. As diferenças entre cada reserva e o oficial ficam em `data/review/playlist-backup-diff.json`. Campo novo `backup` na temporada (`DATA_MODEL.md`); `pnpm playlist:watch` responde `idle`, `watch` ou `late`.
- 2026-12-03: **App 0.1.1-beta.2: aviso de versão nova e limpeza** (pedidos do dono; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md), [ADR-0026](docs/adr/0026-gatilhos-e-vibracao-do-dualsense.md)):
  - **aviso de versão nova:** o app pergunta ao site a versão mais nova, ao abrir e a cada 6 horas, no `/data/app.json` (novo, feito com o site a partir de `app/Directory.Build.props`). Quando há uma, o Início mostra um cartão com "Baixar a versão nova", e o rodapé mostra a versão. O app não se atualiza sozinho (sugestão minha). Vale da 0.1.1-beta.2 em diante;
  - **limpeza da página Controle:** saíram o laboratório de efeitos de gatilho, as amostras de vibração do corpo, a gravação do Race Element e a linha "Último envio dirigindo". O "Como usar sem o DSX" virou "Como ligar", e o texto do fim ficou curto, para o jogador;
  - **"Gravar diagnóstico"** foi da página Conexão para Ajustes → Suporte;
  - **modos de teste retirados:** `--see-through`, `--obs-demo`, `--obs-bench` e `--pad-probe`;
  - **página de download:** o DualSense entrou na lista do que o app tem.
- 2026-12-03: **App: vibrações de escorregamento no estilo do Race Element e gravação do Race Element** (pedido do dono; [ADR-0026](docs/adr/0026-gatilhos-e-vibracao-do-dualsense.md)):
  - **as vibrações de escorregamento:** o pulso do freio e o tremor da patinagem viraram vibrações que fazem o que o Race Element faz, medido na gravação do dono:
    - usam o escorregamento total do pneu (freada e curva juntas);
    - começam antes do limite (25% dele na dianteira ou na traseira);
    - ficam mais rápidas com a soma dos dois eixos: de 3 a 87 Hz no freio e de 6 a 96 Hz no acelerador.

    Na gravação, ligam e desligam como o Race Element em 100% dos pacotes, com a frequência a 2 ou 3 Hz da dele. Cada uma tem na página: onde começa em cada eixo, onde chega à frequência máxima, as duas frequências, a intensidade e o pedal mínimo;
  - **gravar o Race Element:** um cartão novo põe o app no meio, entre o Race Element e o DSX. Ele repassa tudo sem mudar o que o jogador sente e anota cada comando com a telemetria, para refazer e comparar os efeitos. O jogador troca a porta do DSX no Race Element para 6970 enquanto grava;
  - o `--preview` agora tira uma imagem por tela nas páginas muito longas.

  O dono gravou 13 minutos; a gravação guardava cada resposta do DSX e encheu os 200 MB, então agora guarda a resposta só quando ela muda. Falta o teste A/B no jogo.
- 2026-12-03: **App: efeitos ao vivo no DualSense** (etapa 2, aprovada pelo dono; [ADR-0026](docs/adr/0026-gatilhos-e-vibracao-do-dualsense.md), agora aceita). Com **Efeitos ao vivo** ligado na página Controle, o controle segue o carro pela telemetria:
  - **L2:** peso do freio e um pulso quando a roda trava ou o ABS age;
  - **R2:** peso leve, tremor quando a roda de tração patina e zumbido no limitador;
  - **corpo do controle:** zebras e bordas do lado delas, poças e batidas;
  - **opções desligadas no começo:** a troca de marcha e o ronco do motor, pedido do dono;
  - **asfalto liso não vibra**, também pedido do dono.

  Cada efeito tem liga/desliga e força, tudo salvo. O interruptor começa desligado.

  **Aviso de troca e ajuste fino** (segundo teste do dono):
  - o zumbido no limitador virou um aviso de troca no ponto ideal, aprendido por carro, no R2, no corpo ou nos dois;
  - cada efeito que vibra ganhou frequência, além da força;
  - um botão por efeito o toca fora da pista;
  - a página mostra o que o app mandou para os gatilhos com o carro andando e avisa para desligar os efeitos de gatilho do próprio jogo, que podem apagar os do app.

  **Freio progressivo:** depois do primeiro teste no jogo, em que o dono sentiu o freio "fixo num ponto pré-determinado", o peso do freio virou uma curva até o "peso no fim do curso", com um ajuste de "Curva progressiva", também no laboratório. O peso padrão subiu para 75%. Os gatilhos ficam livres nos menus, nas pausas, após 2 s sem telemetria e ao fechar, e a página avisa se o DSX está aberto. Falta testar no jogo.
- 2026-12-02: **App: laboratório do controle DualSense** (pedido do dono; [ADR-0026](docs/adr/0026-gatilhos-e-vibracao-do-dualsense.md), proposta): a página nova **Controle** testa, fora do jogo, efeitos nos gatilhos L2 e R2 (freio que endurece, parede no ponto de travar, ABS, patinagem, peso no acelerador) e oito amostras de vibração do corpo, com força e intensidade. O app só escreve no controle quando o jogador aperta um botão e mexe só nos gatilhos; a vibração do corpo toca como som nos canais 3 e 4, só pelo cabo. Inclui o passo a passo do teste sem o DSX e `--pad-probe`, que procura o controle sem escrever nele. A barra de páginas agora estreita as vagas para caber na janela mais estreita. Testado pelo dono em 2026-12-03 com o DualSense Edge pelo USB: gatilhos e vibração funcionam e, com o DSX fechado, o jogo recebe o controle e o efeito continua nos gatilhos. A página avisa quando a placa de som do controle está desligada no Windows.
- 2026-11-30: **App: todas as voltas, favoritas e limpeza** (pedidos do dono; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **página Voltas com todas as voltas** (antes, só as 15 últimas), por pista, com filtros de pista, carro e favoritas, quantas são e quanto espaço ocupam;
  - **favoritas:** uma estrela em cada volta, na lista e na análise 3D;
  - **"Limpar voltas"**, no lugar de "Apagar todas": guarda as favoritas e a melhor volta de cada carro em cada pista (dá para desmarcar cada opção) e mostra antes quantas voltas vão e quanto espaço isso libera;
  - **análise 3D:** botões para marcar como favorita, enviar (só na versão Colaborador) e apagar cada volta, e o nome do carro quando o app o conhece;
  - **apagar uma volta** agora pede confirmação;
  - **linha fina entre as opções** em todas as páginas, para seguir cada uma da esquerda à direita em tela cheia;
  - `--preview` também desenha o app na menor janela e em tela larga, com voltas de outra pasta e em outro idioma (`--lang`).
- 2026-11-30: **App para Windows em beta no site** ([ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **página `/app/`** (e `/en/app/`), ligada pelo Paddock Lab, com o download da versão 0.1.0-beta.1, a configuração do jogo, o que o app faz e o que ele lê e nunca faz;
  - **página dos colaboradores,** fora do menu, do mapa do site e dos buscadores, com o download da versão Colaborador e o passo a passo para enviar voltas;
  - **releases do GitHub:** uma marca `app-v<versão>` faz o workflow `app` publicar os dois `.exe`, e os botões do site apontam para a release mais nova;
  - **`/data/news.json`:** as novidades das listas de referência, que a página inicial do app mostra, agora vão ao ar com o site.
- 2026-11-30: **Recebimento de voltas de colaboradores no site** ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md), etapa 5):
  - **`worker/`:** o site recebe as voltas em `/api/collab/*`, num Worker do Cloudflare com Workers KV. É a única parte não estática do site, e o resto continua servido como arquivos;
  - **`pnpm collab`:** o dono convida (`invite`), lista (`invites`), cancela (`revoke`), baixa as voltas para `collab-inbox/<rota>/` (`pull`, fora do Git) e as apaga do servidor (`delete`). O nome de quem enviou fica interno;
  - **`pnpm collab:local`:** um recebimento de teste no próprio PC;
  - **no Cloudflare:** o namespace KV `forzapaddock-collab`. A chave do dono fica só no `.env` dele, e o site guarda apenas a impressão digital dela (SHA-256, no `wrangler.jsonc`) ([RUNBOOK §3e2](docs/RUNBOOK.md));
  - **`/api/collab/status`:** diz se o armazenamento e a chave estão ligados, sem mostrar valores.
- 2026-11-30: **Versão Colaborador do app e escolha de idioma** ([ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md), item 3):
  - **idioma do app:** Automático, Português ou English, em Ajustes, nas duas versões;
  - **`ForzaPaddockColaborador.exe`:** o colaborador cola o código de convite e envia a volta que quiser, como "minha volta" ou "benchmark" (em cima da linha de traçado do jogo), com uma observação. A versão pública não inclui o código de envio.
- 2026-11-28: **App: as caixas no OBS,** como no SimHub (pedido do dono):
  - um link por caixa para uma fonte "Navegador" do OBS, e um link com todas as caixas do preset nos seus lugares, numa camada só, com fundo transparente;
  - dá para deixar as caixas só no OBS, sem elas na tela, e para aceitar o OBS de um segundo PC da rede.
- 2026-11-28: **App: caixa de fundo configurável** para as caixas: caixa, sombra suave ou nada, com opacidade, cor, borda e espessura, faixa lima e cantos. A barra de delta tem a sua, sem caixa por padrão.
- 2026-11-28: **App: gravar voltas para a análise 3D só quando você quiser,** com um botão e um atalho que funciona com o jogo na frente (Ctrl+Alt+R por padrão, configurável). Um aviso aparece sobre o jogo. Também dá para apagar uma volta, ou todas.
- 2026-11-28: **App: troca de marcha pela curva do motor** (pedido do dono: seguir o torque e a potência, não porcentagens fixas):
  - **o velocímetro aprende,** para cada carro e tune, a potência e o torque com o acelerador no fundo e a relação de cada marcha. Isso fica guardado no PC, em `engines.json`;
  - **a seta verde** aparece onde a marcha seguinte passa a puxar mais forte, e **a nova seta azul** quando uma marcha abaixo puxaria bem mais;
  - **as luzes de troca** enchem pela faixa ideal de cada marcha e piscam no ponto de troca;
  - **um gráfico novo na página Velocímetro** mostra a curva, os picos e o ponto de troca de cada marcha;
  - até a curva ficar pronta, vale a zona vermelha do design, como antes.
- 2026-11-28: **App: barra de delta nova** (pedido do dono; ele escolheu o desenho "A" entre três mockups; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **uma régua horizontal** cujos traços acendem com brilho neon do zero até o delta, e o número anda por ela;
  - **duas referências com nome:** embaixo, a melhor volta da sessão (desde que o app abriu); em cima, à escolha, o seu melhor com este carro, com qualquer carro ou a volta anterior;
  - **a volta estimada,** menor, embaixo de tudo;
  - **sem caixa por padrão;** fundo, cores, escala, casas decimais, brilho, contorno e o jeito de acender são escolhas do jogador, na página nova "Delta", com prévia ao vivo. O vermelho do padrão virou um coral mais legível, e há cinco pares de cores prontos.
- 2026-11-28: **App: velocímetro configurável** (pedido do dono, "no estilo do FH Companion, com várias opções"; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **uma caixa nova sobre o jogo,** ligada na página nova "Velocímetro". Ela tem um relógio próprio de 60 (ou 30) quadros por segundo, e o ponteiro anda suave entre os pacotes;
  - **seis formatos:** mostrador redondo, arco, barra, coluna, painel digital e dois mostradores;
  - **13 estilos prontos** (entre eles um no visual do site) e **dez temas de cores**;
  - **um editor com seis seções:** mostrador, cores, luz e movimento, moldura e letra, e o que mostra (velocidade, marcha, seta de troca, rotação, luzes de troca, potência, turbo, pedais, luzes TC, ABS e STAB, relógio). Mexer em um estilo pronto cria uma cópia sua; os designs ficam em `speedometers/`, e dá para importar e exportar;
  - **as luzes TC, ABS e STAB** usam os limites medidos pelo FH Companion, com um controle de sensibilidade para cada uma, que pode ser guardado por carro;
  - unidades km/h ou mph e cv, hp ou kW.
- 2026-11-27: **App: caixa "Carro, tune e notas", janela de notas e mais na caixa de tunes** (pedidos do dono, [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **caixa nova:** o carro marcado, o tune que provavelmente está nele (o último que o jogo gravou no save) e as notas do jogador sobre o carro e sobre esse tune;
  - **janela "Notas dos carros":** busca entre os carros do site, um atalho para o carro que está na tela e notas por carro e por tune, salvas na hora;
  - **caixa de tunes:** mostra no topo o tune que está no carro e, em cada tune, de qual planilha ele vem (Noa, Kleis, Attax Johnson, Letz…);
  - **"Car Select":** a escolha de carro antes de um evento também é reconhecida;
  - **save do jogo:** o app lê só os cabeçalhos dos tunes baixados, sem escrever nada, e aprende o número de cada carro no jogo.
- 2026-11-27: **App: leitura da tela e caixa de tunes** (início da etapa 3 do [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md), com os prints do dono):
  - nos menus, o app lê a tela com o OCR do Windows, sem guardar a imagem. Ele reconhece a lista de carros, pelo cartão marcado com a moldura verde-limão, e a tela de tunes, onde lê o nome do tune, o carro e o criador;
  - a caixa nova "Tunes do Forza Paddock" mostra os tunes do site para o carro, com a escolha do Forza Paddock primeiro e o código de compartilhamento. Na tela de tunes, ela diz se o tune mostrado está no site;
  - os dados vêm do `/data/browse.json` do site, baixado quando o app abre e guardado para usar sem internet;
  - por enquanto só com o jogo em inglês; faltam os prints em português.
- 2026-11-26: **App Forza Paddock para Windows, etapa 1 (protótipo)** ([ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md), aceito pelo dono no mesmo dia):
  - **caixas sobre o jogo, em presets:** o jogador posiciona e redimensiona as caixas e salva o preset. Depois de "Carregar preset", cada caixa aparece e some sozinha conforme a situação. Há as opções de abrir com o Windows e de carregar o preset ao abrir;
  - **caixas de telemetria:** delta da volta (contra a melhor volta ou corrida do próprio jogador, com o mesmo carro e classe, guardada só no PC dele), gráfico de pedais e volante, pneus (temperatura e aderência), escorregamento (patinando, travando, saindo de frente ou de traseira) e o carro atual (número, classe, PI e tração);
  - **Data Out:** o app recebe só do próprio PC e repassa para outra porta (SimHub). Ele recusa uma porta que outro programa já usa, em vez de tomar os pacotes dele;
  - **um único `.exe` de cerca de 90 KB,** sem instalar nada (.NET Framework 4.8), com testes em xUnit e CI própria (`app.yml`);
  - "Testar sem o jogo", e as opções `--preview` e `--send-demo` para revisar e testar sem o jogo.
- 2026-11-26: **Análise 3D das voltas no app** (pedido do dono, [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **gravador:** toda volta ou corrida terminada fica salva no PC do jogador com todos os canais a cada cerca de 2 m (as 200 mais recentes);
  - **o gráfico:** a pista em 3D, com uma "cortina" de telemetria ao longo da borda. A altura e a cor mostram pedais, equilíbrio, giro, guinada, pneus dianteiros, pneus traseiros ou velocidade (teclas 1 a 7);
  - **comparação:** duas voltas, A em azul e B em laranja, com um cursor que mostra os valores e a diferença de tempo no ponto;
  - **uma página para o app e o site:** a página fica em `src/telemetry3d/` (three.js) e roda no app pelo WebView2. As DLLs dela e o script vão dentro do `.exe` (cerca de 2 MB);
  - `--preview-3d` grava três voltas inventadas e salva imagens da análise.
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
