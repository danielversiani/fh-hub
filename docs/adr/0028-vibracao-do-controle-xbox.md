# 0028. Controlar os quatro motores do controle Xbox pelo app

- **Status:** Aceita (o dono aprovou em 2026-12-04, depois do teste principal: o app vibrando com o jogo na frente). Os itens 2, 5, 7 e 8 da decisão foram substituídos pelo [ADR-0034](0034-vibracao-xbox-pelo-relatorio-do-controle.md) em 2026-12-12. O item 4 foi ampliado pelo [ADR-0035](0035-ajustes-da-vibracao-xbox-pedidos-pelo-dono.md) em 2026-12-12.
- **Ampliada:** desde 2026-12-23, o jogador escolhe o cabo de saindo de frente e de saindo de traseira, e a aba virou uma página só ([ADR-0043](0043-uma-pagina-de-vibracao.md)).
- **Em teste:** o [ADR-0039](0039-escorregamento-aviso-e-perda.md) (Proposta, em teste desde 2026-12-17) mudaria o item 4 nos quatro escorregamentos (freio, tração, saindo de frente e de traseira): duas fases, aviso e "perdeu", com ritmo fixo em cada uma, sem seguir mais as regras do DualSense.
- **Data:** 2026-12-04
- **Relacionada a:** [ADR-0026](0026-gatilhos-e-vibracao-do-dualsense.md) (o mesmo trabalho para o DualSense) e [ADR-0025](0025-app-de-overlays-no-jogo.md) (o app para Windows).

## Contexto

Pedido do dono em 2026-12-04: *"tem como fazer o mesmo que fizemos com o remapeamento de haptics do controle de ps5 pro controle do xbox? Sobrescrever o que o jogo manda e criar o nosso? Acho que seria útil pra muita gente. O Elite 2 se n me engano também tem motores nos gatilhos né?"*. Ele tem um controle Xbox, mas ele não estava ligado nesse dia.

Fatos relevantes:

- **Os motores:** os controles do Xbox One e do Xbox Series, e o Elite Série 2, têm quatro motores. Dois ficam nos cabos: o da esquerda é mais pesado e o da direita, mais leve. Os outros dois ficam um em cada gatilho (os "impulse triggers"). Sim, o Elite 2 tem os motores nos gatilhos.
- **O que eles não têm:**
  - resistência nos gatilhos, como os gatilhos adaptativos do DualSense. No Xbox, o gatilho só vibra;
  - vibração tocada como áudio. Cada motor só recebe uma força, de 0 a 1.
