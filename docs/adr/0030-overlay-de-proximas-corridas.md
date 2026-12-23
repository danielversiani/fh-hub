# 0030. O overlay de próximas corridas

- **Status:** Aceita (o dono aprovou em 2026-12-04: "Pode começar")
- **Data:** 2026-12-04
- **Relacionada a:** [ADR-0025](0025-app-de-overlays-no-jogo.md) (o app, as caixas sobre o jogo e a leitura da tela) e [ADR-0021](0021-pistas-pela-telemetria.md) (os formatos das rotas e o reconhecimento pelo trajeto).

## Contexto

Pedido do dono em 2026-12-04: _"Criar um overlay de próximas corridas como tem no outro app, o Companion"_. No mesmo dia, o dono completou que, no FH6, as rotas de um campeonato (a feita, a de agora e a próxima) **só aparecem nas telas de carregamento do jogo**. Os prints que ele mandou depois mostraram outra coisa (abaixo): a lista aparece na tela de inscrição, e a corrida da vez, na tela antes da largada.

O que se sabe hoje:

- **O que o FH Companion faz** (pelo README dele, lido em 2026-12-04; app MIT): na tela de inscrição do Horizon Play, ele lê na tela as três rotas oferecidas e a classe. Depois mostra um quadro por rota, com o desenho dela, que vem das voltas do próprio jogador ou da imagem do mapa de Rivals do jogo. Num campeonato, cada rota ganha a cor do estado: feita, agora ou próxima. Os quadros somem quando a corrida começa, ou depois de um tempo que o jogador escolhe. Ele também tem um "o que dirigir", com carros ranqueados pelo site dele.
- **O que o Forza Paddock já tem:**
  - a leitura da tela do jogo com o OCR do Windows, só na memória e só nos menus (hoje, para a caixa de tunes e a de notas);
  - **91 rotas com nome, tipo (circuito ou sprint) e formato** (`Data/routes.json`, do ADR-0021): traçados nossos, feitos a partir das imagens públicas das rotas, dos traçados medidos e das voltas do dono. **Mas só 14 delas têm os pontos em ordem, prontos para desenhar** (medido em 2026-12-04: nenhum salto maior que 2% do tamanho da rota). As outras 77 são nuvens de pontos fora de ordem: servem para reconhecer a rota, não para desenhar uma linha. Também não guardam o comprimento;
  - as melhores voltas do jogador por carro e rota, com o tempo e o caminho (ADR-0025);
  - o reconhecimento da rota pelo formato do trajeto, quando a volta termina (ADR-0021).
- **O que os prints do dono mostram** (2026-12-04, sete telas, jogo em inglês, em 16:9):
  - **a tela de inscrição** ("Event Sign Up"): uma faixa lima diz o campeonato, a corrida em que o jogador entra e o total ("Joining Horizon Play Racing 2/3 - 43.3 KM"). Embaixo vêm as três rotas em ordem, cada uma com o número (01 a 03), o nome, o comprimento total e as voltas ("8.1 KM - 3 LAPS"; num sprint, só os km), e a estação, a hora e o clima. À direita, o estado: "Up Next" na próxima e "In Progress" na corrida que já começou sem o jogador (entrando na 2/3, a 01 fica escura, "In Progress"). No cartão ao lado, a letra da classe ("A"); embaixo, o cronômetro "Select Your Car";
  - **a tela antes da largada** (o lobby): o nome da rota no alto, "Event 2/3", o tipo ("Circuit Race"), as voltas e o comprimento de uma volta ("3 Laps - 2.7 km"), a classe com o PI ("A 700"), a lista de pilotos com os nomes e os carros, e o mapa do jogo;
  - **sem nada da rota:** as telas de carregamento (o "H" em fundo verde e a paisagem com uma estatística), a viagem rápida, o pódio e o carro na vitrine. **A lista das rotas não aparece nas telas de carregamento,** ao contrário do que se pensava;
  - **os cinco nomes dos prints** (Legend Island Circuit, Daikoku Circuit, Highway Circuit, Seaside Park Sprint e Shikisai Sprint) **batem exatamente com os de `routes.json`**. Três deles estão entre as 14 rotas que dá para desenhar. Alguns nomes contêm outros ("Legend Island Circuit" e "Legend Island Cross Country Circuit"), então a comparação precisa preferir o nome inteiro;
  - **o espaço livre:** em 16:9 as telas do jogo ocupam o meio e sobram as faixas dos lados (cerca de um sexto da largura de cada lado na inscrição). Em tela larga sobra mais. As caixas do app já aparecem sobre esses menus nos prints.
