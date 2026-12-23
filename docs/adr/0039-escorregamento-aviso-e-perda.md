# 0039. Separar o aviso da perda nas vibrações de escorregamento do Xbox e do tablet

- **Status:** Proposta, em teste. A primeira versão de teste foi compilada em 2026-12-17, a pedido do dono: *"Tem que compilar uma versão aí pra eu testar."* Na noite do mesmo dia, depois do teste dele, o modelo foi refeito (seção "Segunda rodada", abaixo); a segunda versão foi compilada em 2026-12-18 de manhã, ao sim dele (*"Monta a versão"*), com os 883 testes do Core aprovados. Vira **Aceita** só depois do teste dele no jogo e do sim dele. As perguntas E1 a E8 (no fim) continuam abertas.
- **Data:** 2026-12-17
- **Relacionada a:**
  - [ADR-0026](0026-gatilhos-e-vibracao-do-dualsense.md): o DualSense e a regra de escorregamento medida no Race Element. O DualSense não muda nesta versão (pergunta E6).
  - [ADR-0028](0028-vibracao-do-controle-xbox.md): o item 4, os efeitos do Xbox a partir das regras do DualSense.
  - [ADR-0035](0035-ajustes-da-vibracao-xbox-pedidos-pelo-dono.md): intensidade e frequência em cada efeito, saindo de frente e saindo de traseira.
  - [ADR-0038](0038-vibracao-no-tablet-durante-o-streaming.md): o tablet, que usa os mesmos efeitos do Xbox.
  - [ADR-0034](0034-vibracao-xbox-pelo-relatorio-do-controle.md): o caminho até o controle, que não muda.

## Contexto

### O que o dono disse

- **2026-12-16, à noite, jogando pelo tablet:** nada do que ele mexia na vibração parecia fazer diferença. Uma das causas estava no ajuste do freio dele no Xbox: o começo em 5% e o máximo em 25% do limite, os mínimos da tela. Com isso, o gatilho esquerdo ficava no máximo em quase toda freada (108 de 115 segundos de freada no registro daquela noite), e não dava para sentir nem a força do começo nem o ritmo.
- **2026-12-17, olhando a maquete "Vibração em cartões"** (resumo das palavras dele):
  - os números em % dos escorregamentos ("Máximo em 620%", "frente 330%") não faziam sentido para ele;
  - ele quer só duas coisas: um aviso fraco e sutil, que cresce, quando o pneu está para perder a aderência; e uma vibração claramente mais forte e diferente quando perdeu;
  - uma **sensibilidade só, de 0 a 100**: 0 vibra só quando perde; no alto, avisa a partir de uns 70% da aderência;
  - perguntou se "Freio escorregando" é a roda travando;
  - **decidiu** que o freio conta a partir de um pedal de 0 a 100%, com **50% de padrão**;
  - duvidou do "Segurar" (o tempo que a vibração continua depois do escorregamento).
- **2026-12-17, depois da proposta corrigida:** *"Tem que compilar uma versão aí pra eu testar. A princípio parece que dá pra entender melhor, vamos ver na prática."* Na mesma mensagem, sobre as zebras: *"Tem uma coisa que eu gostei lá das configurações do SimHub [...] uma opção de caixa que desliga progressivamente a vibração em terreno tipo dirt quando o terreno é constante... depois de alguns segundos ele vai desligando. Achei essa ideia legal."*

### O que os números de hoje querem dizer

- **A régua é do jogo.** No Data Out, o escorregamento de cada pneu vem normalizado: acima de 1,0 o jogo diz que o pneu perdeu aderência. "100% do limite" é esse 1,0.
- **"Começa em 25%"** (o padrão herdado do Race Element, ADR-0026) é 0,25: o pneu ainda tem muita aderência sobrando. Por isso o gatilho do freio vibrava em cerca de 99% do tempo de freada nas 1.404 voltas gravadas do dono, e a tração em 53% a 68% do tempo com o acelerador.
- **"Frente 330%"** é a frente escorregando mais de três vezes além do limite. Com o acelerador, a frente passa de 3 em só 0,1% do tempo: na prática, só a traseira ligava a tração, e num carro de tração dianteira a patinagem quase não vibrava.
- **"Máximo em 620%"** nem é de um pneu só: é a soma do pneu que mais escorrega na frente com o que mais escorrega atrás. Fica perto de uma roda totalmente travada.
- Nenhum desses números diz se o pneu está **perto** de perder. O dono tinha razão.

### O que as voltas gravadas mostraram

Duas fontes, as duas só do dono:

- **960 voltas gravadas** com força G e ângulo de deriva (66 configurações de carro, 2,1 milhões de pontos acima de 40 km/h). Quase todas com tração integral, classe A ou S1; poucas de tração traseira e nenhuma de tração dianteira.
- **Pacotes completos do Data Out:** 669.200 pacotes (cerca de 0,85 h, **menos de 1 hora**), de **4 carros de tração integral da classe A**. Só eles têm o escorregamento de cada roda, o que a travada e a patinagem precisam.

O que elas dizem:

