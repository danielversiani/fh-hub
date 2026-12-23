# 0035. Ajustar a vibração do Xbox: aviso de troca no controle todo, intensidade e frequência em cada efeito

- **Status:** Aceita (pedido do dono em 2026-12-12; os detalhes marcados como sugestão aguardam o teste no jogo)
- **Na tela:** desde 2026-12-23, os ajustes ficam na página "Vibração" ([ADR-0043](0043-uma-pagina-de-vibracao.md)).
- **Em teste:** o [ADR-0039](0039-escorregamento-aviso-e-perda.md) (Proposta, em teste desde 2026-12-17) substituiria, nos quatro escorregamentos, o item (a)2 e as sugestões (b)2, (b)3, (b)4, (b)6 e o teste da (b)8, e muda o que (a)3 e (a)4 dão na prática. A versão de teste já usa o modelo novo; o status desta decisão só muda com o sim do dono.
- **Data:** 2026-12-12
- **Relacionada a:** [ADR-0028](0028-vibracao-do-controle-xbox.md) (amplia o item 4 da decisão dele), [ADR-0034](0034-vibracao-xbox-pelo-relatorio-do-controle.md) (o caminho até o controle, que não muda) e [ADR-0026](0026-gatilhos-e-vibracao-do-dualsense.md) (o DualSense, que não muda).

## Contexto

Em 2026-12-12, com o caminho do [ADR-0034](0034-vibracao-xbox-pelo-relatorio-do-controle.md) funcionando, o dono testou um pouco os efeitos ao vivo do Xbox no jogo, numa cópia de teste do app. As palavras dele:

- *"O shift cue no xbox tem que ter as mesmas opções do dualsense... somente no gatilho ou um bump no controle todo (que pra mim deve ser o default)"*
- *"De resto, eu testei aqui um pouco o feedback tátil do xbox e ainda não está muito bom em comparação com o dualsense, ele ativa bem menos os gatilhos e a intensidade não está sendo variável... Tem que ter sliders de intensidade e frequência pra cada uma daquelas opções... pro slip de aceleração, de over e understeer, rumble de curbs, etc."*

Fatos, do código de antes desta decisão:

- **No DualSense, o gatilho vibra o tempo todo em que o pneu escorrega.** Quem faz a vibração é o próprio controle: a força fica fixa (a do Race Element) e a frequência sobe com o escorregamento.
- **No Xbox, a frequência virou um pulso liga e desliga** (ADR-0028, item 4). O motor ficava ligado na primeira metade de cada batida e desligado na outra, sempre na mesma força. No começo do escorregamento, o freio pulsava 5 vezes por segundo e a tração 6: até 100 ms sem nada a cada batida. A batida seguia o relógio, e não o começo do escorregamento. Um escorregamento curto podia cair inteiro numa metade desligada e não ser sentido.
- **O aviso de troca tomava o gatilho direito** por 0,2 s e enquanto o velocímetro mandasse trocar. Nesse tempo, a patinagem não aparecia.
- **Os começos e o pedal mínimo são os mesmos do DualSense.** Não explicam a diferença.
- **Um nível fraco pode não girar o motor de um gatilho.** A vibração do freio, por exemplo, ia de 0 a 25%. Isso não foi medido.
- **Só o aviso de troca, o freio e a tração escorregando tinham ritmo ajustável.** As zebras seguiam a velocidade, e as batidas, o motor e a vibração do freio ficavam ligados direto, sem ajuste.
- **O app já detecta quando o carro sai de frente ou de traseira:** a caixa de escorregamento faz isso, com a sensibilidade da aba Derrapagem. O controle Xbox não tinha esses efeitos.

## Decisão

### (a) O que o dono decidiu

Só o que as duas frases dele dizem. O "como" de cada item está na parte (b).

1. **O aviso de troca tem as mesmas opções do DualSense** ("somente no gatilho ou um bump no controle todo"; o DualSense também tem "nos dois"). O padrão é **o controle todo** ("que pra mim deve ser o default").
2. **Intensidade e frequência em cada efeito** ("sliders de intensidade e frequência pra cada uma daquelas opções... pro slip de aceleração, de over e understeer, rumble de curbs, etc.").
3. **Os gatilhos precisam agir mais** ("ele ativa bem menos os gatilhos").
4. **A intensidade precisa variar** ("a intensidade não está sendo variável").
5. **Saindo de frente e saindo de traseira** viram efeitos no controle ("slip ... de over e understeer").

