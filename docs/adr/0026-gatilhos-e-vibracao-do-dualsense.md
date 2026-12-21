# 0026. Controlar os gatilhos e a vibração do DualSense direto pelo app

- **Status:** Aceita (etapa 2 aprovada pelo dono em 2026-12-03)
- **Em teste:** o [ADR-0039](0039-escorregamento-aviso-e-perda.md) (Proposta, em teste desde 2026-12-17) separa o aviso da perda nas vibrações de escorregamento do Xbox e do tablet e, se aceito, substituiria parte das decisões de 2026-12-03 abaixo. O DualSense continua como aqui até o teste do dono (pergunta E6 de lá).
- **Data:** 2026-12-02
- **Relacionada a:** [ADR-0025](0025-app-de-overlays-no-jogo.md) (o app para Windows). Esta decisão acrescenta uma saída nova ao app: o controle do jogador.

## Contexto

O dono joga com um DualSense Edge ligado por cabo USB. Hoje a cadeia é esta:

- o **DSX** esconde o controle do jogo com o HidHide e entrega ao jogo um controle virtual de Xbox 360;
- o jogo só manda vibração no estilo do Xbox, e o DSX a converte para os motores do DualSense;
- o **Race Element** lê a telemetria do jogo (Data Out) e manda efeitos de gatilho para o DSX.

O resultado tem limites. Os atuadores do corpo do controle quase não são aproveitados, e há pouco controle sobre os efeitos. O dono quer algo no nível do Gran Turismo: o pedal de freio e o acelerador sentidos nos gatilhos, e a pista sentida nas mãos. O critério dele (2026-12-02): *"Quanto menos coisa rodando e puxando recursos do sistema melhor, mas minha preocupação principal é com a qualidade e fidelidade do resultado final, seja por qual caminho for"*.

Fatos relevantes:

- **Gatilhos adaptativos:** o PC os controla por um relatório de saída HID (USB: ID 0x02, 63 bytes; Bluetooth: ID 0x31, 78 bytes com CRC32). Cada gatilho recebe 11 bytes de efeito: resistência por zona, vibração com frequência, ponto de "clique". Esses formatos estão documentados publicamente pelo gerador de efeitos de John "Nielk1" Klein (licença MIT) e pelo driver do Linux.
- **Bandeiras de validade:** o relatório só altera o que suas bandeiras marcam. Um relatório que marca só os gatilhos deixa a vibração, a luz e o resto com quem já os controla.
- **Vibração do corpo (hápticos):** os dois atuadores do DualSense são tocados como áudio. Pelo USB, o controle aparece no Windows como uma placa de som de 4 canais a 48 kHz; os canais 3 e 4 movem os atuadores da esquerda e da direita. A Sony diz que, no PC, isso só funciona pelo cabo.
- **Referência:** o HorizonHaptics (Python, licença MIT) já faz isso para o Forza Horizon, só com o Data Out: escreve só os bytes dos gatilhos e toca os hápticos como áudio nos canais 3 e 4.
- **DSX:** a API dele para a versão 3 não é documentada, e nada documenta o controle dos hápticos por ela.
- **Steam:** o FH6 do dono é a versão do Steam, e o Steam Input pode entregar o DualSense ao jogo sem DSX. Não se sabe ainda se o FH6 tem efeitos próprios de DualSense por esse caminho.

O [ADR-0025](0025-app-de-overlays-no-jogo.md) cobre o que o app lê e mostra, mas não uma saída para o controle. Por isso esta decisão pede um ADR próprio.

## Decisão

1. **O app controla o DualSense direto, só a partir do Data Out.** Valem as mesmas regras do ADR-0025, item 4: o app nunca lê a memória do jogo, nunca acessa os servidores do jogo e não injeta nada no jogo. Ele só fala com o controle, que é do jogador.
2. **Gatilhos pelo relatório HID.**
   - O app abre o controle em modo compartilhado e escreve só as bandeiras dos gatilhos. A vibração clássica, a luz e os LEDs ficam com quem já os controla.
   - Ele escreve só quando o efeito muda.
   - Ele solta os gatilhos (efeito "desligado") quando o jogador desliga a função, quando a telemetria para por 2 segundos e quando o app fecha, sempre que tiver escrito neles antes.
   - USB e Bluetooth usam o mesmo código; só a moldura do relatório muda.