- **Fora do alcance** (regras do projeto): a imagem do mapa de Rivals do jogo, os rankings e os IDs de carro do Companion, e qualquer acesso a servidores do jogo.

## Decisão

Cada item diz se é **pedido** do dono ou **sugestão** do agente. Tudo aqui espera a aprovação do dono.

1. **Uma caixa nova, "Próximas corridas"** (pedido), ligada e posicionada como as outras caixas, com a caixa de fundo comum. Não vem no preset padrão (sugestão).
2. **De onde vêm as rotas** (sugestão, a partir do pedido):
   - **na tela de inscrição,** a lista das rotas, na ordem, com o comprimento, as voltas e a próxima ("Up Next");
   - **na tela antes de cada largada,** "Event N/3" e o nome dizem qual é a de agora; as de antes viram feitas. As telas de carregamento e o pódio não têm nada da rota: o quadro só continua como estava (o pedido do dono era ler nas telas de carregamento; os prints mostraram que a informação está nessas duas telas);
   - **quando o jogador entra no meio** ("Joining 2/3"), a corrida "In Progress" fica como **não corrida**, apagada e sem ✓ (sugestão);
   - **pelo trajeto,** como reforço: quando uma corrida termina e o app reconhece a rota pelo formato, ela vira "feita" e a seguinte vira "agora";
   - **os nomes lidos** são comparados com os nomes das 91 rotas, aceitando pequenos erros do OCR. Um nome que não bate com nenhuma rota fica de fora. Quando um nome contém outro, vale o nome inteiro mais longo que bate.
   - **sem depender do idioma do jogo** (pedido do dono, 2026-12-04: _"não dá pra generalizar pelo contexto?"_): a leitura não procura as palavras do jogo ("Up Next", "In Progress", "Event", "Laps"). Usa só o que é igual em qualquer idioma:
     - **as frações** ("2/3"): na faixa de cima da inscrição, a corrida em que o jogador entra. Ela é a próxima, e as de antes estavam em andamento sem ele. Antes da largada, a fração diz qual é a de agora;
     - **os números:** os km e o número de voltas, pelo número antes da palavra;
     - **os nomes das rotas,** comparados com os 91. Se o jogo em outro idioma traduzir a parte comum do nome ("Circuit", "Sprint"), a comparação usa a parte própria ("Daikoku") e o tipo, que vem da própria linha: com voltas, é circuito;
     - **qual tela é:** três nomes de rota um embaixo do outro, com uma fração em cima, é a inscrição; um nome só, com uma fração, voltas e km, é a tela antes da largada.
   - Quando algo não bate, o quadro mostra só o que reconheceu, e o reconhecimento pelo trajeto, no fim de cada corrida, completa o resto.
3. **Cada rota num quadro** (pedido, como no Companion):
   - **o desenho da rota:** da volta do próprio jogador nesta rota, quando existe; se não, do traçado nosso em `routes.json`, nas 14 rotas que estão em ordem. Nas outras, sem volta do jogador, o quadro mostra só o nome, até um passo de montagem pôr os pontos em ordem (sugestão). Nunca a imagem do jogo. A largada e o sentido aparecem marcados (sugestão);
   - **o estado** (pedido): **feita** apagada, com um ✓; **agora** com a borda em lima; **próxima** normal (as cores são sugestão);
   - **o nome, o tipo e as voltas** (circuito ou sprint), e o comprimento, lido da própria tela: o total na inscrição, o de uma volta antes da largada (sugestão);
   - **o seu melhor nesta rota com este carro,** das voltas guardadas no PC (sugestão), ou "—".