### (b) Sugestões do agente, aguardando o teste do dono no jogo

1. **Frequência = ritmo do pulso.** O motor do Xbox não muda de tom (ADR-0028, item 4). A página chama o ajuste de "Frequência", em pulsos por segundo: de 1 (2 no aviso de troca) a 15, que é "direto" (o motor fica ligado). A ajuda diz isso.
   - **Zebras:** "Acompanhar a velocidade" (ligada de início) mantém o comportamento de antes, com batidas lentas devagar e cada vez mais rápidas com a velocidade. A frequência vira o máximo. Desligada, as batidas ficam sempre na frequência escolhida.
   - **Batidas:** a frequência é o ritmo da vibração dentro da batida, que dura 0,22 s e vai sumindo.
   - **Ronco do motor e vibração do freio:** direto por padrão, como antes.
2. **A intensidade cresce com o escorregamento**, com "Intensidade no começo" e "Intensidade máxima" nos efeitos que crescem: freio, tração, saindo de frente e saindo de traseira. A intensidade sobe junto com a frequência, do começo até o máximo.
   - É a leitura do agente para "a intensidade não está sendo variável". A frase também pode querer dizer que o controle de intensidade não fazia diferença na mão; a força mínima (item 5) e o pulso que não para (item 3) tentam cobrir esse caso. O teste do dono diz qual era.
   - Padrões: freio de 45% a 100%, tração de 35% a 80%.
   - Ajustes salvos antes desta decisão começam em 45% da intensidade máxima.
   - O valor fica no `FeelSetting`, a mesma classe do DualSense, como um campo opcional. O DualSense não usa esse campo e nunca o grava.
3. **O pulso não para:** entre um pulso e outro, o motor cai para 35% do nível em vez de desligar. O gatilho fica ativo o tempo todo em que o pneu escorrega, e o ritmo vira um latejar. É um valor fixo, sem controle na página.
4. **O pulso começa ligado:** quando o escorregamento começa, o pulso começa na metade ligada. Quando a frequência muda, o ritmo continua sem saltos.
   - Depois que o escorregamento acaba, com o pedal ainda apertado, o efeito continua por mais 60 ms, para o motor ter tempo de girar.
   - Um aviso de troca novo também começa ligado.
5. **Força mínima nos gatilhos:** qualquer nível de 1% para cima é espalhado entre 20% e 100% (20% mais 80% do nível). Um nível fraco ainda gira o motor, e um mais forte continua mais forte. É um palpite, sem medição.
6. **Saindo de frente e saindo de traseira, nos cabos,** ligados de início, numa força moderada:
   - **saindo de frente:** no cabo direito (o motor leve), um pulso rápido, de 9 a 13 por segundo, com a intensidade de 25% a 55%. Lembra os pneus da frente arrastando;
   - **saindo de traseira:** no cabo esquerdo (o motor pesado), um pulso mais lento e forte, de 4 a 7 por segundo, com a intensidade de 35% a 70%;
   - **a detecção** usa os números da caixa de escorregamento (`SlipJudge`): a partir de 29 km/h, o eixo que escorrega passa de 1,1 do limite e fica 0,35 acima do outro. Saindo de traseira nunca conta com o freio de mão puxado;
   - **só o escorregamento de lado** (o ângulo de deriva que o jogo manda, já normalizado: acima de 1 é perda de aderência). A caixa lê o escorregamento combinado, que também traz a patinagem e a travada. Sem a espera da caixa, uma patinada em linha reta viraria "saindo de traseira" e uma travada ou o ABS numa freada reta viraria "saindo de frente". Uma traseira que sai sob aceleração continua contando, porque o ângulo dela cresce;
   - **a sensibilidade da aba Derrapagem** multiplica a diferença (0,35) e o quanto o começo (1,1) e o máximo (1,9) passam de 1: Baixa (vezes 1,4) vibra menos, Alta (vezes 0,7) vibra mais. Na caixa, a sensibilidade multiplica as esperas e o pico, não esses limites.;
   - **sem a espera da caixa:** a caixa só avisa depois de 0,35 a 0,6 s e de um custo, tarde demais para sentir na mão. O controle vibra já no começo. A intensidade e a frequência sobem até o ponto em que a caixa considera "bem além do limite" (1,9 do limite na sensibilidade média).