- **Na curva** (ângulo de deriva da frente): uns **70% da aderência de lado em 0,4**, uns **90% em 0,7** e um **platô de 1,0 a 1,5**, onde virar mais o volante não dá mais aderência. Depois, a queda é suave: uns 94% em 2,0 e 85% em 3. O 1,0 do jogo fica no começo do platô.
- **Na freada:** a força fica perto do máximo até uns 1,2 e só cai com clareza acima de 2. Com **3 ou mais, a roda está travando**: gira a uns 60% da velocidade do carro, e a força de frenagem cai de 93–94% para cerca de 79%. O ABS parece ligado: numa freada forte, a frente passa de 1,0 em 46% do tempo, mas de 3,0 em só 0,7%.
- **Rapidez:** a frente vai de 0,4 a mais de 1,0 em 33 ms na mediana, e em até 77 ms em 3 de cada 4 vezes. A traseira escapa ainda mais rápido: um aviso de saindo de traseira quase nunca chega antes.
- **Tremores:** muitas vezes a roda passa do ponto e volta logo, várias vezes seguidas, em toques de 10 a 20 ms. Quase metade das travadas de verdade passa de 0,2 s.
- **Freio com o pé leve:** 13 das 167 travadas (1 em cada 13 a 20) começam com o pedal abaixo da metade, quase sempre soltando o freio na entrada da curva.

**Limites dos dados:** só 4 carros nos pacotes completos, todos de tração integral e classe A, em menos de 1 hora; tração dianteira nunca vista e traseira quase nada; o ABS parece ligado; a parte da travada e da patinagem varia muito de uma sessão para outra (a travada foi 29,5% da freada forte num dia e 0% com o carro 412); o pico da patinagem pura não deu para medir. Os números são um ponto de partida para o teste do dono, não uma medida final.

## Decisão (proposta, como está na versão de teste)

Tudo abaixo é sugestão do agente, salvo o que está marcado com **dono**. Os números ficam fixos no código, sem controle na tela, salvo os ajustes do item 6.

1. **Onde vale:** o controle Xbox ligado no PC e o tablet (os dois usam o mesmo `LiveXbox` e os mesmos ajustes), nos quatro efeitos de escorregamento:
   - **Roda travando (freio)**, no gatilho esquerdo (era "Freio escorregando");
   - **Roda patinando (acelerador)**, no gatilho direito (era "Tração escorregando");
   - **Saindo de frente**, no cabo direito;
   - **Saindo de traseira**, no cabo esquerdo.

   **O DualSense não muda** (pergunta E6). Os outros efeitos do Xbox também não, salvo as zebras (item 8) e a vibração do freio, que fica calada durante a travada (item 6).
2. **Duas fases** (pedido do **dono**: um aviso fraco antes, uma vibração forte e diferente quando perdeu, e uma sensibilidade só):
   - **aviso:** toques fracos, separados, que ficam mais fortes e mais juntos conforme o pneu chega perto de perder;
   - **perdeu:** vibração forte e contínua, na intensidade do cartão.
3. **O que cada efeito lê e onde ele "perdeu"** (`SlipSignals` e `SlipScale`, em `ForzaPaddock.Core/Pad/SlipFeel.cs`):

   | Efeito | O que lê | Perdeu | Só conta com |
   |---|---|---|---|
   | Roda travando | O escorregamento negativo de cada roda (a roda girando mais devagar que o carro). A frente e a traseira à parte; a traseira nunca com o freio de mão puxado. | **3,0** em qualquer roda (o mesmo número da caixa de escorregamento, `SlipJudge`) | o freio no ajuste ou acima; 10 km/h ou mais |
   | Roda patinando | A roda de tração que mais patina, pela tração do carro no Data Out: as da frente, as de trás ou as quatro (as quatro se o jogo mandar outro valor). | **1,5** (a roda a uns 114% da velocidade do carro; pode subir para 2,0 depois do teste) | o acelerador no ajuste ou acima; freio abaixo de 3%; 5 km/h ou mais |
   | Saindo de frente | A média do ângulo de deriva dos dois pneus da frente. Só conta com a traseira em até 0,65 vez a frente. | **1,5**, o fim do platô da curva | 29 km/h ou mais |
   | Saindo de traseira | A média do ângulo de deriva dos dois de trás. Só conta com a frente em até 0,65 vez a traseira, e nunca com o freio de mão puxado. | **1,5** (sem medida de força; a traseira tem um platô muito largo) | 29 km/h ou mais |