4. **Quando aparece** (sugestão): na tela de inscrição, na tela antes da largada e nas telas entre uma corrida e outra do mesmo campeonato (carregamento, pódio). Some quando a corrida começa (o carro anda) ou depois de um tempo que o jogador escolhe. Depois da última corrida, ou sem uma tela nova do campeonato por 10 minutos, o campeonato acaba. Fora de um campeonato, nada aparece.
5. **Três formatos** (sugestão; **decisão do dono, 2026-12-04: os três viram opção**):
   - **A, lado a lado:** três quadros iguais em fila, como no Companion;
   - **B, em lista:** uma coluna estreita, com um desenho pequeno e o nome ao lado de cada rota;
   - **C, foco na de agora:** a rota de agora grande, a feita e a próxima pequenas dos lados.
   - O formato é uma opção do jogador, como nos outros overlays. **O padrão** (sugestão, depois dos prints): **B**, encostado num lado da tela. Em 16:9 é o que cabe nas faixas livres sem cobrir a lista do jogo; A e C cabem melhor em tela larga.
6. **Que carro escolher** (pedido do dono, 2026-12-04): o ranking do Companion vem dos dados do site dele e fica de fora. No lugar, **uma caixa de sugestão de carro no início do campeonato**, *"fundamentado na própria experiência do jogador"*:
   - **os carros mais rápidos, na média, para aquele conjunto de rotas** (pedido), das voltas guardadas no PC, na classe do campeonato (a letra no cartão da inscrição). Ela aparece na inscrição, enquanto corre o "Select Your Car";
   - **a média** (sugestão): de cada carro, o melhor tempo dele em cada rota do campeonato. Entra só o carro que tem tempo em todas as rotas, ou o app diz em quantas ele tem ("2 de 3 rotas"). A lista mostra os três ou cinco primeiros, com a diferença para o primeiro;
   - **um botão para tirar os meta** (pedido: *"um toggle clicável pra filtrar os meta+ (...) e mostrar somente off-meta"*). O que é meta vem dos níveis que o site já junta das fontes públicas (`meta-plus` e `meta` no catálogo do app). Com o botão ligado, só ficam os carros fora dessas listas;
   - **clicável** (pedido): o botão fica na própria caixa. Isso depende de a caixa aceitar o clique do mouse sobre o jogo, o mesmo ponto do item 10.
7. **A leitura da tela** segue a de hoje (ADR-0025): só nos menus, só com o jogo na frente, só com a caixa ligada no preset, e só na memória. O app guarda só os nomes das rotas reconhecidas, nunca nomes de jogadores que estejam na tela. Antes da largada, ele lê só o alto e o painel da direita (o nome, "Event N/3", as voltas e o comprimento), nunca a lista de pilotos.
8. **Como o código se divide** (seguindo o `CONTRIBUTING.md`):
   - **`ForzaPaddock.Core`:** a leitura dos nomes e dos estados a partir das linhas do OCR, a comparação com as rotas e o estado do campeonato. Testado com linhas de texto tiradas dos prints, sem imagens no repositório;
   - **App:** o desenho da caixa e as opções na página dela.
9. **Clicar numa caixa sobre o jogo** (pedido do dono para o botão do item 6; o mesmo pedido para trocar o fantasma do minimapa, no [ADR-0031](0031-secao-de-setores-e-fantasmas.md)): hoje as caixas deixam o clique passar para o jogo (`WS_EX_TRANSPARENT`). Para aceitar um clique só no botão, sem tirar o foco do jogo (`WS_EX_NOACTIVATE`, que as caixas já usam), a caixa precisa deixar o clique passar em todo o resto. Isso fica para o teste no jogo: o FH6 pode esconder o cursor enquanto o carro anda, e um clique fora do jogo pode pausá-lo. Nos menus e nas telas de carregamento o cursor aparece, e é aí que esta caixa vive.
10. **O que falta do dono antes do código:**
   - ~~prints~~: recebidos em 2026-12-04 (inscrição no início e no meio de um campeonato, tela antes da largada, carregamento, pódio, viagem rápida), com o jogo em inglês. Eles ficam só no PC do dono e do agente: no repositório entram só as linhas de texto, sem nomes de jogadores;
   - ~~as mesmas duas telas com o jogo em português~~: não são precisas (decisão do dono, 2026-12-04), porque a leitura não depende do idioma (item 2). Um teste com o jogo em português, quando alguém jogar assim, confirma;
   - ~~a escolha do formato e a resposta sobre o item 6~~: respondidas em 2026-12-04 (os três formatos viram opção; a caixa de sugestão de carro com o botão de fora do meta). Os três formatos estão no mockup de 2026-12-04, com um campeonato de exemplo (Shirakawa Circuit feita, Hokubu Circuit agora, Tateyama Kurobe Sprint próxima; tempos, voltas e comprimentos de exemplo).