- **Como um programa chega aos quatro motores no Windows:**
  - pelo **Windows.Gaming.Input**, que já vem no Windows 10 e 11. A vibração tem quatro valores: motor esquerdo, motor direito, gatilho esquerdo e gatilho direito ([GamepadVibration](https://learn.microsoft.com/en-us/uwp/api/Windows.Gaming.Input.GamepadVibration));
  - pelo **GameInput**, a API mais nova da Microsoft, com os mesmos quatro valores ([GameInputRumbleParams](https://learn.microsoft.com/en-us/gaming/gdk/docs/reference/input/gameinput/structs/gameinputrumbleparams));
  - o **XInput**, que muitos jogos ainda usam, só chega aos dois motores dos cabos.
- **Um comando acerta os quatro motores de uma vez.** Não há como mudar só os gatilhos e deixar os cabos com o jogo, como as bandeiras do DualSense permitem. Vale o último que escreveu. Se o jogo e o app vibrarem ao mesmo tempo, um apaga o outro. Para o app mandar sozinho, o jogador desliga a vibração no FH6.
- **O que o FH6 faz sozinho** (teste do dono com o Elite 2 pelo USB, 2026-12-04): o jogo manda os sinais que queremos, parecido com o que o Race Element faz no DualSense, mas um pouco pior. As zebras dão um tremor fraco no controle todo, e não só do lado da zebra. Não há vibração na hora de trocar a marcha. O jogo só tem duas opções: **Vibration** (ligada ou desligada) e **Vibration Scale** (de 0,0 a 1,0). Não dá para escolher quando nem como vibra em cada coisa. Na opinião do dono, "não é ruim, mas dá pra melhorar bastante".
- **Programa em segundo plano: parecia funcionar; a confirmar** (teste do dono em 2026-12-04; veja a segunda volta, na etapa 2). Um programa de teste à parte, fora do app e do repositório, mandou cada motor pelo Windows.Gaming.Input com o FH6 na frente e o programa em segundo plano. Os quatro vibraram: gatilho esquerdo, gatilho direito, cabo esquerdo e cabo direito ("Tudo funcionou como o esperado"). Foi com o Elite 2 no cabo USB; o Windows o mostra como "Xbox One Game Controller" (fabricante 045E, produto 0B00). Antes do teste, a única pista era o BzzzController, um app do Steam que diz funcionar em segundo plano ([página no Steam](https://store.steampowered.com/app/1642040)). Ainda não foram testados o adaptador sem fio, o Bluetooth e o Steam Input.
- **O que já existe:** o X1nput ([GitHub](https://github.com/CookiePLMonster/X1nput)) leva a vibração aos gatilhos trocando a DLL do XInput dentro do jogo. Isso é injetar algo no jogo, o que o ADR-0025 proíbe.
- **O que o app já tem:** as regras do DualSense ficam no `ForzaPaddock.Core` (`Pad/LiveFeel.cs`): roda travando ou ABS no freio, rodas patinando, zebras de cada lado, batidas, aviso de troca de marcha pela curva do motor. Elas só leem o Data Out e passaram no teste do dono no jogo em 2026-12-03.

## Decisão

Tudo abaixo foi proposto pelo agente e aprovado pelo dono em 2026-12-04 ("Aprovo"), sem mudanças.

1. **O app controla os quatro motores do controle Xbox, só a partir do Data Out.** Valem as regras do ADR-0025, item 4: o app nunca lê a memória do jogo, nunca acessa os servidores do jogo e não injeta nada no jogo. Também não cria controle virtual. Ele só fala com o controle, que é do jogador.
2. **Pelo Windows.Gaming.Input.** Ele já vem no Windows, e o app já usa o mesmo pacote de acesso ao Windows para o OCR. Nenhuma biblioteca nova. Ele vibrou com o jogo na frente no teste de 2026-12-04; o GameInput fica como plano B para alguma ligação em que isso não aconteça (sem fio, Bluetooth).
3. **O jogador desliga a vibração no FH6.** A página Controle explica isso, como já faz com os efeitos de gatilho do DualSense. Com a vibração do jogo ligada, os dois brigam.
4. **Os efeitos, a partir das mesmas regras do DualSense:**
   - **gatilho esquerdo:** um pulso quando a roda trava ou o ABS age. Como não há resistência, o "peso do freio" não existe aqui; uma vibração leve que cresce com o freio pode ser uma opção desligada;
   - **gatilho direito:** um tremor quando as rodas de tração patinam e o aviso de troca de marcha, no mesmo ponto do velocímetro;
   - **cabos:** zebras e bordas do lado delas (motor esquerdo ou direito), batidas e aterrissagens nos dois. O ronco do motor fica como opção desligada;
   - **ajustes:** um interruptor geral, que começa desligado, e força para cada efeito. A "frequência" vira o ritmo do pulso (liga e desliga o motor), porque o motor não muda de tom. A página diz isso.
5. **Quando escreve,** como no DualSense:
   - nada ao abrir o app; só depois que o jogador liga os efeitos;
   - só quando a força muda, e de novo a cada 1 s enquanto o carro anda;
   - zera os quatro motores nos menus e pausas, após 2 s sem telemetria, ao desligar a função e ao fechar o app.
6. **Etapas, cada uma com o sim do dono:**
   1. **Teste fora da corrida:** a página Controle acha o controle Xbox e tem um botão de teste para cada motor. O teste principal é com o FH6 aberto e na frente: a vibração do app chega ao controle? **Pelo cabo, sim** (programa de teste à parte, 2026-12-04). Falta pelo adaptador sem fio e pelo Bluetooth, e com o Steam Input ligado e desligado.
   2. **Efeitos ao vivo,** só depois do teste aprovado. **Feitas as duas em 2026-12-04,** depois do sim do dono: a aba Controle › Xbox (`Ui/XboxPage.cs`, `Pad/XboxLab.cs`) e as regras em `ForzaPaddock.Core/Pad/XboxFeel.cs`. **Primeira volta do dono (2026-12-04):** os botões de teste vibraram; os efeitos ao vivo, não, com o resto da telemetria normal. O app escrevia só quando a força mudava e de novo a cada 1 s, enquanto o programa de teste da etapa 1 reenviava a cada 100 ms. A suspeita é outra escrita, a do jogo, apagando a do app. O app passou a reenviar a cada pacote enquanto algo vibra e a gravar um registro (`Pad/XboxLog.cs`) com o que leu e mandou. Esse registro vai dizer se o app pediu e mandou vibração enquanto o dono não sentiu nada. Se pediu e mandou, a escrita está sendo apagada ou bloqueada, e o plano B é o GameInput. Se não pediu, é uma regra a ajustar. **Segunda volta (2026-12-04, com o reenvio e o registro):** nenhuma vibração. O registro mostrou o app pedindo vibração (gatilho direito no aviso de troca e na patinagem, esquerdo na travada, cabos nas zebras) e mandando centenas de vezes por minuto, com zero falhas e o jogo na frente. Então a escrita pelo Windows.Gaming.Input é aceita, mas não chega aos motores enquanto o FH6 está na frente com o carro andando. No teste da etapa 1, o jogo estava aberto no mundo aberto, não num menu. O dono contou depois que só apertou os botões de teste para ver se o controle respondia e não tem certeza de ter feito o teste de 8 s como pedido, com o jogo na frente. Esse resultado fica em aberto até o próximo teste. Próximo teste: o programa de teste da etapa 1, com os dois botões de 8 s (Windows.Gaming.Input e XInput), com o carro andando. Se o XInput passar, os cabos podem ir por ele. Os gatilhos não têm motor no XInput; os efeitos deles passariam para os cabos. Se nada passar, sobram o GameInput e, sem fio, o Bluetooth, onde o controle aparece como um aparelho HID.
7. **Como o código se divide** (seguindo o `CONTRIBUTING.md`):
   - **`ForzaPaddock.Core`:** a tradução das regras de `LiveFeel` para as quatro forças, com o ritmo dos pulsos. Tudo é testado sem o controle;
   - **App:** só a chamada ao Windows.Gaming.Input.
8. **Licenças:** nada vem do X1nput nem do BzzzController. O que usamos são as páginas da Microsoft.

## Alternativas consideradas

- **XInput:** chega só aos dois motores dos cabos. Os gatilhos, que são o que o dono quer, ficam de fora.
- **Uma DLL dentro do jogo, como o X1nput:** é injetar algo no jogo, proibido pelo ADR-0025. Também pode ser vista como trapaça pelo jogo.
- **Um controle virtual (ViGEm) para pegar a vibração do jogo e misturar com a nossa:** exige instalar um driver e esconder o controle real (HidHide). Foi descartado no ADR-0026 pelo mesmo motivo.
- **Somar a vibração do jogo com a do app:** sem um controle virtual, o app não sabe o que o jogo mandou. Como vale o último que escreve, os dois piscariam.

## Consequências

- **Fica mais fácil:** quem joga com controle Xbox ou Elite 2 sente nos gatilhos a roda travando, a patinagem e a hora de trocar a marcha, com a força e o ritmo que escolher. O próprio FH6 já vibra bem pelo USB, mas sem lado nas zebras e sem aviso de troca (teste do dono em 2026-12-04); é aí que o app pode somar.
- **Fica mais difícil:** o jogador perde a vibração do próprio jogo e fica só com a do app. O app precisa cobrir o que o jogo dava (batidas, piso).
- **Riscos assumidos:**
  - o Windows pode não deixar um programa em segundo plano vibrar o controle. Nesse caso tentamos o GameInput; se ele também não deixar, a ideia para aqui;
  - o Steam Input pode segurar o controle só para ele;
  - os motores dos gatilhos podem não funcionar pelo Bluetooth;
  - se o app travar no meio de uma vibração, o motor pode continuar ligado. Desligar o controle resolve;
  - o efeito tem o atraso da telemetria (um pacote a cada 16 ms) mais o do Windows.
- **Nada muda para quem não tem controle Xbox:** a página continua só com o DualSense, e o app não escreve em nada.