4. **A Sensibilidade diz onde o aviso começa (s, de 0 a 100)** — segunda rodada, 2026-12-17 à noite (a primeira versão e o porquê da troca estão em "Segunda rodada", abaixo):
   - **0:** nenhum aviso, só o "perdeu";
   - **roda patinando, saindo de frente e de traseira** (`SlipScale.SlideWarnLine`): de 1 a 9, a linha desce em reta de 1,5 (o "perdeu") até 1,2, o começo do platô da curva; de 10 a 100, ela segue a aderência medida nas gravações, de 100% da aderência de lado em 10 até 70% em 100, em reta, convertida em escorregamento pela curva medida (aderência → escorregamento: 60% → 0,30; 70% → 0,40; 81% → 0,50; 88% → 0,60; 91,5% → 0,70; 94% → 0,80; 96,5% → 0,90; 98,5% → 1,00; 100% → 1,20). Dá 1,35 em 5; 1,20 em 10; 0,99 em 15; 0,91 em 20; 0,84 em 25; **0,77 em 30**; 0,66 em 40; 0,58 em 50; 0,46 em 80; 0,40 em 100. O acelerador usa a mesma linha (o "perdeu" dele é o mesmo 1,5; a escala em aderência não foi medida para ele);
   - **roda travando** (`SlipScale.LockRearLine`, `LockFrontLine`): **a traseira avisa primeiro**, a partir de `0,8 + 1,8·(1 − s/100)^1,6` (2,32 em 10; **1,82 em 30**; 1,39 em 50; 0,94 em 80; 0,80 em 100), e a frente numa linha 1,0 acima dela, nunca acima de 2,85 (2,85 até 28; 2,82 em 30; 2,39 em 50; 1,94 em 80; 1,80 em 100). É a opção **E2 (d)**, o contrário da (c) da primeira versão: nas gravações, 117 das 124 travadas novas começam atrás. Precisa da palavra do dono;
   - **na tela, palavras, não números.** Roda travando: 0 «Só quando trava»; 1 a 20 «Só bem perto de travar»; 21 a 50 «Um pouco antes»; 51 a 100 «Antes do limite». Roda patinando, saindo de frente e de traseira: 0 «Só quando patina / sai de frente / sai de traseira»; 1 a 9 «Só bem perto de…»; 10 a 25 «No limite do pneu»; 26 a 55 «Um pouco antes»; 56 a 100 «Antes do limite». Só em saindo de frente e de traseira, a partir de 10, entra também «(≈ X% da aderência)», com X = 100 − 30·(s − 10)/90, arredondado de 5 em 5 (100 em 10; 95 em 20 e 30; 90 em 40; 85 em 50 e 60; 80 em 70; 75 em 80 e 90; 70 em 100), com uns 10 pontos de incerteza. No freio e no acelerador, essa escala não foi medida;
   - **padrão 30** (pergunta E3), em todos os quatro.

   Com a sensibilidade em 30, medido de novo nos pacotes completos com o modelo da segunda rodada (freio forte = pedal em 50% ou mais, acima de 20 km/h; acelerador = 15% ou mais, sem freio; curva = acima de 8 m/s; "avisa antes" conta só as perdas novas, a 0,3 s ou mais da anterior; "alarme falso" = aviso sem perda em seguida, por hora do tempo-base):

   | Efeito | Só o aviso | Avisa antes de perder, com um toque inteiro | Alarmes falsos por hora (primeira versão em 30 → agora) | Perdeu |
   |---|---|---|---|---|
   | Roda travando | 24,6% da freada forte (21,4% com o carro 412) | 67% das travadas (35% com 0,25 s ou mais) | 2.913 → 2.044 | 21,3% (0% com o carro 412) |
   | Roda patinando | 16,7% do tempo com acelerador | 72% | 310 → 950 | 5,5% |
   | Saindo de frente | 23,0% do tempo em curva | 70% | 483 → 1.233 | 2,8% |
   | Saindo de traseira | 4,7% | 14% | 133 → 435 | 2,5% |

   Os quatro juntos ligam algum aviso em 32,7% do tempo dirigindo acima de 5 km/h (109 toques por minuto): a quantidade que a primeira versão dava em **80** (33,0%, 121 toques), que foi onde o dono sentiu o aviso, com menos alarmes falsos por hora do que esse 80 nos quatro (travando 2.044 contra 5.201; patinando 950 contra 1.307; frente 1.233 contra 1.871; traseira 435 contra 700). A primeira versão, em 30, ligava algum aviso em 10,9% do tempo (37 toques por minuto). Hoje, para comparar com a beta 5: o freio vibra em cerca de 99% da freada, e a tração em 53% a 68% do tempo com o acelerador.
5. **Quando cada fase liga e desliga** (`SlipWatch`; regras fixas, no lugar do "Segurar" e dos 60 ms do ADR-0035):
   - **o "perdeu" começa** quando pelo menos 3 das últimas 5 leituras estão no "perdeu" ou acima, com pelo menos 20 ms da primeira delas até a última. Assim vale igual com 60 ou 100 pacotes por segundo. Nas gravações, isso pega 89% das patinadas de 0,1 s ou mais (78% com "3 seguidas") e 99% das travadas, e só 11% dos toques isolados de menos de 50 ms;
   - **dura pelo menos** 0,12 s nos gatilhos e 0,2 s nos cabos, para o motor ter tempo de girar e ser sentido;
   - **acaba** depois de 80 ms seguidos abaixo de 90% do "perdeu" (isso junta o vaivém numa vibração só), ou **na hora** quando a condição cai: o pedal abaixo do ajuste, a velocidade abaixo da mínima ou sem carro;
   - **o aviso** lê, nos gatilhos, o **maior** das últimas 3 leituras (uma travada ou uma patinada vem em toques de 10 a 20 ms, que a média de 5 da primeira versão diluía abaixo da linha) e, nos cabos, a média das últimas 8. Liga na linha do aviso e desliga abaixo de 90% dela, mas **nunca antes de 0,37 s (gatilhos) ou 0,42 s (cabos) depois de ligar** (segunda rodada): na primeira versão, metade dos avisos da travada e da patinagem durava menos de 0,1 s e não chegava a ser sentida. Essa duração mínima não vale quando a condição cai (o pé sai do pedal: silêncio na hora) nem quando a telemetria para, e o "perdeu" sempre passa na frente. Só liga com pelo menos 3 leituras desde que a condição começou; com o maior de 3, porém, uma leitura isolada acima da linha nas três primeiras de uma pisada liga o aviso na terceira (a média da primeira versão a diluía): uma consequência a ouvir no teste, nas freadas com o pé em volta do ajuste do pedal. O quanto ele já chegou perto de perder (de 0 a 1) é medido entre a linha do aviso e o "perdeu", numa régua logarítmica (0 abaixo da linha, também durante a duração mínima); na roda travando, vale o maior entre a frente e a traseira;
   - **sem telemetria por mais de 250 ms,** tudo recomeça do zero.