3. **Hápticos como áudio nos canais 3 e 4,** só pelo USB. O app sintetiza os sinais (zebras, piso, troca de marcha, batida, motor) e os toca na placa de som do controle. Pelo Bluetooth, só os gatilhos funcionam.
4. **O jogo recebe o controle pelo Steam Input.** O app não cria controle virtual. O objetivo é que o DSX e o Race Element saiam da cadeia.
5. **Etapas, cada uma com o sim do dono:**
   1. **Laboratório no app, fora do jogo.** Uma tela "Controle" mostra se o controle e a placa de som dele foram encontrados e avisa quando outro programa (DSX, HidHide) os esconde. Ela tem efeitos de amostra para L2 e R2 (rampa de freio, pulso de ABS, parede, patinagem, desligado) e amostras de hápticos, com controles de força. Nada toca sozinho: só quando o jogador aperta um botão. O teste principal é com o DSX fechado: o jogo continua recebendo o controle pelo Steam Input enquanto o app escreve os gatilhos?
   2. **Efeitos ao vivo pela telemetria,** só depois do laboratório aprovado. Inclui ajustes por efeito e o aprendizado, por carro, do ponto em que a roda trava na frenagem.
6. **Plano B:** se o Steam Input não conviver com as escritas do app (o jogo perde o controle ou o Steam apaga os efeitos), os gatilhos passam pelo DSX e os hápticos continuam saindo do app como áudio. Isso seria registrado como atualização deste ADR.
7. **Como o código se divide** (seguindo o `CONTRIBUTING.md`):
   - **`ForzaPaddock.Core`:** a montagem dos efeitos, dos relatórios e do CRC, e a síntese dos hápticos. Tudo é testado sem o controle.
   - **App:** só a parte do Windows: achar o controle, escrever no HID e tocar o áudio pelo WASAPI do próprio Windows. Nenhuma biblioteca nova; o app continua um `.exe` só.
8. **Licenças:**
   - O formato dos efeitos segue o gerador de John "Nielk1" Klein (MIT), com crédito no `app/THIRD_PARTY_NOTICES.md`.
   - O HorizonHaptics (MIT) é referência, também com crédito.
   - Do driver do Linux (GPL-2.0) usamos só os fatos do formato do relatório, sem copiar código.
   - Nada vem do Race Element (GPL-3.0) nem do Forza-Dualsense (AGPL-3.0).

## Alternativas consideradas

- **O app manda os efeitos para o DSX, no lugar do Race Element:** o DSX continua rodando, a API dele para a versão 3 não é documentada e não há como controlar os hápticos por ela. Fica um programa fechado e pago no meio do caminho, e a qualidade depende dele.
- **Caminho misto (gatilhos pelo DSX, hápticos pelo app):** funciona mesmo que o Steam Input não conviva com o app, mas mantém o DSX e o HidHide. Fica como plano B.
- **O app cria o próprio controle virtual:** exigiria instalar um driver (ViGEm). O Steam Input já faz esse papel.
- **Usar só o que o jogo oferecer:** se o FH6 tiver efeitos próprios de DualSense pelo Steam Input, o laboratório compara os dois. O app terá um interruptor por gatilho para não brigar com o jogo.

## Consequências