## Alternativas consideradas

- **A imagem do mapa de Rivals do jogo, como o Companion:** fica de fora pelas regras do projeto. O traçado nosso e as voltas do jogador dão o mesmo desenho.
- **Só pelo trajeto, sem ler a tela:** o app só saberia a rota depois de corrê-la. Não daria para mostrar as próximas antes.
- **O ranking de carros do Companion:** são dados do site dele, raspados de rankings. Fica de fora.

## Consequências

- **Fica mais fácil:** o jogador vê no carregamento como são as rotas que vêm e o tempo dele em cada uma, sem sair do jogo.
- **Fica mais difícil:**
  - a leitura depende do texto e da posição das telas do FH6. Uma atualização do jogo pode mudar as telas e pedir prints novos;
  - o OCR erra nomes às vezes. Por isso a comparação aceita pequenos erros e descarta o que não bate.
- **Riscos:**
  - a inscrição tem um cronômetro e a tela antes da largada dura pouco: o app precisa ler logo que a tela aparece;
  - um campeonato com rotas fora da lista das 91 (EventLab, por exemplo) não terá desenho nem nome;
  - **só 14 das 91 rotas têm desenho pronto.** Nas outras, o desenho depende de o jogador já ter corrido a rota, ou de um passo novo que ponha os pontos do traçado em ordem (trabalho a mais, fora desta proposta); o comprimento também falta e virá das voltas do jogador.

## Como ficou o código (2026-12-04)

Feito no mesmo dia, ainda sem teste no jogo. O que o código decidiu além do texto acima:

- **A classe na inscrição vem da cor:** o cartão ao lado da fração mostra só a letra, que o OCR não lê bem. O app olha a cor do quadradinho (A vermelho, B laranja, C amarelo, D azul-claro, S1 roxo, S2 azul, R rosa, X verde; `ClassBadge`). Nos prints, só a classe A apareceu. Antes da largada, a classe vem da maioria das linhas "A 700" da lista de pilotos.
- **O comprimento é sempre o da corrida inteira:** antes da largada, a tela diz o de uma volta, e o app multiplica pelas voltas.
- **"Nos menus", com o Data Out ligado:** a inscrição aparece por cima do mundo, com o carro parado, e o jogo continua mandando pacotes. Para esta caixa, o app conta como menu o carro parado (abaixo de 5 km/h) e sem o relógio de corrida. Ele lê a tela e mostra a caixa também assim. Isso custa uma leitura de tela por segundo enquanto o carro está parado, só com a caixa no preset.
- **A chegada pela distância:** cada corrida termina quando a distância percorrida chega às voltas × uma volta (`LapTracker.RouteDone`). Também termina quando o relógio para depois de quase uma volta e fica parado por 20 s. O reconhecimento da rota pelo trajeto (item 2) ficou de fora: a distância basta e não depende do desenho da rota.
- **O fim do campeonato:** 3 minutos depois da última corrida, 90 s andando no mundo aberto ou 10 minutos sem tela nova.
- **O carro sugerido:**
  - **a conta:** num circuito, a melhor volta do carro × as voltas da corrida; num sprint, a melhor corrida;
  - **a lista:** os cinco primeiros. Primeiro vêm os carros com tempo em todas as rotas; depois os outros, com "N de M rotas";
  - **a classe:** sem classe lida, vale a do último carro dirigido, e o título diz isso.
- **"Esconder depois de":** 15, 30 ou 60 s depois da última tela do campeonato, ou sem esconder nos menus. A caixa sempre some quando o carro anda.
- **O lugar padrão:** à direita, numa coluna estreita (formato B), ao lado dos menus em 16:9.
- **O clique sobre o jogo** (item 9):
  - **onde:** a caixa deixa o clique passar em tudo, menos no botão;
  - **como:** enquanto o cursor está em cima dele, o app tira o `WS_EX_TRANSPARENT` só dessa caixa e responde ao Windows que ela não toma o foco (`MA_NOACTIVATE`).