6. **Como cada fase é sentida** (`SlipBeat` e `SlipPulse`). F é a Intensidade do cartão; o Geral continua multiplicando tudo depois, e os gatilhos continuam com a força mínima de 20% e os passos de 2% do ADR-0035:
   - **gatilhos, aviso** (segunda rodada): toques de 140 ms, com o motor parado entre eles. O intervalo cai de 210 para 110 ms conforme chega perto de perder (de uns 2,9 para 4 toques por segundo). A força de cada toque vai de 35% a 55% de F, nunca abaixo de 1% com F acima de zero. O primeiro toque sai na hora em que o aviso começa (a primeira versão esperava o resto do intervalo do toque anterior). Um toque que começou sempre termina. Depois do Geral, o toque nunca fica abaixo do corte de 1% do motor do gatilho (sem passar de F): com o Geral em 10% e uma Intensidade de 30% ou 45%, os toques caíam abaixo desse corte e o aviso não chegava ao gatilho. Na primeira versão (100 ms, 20% a 40%), os toques ficavam em 0,36 no gatilho, abaixo do que o motor do tablet mostra;
   - **cabos, aviso** (segunda rodada): pulsos de 160 ms, parados entre eles, com o intervalo de 240 para 120 ms e a mesma força de 35% a 55% de F. Os primeiros 90 ms de cada pulso vão mais fortes, em 75% de F até o máximo de 45% (nunca acima de F): com a frente em 55% e a traseira em 70%, 0,41 e 0,45 contra um "perdeu" de 0,55 e 0,70. Depois do Geral, um pulso nunca fica abaixo de 25% da força do motor (sem passar de F; `LiveXbox.GripTapFloor`): com o Geral do dono em 90%, o corpo do pulso da frente ia a 0,17 e passa a 0,25. Na primeira versão (pulsos de 120 ms, 20% a 40%, pontapé de 40 ms até 30%), pelas hipóteses de motor da análise, nenhum aviso de saindo de frente ou de traseira chegava ao que o motor dos cabos mostra;
   - **perdeu, nos dois:** contínuo, em F;
   - **depois do "perdeu",** o próximo toque de aviso espera 120 ms, para as duas fases não se misturarem (a primeira versão esperava um intervalo inteiro, e os avisos curtos de saindo de traseira, que quase sempre vêm logo depois de um "perdeu", acabavam antes do toque);
   - **a vibração do freio** (opcional, desligada de início) fica calada no gatilho esquerdo enquanto a roda travando estiver no aviso ou no "perdeu", para não encher os intervalos entre os toques;
   - **no gatilho direito,** o aviso de troca continua passando na frente da patinagem, como hoje.
7. **Os cartões na aba Controle › Xbox:** em cada um dos quatro, só o liga/desliga, a **Intensidade** (0 a 100%) e a **Sensibilidade** (0 a 100, de 5 em 5, com a palavra do item 4), e o pedal:
   - **«Só com o freio a partir de»:** de 0 a 100%, de 5 em 5, **padrão 50% (dono)**. A ajuda diz o custo: «cerca de 1 em cada 13 a 20 travadas começa com o pé abaixo da metade, quase sempre soltando o freio na entrada da curva: essas não vibram»;
   - **«Só com o acelerador a partir de»:** de 0 a 100%; o padrão continua 15%;
   - **saem destes quatro cartões:** «Intensidade no começo» e «Intensidade máxima» (vira uma Intensidade só), «Frequência no começo» e «Frequência máxima», «Começa quando a dianteira/traseira passa de» e «Máximo quando frente + traseira somam»;
   - **saindo de frente e de traseira** não seguem mais a sensibilidade da aba Derrapagem. A caixa de escorregamento continua com a dela;
   - **os botões de teste** tocam 2 s: 1,2 s de aviso, chegando cada vez mais perto de perder, e 0,8 s do "perdeu". Com a Sensibilidade em 0, só os 0,8 s do "perdeu". Como antes, eles tocam só num controle ligado no PC; com a saída do tablet ligada e sem controle no PC, a aba diz isso, e no tablet os efeitos se sentem dirigindo.
8. **Zebras que somem em piso contínuo** (a ideia é do **dono**, 2026-12-17; os números são sugestão do agente; `KerbFade.cs`), no cartão das zebras do Xbox e do tablet:
   - **«Sumir em piso contínuo (terra, grama)»,** ligado de início, também para quem já tinha ajustes salvos;
   - **«Começa a sumir depois de»:** de 1 a 10 s, de 0,5 em 0,5 s, padrão 3 s;
   - **como funciona:** o app conta há quanto tempo o sinal de piso irregular (o mesmo que faz as zebras vibrarem, de qualquer lado) está ligado sem parar. Uma falha de menos de 0,5 s conta como o mesmo trecho. Passado o tempo escolhido, a vibração das zebras cai em linha reta até zero em 2 s. Depois de 0,5 s sem piso irregular, ela volta inteira na próxima zebra;
   - **o botão de teste** das zebras não muda. O DualSense não muda.
9. **Ajustes salvos e presets** (uma vez só, em `XboxFeel.Fix`; vale para o `settings.json`, os presets de vibração e os rascunhos deles):
   - **a Sensibilidade** é um campo novo e opcional do `FeelSetting` (`sens`, de 0 a 1). Sem ele, os quatro efeitos recebem **30**. Ela **não** vem do «começa em» antigo: 5% ou 25% na régua velha cairiam perto da sensibilidade máxima;
   - **no mesmo passo, o pedal do freio em 3% ou menos passa para 50%** (o padrão de 50% é decisão do **dono**). Isso também muda o 0% do próprio dono, que pode voltar ao valor que quiser. Outros valores ficam. O pedal do acelerador fica;
   - **o pedal vai de 0 a 100%** (antes, de 0 a 50%);
   - **os números antigos** (`strengthStart`, `hz`, `hzTop`, `slipStart`, `slipFull`, `slipStartRear`) ficam no arquivo, sem uso nestes quatro efeitos, para a beta 5 continuar lendo;
   - **rodar duas vezes não muda nada.** O DualSense nunca recebe a Sensibilidade e segue igual.
