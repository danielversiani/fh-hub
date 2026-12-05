# 0029. O fantasma em todos os overlays, o minimapa e os setores

- **Status:** Aceita (o dono aprovou em 2026-12-04, com as mudanças marcadas abaixo)
- **Data:** 2026-12-04
- **Relacionada a:** [ADR-0025](0025-app-de-overlays-no-jogo.md) (o app e as caixas sobre o jogo) e [ADR-0021](0021-pistas-pela-telemetria.md) (reconhecer a rota pelo formato do trajeto).

## Contexto

Pedido do dono em 2026-12-04: *"quero implementar uma funcionalidade transversal em todos os overlays que vai ser o "fantasma" (...) sempre indicado pela cor roxa"*. Em resumo, o que ele pediu:

- **Velocímetros:** uma linha roxa onde o fantasma estava, no giro e no velocímetro analógico.
- **Pedais:** o fantasma no acelerador e no freio também. Ele mesmo apontou que duas coisas da mesma cor podem confundir.
- **O radar vira um minimapa da pista:**
  - numa pista nova, o mapa se desenha enquanto o jogador dirige;
  - quando o app reconhece o circuito, o mapa já vem da última referência;
  - se reconhecer depender muito do leitor de tela e pesar no meio da corrida, o mapa só se desenha sozinho.
- **No minimapa:**
  - o fantasma é uma bolinha roxa e o jogador, uma branca;
  - o fantasma é a melhor volta da sessão, ou um fantasma escolhido no app para aquela pista;
  - mais de um fantasma só quando o jogador escolher.
- **Embaixo do minimapa:** volta atual, estimada, última volta, melhor da sessão, melhor do combo carro e pista. Numa caixa à parte, o **possível melhor**, a soma dos melhores tempos de cada setor em todas as voltas da sessão. Para isso, é preciso dividir as pistas em setores, inclusive as do EventLab.

No mesmo dia ele completou: *"cada setor se pinta de uma cor conforme a pessoa dirige, vermelho abaixo, verde acima e rosa/magenta, melhor da sessão (pra n confundir com o roxo que vai ser o fantasma), mas o mapa não vai ser pintado conforme o fantasma nesse caso, só vai aparecer mesmo, com a cor roxa e uma tag ao lado "ghost" ou "fantasma" e o jogador pode ficar sem tag mesmo. Se tiver mais de um fantasma, ghost 1, 2, 3, etc."*

Depois de ver a proposta e o mockup, no mesmo dia, o dono aprovou as sugestões, com estas mudanças:

- **a cor dos setores** compara, à escolha do jogador, com a volta anterior, com a melhor volta da sessão ou com o melhor setor da sessão: *"dar opção de configurar como volta anterior ou comparar com melhor volta da sessão, melhor setor da sessão"*;
- **nos velocímetros e pedais,** o fantasma é o do mesmo lugar da pista;
- **as marcas:** *"o "ponta roxa" no velocímetro me agradou mais, nos outros uma linha é suficiente (...) pode ser uma linha mais fina e discreta"*. E: *"mostrar também a marcha que o fantasma estava usando no mesmo lugar que o jogador está, tudo que tem de telemetria, mostrar o do fantasma. Só de ser roxo a pessoa já sabe que é do fantasma, então não precisa escrever "fantasma" no velocímetro digital"*.

Fatos relevantes:

- **O radar de hoje** (`Delta/GhostRadar.cs`, caixa "Radar do fantasma") é uma vista de cima, de perto (25, 40 ou 80 m), centrada no carro e girando com ele. A referência sai das mesmas da barra de delta: melhor da sessão, seu melhor com este carro, com qualquer carro, a volta anterior ou a volta importada. A cor padrão do fantasma é um ciano.
- **As referências da barra de delta** (`LapReference`) guardam só a distância, o tempo e a posição (x, z) de cada ponto. Para marcar o giro, a marcha e os pedais do fantasma, faltam esses canais. As voltas gravadas (LABS › Voltas) já têm todos.
- **Reconhecer a pista não precisa do leitor de tela.** O app já reconhece a rota pelo formato do trajeto (ADR-0021) e acha uma referência pela posição do carro.
- **O "avanço" do jogo:** o Data Out tem um contador de distância percorrida. Nas voltas do dono, ele soma cerca de 5.950 numa volta ou rota, em qualquer pista, e marca o mesmo valor no mesmo lugar em todas as voltas.
- **Roxo já tem um uso:** na análise 3D, roxo é a frente escorregando (sair de frente). Isso fica só na análise, fora dos overlays.

## Decisão

Cada item diz se é **pedido** do dono ou **sugestão** do agente. O dono aprovou as sugestões em 2026-12-04; o que ele mudou está marcado como **decisão do dono**.