- **Falta conferir no jogo:**
  - o clique: se o cursor aparece e se o jogo perde o foco;
  - as cores das outras classes;
  - a chegada com pacotes de verdade;
  - a sugestão com as voltas do dono;
  - o jogo em português.

## Atualizações

- **2026-12-08, sprint, fim do campeonato e o tempo do carro sugerido** (apontados pelo dono com prints):
  - **um sprint virava circuito:** um número solto na linha de um sprint era lido como voltas, e o desenho fechava com uma reta entre a chegada e a largada. Agora o tipo da rota reconhecida vence: num sprint, as voltas lidas são ignoradas na inscrição e antes da largada;
  - **a caixa presa depois de um campeonato que acabou por falta de jogadores** (sem o dono apertar B): o fim passou a ser 30 s andando no mundo aberto (eram 90 s), a garagem ("My Cars") vista depois da largada, ou 3 minutos numa inscrição que nunca começou. Os 3 minutos depois da última corrida e os 10 minutos sem tela nova, já com o campeonato começado, continuam;
  - **"7:08.1" sem explicação:** uma linha acima da lista diz o que é o tempo: "Seu melhor em cada rota, somado nas N corridas".

  Conferido com testes novos; falta ver no jogo.
- **2026-12-08, a caixa ainda presa depois de um campeonato** (segundo teste do dono, no mesmo dia). O registro do controle mostrou a última corrida terminando, uns 10 s dirigindo no mundo aberto e depois só menus (a tela de tunes) por 5 minutos. Mudou:
  - **a tela de tunes também encerra** um campeonato começado, como a garagem. Na inscrição ela não encerra, porque o jogador pode estar escolhendo o tune do carro;
  - **uma tela nunca traz de volta uma corrida feita nem um campeonato acabado.** Os resultados depois de uma corrida podem ser lidos como a tela antes da largada (uma fração "3/3" e um comprimento em km), e isso recriava o campeonato, ou o mantinha vivo a cada leitura. Agora essas leituras são ignoradas e não contam como "tela nova";
  - **uma tela antes da largada sem rota conhecida não começa campeonato nenhum.** Sem a rota, sobrava só uma fração e um comprimento, o que outras telas também têm;
  - **sem tela nova e sem corrida, o campeonato começado acaba em 5 minutos** (eram 10). Entre duas corridas só aparecem os resultados e a tela antes da largada.

  Conferido com testes novos. Não se sabe ainda qual tela o app leu errado no teste do dono; um print da próxima vez que a caixa ficar presa diz isso.