10. **O registro** (`xbox-<data>.txt`) anota, a cada segundo, a fase mais alta de cada um dos quatro (0 nada, 1 aviso, 2 perdeu) e o maior valor da travada e da patinagem (`lockMax`, `spinMax`), só com números. A linha dos ajustes (Sensibilidade, pedais, zebras) sai de novo quando um ajuste muda com os efeitos ligados, no máximo uma vez por segundo, para cada fase do registro poder ser ligada ao ajuste que a fez. Ele sai do caminho do PC (com "Efeitos ao vivo" ligado na aba Xbox), que usa os mesmos pacotes e ajustes do tablet; o tablet não tem registro próprio.

## Segunda rodada (2026-12-17, à noite)

### O que o dono disse

Depois de jogar com a primeira versão de teste, com tração dianteira, traseira e integral (as sensibilidades dele terminaram em 25 no freio, 50 no acelerador e 80 em saindo de frente e de traseira; Geral em 90%): *"Fiz alguns testes aqui com tração dianteira, trazeira e integral e no geral quando eu senti o aviso foi só de 80% de sensibilidade pra cima. Poucas foram as situações em que eu senti o aviso."* O pedido dele continua o do dia: aviso sutil e fraco, "perdeu" mais forte e diferente; 0 só quando perde; no alto, a partir de uns 70% da aderência.

### O que o registro daquela noite e as gravações mostraram

- No registro por segundo (`xbox-20261217-210604.txt`), com as sensibilidades em 25/25/30/25, o "perdeu" apareceu em 61 segundos da travada e 86 da patinagem, mas o aviso sozinho em só 20 e 21; com a patinagem em 80, 59 segundos de aviso para 215 de "perdeu". O "perdeu" quase sempre vinha sem um segundo inteiro de aviso antes, e um registro por segundo esconde avisos mais curtos que o segundo em que acabam.
- Refazendo o modelo da primeira versão sobre as 4 gravações completas (0,85 h, tração integral, classe A), em 30: a linha ficava a um passo do "perdeu" (1,55 na travada; 1,18 na patinagem e nas curvas, dentro do platô), o aviso durava 100 a 230 ms na mediana e **metade dos avisos da travada e da patinagem durava menos de 0,1 s**; os toques (100 ms, 20% a 40% de F) ficavam em 0,36 no gatilho e 0,28 nos cabos e, pelas hipóteses de motor da análise, **nenhum aviso de saindo de frente ou de traseira chegava ao que o motor dos cabos mostra**. Em 80, a linha ficava longe o bastante para o aviso durar: por isso ele só sentiu de 80 para cima.

### O que mudou (tudo sugestão do agente, medido antes nas gravações)

1. **As linhas** passam a seguir a aderência do pneu (item 4): em 30, uns 95% da aderência de lado nas curvas (0,77), e no freio a traseira avisa primeiro (1,82), a frente depois (2,82).
2. **O aviso dura pelo menos 0,37 s nos gatilhos e 0,42 s nos cabos** e, nos gatilhos, lê o maior das últimas 3 leituras em vez da média de 5 (item 5).
3. **Os toques ficam mais longos e mais fortes** (140 ms nos gatilhos, 160 nos cabos; de 35% a 55% de F), o primeiro sai na hora, o pontapé dos cabos vai a 75% de F (até 45%) e dura 90 ms, nos cabos o pulso nunca fica abaixo de 25% depois do Geral, e depois do "perdeu" o próximo toque espera 120 ms em vez de um intervalo inteiro (item 6).
4. **As palavras da tela** e o «≈ X% da aderência» seguem as linhas novas (item 4).

**Não mudou:** a regra do "perdeu" (item 5), os pedais, o padrão 30, o DualSense, as zebras, o registro e os ajustes salvos (as sensibilidades que o dono escolheu, 25/50/80/80, ficam como estão; nada é migrado). Em 0, o comportamento é idêntico ao da primeira versão: só o "perdeu".

### O que a medição diz do modelo novo (gravações mais as 12 voltas do carro 3288 daquela noite)

- Em 30, os quatro efeitos juntos ligam algum aviso em 32,7% do tempo dirigindo (109 toques por minuto): em quantidade, o 80 da primeira versão (33,0%, 121 toques), com menos alarmes falsos por hora nos quatro, avisos 2 a 4 vezes mais longos (mediana de 200 a 430 ms) e 95% a 98% deles acima do que os motores mostram. O "perdeu" fica em 10,3% do tempo, igual em todas as sensibilidades.
- Travada: avisa antes de 67% das travadas com um toque inteiro (era 64%) e 31% com 0,25 s ou mais (era 13%); liga em 24,6% da freada forte (era 19,4%), com menos avisos (273 contra 341) e menos alarmes falsos (160 contra 228). Com o carro 412 (dia de ABS, sem travadas), liga em 21,4% (era 11,4%): a única gravação em que o modelo novo vibra mais que o antigo em 30.
- Patinagem: avisa antes de 51% das patinadas (era 12%); liga em 16,7% do tempo com acelerador (era 2,4%).
- Saindo de frente: avisa antes de 62% (era 42%); liga em 23,0% do tempo em curva (era 7,8%); 86% dos avisos não são seguidos de perda (no 80 da primeira versão, 90%). Nas voltas do carro 3288: 28,9% do tempo (era 6,8%), metade das saídas avisada antes (era 20%).
- Saindo de traseira: as saídas são súbitas (145 nas gravações, 7 nas voltas); nem o modelo antigo nem o novo avisam antes delas. O aviso liga em 4,7% do tempo em curva e 77% dele não é seguido de perda (pergunta E7).
- Aviso e "perdeu" não se confundem pelo nível: nenhum aviso chega a 80% do comando do "perdeu" (gatilhos 0,48 a 0,60 contra 0,92; frente 0,38 contra 0,50; traseira 0,40 contra 0,64), e os toques têm o motor parado por 110 a 120 ms ou mais entre eles.
- Alternativas medidas e descartadas: os cabos também pelo maior de 3 (mais 3 pontos de aviso na frente, mas 37% mais alarmes falsos por hora na traseira); sem os 120 ms depois do "perdeu" (a parte sentida dos avisos de traseira cai de 80% para 63%); padrão 20 ou 25 (dentro de 5 pontos do 30, sem razão para trocar o padrão).

