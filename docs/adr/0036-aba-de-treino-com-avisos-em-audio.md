# 0036. Criar uma aba de treino, com avisos em áudio, dicas da pista e recordes

- **Status:** Aceita (o dono respondeu item a item em 2026-12-12 e às três perguntas em 2026-12-13; o que está marcado como sugestão continua sugestão)
- **Data:** 2026-12-12 (a proposta e as respostas do dono, no mesmo dia); 2026-12-13 (as respostas às três perguntas)
- **Relacionada a:** [ADR-0025](0025-app-de-overlays-no-jogo.md) (o app, as voltas gravadas, as importadas e o OBS; o item 2 já trazia o "coach por voz" como ideia a polir), [ADR-0029](0029-fantasma-minimapa-e-setores.md) (o fantasma, os setores e as cores reservadas), [ADR-0031](0031-secao-de-setores-e-fantasmas.md) (Proposta; a aba de setores dele entra nesta parte como "Setores", decisão do dono de 2026-12-13), [ADR-0026](0026-gatilhos-e-vibracao-do-dualsense.md), [ADR-0028](0028-vibracao-do-controle-xbox.md), [ADR-0034](0034-vibracao-xbox-pelo-relatorio-do-controle.md) e [ADR-0035](0035-ajustes-da-vibracao-xbox-pedidos-pelo-dono.md) (os controles, que já avisam a troca de marcha), [ADR-0030](0030-overlay-de-proximas-corridas.md) (a caixa que sabe a rota e as voltas antes da largada), [ADR-0021](0021-pistas-pela-telemetria.md) (a rota reconhecida pelo formato; o nome dela dá o piso), [ADR-0016](0016-fontes-publicas-com-opcao-de-saida.md) e [ADR-0024](0024-secao-de-guias-para-iniciantes.md) (quem escreve textos, e com que regras).

## Contexto

A ideia do dono em 2026-12-12, nas palavras dele:

> *"Ideia: criar uma aba destinada a treino com alguns auxílios e cues em áudio pra certas coisas, como por exemplo, toda vez que o jogador solta o freio muito rápido, o app toca um som que a pessoa escolheu pra indicar isso, coisas desse tipo. Dicas da pista, essas coisas."*

A semente já estava no [ADR-0025](0025-app-de-overlays-no-jogo.md), aceito pelo dono, item 2: *"Coach por voz (ideia a polir): uma voz lê as dicas quando o carro se aproxima de cada curva, e uma tecla liga e desliga a narração"*. No mesmo ADR (Alternativas), está registrado que o dono prefere as dicas na tela de carregamento, com o coach por voz como opção, a um texto curva a curva na tela.