- **Fica mais fácil:** menos programas rodando (sem DSX nem Race Element) e controle total sobre cada efeito, com ajustes que o jogador vê e muda.
- **O cabo é necessário para os hápticos.** Pelo Bluetooth só há gatilhos, a não ser que um dia o Windows passe a expor o áudio do controle sem fio.
- **Riscos assumidos:**
  - o Steam Input pode escrever no controle ao mesmo tempo, ou segurá-lo só para si. O laboratório testa isso antes de qualquer efeito ao vivo;
  - se o app travar, os gatilhos podem ficar presos num efeito. Tirar o cabo solta, e o botão "Soltar gatilhos" do laboratório também. O app não escreve nada no controle ao abrir, para não apagar os efeitos de outro programa (o DSX, por exemplo);
  - o HidHide pode continuar escondendo o controle depois que o DSX fecha. O laboratório avisa, e o jogador decide o que fazer no HidHide;
  - o DualSense Edge usa o mesmo formato do DualSense comum segundo as fontes, mas isso só se confirma no teste;
  - o áudio passa pelo mixer do Windows, com cerca de 10 a 40 ms de atraso.
- **Nada muda para quem não tem DualSense:** a tela fica parada dizendo que nenhum controle foi encontrado, e o app não escreve em nada.

## Atualizações

- **2026-12-03, teste do laboratório (etapa 1)** com o DualSense Edge do dono, pelo USB:
  - o app achou o controle e escreveu nos gatilhos; os efeitos e as amostras de vibração do corpo funcionaram fora do jogo;
  - a placa de som do controle estava desligada no Windows ("Não permitir"), e sem ela não há vibração do corpo. O dono a ligou, fora da saída padrão. O app manda silêncio nos canais 1 e 2, então o alto-falante do controle não toca nada; a página agora avisa quando a placa está desligada;
  - com o DSX fechado, o jogo recebeu o controle normalmente, e um efeito aplicado pelo app continuou nos gatilhos com o jogo aberto. O caminho direto funciona, e o plano B não foi necessário;
  - com o DSX ainda aberto, o HidHide não escondeu o controle do app.
- **2026-12-03, etapa 2 (efeitos ao vivo) aprovada pelo dono, com dois ajustes.** Sobre o asfalto: *"O asfalto não precisa vibrar nada"*. Sobre a troca de marcha: *"Não precisa desse também, mas pode deixar como opção pra se alguém quiser"*. Este ADR passa a Aceita. O que foi feito:
  - **L2:** peso do freio (a rampa do laboratório) e um pulso quando a roda trava ou o ABS age. O pulso usa o deslizamento do pneu abaixo de −1 com o freio apertado e fica 90 ms, para não piscar entre dois pacotes.
  - **R2:** peso leve; um tremor quando as rodas de tração patinam; um zumbido no limitador (97% do giro máximo ou mais, com mais da metade do acelerador).
  - **Corpo do controle:**
    - zebras e bordas vibram do lado delas, pelo campo de piso do Data Out (`SurfaceRumble`). O campo de zebra (`WheelOnRumbleStrip`) chega sempre zerado no FH6;
    - o asfalto liso não vibra, porque o campo de piso fica em zero nele;
    - poças pelo campo de profundidade (`PuddleDepth`), que ainda não apareceu nas gravações;
    - batidas e aterrissagens por um salto da aceleração entre dois pacotes (mais de 20 m/s²), com pausa de 150 ms;
    - a troca de marcha e o ronco do motor são opções que começam desligadas.
  - **Ajustes:** um interruptor geral, que começa desligado; liga/desliga e força para cada efeito; força geral da vibração do corpo. Tudo fica salvo nas configurações do app.
  - **Quando escreve:**
    - o app só escreve no controle depois que o jogador liga os efeitos ao vivo; ao abrir, nada;
    - ele escreve só quando o efeito muda, e reenvia a cada 1 s enquanto o carro anda;
    - ele solta os gatilhos nos menus e pausas, após 2 s sem telemetria, ao desligar a função e ao fechar;
    - a vibração do corpo para 2 s depois de sair do carro, e a placa de som fecha sozinha em seguida.
  - **Simulação com as gravações do dono** (cerca de 50 min na pista, sem o controle):
    - de 1 a 4 escritas por segundo nos gatilhos;
    - pulso de freio em cerca de 9% do tempo, patinagem em 12 a 15% e limitador em 0,1%;
    - zebras em 6 a 9%, batidas em menos de 1 por minuto.
  - **Pendente:**
    - o teste no jogo;
    - o aprendizado, por carro, do ponto em que a roda trava (uma "parede" no L2) ficou para um passo seguinte, que também depende do sim do dono.