### O que fica em aberto nesta rodada

- A **E2 (d)**, traseira primeiro, inverte a (c) da primeira versão: é o dono quem decide.
- O **padrão 30** vale a quantidade do 80 que ele sentiu; se for demais, 20 ou 15 no mesmo controle; cada efeito pode ter o seu (E3).
- **Saindo de traseira:** manter o aviso ou deixar em 0 a 10 por padrão (E7).
- **O pontapé de saindo de frente** chega a 76% do "perdeu" dela por 90 ms (E8).
- **Com o maior de 3 nos gatilhos,** uma leitura isolada acima da linha nas três primeiras de uma pisada liga o aviso na terceira (a média da primeira versão não ligava): a ouvir nas freadas em volta do ajuste do pedal. A duração mínima acaba na hora quando o pé sai do pedal, como antes.
- **A base de dados** continua a mesma: 4 gravações de tração integral, classe A, ABS ligado, mais os ângulos das voltas do carro 3288; tração dianteira e traseira sem gravação completa; o «≈ X% da aderência» tem uns 10 pontos de incerteza; a escala do acelerador em aderência não foi medida. Os "sentidos" vêm de hipóteses de motor, não de medida no aparelho.

### Roteiro de teste para o dono (sugestão)

1. Parado, na aba Controle › Xbox, os quatro em 30: o botão de teste de cada um. Esperado: 1,2 s de toques cada vez mais rápidos e um pouco mais fortes, depois 0,8 s contínuo e claramente mais forte (na frente e na traseira, cada pulso abre com um pontapé mais forte). Um efeito em 0 e o botão de novo: só a parte contínua.
2. Asfalto, ABS ligado: freadas fortes em reta entrando na curva, algumas limpas e algumas fortes demais. Esperado: 2 ou 3 toques no gatilho esquerdo logo antes de travar, contínuo enquanto trava; numa freada limpa, nada ou um grupo curto de toques que para quando o pé alivia. Dizer se os toques vêm com o carro ainda reto (a traseira avisa primeiro) e se vêm em quase toda freada (demais → 20).
3. Acelerador no fundo saindo de curvas lentas e da parada: toques no gatilho direito antes de patinar, contínuo patinando; nada em velocidade constante.
4. Curvas rápidas, um pouco rápido demais na entrada: pulsos no motor leve (frente), com o pontapé no começo de cada um, contínuo só quando a frente sai de verdade; o motor pesado (traseira) só quando a traseira escapa. Em duas ou três voltas limpas, contar por alto quantas vezes os pulsos vieram sem o carro perto do limite: se for "sempre", ir para 20 ou 15 e repetir.
5. Os quatro em 0 por uma volta: só o "perdeu" contínuo, igual a hoje.
6. Dizer, por efeito: pouco, certo ou demais em 30; qual ajuste ficou bom; se confundiu aviso com "perdeu" (em especial o pontapé da frente); se a traseira avisar primeiro no freio pareceu certo (é a resposta da E2); e se o DualSense continuou como antes.

### Não verificado

A segunda versão foi escrita com o dono no jogo e compilada na manhã seguinte (2026-12-18), ao sim dele, com os 883 testes do Core aprovados (`SlipFeelTests`, `XboxFeelTests` incluídos). Não foi vista na tela nem sentida no tablet: falta conferir a página Xbox (as palavras da Sensibilidade por efeito, o «≈ X%» a partir de 10, os botões de teste) e o registro, e depois o teste dele no jogo pelo roteiro acima.

## O que este ADR substituiria, se aceito

As decisões do dono nos ADRs abaixo estão citadas com as palavras dele. O teste dele diz se elas mudam.

### No ADR-0026 (2026-12-03)

- **«Começar em 25% do limite»** (*"Faz todo sentido, eu quero sentir o carro saindo e não sentir depois que perdi pra daí consertar"*). O objetivo continua: é para isso que serve o aviso. A linha de 25% sai, porque ligava em quase toda freada.
- **«A frequência acompanha o deslizamento»** (*"Boa, façamos assim então"*). Não há mais frequência escolhida nos quatro efeitos: no aviso, o ritmo acelera conforme chega perto de perder; no "perdeu", a vibração é contínua.
- **A regra medida do Race Element** (escorregamento combinado; começos de 25% e 25% no freio, 330% e 25% no acelerador; máximo perto de 620% e 340%; sem espera). A ressalva da tração dianteira (frente a partir de 330%) se resolve pela tração do carro.
- **A aprovação do dono no jogo** (*"Já fiz o teste com o nosso, ficou bom"*) foi do DualSense. **Por isso o DualSense fica como ele aprovou** até ele testar o modelo novo no Xbox, pelo tablet (pergunta E6). Nesta versão de teste, o ADR-0026 vale inteiro para o DualSense.

### No ADR-0035 (2026-12-12)

