# 0034. Vibrar o controle Xbox pelo relatório de vibração, reenviado rápido

- **Status:** Aceita (o dono aprovou em 2026-12-12: "Aprovo")
- **Data:** 2026-12-12
- **Relacionada a:** [ADR-0028](0028-vibracao-do-controle-xbox.md) (substitui os itens 2, 5, 7 e 8 da decisão dele), [ADR-0025](0025-app-de-overlays-no-jogo.md) (o app para Windows) e [ADR-0026](0026-gatilhos-e-vibracao-do-dualsense.md) (o mesmo trabalho para o DualSense).

## Contexto

O [ADR-0028](0028-vibracao-do-controle-xbox.md) escolheu o Windows.Gaming.Input para o app vibrar os quatro motores do controle Xbox. Na segunda volta do dono, em 2026-12-04, o app pedia e mandava a vibração, mas nada chegava ao controle com o FH6 na frente.

Pedido do dono em 2026-12-12: *"Vamos voltar a trabalhar no suporte pra controle xbox e fazer os gatilhos funcionarem com o feedback tatil personalizado que fizemos no app"*. Ele quer os quatro motores pelo adaptador sem fio **e** pelo Bluetooth (e pelo cabo), sem controle virtual, e aceita um driver só se for o único caminho.

Fatos, todos medidos com o Elite Série 2 do dono e programas de teste à parte, fora do app e do repositório (2026-12-05 a 2026-12-12):