- **2026-12-03, primeiro teste dos efeitos ao vivo no jogo.** O dono: *"O peso do pedal do freio não está progressivo, está fixo num ponto pré-determinado. O ideal seria ser uma curva progressiva"*.
  - **A causa:**
    - o controle tem só 8 níveis de força por zona;
    - a rampa antiga ia, por igual, do nível 1 até a força escolhida;
    - o dono deixou a força em 25%, o que dá o nível 2. Sobrou um degrau só, no meio do curso.
  - **A mudança:**
    - o peso do freio virou uma curva que usa todos os níveis entre o 1 e o "peso no fim do curso";
    - um ajuste novo, "Curva progressiva", vai de 0% (cresce por igual) a 100% (leve por mais tempo e firme no fim). Ele começa em 50%;
    - o peso padrão subiu de 50% para 75%. Quem já tinha salvo continua com o próprio valor;
    - o laboratório tem a mesma curva, para sentir sem dirigir.
  - **A curva fica no próprio controle,** zona por zona, então acompanha o dedo sem o atraso da telemetria.
  - **Limite:** com o peso baixo continuam poucos degraus. A página recomenda peso alto e curva alta para um freio leve e progressivo.
- **2026-12-03, segundo teste no jogo.** Três pedidos do dono:
  - **Freio:** *"Eu não estou sentindo diferença nenhuma entre 10% e 100% de pressão."*
    - Ele estava com a versão nova: efeitos ao vivo ligados, peso em 10% e curva em 100%. Do 10% ao 100%, os níveis no fundo do curso vão de 1 a 8. Se o efeito do app chegasse ao gatilho, a diferença seria grande.
    - A suspeita principal é o jogo escrever os próprios efeitos de gatilho. O README do HorizonHaptics manda desligar *"in-game controller vibration and trigger effects"*: com os dois ligados, *"they conflict and cancel each other out"*.
    - Não sabemos se o FH6 tem essa opção nem o nome dela. A página agora mostra o que o app mandou por último com o carro andando, para separar "o app não mandou" de "outro programa escreveu por cima".
  - **Troca de marcha:** *"Quero que o controle vibre o gatilho ou o próprio controle no ponto ideal de passar marcha e não no limite do conta-giros."*
    - O zumbido no limitador virou um aviso de troca. Ele usa o mesmo ponto do velocímetro: a curva de força aprendida por carro, um tempo de reação antes, com o acelerador no fundo.
    - O jogador escolhe onde senti-lo: R2, corpo do controle ou os dois. Começa no R2, sugestão minha.
  - **Controle mais granular:** *"Quero um controle mais granular para cada coisa, controlando a intensidade da vibração e também a frequência da vibração."*
    - Cada efeito que vibra ganhou frequência, além da força: o pulso do freio, a patinagem, o aviso de troca, as zebras, as poças, as batidas e a troca de marcha. O ronco do motor segue o giro.
    - Um botão por efeito toca o efeito com os ajustes, fora da pista.