- **(a)2, intensidade e frequência em cada efeito** (*"sliders de intensidade e frequência pra cada uma daquelas opções... pro slip de aceleração, de over e understeer"*): nestes quatro cartões, saem a intensidade no começo e máxima e as duas frequências, e fica uma Intensidade e a Sensibilidade (pergunta E5). Nos outros efeitos, nada muda.
- **(a)3, «os gatilhos precisam agir mais»** (*"ele ativa bem menos os gatilhos"*): **o modelo novo faz o gatilho do freio agir bem menos vezes do que hoje**: de cerca de 99% da freada para uns 20% de aviso e 21% de "perdeu" (com o carro 412, 11% e 0%). É o objetivo da mudança, mas vai contra a letra do pedido dele. O teste diz se ele prefere assim.
- **(a)4, «a intensidade precisa variar»** (*"a intensidade não está sendo variável"*): a força passa a variar por fase (o aviso cresce de 20% para 40% de F, o "perdeu" vai a F), e não mais continuamente com o escorregamento.
- **(a)5, saindo de frente e de traseira nos cabos:** continuam, com os mesmos motores.
- **Sugestões do agente substituídas nestes quatro efeitos:** (b)2 (do começo ao máximo), (b)3 (o pulso que cai para 35% em vez de parar), (b)4 (o pulso que começa ligado e os 60 ms depois do escorregamento), (b)6 (os números 1,1, 0,35 e 1,9 de saindo de frente e de traseira, e a sensibilidade da aba Derrapagem) e o teste de 2,5 s da (b)8.
- **Continuam:** (b)1 (frequência = ritmo do pulso, nos outros efeitos), (b)5 (a força mínima de 20% nos gatilhos; pergunta E4) e (b)7 (o aviso de troca).

### No ADR-0028 (2026-12-04)

- **O item 4** (*"Aprovo"*: os efeitos a partir das mesmas regras do DualSense, um pulso no gatilho esquerdo «quando a roda trava ou o ABS age», a frequência como ritmo do pulso). Nestes quatro efeitos, o Xbox deixa de seguir as regras do DualSense (pelo menos enquanto o DualSense fica como está), o ritmo passa a ser fixo em cada fase, e o ABS só conta como "perdeu" quando uma roda passa de 3 (pergunta E1). Os motores de cada efeito não mudam.

### O que não muda

- O caminho até o controle ([ADR-0034](0034-vibracao-xbox-pelo-relatorio-do-controle.md)) e o pacote do tablet ([ADR-0038](0038-vibracao-no-tablet-durante-o-streaming.md)). A saída do tablet não obedecer ao "Efeitos ao vivo" é outra questão, em aberto.
- Os outros efeitos do Xbox: o aviso de troca, a vibração do freio (só calada durante a travada), as batidas e o ronco do motor. As zebras só ganham o item 8.

## Alternativas consideradas

- **Manter a regra de hoje e só trocar os números da tela por palavras:** o gatilho do freio continuaria ligado em quase toda freada, e o aviso não diria nada.
- **"Perdeu" no limite do jogo (1,0):** bate com a ideia de que 100% é perder, mas a vibração forte ligaria em 48% da freada forte, mais ou menos uma vez por freada: o "sempre vibrando" de antes, só que mais forte.
- **Só a frente avisa na travada (E2 a)** ou **as quatro rodas na mesma linha (E2 b):** a primeira avisa antes de só 7% das travadas; a segunda avisa antes de 78%, mas fica ligada em 33% da freada forte. A traseira numa linha própria, mais alta (E2 c), avisa antes de 69% e fica ligada em uns 20%.
- **Tirar a Sensibilidade do «começa em» antigo:** 5% ou 25% na régua velha cairiam perto da sensibilidade máxima, o contrário do que o dono quer.
- **A Sensibilidade em % da aderência nos quatro:** no freio e no acelerador essa escala não foi medida; ali só palavras.
- **"Segurar" ajustável:** o problema real é o vaivém de 10 a 20 ms em volta do limite. As regras fixas do item 5 juntam o vaivém e ignoram um toque isolado, sem mais um controle na tela.
- **"3 leituras seguidas" para o "perdeu":** pega 78% das patinadas de verdade, contra 89% com "3 das últimas 5".
- **Mudar o DualSense junto:** o dono aprovou o DualSense no jogo. Melhor ele testar primeiro no Xbox (pergunta E6).

## Consequências

- **Fica mais fácil:** menos números na tela, palavras no lugar deles e duas sensações diferentes, uma para "quase" e outra para "perdeu". O gatilho do freio deixa de ficar ligado o tempo todo, e a patinagem passa a valer em carros de qualquer tração.
- **Fica mais difícil:**
  - o Xbox e o DualSense passam a se comportar diferente, até a resposta da E6;
  - **mais silêncio:** as travadas com o pé abaixo do ajuste do freio não vibram (1 em cada 13 a 20 com 50%); saindo de traseira quase nunca avisa antes; a patinagem só vibra forte a partir de 1,5.
- **Riscos assumidos:**
  - os números vêm de menos de 1 hora de 4 carros de tração integral da classe A, com o ABS ligado. Tração dianteira e traseira estão sem teste. O "perdeu" da patinagem (1,5 ou 2,0), a linha da traseira na travada e o «≈ X% da aderência» são estimativas;
  - **com o Geral em 10%** (o dono usava; hoje está em 90%), o aviso e o "perdeu" podem ficar parecidos demais: nos gatilhos, uns 23–24% contra 28%; nos cabos, o piso de 25% da segunda rodada vira a própria Intensidade, e o aviso fica no nível do "perdeu" (5,5% na frente), separado só pelo ritmo (pergunta E4);
  - o tempo que cada motor leva para girar, o pontapé dos pulsos (75% de F até 45%), o piso de 25% dos cabos e os ritmos pelo Moonlight, pelo Wi-Fi e pelo Bluetooth não foram medidos no aparelho; os "sentidos" da segunda rodada vêm de hipóteses de motor da análise, não de medida;
  - **voltar para a beta 5** funciona: ela lê o arquivo, com os números antigos. Mas ela não conhece os campos novos e os perde se gravar o arquivo; e o freio fica com o pedal em 50%. Voltando para esta versão, a Sensibilidade volta a 30.