1. **As cores:**
   - **roxo é o fantasma** em todos os overlays (pedido). A cor do radar muda de ciano para roxo. A cor continua ajustável num lugar só, e todas as caixas seguem (sugestão);
   - **magenta é o melhor da sessão** nos setores (pedido). O magenta precisa ser bem diferente do roxo: um rosa quente contra um roxo azulado (sugestão).
2. **Qual fantasma:**
   - **por padrão, a melhor volta da sessão** (pedido). A sessão é a mesma da barra de delta: este carro e esta classe nesta rota, desde que o app abriu;
   - **um fantasma escolhido para a pista** (pedido): em LABS › Voltas, "Usar como fantasma nesta pista", para uma volta sua ou importada (sugestão);
   - **mais de um só quando o jogador escolher** (pedido), com as etiquetas "fantasma 1", "fantasma 2"... (pedido). O 2º e o 3º em roxos mais claros, até três fantasmas (sugestão).
3. **O minimapa** (pedido), no lugar do radar:
   - **o mapa:** com a pista reconhecida pelo formato do trajeto e uma referência achada, o mapa aparece inteiro desde o início. Numa pista nova ou no EventLab, a linha cresce atrás do jogador; da segunda volta em diante, o mapa fica inteiro. Sem leitor de tela (sugestão, como o dono permitiu);
   - **o desenho:** o mapa é desenhado uma vez por pista e guardado; a cada quadro só as bolinhas e as cores mudam. O mapa fica parado, sem girar com o carro (sugestão);
   - **as bolinhas:** o jogador é branco e sem etiqueta. O fantasma é roxo, com a etiqueta "fantasma" ("ghost" em inglês) (pedido). No mapa, o fantasma fica onde estava no mesmo tempo de volta (pedido);
   - **o fantasma não pinta o mapa** (pedido);
   - **os setores se pintam** (pedido): vermelho mais lento, verde mais rápido, magenta melhor da sessão. O setor ganha a cor quando o jogador sai dele, com o tempo fechado; o setor em que ele está fica cinza (sugestão);
   - **mais lento ou mais rápido que o quê** (decisão do dono): o jogador escolhe entre o mesmo setor da **volta anterior** (o padrão, sugestão), da **melhor volta da sessão** ou o **melhor setor da sessão**. Nesta última, quem bate o melhor setor já fica magenta; então só aparecem vermelho e magenta;
   - **o radar de hoje** fica como um segundo modelo da caixa, "De perto" (sugestão).
4. **Os tempos embaixo do minimapa** (pedido):
   - volta atual, estimada, última, melhor da sessão e melhor do carro nesta pista;
   - **estimada:** o tempo do fantasma mais a diferença de agora; sem fantasma ainda, "—" (sugestão);
   - **melhor do carro nesta pista:** a referência "seu melhor com este carro" que o app já guarda (sugestão).
   - **Possível melhor**, numa caixa à parte (pedido): o melhor S1, o melhor S2 e o melhor S3 da sessão, somados, com o mesmo carro na mesma rota. Cada parte mostra de que volta veio (sugestão).
5. **Os setores** (sugestão): **três partes iguais do avanço** do jogo. Valem para qualquer pista, EventLab inclusive, sem cadastrar nada, e caem no mesmo lugar em todas as voltas. Num sprint, também três partes. Mais setores (5 ou 10) podem servir só ao possível melhor, que fica mais perto do que o jogador consegue.
6. **Os velocímetros** (pedido; a forma é decisão do dono):
   - **no mostrador redondo,** uma ponta roxa na borda, no giro do fantasma, e outra na velocidade quando o mostrador é de velocidade;
   - **nos outros formatos,** uma linha roxa fina e discreta no giro do fantasma;
   - **tudo o que o velocímetro mostra de telemetria tem o do fantasma, em roxo:** a marcha, a velocidade, o giro em número, a potência e o turbo, cada um pequeno, junto do do jogador;
   - **sem a palavra "fantasma":** o roxo já diz de quem é.
7. **Os pedais** (sugestão aprovada): as duas formas, cada uma ligando sozinha, e a opção de mostrar só o freio do fantasma:
   - **nas barras:** um traço roxo fino em cada barra, no nível do fantasma;
   - **no gráfico:** o acelerador do fantasma em roxo cheio e o freio em roxo tracejado.
8. **De que momento é o fantasma nos velocímetros e pedais** (decisão do dono): **do mesmo lugar da pista.** O que o fantasma fez onde o jogador está agora: onde ele freou, quanto, em que marcha. Funciona mesmo longe do fantasma. O mapa continua mostrando o fantasma no mesmo tempo de volta (quem está na frente). A outra forma, o mesmo tempo de volta, daria o giro e os pedais de outro trecho quando o fantasma está longe.
9. **Os dados** (sugestão):
   - as referências passam a guardar velocidade, giro, marcha, acelerador e freio;
   - as referências guardadas antes disso continuam valendo para o mapa e os tempos, sem as marcas nos velocímetros e pedais, até o jogador fazer uma volta nova;
   - **na implementação** (2026-12-04): uma melhor volta antiga só é trocada quando o jogador bate o tempo dela, então "uma volta nova" podia demorar. Por isso o app completa a melhor volta antiga com a gravação da mesma volta em LABS › Voltas, quando ela existe (mesmo carro, classe, tipo, tempo, distância e largada), e guarda de novo, uma vez só (sugestão, aprovada pelo dono em 2026-12-04);
   - uma volta escolhida em LABS › Voltas já tem tudo.