- **Os caminhos oficiais só vibram com o programa na frente.** O Windows.Gaming.Input, a mensagem de vibração pela API pública do controle (GIP) e a mesma mensagem escrita direto no driver (`\\.\XboxGIP`) vibraram os quatro motores com o programa de teste na frente. Com qualquer outra janela na frente, nada: o FH6, a janela do Claude, o jogo pausado, com a vibração do jogo ligada ou desligada. A Microsoft documenta isso para o GameInput: a vibração de um programa fica desligada quando ele perde o foco ([Input fundamentals](https://learn.microsoft.com/en-us/gaming/gdk/docs/features/common/input/overviews/input-fundamentals)).
  - Pôr o programa de teste na lista de liberação em segundo plano do GameInput, no registro do Windows, não mudou nada. A lista foi desfeita no mesmo dia.
  - Como administrador, com o modo de desenvolvedor ligado, a porta de administrador do driver (`\\.\XboxGIP_Admin`) também só vibrou com o programa na frente.
- **O XInput vibra em segundo plano, mas só os cabos.** Ele não tem os motores dos gatilhos.
- **O relatório de vibração escrito no aparelho que o XInput usa funciona em segundo plano.** São 9 bytes, `03 0F LT RT LG RG FF 00 00`, com cada força de 0 a 100, escritos com uma escrita comum de arquivo no aparelho do controle que o próprio XInput abre (a interface XUSB, `{EC87F1E3-C13B-4100-B5F7-8B84D54260CB}`). O segundo byte diz quais motores o relatório muda (1 cabo direito, 2 cabo esquerdo, 4 gatilho direito, 8 gatilho esquerdo).
  - Vibrou os quatro motores com outra janela na frente, **sem administrador**, pelo **adaptador** (2026-12-12), pelo **Bluetooth** e pelo **cabo** (os dois também em 2026-12-12).
  - O formato vem de escritos públicos: o X1nput, licença MIT ([GitHub](https://github.com/araghon007/X1nput)), e uma issue do SDL, licença zlib ([#12071](https://github.com/libsdl-org/SDL/issues/12071)). Só os fatos; nenhum código deles.
  - O mesmo relatório no aparelho HID comum do controle, com 16 bytes, também funcionou pelo adaptador. Fica como reserva.
- **O FH6 escreve por cima da nossa vibração sempre que o jogador mexe no controle,** com a vibração do jogo ligada ou desligada. Com o controle parado, a nossa segura. Com o FH6 fechado, apertar botões não corta nada; então quem escreve por cima é o jogo, não o Windows.
- **Reenviar rápido vence o jogo.** Notas do dono dirigindo, com a vibração do jogo desligada:

  | Ligação | Melhor | Corta um pouco | Tempo de cada envio |
  |---|---|---|---|
  | Adaptador | a cada 1 ms (forte) | a cada 3 ms; a cada 10 ms ou mais corta mais | menos de 0,1 ms |
  | Cabo | a cada 1 ms e a cada 3 ms | (não testado mais devagar) | menos de 0,1 ms |
  | Bluetooth | a cada 3 ms | a cada 1 ms começa fraco e depois firma | cerca de 0,8 ms |

  Em nenhum teste o carro respondeu com atraso.
- **Dividir não serve:** gatilhos pelo relatório e cabos pelo XInput funcionaram no adaptador e no Bluetooth, mas no cabo os gatilhos pararam. O XInput zera os gatilhos a cada escrita.
- **Controles de outras marcas:** os licenciados para Xbox falam com o Windows como o controle da Microsoft e devem aceitar o mesmo relatório; alguns não têm motores nos gatilhos. Os "estilo Xbox 360", como a maioria dos 8BitDo e GameSir no modo PC, só têm os cabos, pelo XInput. Nada disso foi testado. O dono quer deixar liberado e pedir a colaboradores que testem.

## Decisão

Tudo abaixo foi proposto pelo agente e aprovado pelo dono em 2026-12-12 ("Aprovo"), sem mudanças.

1. **Continuam valendo os itens 1, 3, 4 e 6 do ADR-0028:** só o Data Out, nada injetado no jogo, nenhum controle virtual, o jogador desliga a vibração do FH6, e os mesmos efeitos.
2. **O caminho:** o app escreve o relatório de vibração de 9 bytes no aparelho do XInput do controle, aberto compartilhado. Se o controle recusar, tenta o mesmo relatório no aparelho HID comum. Se também recusar, usa o XInput, só nos cabos, e os efeitos dos gatilhos passam para os cabos (uma opção que começa ligada). O Windows.Gaming.Input deixa de ser usado para vibrar.
3. **O ritmo:**
   - enquanto algum motor está ligado, o app reenvia a cada 1 ms pelo adaptador e pelo cabo, e a cada 3 ms pelo Bluetooth;
   - isso roda numa linha própria, nunca na da telemetria nem na da tela;
   - quando tudo zera, manda zero algumas vezes e para de enviar;
   - cada relatório pede no máximo 0,5 s de vibração. Se o app travar, o motor para sozinho;
   - continua zerando nos menus e pausas, após 2 s sem telemetria, ao desligar a função e ao fechar o app.
4. **Quais controles:** qualquer controle que o Windows mostre como controle Xbox, de qualquer marca. A página Controle › Xbox mostra o caminho em uso e a ligação (adaptador, cabo ou Bluetooth).
5. **Como o código se divide:**
   - **`ForzaPaddock.Core`:** monta o relatório, converte as forças para 0 a 100, define a duração, o ritmo de cada ligação e a ordem dos caminhos. Tudo testado sem o controle;
   - **App:** só acha o aparelho, abre e escreve.
6. **Licenças:** nenhum código de fora. O formato do relatório vem de fatos publicados pelo X1nput (MIT) e pelo SDL (zlib), com crédito no `app/THIRD_PARTY_NOTICES.md` como "só fatos". Nada de código GPL.
   - *Emendado pelo [ADR-0038](0038-vibracao-no-tablet-durante-o-streaming.md) (item 8), 2026-12-14:* só no app Android do tablet (`app/android/`) entra a biblioteca HiddenApiBypass 6.2 (Apache-2.0). O app do PC continua sem código de fora.

## Alternativas consideradas

- **Windows.Gaming.Input, GameInput ou a mensagem direta ao driver:** só vibram com o programa na frente (testado).
- **Uma parte do app como administrador ou como serviço do sistema:** a porta de administrador do driver também só vibrou com o programa na frente, e isso daria mais trabalho ao jogador.
- **Um driver (o "Xbox Extended Feature Support" do Steam):** só funciona com o Steam Input, e o dono o removeu porque deixava o PC lento.
- **Gatilhos pelo relatório e cabos pelo XInput:** os gatilhos param no cabo.
- **Só o XInput:** deixa os gatilhos de fora.
- **Reenviar devagar (de 10 a 100 ms):** o jogo ganha e a vibração corta.

## Consequências

- **Fica mais fácil:** os quatro motores, gatilhos inclusive, com o FH6 na frente, pelo adaptador, pelo Bluetooth e pelo cabo, sem driver e sem administrador.
- **Fica mais difícil:**
  - enquanto vibra, o app manda até mil relatórios por segundo. Isso foi testado em trechos de 4 s, sem atraso nos comandos. Falta medir numa sessão longa no app: uso do processador, bateria do controle e o Bluetooth;
  - com a vibração do jogo ligada, as duas se misturam. A página Controle continua pedindo para desligar a do jogo.
- **Riscos assumidos:**
  - uma atualização do Windows ou do controle pode fechar esse caminho. Nesse caso o app cai no XInput (só cabos) e a página avisa;
  - o que o dono sentiu foi no programa de teste. Ainda não foi visto no app, com os efeitos de verdade;
  - os controles de outras marcas estão sem teste;
  - o Steam Input ligado não foi testado.

## Atualizações

- **2026-12-14:** o item 6 foi emendado pelo [ADR-0038](0038-vibracao-no-tablet-durante-o-streaming.md) para o app Android do tablet, que escreve o mesmo relatório de 9 bytes no controle pareado com ele. O PC ganhou a saída "Tablet (streaming)", que manda os quatro níveis destes efeitos ao tablet pela rede, com o ritmo do ADR-0038; o ritmo de 1 a 3 ms deste ADR vale só para o controle ligado no PC.