- **Não verificado:** a primeira versão foi conferida com os testes do Core; a segunda (à noite) foi compilada na manhã seguinte com os 883 testes do Core aprovados. Nada visto no jogo nem sentido no tablet. Nem se o sinal de piso fica mesmo ligado o tempo todo na terra e na grama (vem da descrição do dono, não das gravações).

## Perguntas ao dono

Nenhuma respondida ainda. A versão de teste usa as escolhas marcadas abaixo, para o dono sentir e decidir.

- **E1. No freio, quando conta "travou"?**
  - (a) Roda travando de verdade, a uns 60% da velocidade do carro: uns 21% da freada forte (30% num dia, 0% com o carro 412). **Sugestão do agente, usada na versão de teste.**
  - (b) ABS forte, a frente uns 30% mais lenta: uns 32% (42% e 7%).
  - (c) No limite do jogo: uns 48% (26% com o carro 412), quase uma vez por freada.
- **E2. Quem liga o aviso fraco no freio?** (com a Sensibilidade em 30)
  - (a) Só a frente: uns 11% da freada forte; avisa antes de só 7% das travadas.
  - (b) As quatro rodas, na mesma linha: avisa antes de 78%, mas liga em uns 33% (35% com o carro 412).
  - (c) A frente, e a traseira só bem perto de travar: avisa antes de 69%, liga em uns 20% (11% com o carro 412). **Sugestão do agente na primeira versão de teste.**
  - (d) **A traseira primeiro**, numa linha mais baixa (1,82 em 30), e a frente numa linha 1,0 acima (2,82). Com o modelo da segunda rodada: liga em 24,6% da freada forte (a (c) refeita com os eixos trocados: 24,5%, com os mesmos 160 alarmes falsos) e avisa antes de 67% das travadas com um toque inteiro (a (c) refeita: 32%), 35% com 0,25 s ou mais (16%); em 50, 76% contra 55%. Nas gravações, 117 das 124 travadas novas começam atrás. **Sugestão do agente na segunda rodada, usada na segunda versão de teste. Inverte a (c): precisa da sua palavra.**
- **E3. Sensibilidade padrão** (números da segunda rodada):
  - (a) 0.
  - (b) 30, um pouco antes de perder: freio uns 25%, acelerador uns 17%, frente uns 23%, traseira uns 5% do tempo de cada um; os quatro juntos em 32,7% do tempo dirigindo, a quantidade da primeira versão em 80. **Sugestão do agente, usada nas duas versões de teste.** Se for demais, 20 (27,5%) ou 15 (24,2%) no mesmo controle, sem mudar código; cada efeito pode ter o seu padrão.
  - (c) 50, uns 85% da aderência na curva: freio uns 45%, frente uns 28%.
  - (d) 70, uns 80% da aderência na curva: freio uns 49%, frente uns 32%.
- **E4. Com o Geral em 10%** (os gatilhos com mínimo de 20%, os cabos muito fracos):
  - (a) Medir no tablet (uns 2 minutos), gatilhos e cabos, e usar a medida como o mínimo de cada motor e como o toque mais forte no começo de cada pulso. Sugestão do agente; depende do dono.
  - (b) Manter o mínimo de 20% e subir o Geral para 30% ou mais.
  - (c) O Geral deixa de valer para esses quatro efeitos.
  - **Na versão de teste: nada mudou** (escolha do agente só para o teste). O Geral e o mínimo de 20% ficam como estão, e os 30% do começo dos pulsos são um palpite.
- **E5. A intensidade e a frequência que você pediu em 2026-12-12 saem desses quatro cartões. Tudo bem?**
  - (a) Sim: o ritmo passa a dizer a fase. **Sugestão do agente, usada na versão de teste.**
  - (b) Não: "Força do aviso" e "Ritmo do aviso" num "Avançado".
- **E6. O DualSense muda agora?**
  - (a) Muda junto.
  - (b) Fica como você aprovou em 2026-12-03 ("ficou bom") até você testar o novo no Xbox, pelo tablet. **Sugestão do agente, usada nas duas versões de teste.**
  - **Resposta do dono (2026-12-23):** a mesma linguagem visual nos dois, com cada um funcionando do seu jeito. O DualSense ganhou o "Quando avisar" e a faixa e manteve a regra dele ([ADR-0043](0043-uma-pagina-de-vibracao.md), item 4).
- **E7. Saindo de traseira: o aviso fica?** (segunda rodada) As saídas de traseira são súbitas: nem a primeira versão nem a segunda avisam antes delas (3% das 145 saídas das gravações, nenhuma das 7 das voltas), e em 30 o aviso liga em 4,7% do tempo em curva, 77% dele sem perda em seguida.
  - (a) Fica, em 30 como os outros. **Usada na segunda versão de teste.**
  - (b) Padrão de 0 a 10 só nesse cartão (a sensibilidade já é de cada efeito).
- **E8. O pontapé de saindo de frente confunde com o "perdeu"?** (segunda rodada) No cabo direito, o pontapé chega a 0,38 por 90 ms contra um "perdeu" de 0,50 (76%); a traseira, 0,40 contra 0,64.
  - (a) Fica em 75% de F (`SlipPulse.KickShare`). **Usada na segunda versão de teste**, porque foi o que a análise deu como sentido no motor lento.
  - (b) Cai para 60% de F (pontapé de 0,30 na frente).