- **2026-12-03, comparação com o Race Element.** O dono: *"A resposta háptica que o Race Element manda pro DSX está muito melhor. Eu consigo entender muito melhor o que está acontecendo com a aceleração e frenagem com ele do que com o nosso."* Ele descreveu *"uma vibração bem fina em diferentes pontos e em diferentes situações de aceleração e desaceleração"*.
  - **A diferença, pela configuração do Race Element do dono:**
    - os nossos efeitos só começavam depois do limite do pneu (deslizamento 1), numa frequência fixa;
    - o Race Element começa em 25% do limite e muda a frequência com o deslizamento: de 3 a 87 Hz no freio e de 6 a 96 Hz no acelerador;
    - o freio só conta a partir de 3% de pedal; o acelerador, a partir de 15%.
  - **Três decisões do dono:**
    - começar em 25% do limite: *"Faz todo sentido, eu quero sentir o carro saindo e não sentir depois que perdi pra daí consertar"*;
    - a frequência acompanha o deslizamento: *"Boa, façamos assim então"*;
    - a "força" do Race Element é a intensidade da vibração, não a resistência do gatilho: *"eu nunca senti pressão especificamente, só vibrar mais intensamente ou menos intensamente"*.
  - **Os efeitos novos:**
    - o pulso do freio e o tremor da patinagem viraram vibrações de escorregamento, com os números do Race Element do dono como padrão;
    - a intensidade fica fixa; a frequência sobe com o deslizamento, da "frequência no começo" até a "frequência máxima";
    - **ajustes na página:** onde começa e onde chega à frequência máxima (em % do limite), as duas frequências, a intensidade e o pedal mínimo;
    - **escolhas minhas, a conferir com a gravação:**
      - a frequência máxima chega no limite do pneu (100%);
      - a vibração cobre todo o curso do gatilho;
      - o freio usa as quatro rodas e o acelerador, as rodas de tração;
      - o deslizamento é o longitudinal (`TireSlipRatio`).
    - Quem tinha salvo os efeitos antigos recebe os números novos, mas o liga/desliga é mantido;
    - o teste de cada um sobe da frequência do começo até a máxima em 3 segundos.
  - **Gravar o Race Element** (proposta aprovada pelo dono com *"Pode ser"*):
    - o app fica no meio, entre o Race Element e o DSX: escuta na porta 6970 e repassa cada mensagem, sem mudar nada, para a porta do DSX (lida do arquivo de configuração dele). As respostas do DSX voltam ao Race Element;
    - cada mensagem é anotada com a hora num arquivo `.dsx.jsonl` em `diagnostics`, junto com uma gravação da telemetria (`.fpdiag`) no mesmo relógio;
    - enquanto grava, os efeitos ao vivo do app ficam parados, e o app não escreve nada no controle;
    - **o que o jogador faz:** troca a porta do DSX no Race Element de 6969 para 6970 e, no fim, volta para 6969.
    - **Licença:** o Race Element é GPL-3.0, e nenhum código dele é usado. Só olhamos, no PC do dono e com a permissão dele, o que ele manda ao DSX.
  - **Simulação com as gravações do dono** (cerca de 54 min dirigindo, padrões novos):
    - a vibração do freio fica ligada em 76% do tempo de frenagem, quase sempre já na frequência máxima. O ABS segura o pneu além do limite;
    - a do acelerador fica ligada em 86% do tempo com o acelerador acima de 15%, com frequência mediana de 25 Hz;
    - o app passa a escrever nos gatilhos cerca de 27 vezes por segundo, contra 1 a 4 antes.
  - **Próximo passo:** com a gravação, comparar o que o Race Element manda com a telemetria, ajustar os nossos efeitos e fazer o teste A/B com o dono.