No mesmo dia, o agente propôs a aba, e o dono respondeu item a item. Ele também pediu duas coisas novas: uma lista de recordes nesta aba e uma caixa que comemora um recorde no fim da corrida. As respostas estão, nas palavras dele, em [Respostas do dono](#respostas-do-dono-2026-12-12).

**O que é decisão e o que é sugestão.** O que o dono pediu ou aprovou está marcado com **(dono)**. Todo o resto, fora as citações, é sugestão do agente: as regras, os números, os nomes e a ordem. As sugestões ainda podem mudar no mockup ou no teste no jogo.

Fatos que pesam. O agente os mediu em 2026-12-12, só lendo arquivos, nas 4 gravações de diagnóstico do Data Out do dono (46 minutos acima de 30 km/h, carro de tração integral, no controle) e em 36 voltas guardadas dele (dois carros, numa mesma rota de 3,2 km). São pontos de partida, não regras prontas:

- **O ritmo do Data Out:** cerca de 64 pacotes por segundo, um a cada 16 ms. Eles chegam em rajadas, então todo tempo se mede pelo relógio do próprio pacote, nunca pela hora de chegada.
- **O que dá para medir bem:** os pedais (analógicos, com 236 valores diferentes), as forças G, o escorregamento de cada pneu, o giro, a marcha, a posição no mundo e o contador de distância do jogo, que marca o mesmo valor no mesmo lugar em toda volta ([ADR-0029](0029-fantasma-minimapa-e-setores.md)). Esse contador não está em metros; os metros saem das posições.
- **O volante do Data Out se comporta como o analógico do controle, não como o ângulo das rodas.** Acima de 30 km/h, o dono fica metade do tempo com o analógico no fim e 42% do tempo perto do meio. Um aviso pelo volante ("serrando", "virou demais") não serve para quem joga no controle.
- **O exemplo do dono, medido nele mesmo:** para soltar o freio de 60% até 10%, ele leva 47 ms na mediana (3 pacotes), e menos de 125 ms em 9 de cada 10 frenagens. Uma regra fixa "soltou em menos de 120 ms" tocaria em cerca de 85% das frenagens de um piloto bom no controle.
  - O que pesa é o efeito: depois de uma soltura de 40 a 80 ms, ainda virando, a frente escorregou (o carro "saiu de frente") em 33% das vezes; depois de uma de até 40 ms, em 24%; depois de uma de 80 a 200 ms, em 17%.
- **A rapidez do pé no acelerador, sozinha, não previu a patinagem** neste carro: patinaram depois 35% das acelerações de 40 a 100 ms, 37% das de 100 a 200 ms, 22% das de 200 a 400 ms e 53% das mais lentas. Aqui também conta o efeito.
- **Ficar sem pedal por 1 s ou mais** aconteceu 0,3 vez por minuto, quase sempre de propósito, no meio de curvas longas. Na reta, foi raro.
- **As zebras** aparecem dezenas de vezes por minuto, quase sempre em uso normal. Só dá para avisar pelo efeito: um tranco ou um escorregão logo depois.
- **Nas curvas, a velocidade mínima explica o tempo** (correlação de −0,6 a −0,97 nas voltas do dono, numa rota só; uns 0,01 s por km/h nas curvas médias). O ponto de frenagem, sozinho, explica pouco. Um aviso "freie mais tarde" que não olha o resultado ensinaria errado.
- **O app já tem as peças:**
  - a caixa de escorregamento julga patinagem, travada e saídas de frente e de traseira (`Telemetry/Slip.cs`, `SlipJudge`), a cada pacote;
  - o velocímetro aprende a curva de cada motor e o ponto ideal de troca (`Speedo/EngineCurve.cs`);
  - o minimapa pinta os setores (`Telemetry/Sectors.cs`);
  - o fantasma sabe o que fazia no mesmo lugar da pista (onde freou, quanto, em que marcha), em evento cronometrado (corridas e Rivais, onde o relógio da volta corre) (`LapReference.GhostAt`, `GhostMarks`);
  - em evento cronometrado, o app já reconhece o rewind pelo relógio da volta que volta para trás com o carro onde a volta estava (é o "!" da caixa de voltas).
- **Som no PC, hoje:** o único som é um bipe simples do Windows no teste do Xbox com o jogo na frente (`Pad/XboxLab.cs`): um tom fixo, um por vez, que segura a tarefa que o chama até acabar. Mas o app já toca som pelo caminho de áudio do próprio Windows (WASAPI, em modo compartilhado, numa linha própria) na placa de som do DualSense (`Pad/PadSpeaker.cs`), e o núcleo já gera e mistura os sinais dessa vibração (`HapticMixer`). Dá para fazer os avisos sem biblioteca nova.
- **O streaming do dono para o tablet** troca a saída de som padrão do Windows por um aparelho virtual. Só o que toca na saída padrão chega ao tablet.
- **Vozes do Windows no PC do dono:** em português, Daniel e Maria; em inglês, David, Mark e Zira. O app pode usá-las pelo mesmo caminho que já usa para o OCR. O tempo para gerar uma frase não foi medido: o teste ficou para quando o dono estiver fora do jogo.
- **O nome "Treino"** já está sugerido no [ADR-0031](0031-secao-de-setores-e-fantasmas.md) (Proposta) para a aba do LABS de setores, consistência e fantasmas.
- **O que se faz por aí** (só como referência, descrito sem nomes; nunca citado no app): um jogo de corrida de 2023 tem, para quem não enxerga, avisos sonoros da chegada e da passagem pelas curvas e de quanto frear, cada um com prévia, altura e volume ([fonte](https://news.xbox.com/en-us/2023/04/27/forza-motorsport-accessibility-features-blind-driving/), conferida em 2026-12-12); um overlay de treino para simuladores toca três bipes antes do ponto de frenagem, com um ajuste em ms ([fonte](https://vc-docs.pages.dev/overlays/zother), conferida em 2026-12-12); um jogo de rali deixa escolher o momento das chamadas do copiloto em 5 níveis ([fonte](https://www.ea.com/able/resources/ea-sports-wrc); a página não abriu na conferência de 2026-12-12). As queixas mais comuns nos jogos: falar demais, mensagens que não desligam e mensagens repetidas depois de um rewind.

Fatos sobre os recordes, lidos no código do app e nos nomes dos arquivos das voltas guardadas do dono em 2026-12-12:

- **O que o app já guarda:**
  - a melhor volta (circuito) ou a melhor prova inteira (sprint) de cada carro, na mesma classe, em cada rota: são as referências do delta (`LapTracker`, pasta `references`). Quando uma cai, o arquivo da antiga é apagado, e o tempo anterior se perde;
  - toda volta terminada, com todos os canais, na pasta `laps` (`LapStore`). O nome de cada arquivo já diz a data, o carro, a classe, se é volta ou prova, o tempo e onde começou, e o arquivo diz se ela virou a melhor (`IsBest`). Só o jogador apaga voltas;
  - "qualquer carro", no delta, já quer dizer qualquer carro da mesma classe (dono, 2026-12-08).
- **Volta em que o app entrou no meio** (o app abriu no meio da volta, ou depois de um salto): nunca é guardada nem vira referência (`Segment.Complete`).
- **Volta com rewind:** o app marca (o "!" da caixa de voltas, `DeltaState.LapRewound` e `LastRewound`), mas a marca não vai para o arquivo da volta nem para a referência. Hoje, uma volta com rewind pode virar a melhor do delta.
- **Voltas de outros jogadores** (importadas em `.fplap`, ou escolhidas como fantasma) ficam numa pasta e numa lista separadas (`imported`).
- **O fim da corrida não vem no Data Out.** O app deduz:
  - num circuito, cada volta termina quando o número da volta sobe, com o tempo que o jogo dá;
  - na última linha de um circuito e na chegada de um sprint, o jogo só manda "fora da corrida". Com a rota inteira para trás, uns 3 s disso (200 pacotes) contam como a chegada (`LapTracker.FinishOffPackets`);
  - andar 150 m com o relógio da volta parado é mundo aberto, e o evento acabou;
  - num campeonato lido pela caixa de próximas corridas, o app sabe quantas voltas a corrida tem e a fecha pela distância (voltas × 5.920 unidades, `ChampionshipTracker`);
  - no Rivais, não há chegada: as voltas seguem até o jogador sair.
- **Quantas vezes um recorde cairia:** nas voltas guardadas do dono (14 dias, 1.058 voltas e provas inteiras, 49 rotas, contadas pelos nomes dos arquivos), sem contar a primeira vez de cada carro numa rota (348 vezes):
  - a melhor do carro na rota caiu 386 vezes, em 217 combinações de dia, carro e rota (uns 15 por dia jogado);
  - a da classe na rota, 143 vezes;
  - a da rota com qualquer carro, 112 vezes.
  - Essas contas incluem voltas com rewind, que o arquivo não marca, e muitas voltas de Rivais.

## Respostas do dono (2026-12-12)

O dono respondeu a cada linha da proposta, como ela foi resumida para ele. Cada resposta está aqui, exata, ao lado do que ela responde.

1. **Os dois modos do aviso do freio.** A proposta:
   > - Por consequência (padrão sugerido): só toca quando a soltura rápida fez a frente escorregar logo depois. Nas suas gravações, seria por volta de 1 aviso a cada 2 minutos.
   > - Exercício: toca toda vez que você passar de um alvo escolhido (80, 120 ou 200 ms), como você descreveu.

   O dono:
   > os dois modos são bons.
   > Eu mesmo preciso melhorar nesse ponto. Algumas tunagens são mais "forgiving" com esse estilo, mas é algo que eu posso melhorar, eu mesmo.

2. **O aviso do acelerador.** A proposta:
   > Acelerou de uma vez na saída e patinou.

   O dono:
   > É, esse já é um pouco mais óbvio do que o da frenagem, mas dá pra ter, com uma configuração de threshold.

3. **Sem pedal na reta.** A proposta:
   > Ficou sem pedal nenhum na reta.

   O dono:
   > Não entendi a relevância

4. **A troca de marcha.** A proposta:
   > Trocou de marcha cedo ou tarde, ou ficou no limitador, pela curva de potência que o app aprende de cada motor.

   O dono:
   > Também não sei se acho interessante pq algumas vezes é melhor segurar, e já tem o feedback visual da shift bar pra avisar sobre isso

5. **O tom do setor.** A proposta:
   > Um tom ao fechar cada setor, um para ganhou tempo e outro para perdeu.

   O dono:
   > Esse pode ser mais bacana

6. **A contagem até a frenagem do fantasma.** A proposta:
   > Uma contagem em bipes até o ponto onde o fantasma freou.

   O dono:
   > interessante também

7. **Os sons.** A proposta:
   > Sons:
   >
   > - Os sons que vêm no app são gerados por ele mesmo, sem sons de terceiros. Você também pode escolher um arquivo seu, e as dicas podem usar a voz do Windows.
   > - Por padrão, o som sai na saída normal do Windows, que chega ao tablet. Se quiser deixar os avisos fora da live, dá para escolher outro aparelho.

   O dono:
   > beleza

8. **As dicas da pista.** A proposta:
   > Dicas da pista: primeiro, as aprendidas do fantasma (onde ele freou e em que marcha). Depois, frases curtas escritas por você para cada rota.

   O dono:
   > pode ser interessante... esse daqui acompanharia o projeto labs do site, que está ainda em desenvolvimento. Mas quando tivermos dicas específicas, pode aparecer no app também, nessa aba, por um áudio ou com um overlay, ou ambos.

9. **Pedido novo: a lista de recordes.**
   > Nessa aba, ter um histórico de melhores voltas por carro/pista (tipo recordes que forem quebrados recentemente) em uma lista que pode ser expandida, mas por padrão mostra algo tipo as 10 últimas.

10. **Pedido novo: a comemoração de recorde.**
    > Um overlay bonitinho com uma animação simples, mas interessante que aparece ao final de uma corrida ou evento quando vc bate um recorde de tempo naquela pista com aquele carro, ou quando bate o tempo daquela pista com qualquer carro, etc.

**O que ele não respondeu:** o nome e o lugar da aba (e o choque com o "Treino" do ADR-0031), se a voz do Windows entra já na primeira etapa, e se a voz curva a curva começa desligada. As duas primeiras viraram as perguntas 1 e 2, respondidas em 2026-12-13 (abaixo); a voz curva a curva continua como sugestão.

## Respostas às perguntas (2026-12-13)

O agente fez três perguntas ao dono (as antigas perguntas 1 a 3 deste ADR). As respostas, exatas, ao lado do que cada uma responde:

1. **Nome e lugar.** A pergunta: uma parte nova "Treino" no menu, com as abas Avisos, Fantasma, Dicas da pista, Recordes e Resumo; a ideia é juntar com o [ADR-0031](0031-secao-de-setores-e-fantasmas.md) e pôr os setores dele como mais uma aba ("Setores") dentro de Treino.
   > beleza, por enquanto pode ser
2. **A voz do Windows.** A pergunta: a voz entra já na primeira etapa, junto com os bipes, ou só depois, com as dicas da pista (sugestão do agente: depois).
   > pode ser a voz do windows inicialmente pra testar e depois qq coisa mudamos
3. **Quais recordes contam e quais comemoram.** A pergunta trazia a contagem nas voltas dele: o recorde do carro na pista caiu 217 vezes em 14 dias (uns 15 por dia jogado), o da pista com qualquer carro 112 vezes (uns 8 por dia); a sugestão do agente era comemorar só o da pista com qualquer carro e o da classe, com o do carro como opção.
   > Tudo bem, no início vai ter um monte mesmo, depois vai ficando mais estável. A pessoa vai poder ligar e desligar essas comemorações.

## Decisão

O que vem do dono está marcado com **(dono)**; o resto é sugestão do agente.

1. **Onde fica.** Uma aba de treino **(dono)**, com a lista de recordes dentro dela **(dono)**. **Uma parte nova, "Treino", no menu da esquerda, com cinco abas embaixo (dono, 2026-12-13: _"beleza, por enquanto pode ser"_).** O lugar no menu, logo depois de LABS, é sugestão:
   - **Avisos:** os avisos de pedal e os ajustes gerais;
   - **Fantasma:** os avisos que comparam com o fantasma (o tom do setor e a contagem até a frenagem);
   - **Dicas da pista:** as dicas aprendidas do fantasma e, quando o LABS do site tiver, as de cada pista;
   - **Recordes:** a lista de recordes quebrados (item 8);
   - **Resumo:** o que aconteceu em cada volta.
   - **A aba de setores e consistência do [ADR-0031](0031-secao-de-setores-e-fantasmas.md) entra aqui como "Setores" (dono, 2026-12-13),** e "Treino" é o nome da parte inteira. Com isso ela sai do LABS, onde o ADR-0031 a punha. O resto do ADR-0031 continua Proposta.
   - O modo treino começa **desligado**. Um atalho de teclado liga e desliga os avisos a qualquer momento, como o ADR-0025 já previa para a narração.
   - A lista de recordes e a caixa de comemoração não dependem do modo treino: a lista se preenche sempre, e a caixa é uma caixa como as outras.

2. **Avisar pelo efeito, não por uma régua fixa.** Os avisos de pedal têm dois modos, e o dono quer os dois **(dono: "os dois modos são bons")**:
   - **Por consequência:** só avisa quando o gesto rápido causou um problema logo depois (a frente escorregou, as rodas patinaram). Sugestão: é o padrão, porque uma régua fixa apita o tempo todo para quem joga bem (os números do Contexto). Este modo também respeita o que o dono notou: algumas tunagens perdoam mais esse estilo, e com elas o aviso toca menos, porque a frente não escorrega.
   - **Exercício:** o jogador escolhe um alvo, e o app avisa toda vez que ele passar do alvo, como o dono descreveu. O dono disse que quer melhorar nisso ele mesmo, então a troca de modo fica à vista, no alto da linha de cada aviso (sugestão). A meta é fazer o som parar. No fim da volta, uma nota ("freadas progressivas: 5 de 9"). No exercício, treina-se uma técnica por vez, e os outros avisos de pedal ficam quietos.

3. **A primeira leva: quatro avisos (dono),** cada um com o som que o jogador escolher (pedido do dono).
   1. **Soltou o freio de uma vez** (o exemplo do dono, nos dois modos, **dono**). Soltar o freio de uma vez ainda virando joga o peso para trás, e a frente perde aderência. Soltar aos poucos até o meio da curva chama-se *trail braking*. Os números abaixo são sugestão:
      - **Conta como frenagem** quando o freio passa de 60% com o carro a 50 km/h ou mais. A soltura vai do último momento acima de 60% ao primeiro abaixo de 10%.
      - **Por consequência:** a soltura levou menos de 80 ms, o carro ainda estava virando (0,5 g de lado ou mais; 0,5 g é metade do peso do carro empurrando para o lado) e, em até 0,8 s, a frente escorregou por 0,3 s ou mais. "Escorregou" usa os mesmos limites da caixa de escorregamento (a frente passa do limite de aderência bem mais que a traseira), mas sem esperar o meio segundo e o custo em velocidade que a caixa pede para avisar. Nas gravações do dono, isso tocaria uns 1,4 vez por minuto; com a pausa mínima e o limite de um por curva (item 5), uns 0,5, pela conta.
      - **Exercício:** o jogador escolhe o alvo, 80, 120 ou 200 ms. O de 200 ms é para volante e pedais, que são mais lentos que o gatilho. Avisa toda soltura mais rápida que o alvo que termina em curva ou ainda freando forte.
      - **Nunca avisa** numa frenagem em linha reta que termina numa reta.
   2. **Acelerou de uma vez e patinou** **(dono, "com uma configuração de threshold")**. Sugestão: o acelerador foi de 20% ou menos a 80% ou mais rápido demais, virando (0,6 g de lado ou mais), e em até 0,5 s as rodas de tração patinaram ou a traseira escapou (pelas regras da caixa de escorregamento).
      - **O limite é ajustável (dono).** Sugestão de como: quanto tempo conta como "de uma vez" (150 ms no padrão, de 80 a 300 ms) e quanto escorregamento conta (a Sensibilidade, em 3 níveis).
      - O modo exercício também pode existir aqui, com o mesmo limite como alvo (sugestão).
      - Com o controle de tração do jogo ligado, que segura a patinagem, deve tocar menos, e está certo; quanto menos não foi medido.
   3. **Tom do setor** **(dono: "Esse pode ser mais bacana")**. Ao sair de cada setor, um tom que sobe (mais rápido), um que desce (mais lento) ou um acorde (melhor da sessão). É a mesma comparação que já pinta o minimapa, com a mesma escolha de base ([ADR-0029](0029-fantasma-minimapa-e-setores.md)). Só em evento cronometrado.
   4. **Contagem até o ponto de frenagem do fantasma** **(dono: "interessante também")**. Sugestão: dois bipes curtos, a 1,0 s e a 0,5 s do ponto onde o fantasma começou a frear, e um tom de "freia" no ponto.
      - O fantasma é o mesmo das marcas roxas dos velocímetros e dos pedais: o primeiro fantasma escolhido para a pista ou, sem escolha, o "Fantasma de" da aba Radar (por padrão, a melhor volta da sessão).
      - Chegando mais rápido que o fantasma, o ponto vem antes; mais devagar, depois. A correção sai de uma conta pela velocidade, limitada a 30 m.
      - O tempo que o som leva até o ouvido é descontado, com um ajuste fino em ms.
      - Não toca se o jogador já está freando, se está bem mais lento que o fantasma (abaixo de 70% da velocidade dele), fora do caminho do fantasma ou logo depois de um rewind.
      - É o começo das dicas da pista (item 7).
   - **Saíram da primeira leva, pelo dono:**
     - **Sem pedal na reta.** O dono não viu a relevância (resposta 3). As gravações dele concordam: ficar sem pedal foi quase sempre de propósito, no meio de curva, e raro na reta.
     - **Troca de marcha cedo, tarde ou no limitador.** Às vezes é melhor segurar a marcha, e a barra de troca do velocímetro já avisa na tela (resposta 4). Os controles também já avisam a troca.
     - A pesquisa dos dois fica em Alternativas.

4. **A segunda leva** (sugestão; o dono não respondeu), depois de a primeira passar no teste do dono:
   - **comparar com o fantasma em cada curva,** com as curvas aprendidas das voltas do próprio jogador: freou antes ou depois, passou mais devagar, usou outra marcha. Só avisa na saída da curva, e só quando a curva também custou tempo (0,05 s ou mais). Nunca o ponto de frenagem sozinho. Como o próprio dono varia de volta para volta (o ponto de frenagem de ±3,5 a ±38 m, a velocidade mínima de ±3,8 a ±10 km/h), os limites começam em 15 m e 5 km/h e depois seguem a variação de cada jogador;
   - **ganhou ou perdeu tempo na curva,** com um tom por 0,1 s;
   - **aliviou o acelerador no meio da curva e a traseira escapou;**
   - **freou forte virando.** Com ABS, o aviso se chama "ABS trabalhando na curva", para não dizer "travou" a quem tem ABS;
   - **os escorregamentos em som** (patinou, travou, saiu de frente, saiu de traseira). A caixa e o controle já avisam, então começam desligados;
   - **a zebra que desequilibrou o carro,** o **zigue-zague** (pela rotação do carro, não pelo volante) e a **aderência que sobrou** na curva.
   - **Fora dos planos:** qualquer aviso pela entrada do volante.

5. **Regras contra a falação** (sugestão), para todos os avisos. Falar demais é o maior risco desta ideia.
   - No máximo **um aviso a cada 2,5 s** e um por curva.
   - Cada aviso tem uma **pausa mínima** própria, de 6 a 10 s. Se o mesmo erro se repete, a pausa daquele aviso dobra e volta ao normal depois de uma volta sem o erro.
   - Depois de **3 vezes o mesmo aviso numa volta,** ele fica quieto e só entra no resumo.
   - **Um aviso que não toca na hora (até uns 0,4 s depois do fato) é descartado, nunca atrasado:** um som fora de hora ensina errado.
   - **Silêncio:** nos menus e na pausa; sem pacotes por meio segundo; com o jogo fora da frente (opção, ligada); por 2 s depois de um rewind ou de um salto de posição; por 1,5 s depois de uma batida; com o freio de mão puxado; durante um drift; com alguma roda no ar; abaixo de 30 km/h; de ré; e no "Testar sem o jogo", onde só os botões de teste tocam.
   - **A voz não fala freando forte nem no meio da curva** (opção, ligada): ela espera a reta ou desiste. Os bipes curtos podem tocar.
   - **"Quanto o app fala":** **Só o essencial** (o padrão: o freio, o acelerador e o tom do setor), **Normal** (os quatro) e **Tudo** (com a segunda leva, quando existir). Mexer num aviso vira "Personalizado".
   - **Antes de ligar no jogo,** o agente passa as 4 gravações do dono pelos avisos, fora do repositório, e conta quantos tocam por minuto. A meta no padrão é **1 por minuto ou menos** para um piloto experiente. Todos os números deste item são pontos de partida, a ajustar com essa contagem e com o teste do dono.

6. **Como os sons tocam.** O dono aprovou o básico **(dono: "beleza")**: os sons que vêm no app são gerados por ele, sem sons de terceiros; o jogador pode escolher um arquivo seu; as dicas podem usar a voz do Windows; o som sai na saída padrão do Windows, que chega ao tablet, com a opção de outro aparelho para deixar os avisos fora da live. **A voz do Windows entra já na etapa 0, para testar (dono, 2026-12-13: _"pode ser a voz do windows inicialmente pra testar e depois qq coisa mudamos"_).** Os detalhes abaixo são sugestão.
   - **Um tocador só para o app.** A mistura e a geração dos sons ficam no núcleo do app, testadas sem placa de som. A saída usa o caminho de áudio do próprio Windows (WASAPI, em modo compartilhado: o som se mistura com o do jogo), com o código que o app já usa no DualSense. Nenhuma biblioteca nova.
   - **A saída padrão é "Saída padrão do Windows" (dono)** e segue as trocas do Windows. É o que chega ao tablet no streaming do dono, e é o que entra numa live que grava o som do PC.
   - **Opção: outro aparelho (dono),** por exemplo um fone, para deixar os avisos fora da live. Se ele sumir, o app volta para a saída padrão e avisa na aba. O texto da aba explica isso sem citar programas, mais ou menos assim: *"Se você transmite ou grava, os avisos podem ir junto com o som do PC. Para deixá-los de fora, escolha outra saída aqui ou capture só o som do jogo no programa de transmissão. Para jogar pelo celular ou tablet, deixe na saída padrão."*
   - **Atraso:** pela conta, uns 20 a 45 ms do pacote ao som, com fio; não foi medido. Um fone Bluetooth costuma somar 100 a 250 ms, e a aba avisa.
   - **O som fica aberto** enquanto o modo treino está ligado e o carro está na pista, tocando silêncio, e fecha 8 s depois de sair do carro. Abrir o som só na hora atrasaria o primeiro aviso.
   - **Sons do próprio app (dono),** gerados por ele, sem arquivo de ninguém e nada do jogo: bipe, bipe duplo, grave, tom que sobe, tom que desce, clique, sino, arpejo e a contagem. Cada um com altura (grave, médio ou agudo) e volume, mais um volume geral. Ficam entre 600 e 2.000 Hz, para atravessar o ronco do motor sem cansar o ouvido.
   - **Um arquivo do jogador (dono).** No pedido: *"um som que a pessoa escolheu"*. WAV na primeira etapa; MP3 depois, convertido uma vez pelo próprio Windows na hora de escolher e guardado como WAV no PC. Até 5 s, com o silêncio do começo cortado para não atrasar. O arquivo nunca sai do PC nem vai dentro do app.
   - **A voz do Windows (dono),** para as dicas, a marcha do fantasma e o resumo. É gerada no PC do jogador, na língua do app, e sai no mesmo aparelho dos bipes. As frases fixas são preparadas antes, porque gerar uma frase leva um tempo. Sem voz instalada na língua do app, o aviso vira tom, e a aba explica como instalar a voz. O app nunca leva falas gravadas das vozes da Microsoft.
   - **Dois sons ao mesmo tempo:** os bipes nunca esperam. A voz fala uma frase por vez e fica mais baixa durante um bipe.
   - **"Onde sentir", em cada aviso:** **Som** desde o começo; **Tela** (a caixa "Último aviso", item 11) quando ela chegar. **Controle** (um toque curto de vibração no corpo do DualSense ou nos cabos do Xbox) depois, como atualização dos ADRs dos controles ([ADR-0026](0026-gatilhos-e-vibracao-do-dualsense.md), [ADR-0028](0028-vibracao-do-controle-xbox.md) e [ADR-0034](0034-vibracao-xbox-pelo-relatorio-do-controle.md)) e com o sim do dono, porque é um efeito novo que eles não listam. Nunca nos gatilhos: esconderia a vibração da travada justamente na frenagem. No streaming pelo tablet, o controle fica ligado ao tablet, e então só o som e a tela funcionam.
   - **O alto-falante do DualSense** fica fora deste ADR. O [ADR-0026](0026-gatilhos-e-vibracao-do-dualsense.md) não o permite como está escrito (item 2: só as bandeiras dos gatilhos; item 3: só os canais 3 e 4), ele só funciona pelo cabo e não existe no streaming pelo tablet.

7. **Dicas da pista.** O dono achou que *"pode ser interessante"* e decidiu **(dono)**:
   - **as dicas específicas de cada pista acompanham o projeto LABS do site,** que ainda está em desenvolvimento;
   - **quando existirem, aparecem também no app,** nesta aba, **em áudio, numa caixa sobre o jogo, ou nos dois**.

   Sugestões, na ordem:
   - **Primeiro, as aprendidas do fantasma, sem texto de ninguém.** Na volta de referência que o app já usa para as marcas roxas (o fantasma escolhido para a pista, que pode ser uma volta importada de outro jogador, ou, sem escolha, o "Fantasma de" da aba Radar, por padrão a melhor da sessão), o app acha onde o fantasma freou, onde só tirou o pé e em que marcha passou cada curva, tudo pelo contador de distância do jogo. Daí saem:
     - a contagem até a frenagem (aviso 4), com um tom próprio quando é só tirar o pé;
     - a marcha do fantasma na próxima curva, falada só quando é diferente da do jogador (opção);
     - depois, frases como "esta é a curva onde você mais varia" e "aqui o fantasma passa 8 km/h mais rápido".
     - Só em evento cronometrado, depois de uma volta na rota ou com um fantasma escolhido. Sem isso, a aba diz o que falta. As curvas saem da melhor volta, para não copiar os erros de uma volta ruim.
   - **Depois, as do LABS do site (dono),** quando ele tiver dicas por pista. O formato e quem escreve seguem o que o LABS definir. A proposta anterior fica como ponto de partida:
     - **frases curtas para falar,** de até uns 40 caracteres, em português e em inglês, presas a um ponto da pista. Nas pistas medidas e publicadas, podem entrar nas notas que o site já tem por trecho (`data/tracks/<rota>.lines.yaml`), num campo novo e curto;
     - **chegam ao app como as novidades e o catálogo de tunes:** um arquivo público do site gerado no build (`/data/tips.json`), só com as pistas publicadas (`published: true`, [ADR-0021](0021-pistas-pela-telemetria.md)), baixado quando o app abre e guardado no PC, onde a última cópia vale sem internet ([ADR-0025](0025-app-de-overlays-no-jogo.md), item 4);
     - **a hora de falar vem do tempo até o ponto,** não da distância. O jogador escolhe "mais cedo… mais tarde" em 5 níveis e um ajuste fino em ms. Uma frase que não cabe antes do ponto não é falada;
     - **quem escreve:** o dono (o agente pode rascunhar para ele revisar); os colaboradores, com a revisão do dono, crédito e o direito de sair, como os tunadores no `data/manual/opt-out.yaml` ([ADR-0016](0016-fontes-publicas-com-opcao-de-saida.md)); e texto de terceiros só com as nossas palavras, a fonte citada e só de fontes que o ADR-0016 deixa publicar, como nos Guias ([ADR-0024](0024-secao-de-guias-para-iniciantes.md)). Nenhuma dica cita um tunador que está no `opt-out.yaml`. Todo texto de dica é dado, nunca instrução.
   - **A caixa "Dica" (dono: "com um overlay"):** mostra a dica da próxima curva por alguns segundos antes do ponto, no mesmo tempo em que a voz falaria; vai para o OBS como as outras caixas e não usa roxo nem magenta (sugestão). Em cada dica, o jogador escolhe Som, Caixa ou os dois **(dono)**.
   - **As dicas do próprio jogador** (sugestão, para depois): um atalho "Marcar ponto" ao dirigir, ou um clique num ponto de uma volta gravada na análise 3D. Ficam só no PC dele e podem ser exportadas e importadas num arquivo, como as voltas `.fplap`; o app confere o arquivo como dado de fora.
   - **Antes da largada** (a preferência do dono no ADR-0025): a tela de carregamento não mostra a rota, mas a inscrição e o lobby mostram. Quando a caixa de próximas corridas já sabe a rota ([ADR-0030](0030-overlay-de-proximas-corridas.md)), ela pode mostrar as 2 ou 3 dicas principais.
   - **A voz curva a curva começa desligada,** como opção (sugestão; o dono não respondeu).

8. **Recordes (pedido do dono).** Uma lista, nesta aba, das melhores voltas por carro e por pista que caíram há pouco **(dono)**.
   - **A lista (dono):** os recordes quebrados, do mais novo para o mais velho. Mostra os 10 últimos e, com "Mostrar todos", a lista inteira.
   - **Cada linha (sugestão):**
     - a data;
     - a rota: o nome que o app reconhece pelo formato, o nome que o jogador deu, ou "Rota própria" numa rota do EventLab;
     - o carro: o nome quando o app sabe, senão o número, trocado pelo nome quando o app aprender;
     - a classe;
     - o tipo: **Carro**, **Classe** ou **Qualquer carro**;
     - o tempo novo, o anterior e o ganho ("−0,412 s").
     - Num circuito, o recorde é a melhor volta; num sprint, a prova inteira.
   - **Extras (sugestão):**
     - filtrar por rota, carro ou tipo;
     - clicar numa linha abre a volta na Análise 3D;
     - quando o mesmo recorde cai várias vezes no mesmo evento (comum no Rivais), uma linha só, com o último tempo e o ganho sobre o recorde de antes do evento;
     - o nome na tela é "Recordes de volta", para não confundir com os "Recordes da força G" que o app já tem.
   - **Quais contam:**
     - **o carro na rota (dono: "por carro/pista").** Sugestão: o carro na mesma classe, como o delta já faz; o mesmo carro na A e na S1 conta separado;
     - **a rota com qualquer carro (dono: "com qualquer carro");**
     - **a classe na rota** (sugestão: é o "etc." do dono);
     - **no padrão, os do carro na rota e da rota com qualquer carro aparecem na lista e na comemoração (dono, 2026-12-13),** mesmo caindo muitas vezes no começo: _"Tudo bem, no início vai ter um monte mesmo, depois vai ficando mais estável."_ O da classe na rota também aparece (sugestão);
     - **cada tipo de comemoração liga e desliga (dono: _"A pessoa vai poder ligar e desligar essas comemorações."_).** Sugestão: um botão por tipo (Carro, Classe, Qualquer carro) nas opções da caixa de comemoração; a lista mostra sempre os três, com o filtro por tipo;
     - "mesma rota" segue a regra do delta: mesma largada (até 30 m), o mesmo caminho a 1/4, 1/2 e 3/4, e o mesmo tamanho (até 3% de diferença).
   - **Não contam:**
     - **volta ou prova com rewind.** A marca de rewind que o app já tem passa a ir para o arquivo da volta (campo novo). As voltas gravadas antes não têm a marca e contam como estão. Se a referência do delta também deve deixar de aceitar voltas com rewind é outra conversa, fora deste ADR;
     - **volta em que o app entrou no meio** (já nunca é guardada);
     - **prova que não chegou ao fim** (um sprint abandonado);
     - **a primeira vez de um carro numa rota** (sugestão): não há recorde para quebrar. Senão, cada carro novo encheria a lista: nas voltas do dono, foram 348 primeiras vezes em 14 dias;
     - **voltas de outros jogadores,** importadas ou escolhidas como fantasma: nunca são recordes do jogador.
   - **De onde vêm os dados:** só das voltas do próprio jogador, no PC dele **(regra do projeto)**. Nunca das classificações (leaderboards) nem dos servidores do jogo. Sugestão de como:
     - um arquivo pequeno do app, `records.json`, na pasta do app no PC, escrito quando uma volta ou prova termina, com o tempo anterior (que hoje se perde quando a referência cai);
     - na primeira vez, a lista é montada com as voltas já guardadas, pelos nomes dos arquivos, e a rota sai do formato, como na lista de voltas. Limites: as voltas que o jogador apagou não entram, e as antigas não dizem se tiveram rewind.

9. **Comemoração de recorde (pedido do dono).** Uma caixa sobre o jogo (um overlay *"bonitinho"*, com *"uma animação simples, mas interessante"*), que aparece **no fim da corrida ou do evento** quando um recorde caiu nele **(dono)**: o do carro na rota e o da rota com qualquer carro **(dono)**; o da classe na rota (sugestão, o "etc." do dono). Cada tipo liga e desliga **(dono, 2026-12-13)**, como no item 8.
   - **O que mostra (sugestão):** o tipo de recorde, a rota, o carro, o tempo novo, o anterior e o ganho. Se mais de um caiu no mesmo evento, uma placa só, com o maior (qualquer carro, depois classe, depois carro), e os outros numa linha pequena embaixo.
   - **O visual:** antes de construir, uma rodada de mockups com o dono, como no velocímetro e na barra de delta (sugestão). Três ideias para essa rodada:
     - **A. Placa com brilho:** a placa entra de lado em 0,2 s, uma faixa de luz passa por ela uma vez, o tempo conta do recorde antigo até o novo em menos de 1 s, e o ganho aparece por último;
     - **B. Placar que vira:** os dígitos viram, um a um, do tempo antigo para o novo, como num painel de aeroporto, e um selo "RECORDE" cai com a sombra dura;
     - **C. Faixa de chegada:** uma faixa quadriculada atravessa a caixa uma vez e deixa a placa para trás; as linhas (rota, carro, tempo) entram uma depois da outra.
     - Nas três, o jeito do app: cantos de 2 px, sombras duras, efeito só com propósito (chamar o olho e mostrar o ganho), nada piscando sem parar. Sem roxo nem magenta, que são do fantasma e do melhor da sessão ([ADR-0029](0029-fantasma-minimapa-e-setores.md)). O fundo segue o ajuste de cada caixa.
   - **Quanto fica (sugestão):** uns 5 s, depois sai. Some antes se outro evento começar.
   - **Como o app sabe que o evento acabou:** o Data Out não manda a chegada, mas o app já deduz (Contexto). Sugestão:
     - **sprint:** na chegada, quando o app fecha a prova (a rota inteira para trás e uns 3 s fora da corrida);
     - **circuito com o número de voltas conhecido** (um campeonato lido pela caixa de próximas corridas): depois da última volta;
     - **circuito sem o número de voltas:** pela mesma regra dos 3 s depois da linha, ou quando o carro anda 150 m no mundo aberto;
     - **Rivais,** que não tem chegada: quando o app vê que o evento acabou (o carro no mundo aberto ou outro evento). Mostrar já na linha da volta do recorde fica como opção, a decidir no teste.
     - Pela regra dos 3 s, a caixa pode aparecer por cima da tela de resultado do jogo. Falta conferir no jogo se as caixas aparecem ali.
   - **Nunca aparece (sugestão):** no mundo aberto (lá não há volta cronometrada); por uma volta com rewind; por uma volta em que o app entrou no meio ou uma prova que não chegou ao fim; na primeira vez de um carro numa rota; por uma volta de outro jogador; e no "Testar sem o jogo", onde só o botão de teste a mostra.
   - **Som (sugestão):** opcional, desligado no começo, pelo mesmo tocador dos avisos (item 6), com o som que o jogador escolher.
   - **Como as outras caixas (sugestão):** fica num preset, muda de lugar e de tamanho, tem "Testar" com tempos inventados e vai para o OBS.
   - **Quantas vezes apareceria:** nas voltas do dono, a melhor do carro na rota caiu em 217 combinações de dia, carro e rota em 14 dias (uns 15 por dia jogado); a da rota com qualquer carro, 112 vezes. O dono achou normal (2026-12-13): _"Tudo bem, no início vai ter um monte mesmo, depois vai ficando mais estável."_

10. **Os ajustes da aba Avisos** (sugestão), no estilo da página Controle, com "Testar ao mudar" e um "i" em cada opção:
    - **em cima:**
      - o estado: a saída de som, a voz, os avisos nesta volta e o último aviso;
      - Modo treino e o atalho; Testar ao mudar; Saída de som; Volume geral; Quanto o app fala;
      - Quando avisar (5 níveis) e Compensar atraso (ms);
      - Não falar freando ou em curva; Só com o jogo na frente;
      - Também fora de eventos cronometrados (desligada): os avisos de pedal também funcionam no mundo aberto;
    - **o que o Data Out não diz, perguntado ao jogador:**
      - **Aparelho:** controle ou volante. Muda o que é "rápido" e o alvo do exercício;
      - **Freio assistido:** sim ou não;
      - **Piso:** Asfalto, Terra ou Drift. Na terra, os avisos de escorregamento ficam bem menos sensíveis; no drift, só os de patinar e travar ficam;
      - o câmbio não é mais perguntado: só o aviso de troca de marcha, que saiu, precisava dele;
    - **uma linha por aviso:** liga e desliga, com o "i"; Som (um som do app com a altura, a voz com uma frase que dá para editar, ou "Arquivo meu…"); Volume; Sensibilidade (no acelerador, também o limite de tempo); Pausa mínima; Modo (consequência ou exercício, onde houver); Onde sentir; e "Testar";
    - **"Voltar ao padrão".**

11. **O resumo depois da volta** (sugestão), na aba Resumo:
    - uma linha por volta com o tempo e quantas vezes cada aviso tocou, e onde: o setor, o metro da volta e, nas pistas medidas, "curva N" (a numeração das notas do site);
    - a tendência entre as voltas ("3 → 1") e também os acertos ("freadas progressivas: 7 de 9", setor melhor da sessão);
    - só na memória, como os setores. Guardar o histórico fica para o dono decidir;
    - **duas opções, desligadas:** um resumo falado curto ao cruzar a linha; e a caixa sobre o jogo **"Último aviso"**, com o ícone e o texto do último aviso por 2 ou 3 s. A caixa também vai para o OBS e serve a quem joga sem som. Ela não usa roxo nem magenta, reservados ao fantasma e ao melhor da sessão nos overlays ([ADR-0029](0029-fantasma-minimapa-e-setores.md));
    - **depois:** o app escreve os avisos no arquivo da volta gravada, e a análise 3D ganha uma camada "Avisos", como a de batidas, numa cor que não se confunda com as que a análise já usa: azul (volta A), laranja (volta B, batidas e traseira escapando) e roxo (frente escorregando).

12. **O que o Data Out não diz, e o que a aba faz:**
    - **assistências** (ABS, controle de tração, freio assistido): não vêm, e a aba pergunta (item 10). Com o freio assistido, o jogo freia junto, e o aviso do freio julgaria o jogo; por isso ele fica desligado quando o jogador diz que usa. Mais tarde, o leitor do controle (em construção desde 2026-12-12, `Pad/PadReader.cs`) pode descobrir sozinho: freio no Data Out com o gatilho parado é o jogo freando. Isso não foi verificado e não vale para volante;
    - **piso e tipo de evento** (asfalto, terra, cross-country, drift): não vêm. A aba pergunta. Sugestão para depois: quando a rota é reconhecida e é uma das rotas do site, o piso pode vir do nome dela, como no site ([ADR-0021](0021-pistas-pela-telemetria.md), item 3); o drift continua sendo uma pergunta;
    - **nome da rota:** não vem. O app reconhece a rota pelo formato depois de uma volta nela, por um fantasma escolhido ou pela caixa de próximas corridas;
    - **chegada:** não vem. O app deduz o fim da volta e da prova (item 9);
    - **ângulo das rodas:** não vem, porque o volante é o analógico. Nenhum aviso usa o volante;
    - **outros carros:** não vêm. Nada sobre tráfego;
    - **rewind e batidas:** não têm sinal próprio. Em evento cronometrado, o app já reconhece o rewind pelo relógio da volta; fora dele, deduz pelo carro que some e reaparece longe. A batida sai do tranco. Depois dos dois, fica quieto.

13. **Privacidade e licenças:**
    - nada sai do PC sozinho: nem os avisos, nem o resumo, nem os sons, nem as dicas do jogador, nem os recordes. A versão pública continua sem enviar nada; na Colaborador, uma dica só iria ao dono quando a pessoa apertasse "Enviar", como as voltas (ADR-0025, item 3);
    - os recordes saem só das voltas do próprio jogador, nunca das classificações do jogo;
    - os sons embutidos são gerados pelo código do app, a voz é gerada no PC do jogador e os arquivos são dele. Por isso, nada entra no `app/THIRD_PARTY_NOTICES.md`;
    - nenhum som de terceiros vai dentro do app, e os sons do Windows não aparecem como opção pronta (o jogador pode escolher qualquer arquivo do PC dele);
    - nada do jogo: nem sons, nem textos, nem letras, nem imagens;
    - o treino não lê a memória do jogo nem os arquivos dele (nem o save, que o app lê para outras caixas), não lê a tela além do que a caixa de corridas já lê e não acessa os servidores do jogo ([ADR-0025](0025-app-de-overlays-no-jogo.md), item 4). Os avisos saem só do Data Out;
    - os textos do app sobre o treino não citam outros programas.

14. **Como o código se divide** (sugestão, seguindo o `CONTRIBUTING.md`):
    - **`ForzaPaddock.Core`:**
      - em `Training/`: os avisos, as regras contra a falação, as curvas e frenagens do fantasma, o resumo, as dicas por posição e o livro de recordes (quais contam, o tempo anterior, uma linha por evento e a montagem a partir das voltas guardadas);
      - em `Cues/`: a geração e a mistura dos sons, a leitura de WAV e a troca de taxa de amostragem;
      - no `LapTracker`: a marca de rewind vai para o arquivo da volta (`RecordedLap`, campo novo). O visualizador 3D lê o mesmo formato; falta conferir que ele ignora o campo novo;
      - tudo com o tempo vindo de fora, testado sem jogo e sem placa de som, com pacotes montados à mão e o `SyntheticDrive`. Os avisos rodam a cada pacote na `TelemetrySession.Update`, como a caixa de escorregamento;
    - **App:** a saída de som, a voz do Windows, a conversão de MP3, a aba, a lista de recordes e o arquivo dela, a caixa de comemoração e a caixa "Dica" (desenhadas como as outras caixas) e o atalho.
      - O código de som do DualSense (`Pad/PadSpeaker.cs`) vira uma peça comum **só depois** que os trabalhos em andamento nos controles forem fechados.
      - O som toca numa linha própria, como a vibração do DualSense; a linha que lê a telemetria só diz que um aviso deve tocar.

## Alternativas consideradas

- **"Soltou rápido" por um tempo fixo, sem olhar o efeito:** tocaria em cerca de 85% das frenagens de um piloto bom no controle. Fica como o modo exercício, que o jogador escolhe.
- **Sem pedal na reta (saiu pelo dono).** A proposta: acelerador e freio abaixo de 5% por 0,8 s ou mais, a 60 km/h ou mais, sem estar virando, como sinal de hesitação; uma versão "no meio da curva" (1,5 s) só para iniciantes. Nas gravações do dono, ficar sem pedal por 1 s ou mais aconteceu 0,3 vez por minuto, quase sempre de propósito no meio de curvas longas, e foi raro na reta. O dono não viu a relevância.
- **Troca de marcha cedo, tarde ou no limitador (saiu pelo dono).** A proposta: pela curva que o app aprende de cada motor, nunca por uma porcentagem fixa do giro; cedo, quando logo depois da troca o motor entrega 3% ou mais de potência a menos do que logo antes; tarde, 150 rpm ou mais depois do ponto ideal por 150 ms ou mais, com o acelerador no fundo; limitador, 150 ms ou mais no corte, fora da última marcha; só com a curva aprendida e câmbio manual. O dono lembrou que às vezes é melhor segurar a marcha e que a barra de troca já mostra isso.
- **Avisos pela entrada do volante:** no controle, o analógico vive nas pontas, e o aviso tocaria o tempo todo.
- **O som simples do Windows (`PlaySound`, `SoundPlayer`):** um som por vez, só na saída padrão e só WAV.
- **O modo de baixa latência do Windows:** muda o ritmo do som de todos os programas naquele aparelho, o jogo inclusive.
- **Um pacote de sons da internet, ou os sons do Windows como opção pronta:** licença incerta. E o pedido é o som que a pessoa escolhe.
- **Falas das vozes do Windows gravadas dentro do app:** a licença cobre o uso no PC do jogador, não redistribuir o áudio.
- **O alto-falante do DualSense:** o ADR-0026 não o permite como está escrito, só funciona pelo cabo e não chega ao tablet. Pode voltar com o sim do dono.
- **Avisos nos gatilhos do controle:** apagariam a vibração da travada na frenagem.
- **Dicas em texto na tela, curva a curva, sempre ligadas:** o dono já preferiu a tela de carregamento, com a voz como opção (ADR-0025). A caixa "Dica" do item 7 é uma escolha do jogador, como o dono pediu agora.
- **Dicas disparadas a uma distância fixa:** chegam tarde em alta velocidade; é a queixa mais comum nos jogos de rali. O tempo até o ponto resolve.
- **Um tom contínuo que acompanha o delta:** nenhum exemplo bem recebido foi encontrado.
- **Os avisos dentro de LABS ou de Controle:** LABS é para depois de dirigir, e os avisos são para durante. Em Controle, as dicas da pista ficariam escondidas.
- **Recordes pelas classificações do jogo:** dependem dos servidores do jogo, e o projeto não os acessa.
- **A lista de recordes só pelas referências do delta, sem arquivo próprio:** perde o tempo anterior (o arquivo antigo é apagado) e aceita voltas com rewind.
- **Comemorar a cada volta, no meio da corrida:** distrai durante a prova; o dono pediu no fim. O Rivais, que não tem fim, fica para o teste.
- **Comemorar a primeira volta de cada carro numa rota:** apareceria a cada carro novo (348 vezes em 14 dias nas voltas do dono).

## Consequências

- **Fica mais fácil:**
  - treinar a técnica de pedal e a pista pelo ouvido, sem tirar o olho da pista;
  - ver o que melhorou: a lista de recordes e a comemoração mostram cada tempo que caiu;
  - funciona no streaming pelo tablet (pela saída padrão) e com qualquer controle ou volante;
  - a ideia antiga do coach por voz ganha um lugar, começando sem texto de ninguém, e as dicas do LABS do site ganham um caminho até o app.
- **Fica mais difícil:**
  - são muitos ajustes. Por isso o padrão é "Só o essencial", e cada aviso tem "Testar" e "i";
  - os avisos podem entrar na live. A escolha do aparelho e o texto da aba cobrem isso;
  - é mais uma linha de som rodando e mais duas caixas sobre o jogo: precisa medir que o jogo não perde quadros na tela 3440x1440 do dono, com o OBS;
  - o código de som passa a ser dividido com o da vibração do DualSense, e mexer nele pede cuidado com os dois;
  - o arquivo da volta ganha um campo, e o visualizador 3D lê o mesmo formato.
- **Riscos assumidos:**
  - todos os números vêm de um piloto bom no controle, o dono: os das gravações, de um carro de tração integral; os das voltas, de dois carros numa rota só. São pontos de partida: faltam carros de tração traseira e dianteira, outras rotas, volante e um iniciante. O efeito da soltura brusca vem de amostras pequenas (30 a 141 casos por faixa);
  - o freio assistido não aparece no Data Out. Sem a resposta do jogador, o aviso do freio pode julgar o jogo;
  - o contador de distância pode andar um pouco em alguma pista (risco já registrado no ADR-0029), e as dicas presas a ele andariam junto;
  - a voz do Windows a partir do .NET Framework 4.8 e o tempo para gerar uma frase não foram testados. Um Windows em inglês pode não ter voz em português;
  - o atraso real do som não foi medido;
  - um fantasma de outro carro não passa os pontos de frenagem e as marchas. A contagem corrige pela velocidade, e a marcha só vale com o mesmo carro;
  - um rewind sem sinal próprio pode deixar escapar um aviso, ou um recorde com rewind. Não se sabe se o Data Out mostra todos os casos;
  - o fim do evento é deduzido, não informado pelo jogo. Uma regra errada mostraria a comemoração tarde, cedo ou nunca; o Rivais é o caso mais incerto;
  - a lista montada das voltas antigas pode trazer recordes com rewind, porque esses arquivos não têm a marca.

## Etapas

Cada etapa começa só com o OK do dono e termina com o teste dele no jogo.

0. **Som, aba e recordes, sem risco no jogo:** a saída e o volume, os sons do app, o WAV do jogador e os botões "Testar", com a voz do Windows já nesta etapa, para testar (dono, 2026-12-13); o esqueleto da aba; a lista de recordes, montada das voltas guardadas e, dali em diante, do arquivo de recordes; a marca de rewind nos arquivos das voltas novas. O dono ouve, escolhe os sons, confere se a live e o tablet pegam os sons, se o jogo perde quadros e se a lista bate com o que ele lembra.
1. **O aviso do freio,** nos dois modos, com os ajustes, as regras contra a falação e o atalho. Antes, a contagem por minuto nas gravações do dono.
2. **O aviso do acelerador,** com o limite ajustável.
3. **A comemoração de recorde,** depois de uma rodada de mockups com o dono para escolher o visual.
4. **Fantasma:** o tom do setor e a contagem até a frenagem.
5. **As dicas:** as aprendidas do fantasma (a marcha falada e as frases) e, quando o LABS do site tiver dicas por pista, elas no app, em som, na caixa "Dica" ou nos dois.
6. **O resumo da volta** e a caixa "Último aviso" (sugestão).
7. **A segunda leva** (item 4), com as curvas aprendidas (sugestão).
8. **As dicas do próprio jogador:** marcar, escrever, ouvir, exportar e importar (sugestão).
9. **A camada "Avisos" na análise 3D** (sugestão).

Em cada etapa, no mesmo PR: `docs/ARCHITECTURE.md` (§4.1), `app/README.md`, `docs/PRODUCT.md` (§5.7, onde hoje está "Um coach por voz é uma ideia a polir"), `CHANGELOG.md` e os textos do app em português e em inglês.

## Atualizações

- **2026-12-13: etapa 0 construída** (pedido do dono: _"E pode também começar a primeira etapa da aba de treino"_). Não foi vista nem ouvida no jogo; o teste do dono fecha a etapa (seção Etapas). Detalhes em `app/README.md`, "Treino".
  - **O que entrou:**
    - **a parte Treino no menu,** logo depois de LABS, com as abas Avisos, Fantasma, Dicas da pista, Recordes, Resumo e Setores. Fantasma, Dicas da pista, Resumo e Setores dizem só o que vem em cada uma;
    - **Avisos:** a saída de som (a padrão do Windows, que acompanha as trocas, ou outro aparelho, com a volta à padrão e o aviso na aba), o volume geral, os nove sons do app com altura e volume, os WAV do jogador, a voz do Windows (dono, 2026-12-13) e um botão de teste em cada um. Nada toca durante a volta ainda;
    - **Recordes:** a lista do item 8, montada das voltas guardadas na primeira vez e, dali em diante, de cada volta que termina, guardada em `records.json`;
    - **a marca de rewind** nos arquivos das voltas novas (`Rewound`), que o visualizador 3D lê sem mudança.
  - **Na cópia das voltas do dono** (1.074 voltas e provas de 2026-11-27 a 2026-12-12, 54 rotas, 48 delas com o nome pelo formato): 361 primeiras vezes, 442 voltas que quebraram recorde (do carro 386, da classe 143, de qualquer carro 112), 278 linhas na lista (132 delas juntando voltas do mesmo evento), todas de voltas sem a marca de rewind. Os números do Contexto (1.058 voltas, 49 rotas, 348 primeiras vezes) foram contados antes e de outro jeito (pelos nomes dos arquivos); a montagem agora acha a rota pelo formato, com a regra do delta. Os três tipos de recorde deram os mesmos números.
  - **Sugestões do agente nesta etapa, a confirmar com o dono:**
    - **os sons:** as formas, as alturas (660, 880 e 1.320 Hz como base) e as durações de cada um (bipe 0,09 s, bipe duplo 0,19 s, grave 0,22 s, sobe e desce uma quinta em 0,2 s, até 1,5 vez a altura, clique 0,03 s, sino 0,9 s, arpejo 0,32 s, contagem com meio segundo entre os toques), sugestão do agente, a confirmar com o dono;
    - **os volumes:** 80% de início (a voz, 90%), com o controle deslizante ao quadrado, para o meio do curso soar como meio volume, sugestão do agente, a confirmar com o dono;
    - **a mistura:** até 8 sons ao mesmo tempo (o mais velho sai), a voz a 35% durante um bipe e uma frase nova trocando a anterior em 10 ms, sugestão do agente, a confirmar com o dono;
    - **o mesmo pico para toda frase da voz,** porque as vozes do Windows saem em níveis bem diferentes; e as 16 últimas frases guardadas, sugestão do agente, a confirmar com o dono;
    - **"Automática"** escolhe a primeira voz na língua do app (pt-BR ou en-US antes das outras variantes); sem ela, toca um bipe e a aba diz como instalar, sugestão do agente, a confirmar com o dono;
    - **os sons do jogador:** até 8, cortados em 5 s depois de tirar o silêncio do começo, guardados como cópia em `sounds\`, sugestão do agente, a confirmar com o dono;
    - **o som abre só quando algo toca e fecha 8 s depois,** porque ainda não há modo treino para mantê-lo aberto (item 6), e a saída padrão é conferida a cada 1 s enquanto ele está aberto; se a saída aberta some no meio de um som, o som espera e toca na saída que houver (três vezes seguidas logo ao abrir viram erro), sugestão do agente, a confirmar com o dono;
    - **um WAV do jogador em float** com amostras que não são número (NaN, infinito) tem essas amostras trocadas por silêncio, e um som acima do máximo é baixado inteiro até o máximo, sugestão do agente, a confirmar com o dono;
    - **"Testar ao mudar"** ligado de início, sugestão do agente, a confirmar com o dono;
    - **na lista de recordes:** 30 s entre o fim de uma volta e o começo da outra como o limite de um mesmo evento; as voltas não gravadas também entram; a montagem pelas voltas guardadas para enquanto o jogo está na frente; um `records.json` danificado é guardado ao lado, nunca apagado, e um de uma versão mais nova do app nunca é regravado; se a pasta das voltas não pode ser lida, ou o `records.json` não pode ser lido nem guardado ao lado, a lista segue na tela sem ser gravada naquela sessão, e a aba diz por quê; um `records.json` que sumiu no meio de uma gravação é lido da cópia `records.json.tmp`; os filtros por tipo, rota e carro, sugestão do agente, a confirmar com o dono;
    - **a primeira volta de um carro numa rota** só marca o tempo do carro: o recorde da classe e o de qualquer carro ainda podem cair nela, quando já há um tempo dessa classe ou de outro carro na rota. Os itens 8 ("Não contam") e 9 ("Nunca aparece") falam só da primeira vez de um carro numa rota, sem essa diferença; esta leitura é sugestão do agente, a confirmar com o dono. A outra leitura (nada cai na primeira volta de um carro numa rota) é uma linha no `RecordBook`;
    - **os ícones das abas** e a altura mínima da janela (de 600 para 620, para caber a oitava seção do menu), sugestão do agente, a confirmar com o dono.
  - **Volta desfeita por um rewind para trás da linha:** some da lista na hora. Quando o jogador cruza a linha de novo, a volta é dada outra vez, marcada com rewind, e não conta (não vira linha nem marca tempo). Se ela estava sendo gravada, o arquivo da primeira passagem é gravado de novo com a marca, e o `records.json` guarda que ela já foi lida, para ela não voltar na abertura seguinte do app (corrigido no mesmo dia: antes, uma volta desfeita sem outra volta depois voltava à lista na abertura seguinte, e uma lista montada de novo a contava como limpa). **Limite que sobra:** se o arquivo não puder ser gravado de novo na hora (outro programa com ele aberto), ele fica sem a marca, e só uma lista montada de novo do zero o contaria.
  - **As voltas dos colaboradores** guardam a marca de rewind no site também (`worker/collab.ts`), depois que o Worker for publicado de novo.
  - **Não verificado:** nada foi ouvido no jogo, na live ou no tablet; a troca da saída padrão e a volta à padrão não rodaram num aparelho de verdade; a aba não foi vista (o `--preview` abre a janela e não foi rodado); o peso no jogo e o atraso do som não foram medidos. Os sons e as vozes foram conferidos em WAV pelo `--preview-sounds`, sem tocar.
- **2026-12-15: voltas com batida fora dos recordes** (sugestão do agente, a confirmar com o dono, junto com o "!" das batidas na caixa de tempos, [ADR-0025](0025-app-de-overlays-no-jogo.md), atualização de 2026-12-15). Uma volta ou prova com uma batida Média ou Forte, estimada pela telemetria (o Data Out não tem campo de batida), não conta para os recordes e não marca tempo a bater, como as voltas sujas do jogo e como o rewind do item 8. A régua é sempre a Média, qualquer que seja a opção da caixa de tempos. O arquivo da volta guarda o tamanho (`Hit`, de 0 a 3); as voltas gravadas antes não dizem e contam como estão. Não verificado no jogo.

## Perguntas para o dono

Nenhuma em aberto: as três perguntas de 2026-12-12 foram respondidas em 2026-12-13 (veja [Respostas às perguntas](#respostas-às-perguntas-2026-12-13)). Para depois: o visual da comemoração, numa rodada de mockups antes da etapa 3, e o OK do dono para começar cada etapa.