- **2026-12-09, só a corrida 1 com rota** (print do dono: *"Isso aqui tem acontecido muito. Acho que é quando eu pego um carro novo"*). A caixa mostrava a corrida 1 feita e as duas seguintes como "Rota não lida". É o que acontece quando a tela antes da largada começa um campeonato sozinha: ela só sabe a própria corrida. As voltas dele no dia mostram que trocou de carro a cada campeonato. Sem registro, não deu para saber qual destas duas causas foi, e as duas foram tratadas:
  - **a última leitura da inscrição veio pela metade:** com o carro novo, o dono sai logo da inscrição, e a leitura pega a tela deslizando, com 2 das 3 rotas. A fração só valia quando batia com o número de linhas, então a leitura virava um campeonato de 2 corridas e tomava o lugar do certo. A tela antes da corrida 1 ("1/3") não batia com ele e começava outro, só com a corrida 1. Agora a fração vale mesmo com linhas a menos: o total vem dela, cada rota vai para o seu lugar pela altura, e o lugar não lido fica vazio. Uma leitura assim, ou uma mais curta sem a fração, só completa o campeonato que já está na caixa: cada rota dela vai para a mesma rota ou para um lugar ainda vazio, na ordem;
  - **a fração precisa estar junto das rotas:** começando pouco à esquerda delas e dizendo no máximo 2 corridas a mais do que as lidas. Sem isso, o "A 718" do carro na barra de cima virava "7/8" quando a fração de verdade não era lida (achado da revisão). Uma rota sozinha só vale com o seu próprio "1/1";
  - **a inscrição apareceu rápido demais, ou foi esquecida antes da largada:** o app agora guarda a última inscrição lida à parte, por 10 minutos. Quando a tela antes da largada não bate com o campeonato da caixa, ou não há campeonato, ela pega as rotas dessa inscrição, se as duas concordam: o mesmo número de corridas, a mesma rota naquele lugar e nenhuma rota diferente. A inscrição de um campeonato que terminou, ou que começou e foi deixado (a garagem, a tela de tunes, o mundo aberto), não fica guardada, para não emprestar rotas ao próximo. Uma inscrição lida de novo com a fração também acerta em qual corrida você entrou;
  - **leitura mais rápida:** enquanto a inscrição não foi lida inteira, o app lê a tela a cada 0,35 s, por até 2 s depois dela e no máximo 5 s seguidos, e só com a caixa no layout. A tela antes da largada e os resultados não aceleram a leitura: ficam parados na tela e, sem rota conhecida, nunca seriam lidos inteiros;
  - **dois campeonatos sem nenhuma rota no mesmo lugar** contavam como o mesmo. Com isso, a inscrição de um campeonato novo podia ser ignorada como tela do anterior. Agora precisam ter uma rota em comum no mesmo lugar;
  - **uma volta de um circuito não lido encerrava mais de uma corrida:** o jogo manda, em cada linha de chegada, um pacote sem o relógio de corrida, e esse pacote liberava a contagem da próxima corrida no meio do circuito. Agora só 3 s sem o relógio liberam. Nas voltas que faltam desse circuito, o campeonato conta como visto e não é esquecido pelos 5 minutos sem tela nova;
  - **velocidades não são mais lidas como comprimento** ("309,4 km/h" nas telas de tunes e da garagem);
  - **um registro para a próxima vez:** com a caixa no layout, o app anota em `%AppData%\ForzaPaddock\diagnostics\races-<data>.txt` o que leu, se a tela estava sendo lida (e por que não), e cada decisão do campeonato. São só ids de rota e números, nunca o texto lido da tela, que tem os nomes dos pilotos. Uma fração vista e não aceita aparece com o motivo, e o tamanho da tela vai junto. Ficam os 10 mais novos, só no PC.

  Uma revisão independente do código achou mais cinco casos, todos corrigidos e com testes: a corrida esquecida no meio de um circuito lido como sprint, uma leitura curta que ainda substituía o campeonato, a corrida em que você entrou guardada errada, a inscrição de um campeonato deixado emprestando rotas, e o PI do carro lido como fração. Ficou de fora um caso que já existia: o mesmo campeonato de novo, com as mesmas rotas, até 3 minutos depois do fim do anterior. A inscrição dele é tomada pela do campeonato que acabou, e só um registro que mostre isso no jogo justifica mexer na regra de 2026-12-08.

  Conferido com testes novos (as leituras reais dos prints 78, 80 e 83, com linhas tiradas) e com `--ocr` nos 52 prints guardados (as duas inscrições e a largada lidas como antes; nenhuma outra tela lida como corrida). Falta ver no jogo.