10. **A barra de delta** continua como está, com a escolha de referência dela. "Fantasma" entra como mais uma opção (sugestão).
11. **Etapas, cada uma com o teste do dono no jogo** (sugestão):
    1. setores, minimapa, tempos e possível melhor. **Feita em 2026-12-04** (`Telemetry/Sectors.cs`, `Delta/Minimap.cs`, `BoxPainter.Minimap.cs`); falta o teste do dono no jogo;
    2. marcas nos velocímetros e pedais. **Feita em 2026-12-04** (`LapSample` e `LapReference.GhostAt` em `Telemetry/LapTracker.cs`, `GhostMarks` em `Delta/GhostRadar.cs`, `Telemetry/ReferenceFill.cs`, `Speedo/SpeedoPainter.cs`, `BoxPainter.cs` e `BoxPainter.Models.cs`). O fantasma das marcas é o do radar, com a cor dele. A marcha do fantasma fica num quadradinho roxo no canto da marcha, e a velocidade dele, em roxo, depois da unidade. Essas escolhas eram sugestões; o dono aprovou em 2026-12-04, depois de ver as prévias. Falta o teste do dono no jogo;
    3. mais de um fantasma e o fantasma escolhido por pista. **Feita em 2026-12-04** (`Delta/GhostChoice.cs`, `LapTracker.SetChosen`, `BoxPainter.Minimap.cs`, o círculo em `Ui/LapList.cs`). Na implementação, como sugestões: os fantasmas escolhidos de uma pista **substituem** a referência do radar nela, e uma opção da aba Radar (desligada) a soma depois deles; o primeiro escolhido vale para os velocímetros, os pedais e o radar "De perto", e os outros só aparecem no minimapa; "Limpar voltas" nunca apaga uma volta escolhida. Falta o teste do dono no jogo.
    Depois da etapa 3, no mesmo dia e a pedido do dono, o minimapa ganhou o enquadramento "Seguindo o carro" (com a distância do carro até a borda), a pista girada para caber maior, bolinhas menores e os tempos em duas colunas. O dono pediu também uma aba própria do LABS para escolher os fantasmas, com os tempos por setor: [ADR-0031](0031-secao-de-setores-e-fantasmas.md) (Proposta).
12. **Como o código se divide** (seguindo o `CONTRIBUTING.md`):
    - **`ForzaPaddock.Core`:** os setores, o possível melhor, o mapa da pista, a escolha do fantasma e onde ele está. Tudo testado sem o jogo;
    - **App:** só o desenho das caixas e as opções nas páginas.

## Alternativas consideradas

- **Ler o nome do circuito na tela:** custa processamento no meio da corrida, e o formato do trajeto já reconhece a rota. O dono deixou de fora se pesasse.
- **Setores desenhados à mão para as pistas conhecidas:** dá setores "de verdade", mas é trabalho para cada pista, e o EventLab fica sem.
- **Setores cortados pelo formato da pista** (nas retas, por exemplo): mudariam de volta para volta, e um setor de uma volta não seria comparável ao de outra.
- **Pintar o mapa pelo fantasma:** o dono não quis; o fantasma só aparece.
- **Cores de setor como na F1** (amarelo, verde e roxo): o roxo ficaria com dois sentidos. O dono escolheu vermelho, verde e magenta.

## Consequências

- **Fica mais fácil:** o jogador vê no mapa onde está em relação ao fantasma, em que setor ganhou ou perdeu tempo e quanto ainda pode tirar da volta. O fantasma tem a mesma cor em todas as caixas.
- **Fica mais difícil:**
  - as referências ficam maiores, com cinco canais a mais;
  - o roxo vira cor reservada: as outras caixas não podem usá-lo para mais nada;
  - os setores iguais não batem com os setores oficiais de nenhuma pista. São uma régua do app.
- **Riscos assumidos:**
  - se o "avanço" do jogo não fechar igual em alguma pista, os setores dela andam um pouco. O teste no jogo confere em várias pistas;
  - com dois ou três fantasmas e etiquetas, o mapa pequeno pode ficar cheio. Por isso mais de um fantasma só por escolha;
  - o magenta e o roxo podem se confundir para quem enxerga cores de outro jeito. As etiquetas e a forma (setor é linha, fantasma é bolinha) ajudam.