7. **O aviso de troca, no controle todo, é um tranco firme de 0,2 s a cada vez que o ponto chega,** com a frequência "direto" de início (antes, 10 por segundo).
   - O velocímetro continua mandando trocar enquanto o pé fica no fundo depois do ponto, até no limitador e na última marcha. Por isso o tranco não se repete: só volta depois que o "trocar agora" some por 0,3 s ou a marcha muda. Um aviso que ficasse ligado nos dois cabos esconderia saindo de frente, de traseira, zebras e batidas.
   - No gatilho, o aviso dura enquanto o velocímetro mandar trocar, mais 0,2 s, como no DualSense, e continua passando na frente da patinagem. No controle todo, o gatilho direito fica livre para ela. Nos dois, o gatilho segue a regra do gatilho e os cabos dão o tranco.
   - Ajustes salvos antes desta decisão também passam para o controle todo, porque eles nunca tiveram a escolha.
   - Quem tinha salvo o ritmo padrão antigo (10) passa para o novo. Quem escolheu outro ritmo fica com ele.
8. **Os testes da página:** o do aviso de troca toca três avisos, como na pista. Os dos escorregamentos sobem do começo até o máximo, na intensidade e na frequência, em 2,5 s. Saindo de frente e saindo de traseira ganham botões.

### O que muda no ADR-0028

O item 4 da decisão do [ADR-0028](0028-vibracao-do-controle-xbox.md) foi ampliado:

- o aviso de troca deixa de ficar só no gatilho direito;
- entram dois efeitos novos nos cabos (saindo de frente e saindo de traseira);
- todos os efeitos ganham intensidade e frequência (o ritmo do pulso), não só os escorregamentos e o aviso de troca;
- nos efeitos que crescem, o pulso deixa de desligar o motor entre as batidas (cai para 35%, sugestão da parte (b), item 3).

## Alternativas consideradas

- **Usar o aviso da caixa de escorregamento como ele é:** chega de 0,35 a 0,6 s depois do começo, e só quando o escorregamento custa velocidade ou passa muito do limite. Para sentir na mão, é tarde.
- **Um controle "Contraste do pulso" em cada efeito:** seria mais um controle em quatro efeitos. Fica o valor fixo até o dono pedir.
- **O pulso liga e desliga de antes, só com a intensidade variável:** o gatilho continuaria parado metade do tempo.
- **Só subir os níveis fracos até 20%, sem espalhar:** a vibração do freio, com força de 25%, ficaria quase igual do começo ao fim do curso.
- **Guardar a intensidade no começo à parte, no `XboxFeel`:** seria um segundo lugar para os ajustes de cada efeito. O `FeelSetting` já tem campos de escorregamento que só alguns efeitos usam.

## Consequências

- **Fica mais fácil:** o dono pode ajustar cada efeito como no DualSense. Os gatilhos ficam ativos o tempo todo em que o pneu escorrega, com força que cresce. O aviso de troca vira um tranco no controle todo, sem tirar a patinagem do gatilho.
- **Fica mais difícil:** a aba fica mais longa, com 3 a 9 controles por efeito.
- **Riscos assumidos:**
  - os números da parte (b) são palpites, a ajustar com o dono no jogo;
  - a força mínima pode deixar os efeitos fracos mais fortes do que o desejado;
  - saindo de frente e de traseira, sem a espera da caixa, podem vibrar demais. Se for o caso, dá para baixar a intensidade ou desligar o efeito. Diminuir a sensibilidade na aba Derrapagem (Baixa) também ajuda;
  - o motor pesado (cabo esquerdo) demora mais para girar que o leve. Um tranco curto nele pode ficar fraco.
- A janela passa a sensibilidade da aba Derrapagem ao Xbox (`MainForm.ApplyBoxOptions`), junto com as outras opções das caixas.
- **Nada muda no DualSense** nem no caminho até o controle Xbox (ADR-0034).