- **2026-12-12, carros com o nome errado na sugestão** (pedido do dono: *"Sobre o overlay próximas corridas e carros sugeridos, reparei que ele ainda está com um monte de carros mostrando errado, como o Salen S7 LM que está sendo colocado na lista da classe A, mas ele é da S1. Pode ser resquício das leituras erradas."*). O filtro da classe estava certo; o nome é que estava errado. Um número do dono com voltas em A estava ligado ao Saleen S7 LM (S2 de fábrica, com tunes no site só em S1) por uma ligação antiga, da comparação solta de nomes de tune corrigida em 2026-12-11. Mudou (sugestão do agente, a confirmar com o dono):
  - **só nomes confiáveis:** um carro provado aparece com o nome; um palpite (pelo save, ou uma ligação antiga), com um "?" pequeno depois do nome, como na caixa Carro; um palpite que as voltas do próprio número desmentem, ou um número sem carro, aparece como "Carro nº …", apagado e sem a etiqueta META (antes, "#" e o número);
  - **desmentir** é ter a maioria (mais da metade) das voltas numa classe abaixo da classe de fábrica do carro e de todas as classes em que o site lista tunes dele; sem tune no site, uma classe abaixo da de fábrica ainda vale. Na primeira versão bastava uma volta; a revisão do mesmo dia mudou para a maioria, porque quem rebaixa um carro uma vez para um evento não mostrou que a ligação está errada (o número do dono que caía na regra tem 82% das voltas abaixo, e continua caindo). Vale a classe, não um limite de PI: o FH6 deixa baixar muito a classe (o site lista 138 carros com tunes abaixo da classe de fábrica), e um limite de PI pegava ligações certas. A classe de fábrica vem do `browse.json` que o app já baixa. Provas (o jogador, a tela de tunes, a lista de carros com a barra de cima concordando, sair dirigindo) nunca são desmentidas; só o cartão da lista é palpite (revisão do mesmo dia, no [ADR-0025](0025-app-de-overlays-no-jogo.md));
  - **a limpeza:** uma segunda limpeza única do `car-ordinals.json` (versão 3), assim que as voltas estão listadas, tira as ligações antigas desmentidas sem bloquear o par, com uma cópia em `car-ordinals.v2.json` antes da primeira mudança; o palpite pelo save não cria um desmentido. Um palpite pelo save já feito fica, e só aparece como "Carro nº …" (revisão do mesmo dia: desde 2026-12-11 ele é o mesmo tune do mesmo criador, listado só para aquele carro, e o palpite não o refaria depois de apagado). No arquivo do dono, só aquele número cai na regra (conferido lendo o arquivo, sem mudá-lo);
  - **o registro da caixa** (`races-<data>.txt`) ganha uma linha com os carros sugeridos: o número, o id do carro do site e a origem da ligação.

  O nome certo vem da lista de carros, no [ADR-0025](0025-app-de-overlays-no-jogo.md) na mesma data. Conferido com testes novos; falta ver no jogo.
- **2026-12-19, o desenho da pista, a estação, o clima e o horário** (pedido do dono: *"o de próximas corridas tem que ter opção de ver o desenho da pista, e aproveitar pra adicionar aqui através da leitura da tela qual o estado da pista (inverno, primavera, verão. Se vai ter chuva, neblina, etc... o jogo usa icones pra essas coisas)"*):
  - **de onde vem:** da linha de palavras que a inscrição mostra sob cada rota ("Summer / Late Afternoon / Clear"), lida numa faixa estreita logo abaixo dos km daquela rota, para não cair na corrida errada quando uma linha se perde. Os ícones do jogo não são lidos nem copiados: os do app são desenhos próprios. A cor do quadrinho da estação só desempata verão e inverno quando a palavra não foi lida. Esta é a primeira leitura da caixa que depende das palavras do jogo: aceita inglês e português, e o que não reconhece fica vazio;
  - **quanto dura:** até o fim do campeonato. Uma leitura posterior sem as condições não apaga nada; duas leituras iguais corrigem uma parte já mostrada; as de um campeonato mais velho não passam para o novo;
  - **o que não há:** o jogo não diz ali se a pista está seca ou molhada, então a caixa também não diz;
  - **opções:** `racesTrack` e `racesConditions`, ligadas por padrão, nos dois estilos. Numa linha baixa do Clássico, as condições viram só ícones, para o melhor tempo não sair;
  - **no estilo Cartões:** a corrida de agora mostra o desenho da rota em pontos e, quando o app conhece um, um tune que serve nela. Os formatos A e C se arrumam na vertical numa caixa estreita;
  - **registro:** o `races-<data>.txt` ganha as palavras das condições; continua sem texto da tela e sem nomes de pilotos.

  Conferido com testes e nos prints do dono: as seis corridas de duas inscrições saíram certas, e nenhuma outra tela foi tomada por uma. Vistos em prints: verão e inverno; nascer do sol, manhã, começo e fim de tarde, noite; limpo e nublado. Chuva, neblina, neve, primavera, outono e as palavras em português são palpite: falta um print de cada. Nada visto no jogo.