- **2026-12-03, gravação do Race Element analisada.** O dono gravou 13 minutos com o carro 412 (tração integral). O cartão mostrou um erro: o arquivo de comandos encheu os 200 MB, porque guardava cada resposta do DSX, que eram 80% dele. O repasse ao DSX seguiu normal. Agora a resposta só é guardada quando muda.
  - **O que o Race Element manda:**
    - cerca de 250 mensagens por segundo para cada gatilho;
    - sem escorregamento, o gatilho livre ("Normal");
    - com escorregamento, uma resistência ("Feedback", força 0 a 8) e, na mesma mensagem e depois dela, uma vibração ("Vibration", a partir da zona 0). A vibração fica com amplitude 8 no L2 e 7 no R2, e a frequência sobe com o escorregamento. Como a vibração vem depois, ela toma o lugar da resistência; o dono nunca sentiu resistência.
  - **A regra, medida contra a telemetria:**
    - o número é o escorregamento total do pneu (`TireCombinedSlip`, freada e curva juntas), e não o longitudinal que usei;
    - liga quando a dianteira ou a traseira passa do começo dela: 25% e 25% no freio, a partir de 3% de pedal; 330% e 25% no acelerador, a partir de 15%;
    - a frequência acompanha a dianteira mais a traseira e chega ao máximo perto de 620% no freio e de 340% no acelerador;
    - não há espera: cada pacote decide.
  - **As mudanças no app:**
    - as vibrações de escorregamento seguem essa regra, com um começo para cada eixo na página;
    - a espera de 90 ms saiu dessas duas vibrações e ficou só no aviso de troca.
    - Arquivos salvos antes recebem os números novos, mas mantêm o liga/desliga.
  - **Conferido na mesma gravação:**
    - o app liga e desliga como o Race Element em 100% dos pacotes, nos dois gatilhos;
    - a frequência fica a 2 Hz (L2) e 3 Hz (R2) da dele na mediana, e a até 5 Hz em 90% do tempo;
    - o app escreve nos gatilhos cerca de 32 vezes por segundo.
  - **Escolhas minhas (sugestões):**
    - não mandar a resistência que a vibração apaga;
    - escrever só quando o efeito muda, e não 250 vezes por segundo.
    - Num carro de tração dianteira, o padrão herdado do Race Element (dianteira a partir de 330% no acelerador) quase não vibra com a patinagem da frente; a página permite baixar.
  - **Próximo passo:** o teste A/B no jogo, com o DSX e o Race Element fechados para o app, e abertos para comparar (feito; veja abaixo).
- **2026-12-03, teste no jogo e limpeza para a 0.1.1-beta.2.** O dono testou as vibrações novas no jogo: *"Já fiz o teste com o nosso, ficou bom. Não precisei comparar com o outro pq já tinha uma memória muscular boa pra saber que ficou bem igual."* Em seguida, pediu a beta 2 e uma limpeza, porque o app *"tá cheio de resquícios de testes"*.
  - **O que saiu da página Controle:** o laboratório de efeitos de gatilho (com o reenvio a cada segundo, para o teste com o Steam), as amostras de vibração do corpo, a gravação do Race Element e a linha "Último envio dirigindo". Também saiu o `--pad-probe`. O código continua no histórico do Git (`git log --all -S DsxRelay`).
  - **O que ficou:** o status do controle, os efeitos ao vivo com um botão de teste por efeito, o "Soltar gatilhos" e o passo a passo, agora "Como ligar".
  - **Continua em aberto:** por que o peso do L2 parado não aparece no jogo (o jogo ou o Steam pode estar escrevendo por cima). Para investigar, o "Gravar diagnóstico" está agora em Ajustes → Suporte.
- **2026-12-03, "Testar ao mudar"** (pedido do dono, na nova arrumação da janela, [ADR-0025](0025-app-de-overlays-no-jogo.md)):
  - **Como funciona:** com a chave ligada, ao soltar um controle de um efeito ligado, o controle toca esse efeito com o valor novo. Nos gatilhos, por 3 segundos; no corpo, pelo tempo da amostra de teste. É o mesmo teste dos botões.
  - **Desligada por padrão:** nada chega ao controle sem o jogador ligar a chave.
  - **Na tela:** as frequências já apareciam em hertz. Cada controle ganhou um "i" que explica o que ele faz.
  - **Ainda não testado com o controle.**
- **2026-12-15, presets de vibração** (pedido do dono; detalhes no [ADR-0025](0025-app-de-overlays-no-jogo.md), Atualizações, e no `app/README.md`): os ajustes dos efeitos ao vivo do DualSense, junto com os do Xbox, ficam em presets com nome, trocados pela lista, por atalho, por um preset de overlays ou sozinhos na largada de uma corrida.
  - **Fora dos presets** (sugestão do agente): o interruptor "Efeitos ao vivo" e o "Testar ao mudar". Um preset nunca liga nem desliga o app no controle.
  - **A troca** põe os ajustes no lugar, efeito por efeito, com uma cópia nova de cada um, então um pacote vê os ajustes antigos ou os novos de cada efeito, nunca meio de cada.
  - **Ainda não testado com o controle.**
