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
