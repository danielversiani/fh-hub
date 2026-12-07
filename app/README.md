# App Forza Paddock para Windows

Caixas por cima da tela do jogo ([ADR-0025](../docs/adr/0025-app-de-overlays-no-jogo.md)). **Versão beta (0.1.1-beta.3, 2026-12-05; antes vieram a 0.1.1-beta.2, em 2026-12-03, e a 0.1.0-beta.1, em 2026-11-30):** o download fica na página [`/app/`](https://forzapaddock.racing/app/) do site, e cada versão é uma release do GitHub feita pelo workflow `app` a partir de uma marca `app-v<versão>` (passo a passo no [RUNBOOK §3e3](../docs/RUNBOOK.md)).

## Para quem joga

1. **No jogo:**
   - Configurações › HUD e jogabilidade › **Data Out**: Ligado, IP `127.0.0.1` e uma porta (por exemplo `5300`);
   - nas opções de vídeo, o jogo em **janela sem bordas**. Em tela cheia exclusiva, nenhuma janela aparece por cima do jogo.
2. **No app:**
   - na página **Conexão**, a mesma porta em "Porta do Data Out", e depois **Aplicar**;
   - **Carregar preset** (no Início ou em Overlays). As caixas aparecem e somem sozinhas, conforme a situação do jogo.
3. **SimHub:** se ele já recebe o Data Out, ele ocupa a porta. O app avisa quando isso acontece e não toma a porta. Há duas saídas:
   - usar no app a porta para onde o SimHub repassa (no PC do dono, `5301`);
   - mandar o jogo para o app e pôr a porta do SimHub em "Repassar".
4. **Testar sem o jogo** inventa uma corrida, para você ver e posicionar as caixas.

**Editar caixas:** mostra todas as caixas do preset, mesmo sem o jogo.
- Arraste uma caixa para mudá-la de lugar e puxe o canto de baixo à direita para mudar o tamanho.
- Marque ou desmarque as caixas do preset.
- Cada mudança é salva na hora, sem botão de salvar.

As posições são guardadas como fração da tela, então o mesmo preset serve em qualquer resolução.

### A janela do app

A organização é a do mockup v2 que o dono aprovou em 2026-12-03 (antes era a do Wisp, outro app de telemetria do FH6); o visual é o do site.
- **À esquerda:** uma coluna de ícones com as seções: Início, Overlays, LABS, Notas, Conexão, Controle e Ajustes.
- **Em cima:** o nome da página (com a seção em letras pequenas), uma pílula com o que o app está recebendo (aguardando o jogo, recebendo, menu ou pausa, porta ocupada) e o botão **Ligar overlays**.
- **Embaixo:** nas seções com mais de uma parte, uma barra flutuante com uma aba para cada uma; e uma linha que lembra que os dados ficam no PC, mostra a versão (e a versão nova, quando sai uma) e diz se os overlays estão ligados.
- **"i" ao lado das opções:** passar o mouse mostra o que a opção faz.

| Seção | Abas e o que têm |
|---|---|
| Início | O aviso de versão nova, quando sai uma (abaixo); cartões com o preset, a última volta e a conexão, e as **novidades nas listas de referência**: o mesmo resumo da página inicial do site |
| Overlays | **Layout:** o preset em uso (carregar, editar as caixas, testar sem o jogo), cada caixa ligada ou desligada e a lista de presets. **Uma aba por overlay** (Delta, Radar, Pedais, Pneus, Derrapagem, Carro, Tunes, Notas, Corridas, Velocímetro): se aparece no jogo, o exemplo no meio, mexendo, e as opções ao lado |
| LABS | **Análise 3D** das voltas, dentro da janela, e **Voltas**: gravar (botão e atalho), a lista de todas as voltas e as voltas de outros jogadores (abaixo) |
| Notas | As notas sobre os carros e os tunes (abaixo) |
| Conexão | Se o Data Out está chegando, as portas, como ligar no jogo e como usar junto com o SimHub |
| Controle | Duas abas. **DualSense:** o status do controle, os efeitos ao vivo com um botão de teste para cada um, "Testar ao mudar" e como ligar. **Xbox:** o controle que o Windows vê, um teste para cada um dos quatro motores e os efeitos ao vivo (abaixo, em "Controle Xbox") |
| Ajustes | **Geral** (abrir com o Windows, carregar o preset ao abrir, o X manda para a bandeja, só mostrar com o jogo na frente, a pasta dos dados), **Aparência** (a cor de destaque, com sugestões, e o resto do visual), **Idioma**, **Suporte** (gravar diagnóstico) e **Sobre** |

**Visual:**
- fundo `#0d0f10`, cartões `#16191b` e destaque `#caff02`, os mesmos do site;
- títulos em Bahnschrift condensada, que vem no Windows, porque baixar a Barlow do site não estava autorizado; textos em Segoe UI e ícones da Segoe Fluent Icons (ou MDL2 Assets, no Windows 10);
- **cantos retos, como no site** (2 px), escolhidos pelo dono em vez dos cantos redondos do Wisp. Valem para a janela, a análise 3D e as caixas sobre o jogo;
- **sombra dura do site:** os cartões e a barra de páginas têm uma sombra preta reta, deslocada para baixo e para a direita (5 px), e o botão verde-limão também (3 px); ao clicar, ele "afunda" na sombra;
- **barra verde-limão à esquerda,** como nas linhas do site, no cartão principal de cada página e nas caixas sobre o jogo;
- **rótulos pequenos em maiúsculas,** na letra condensada, como no site. Na análise 3D, os nomes ficam como são escritos (pedido do dono, 2026-12-03);
- **cor de destaque:** a verde-limão do site por padrão; em Ajustes › Aparência, outra cor (ou duas), com sugestões. Ela vale para a janela e a análise 3D, não para as caixas sobre o jogo;
- barra de título e barras de rolagem escuras.

### As caixas e quando aparecem

São as primeiras regras do protótipo (`BoxRules` em `src/ForzaPaddock.Core/Telemetry/TelemetrySession.cs`), a ajustar com o dono:

| Caixa | Mostra | Aparece |
|---|---|---|
| Barra de delta | A diferença, ponto a ponto da pista, para a melhor volta da sessão (embaixo da régua) e para a referência que você escolher (em cima), e a volta estimada. Sem caixa, no modelo e no visual escolhidos na página Delta (abaixo) | Com o relógio da volta correndo, isto é, num evento. Some na pausa e no rewind e volta de onde o carro está; no mundo aberto, some |
| Radar do fantasma | O fantasma visto de cima, em dois modelos: o **minimapa** (a pista inteira, o fantasma em roxo, os três setores coloridos, os tempos e o possível melhor) e o **de perto** (o radar de antes). Abaixo, em "Radar do fantasma". Não vem no preset padrão | Como a barra, num evento |
| Pedais e volante | Três modelos, à escolha em Overlays › Modelos e avisos das caixas: **Telemetria** (o padrão, no estilo de uma referência do dono de 2026-11-28: o rótulo "TELEMETRIA" em pé, o gráfico dos últimos 8 s de acelerador e freio, barras de embreagem, freio e acelerador, e um mostrador redondo com a marcha, a velocidade e o volante como uma marca branca na borda); **Clássico** (a primeira caixa: o gráfico com o volante, duas barras e a marcha e a velocidade no canto); **Volante e pedais** (um volante que gira, a marcha e a velocidade, e os três pedais em barras com a porcentagem; acende "FREIO DE MÃO" quando puxado). A velocidade segue a unidade do velocímetro. **O fantasma em roxo** (desde 2026-12-04): um traço fino em cada barra e, no gráfico, o acelerador dele em linha cheia e o freio tracejado (veja "Radar do fantasma") | Dirigindo |
| Pneus | Dois modelos: **em volta do carro** (o padrão: o carro visto de cima, cada pneu na cor da temperatura, os graus ao lado, e um contorno laranja perto do limite de aderência e vermelho passando dele) ou a **grade 2 × 2** de antes | Dirigindo |
| Escorregamento | Patinando, roda travando, saindo de frente ou de traseira, com um carrinho mostrando as rodas que escorregam e quanto o escorregão custou (−4 km/h). Só para escorregões que valem o aviso (abaixo) | Quando acontece, e por 2 s depois |
| Carro atual | O nome do carro com o ano, a classe, o PI, a tração e os cilindros; embaixo, o tune provável no carro (nome, tunador e, se o site o lista, o código). Enquanto o app não aprendeu o número do carro, mostra "Carro nº …" (veja "Save do jogo e notas") | Por 8 s ao trocar de carro, e com o carro parado |
| Tunes do Forza Paddock | Os tunes do site para o carro, com a escolha do Forza Paddock (★) primeiro, a planilha de onde cada um vem (Noa, Kleis, Attax Johnson, Letz…) e o código de compartilhamento. No topo, o tune que está no carro. Na tela de tunes, diz também se o tune mostrado está no site | Nos menus: na lista de carros (o carro marcado, se o site o conhece) e na tela de tunes |
| Carro, tune e notas | O carro marcado, o tune que está nele (se está no site) e as suas notas sobre o carro e sobre esse tune | Nos menus, com um carro que o site conhece |
| Velocímetro | Velocidade, rotação e marcha no visual escolhido na página Velocímetro (abaixo). Não vem no preset padrão, porque o jogo já tem o dele | Dirigindo |
| Próximas corridas | As rotas do campeonato do Horizon Play: feita, agora, próxima ou não corrida, com o desenho, as voltas, os km e o seu melhor em cada uma; na inscrição, o carro mais rápido nas suas voltas, com o botão "Só fora do meta". Abaixo, em "Próximas corridas". Não vem no preset padrão | Entre as corridas de um campeonato, nos menus e com o carro parado |

Com "Só mostrar com o jogo na frente" marcado, as caixas somem quando você troca de janela.

**Aviso de escorregamento** (pedido do dono em 2026-11-28: "qualquer coisinha ele acusa 'saindo de frente/traseira' e vira ruído"; avisar quando o escorregão custa velocidade ou passa de um tanto relevante). Os números são uma primeira escolha do agente, a ajustar com as voltas do dono (`SlipJudge` em `src/ForzaPaddock.Core/Telemetry/Slip.cs`):
- **cada escorregão é acompanhado do começo ao fim;** voltando em menos de 0,15 s, é o mesmo;
- **saindo de frente ou de traseira:** o eixo que escorrega passa de 1,1 e escorrega 0,35 a mais que o outro. Avisa depois de 0,45 s (de traseira, 0,35 s) se custou 3 km/h fora do freio, se passou de 1,9 ou se já dura 1,2 s. Frear para a curva não conta como custo. De traseira com o freio de mão puxado é de propósito e nunca avisa;
- **patinando:** a roda de tração passa de 1,5 (o que o controle de tração do jogo deixa passar só 5% do tempo) por 0,3 s, ou dá um pico de 3;
- **roda travando:** passa de −3 por 0,15 s. O ABS do jogo segura a roda perto de −1,6, e isso não avisa;
- **o que o jogador escolhe** em Overlays › Modelos e avisos das caixas: a sensibilidade (baixa, média ou alta: os limites vezes 1,4, 1 ou 0,7), quais tipos avisam e se mostra quanto custou. Escorregadas pequenas continuam visíveis na caixa dos pneus.

**Ainda não calibrado:** as faixas de temperatura dos pneus (azul abaixo de 60 °C, verde de 85 a 105 °C, vermelho acima de 120 °C).

As duas coisas são palpites iniciais, a conferir com voltas de verdade.

### Velocímetro

Pedido do dono em 2026-11-28: velocímetros configuráveis "no estilo do FH Companion, com várias opções". A organização (um design com muitas opções, estilos prontos que são só designs, um tema de cores por cima, luzes TC, ABS e STAB) segue a do FH Companion, como o dono pediu. Os estilos, o desenho e o código são do Forza Paddock.

**Na página Velocímetro:**
- **No jogo:** liga a caixa do velocímetro no preset em uso e escolhe as unidades (km/h ou mph; cv, hp ou kW) e os quadros por segundo (60 ou 30). Posição e tamanho se ajustam em Overlays › Editar caixas; a altura segue o formato do design.
- **Luzes:** três controles de sensibilidade (TC, ABS e STAB). Ao lado de cada um, o quanto falta agora para a luz acender. Os valores podem ser guardados para o carro que você está dirigindo.
- **Designs:** os 14 estilos prontos e os seus designs, em miniaturas, numa caixa de cantos arredondados por cima do exemplo, à esquerda (pedido do dono, 2026-12-03), com "Importar…" e "Exportar…" no fim. Os arcos prontos ficam sem caixa atrás, soltos sobre o jogo; a placa e a moldura continuam no editor. As barras se chamam "Barra horizontal" e "Barra vertical". No meio, o design grande, em movimento: a telemetria ao vivo quando você dirige, uma demonstração quando não. À direita, o editor, em seis seções (Geral, Mostrador, Cores, Luz e movimento, Moldura e letra, O que mostra).

**Estilos prontos nunca mudam.** Ao mexer em um, o app faz uma cópia sua ("Brilho neon (meu)") e edita a cópia; se o estilo estava em uso, a cópia passa a ser usada. Cada mudança aparece na hora no velocímetro sobre o jogo e é salva quando você para de mexer.

**Formatos:** mostrador redondo, arco, barra, coluna vertical, painel digital, dois mostradores e Legacy.

**Legacy** (pedido do dono em 2026-12-03: igual ao velocímetro do jogo; feito em 2026-12-04 a partir dos prints dele, em km/h). O app desenha com as fontes do Windows, sem nenhum arquivo do jogo. Medido nos prints, como parte do raio R do arco:
- **o arco:** fino, aberto embaixo, com a zona vermelha (rosa) mais grossa. Vai do 0 ao próximo milhar acima da rotação máxima, como no jogo (9 para um motor que corta perto de 8.300). O começo do arco é mais claro, como nos prints;
- **a zona vermelha:** começa na parte da rotação máxima escolhida no design (90%, como nos prints) e vai até o fim do mostrador;
- **os números:** os milhares por dentro do arco, a 0,87 R, com uma marca do lado de fora a cada milhar; na zona vermelha, uma marca para dentro;
- **o ponteiro:** de 0,58 R até o arco, claro na ponta, com um rastro de onde estava há um instante;
- **LC e ABS** em dois pedaços de anel sobre a marcha. ABS acende com a luz de ABS do app. O LC fica sempre apagado, porque não se sabe o que o acende no jogo (decisão do dono, 2026-12-04);
- **a marcha** num anel (0,235 R), que fica rosa na hora de subir a marcha, pela curva do motor (veja "Troca de marcha");
- **a velocidade** em três algarismos grandes embaixo à direita, com os zeros da frente apagados ("022"), e a unidade em cima deles (KM/H ou MPH). A velocidade é cortada, não arredondada, como no jogo: nos prints, o jogo mostrava 219 onde as outras caixas do app mostravam 220.

Em mph, só a unidade e o número mudam; o mostrador de rotação é o mesmo. O `--preview` desenha o Legacy nos momentos dos prints (`speedo-legacy.png`).

**O que dá para mudar:**
- **Mostrador:** o preenchimento da rotação (contínuo, segmentos, blocos ou traços), os segmentos, a espessura, o início e a abertura do arco, o ponteiro (clássico, linha, cunha, luminoso ou nenhum), as marcas e os números, o degradê e onde começa a zona vermelha.
- **Cores:** dez cores, a opacidade do fundo e dez temas de cores prontos.
- **Luz e movimento:** o brilho (que pode acompanhar a rotação), a zona vermelha pulsando, o piscar no limitador, a marcha que "salta" ao trocar e a suavização do ponteiro.
- **Moldura e letra:** moldura (placa, aro de metal, contorno, cantos cortados ou nenhuma), placa de fundo, raio dos cantos, quatro letras que vêm no Windows, itálico e o tamanho da velocidade e da marcha.
- **O que mostra:** velocidade e unidade, marcha, setas de troca, rotação em número (no painel digital, o número grande da direita; desligada, a potência ou o turbo ficam no lugar, ou a velocidade e a marcha vão para o meio), luzes de troca (quantas e em que ponto da faixa ideal começam), potência, pressão do turbo, acelerador e freio, as luzes TC, ABS e STAB, um relógio (hora do PC, tempo de corrida ou da volta; a hora do jogo não vem na telemetria) e o **fantasma em roxo** (ligado por padrão; veja "Radar do fantasma").

**As luzes**, porque o jogo não diz quando as ajudas agem:
- **TC:** uma roda de tração patina com o acelerador apertado;
- **ABS:** uma roda trava com o freio apertado;
- **STAB:** acima de 25 km/h, uma roda que corre de lado passa do limite de aderência (amarelo: perto de escorregar; vermelho: escorregando).

Os limites partem das medições do FH Companion (veja `THIRD_PARTY_NOTICES.md`). Cada controle dobra o limite (0) ou o corta pela metade (100). Uma luz só acende depois de 80 ms acima do limite e só apaga depois de 250 ms abaixo, para não piscar a cada pacote.

**Troca de marcha pela curva do motor** (pedido do dono em 2026-11-28: seguir o torque e a potência de cada motor, e não porcentagens fixas, porque há motores com muito torque em baixa):
- **O que o app aprende,** só com o Data Out e para cada carro e tune (carro, PI, tração, cilindros e giro máximo):
  - a potência e o torque com o acelerador no fundo, em faixas de 100 rpm. Vale o maior valor de cada faixa, o que ignora os cortes do controle de tração. Embreagem acionada e o limitador não contam;
  - a relação de cada marcha, pelo giro das rodas de tração (rad/s) e não pela velocidade, para a patinada não atrapalhar.
- **Ponto de troca de cada marcha:** é onde a marcha seguinte passa a puxar mais forte. A força nas rodas é o torque vezes a relação, e depois da troca o motor gira mais devagar na proporção entre as relações (k). Então a marcha seguinte ganha quando a potência agora cai até a potência que o motor terá depois da troca: P(r) ≤ P(k·r).
  - **Torque em baixa:** a troca sai bem antes do corte.
  - **Potência subindo até o fim:** a troca sai no limitador.
  - **Marcha seguinte ainda desconhecida:** a troca sai um pouco depois do pico de potência, onde ela caiu 4%.
- **Faixa ideal de cada marcha:** vai de onde o motor cai ao trocar para ela no ponto certo até o ponto de troca dela. Na 1ª, ou sem as relações, começa onde a potência chega a 85% do pico.
- **Seta verde (suba):** com o acelerador quase no fundo, quando a rotação chega ao ponto de troca, ou vai chegar em 0,2 s.
- **Seta azul (reduza):** uma marcha abaixo daria pelo menos 8% mais potência sem passar do ponto de troca dela. Só aparece acelerando (metade do pedal ou mais) ou freando para uma curva, acima de 18 km/h. Ela espera 0,25 s para aparecer e para sumir.
- **Luzes de troca:** enchem pela faixa ideal da marcha. A opção "Primeira luz" diz em que ponto da faixa a primeira acende (0% = no começo dela). Todas acendem no ponto de troca e piscam depois dele.
- **Subidas e descidas** (ideia do dono em 2026-11-28: favorecer o torque nas subidas e a potência nas descidas; a forma é proposta do agente). Ligado por padrão, em Velocímetro › A curva do motor:
  - para acelerar com o pé no fundo, a melhor marcha é a que dá mais potência na roda naquela velocidade, em subida ou descida, porque a gravidade é a mesma em qualquer marcha. Por isso o ponto de troca continua o da curva;
  - o que a inclinação muda é a rapidez com que a rotação sobe. As luzes de troca passam a olhar 0,2 s à frente pela subida da rotação (no máximo 8% do giro): acendem mais cedo numa descida e mais tarde numa subida;
  - numa subida de 4% ou mais que faz o carro perder velocidade com o acelerador no fundo, a seta azul de reduzir aparece com 2% a mais de potência na marcha de baixo, em vez de 8%: ficar na marcha só faz o carro perder mais;
  - a inclinação sai da altura do carro nos últimos 12 m rodados, e não do "pitch" da carroceria, que agacha ao acelerar e mergulha ao frear. A página mostra a inclinação de agora.
- **Curva pronta:** quando a maior parte da faixa de 35% a 97% do giro máximo foi acelerada no fundo, até 88% dele pelo menos. Até lá, valem a zona vermelha do design e uma faixa de 70% a 100% dela, como antes.
- **Na página Velocímetro,** o cartão "A curva do motor" mostra a curva do último carro dirigido: a potência e o torque, os picos, o ponto de troca de cada marcha e a faixa ideal da marcha em uso. Ele tem um botão para esquecer a curva e aprender de novo.
- **Onde fica:** as curvas ficam em `engines.json`, no PC. O app grava quando o carro muda, a cada 30 s aprendendo e ao fechar.

O FH Companion também tem um ponto de troca aprendido. O método daqui (relações pelo giro das rodas e a comparação de potência antes e depois da troca) foi escrito do zero, a partir da física.

**Fluidez:** a caixa do velocímetro tem um relógio próprio, de 60 (ou 30) quadros por segundo. O ponteiro anda um pouco a cada quadro em direção ao último pacote, e o app só redesenha quando algo na imagem mudou.

### Barra de delta

Pedido do dono em 2026-11-28. Ele viu mockups de três desenhos e escolheu o "A", a régua espelhada; as outras opções viraram escolhas do jogador, inclusive as cores, porque o vermelho do primeiro mockup não estava bem legível. No mesmo dia ele achou a barra "grosseira" e alta demais, e mandou como referência visual uma barra de ângulo de drift. A barra ficou mais fina, mais larga e com a letra da referência.

**O desenho:**
- **duas fileiras de traços finos,** no estilo régua (longos, médios e curtos), com os segundos escritos entre elas (−2, −1,5 … +2) e o zero no meio. Mais rápido fica à esquerda, mais lento à direita. Os traços apagados têm um toque das cores, como na referência;
- **os traços acendem do zero até o delta,** com um brilho suave, mais forte na ponta. Um marcador fino (um "I" com a ponta para fora) mostra o ponto exato;
- **embaixo, a melhor volta da sessão;** em cima, a referência que você escolher. Cada número anda pela régua, o de cima menor;
- **numa linha embaixo de tudo,** como na referência: à esquerda, o nome e o tempo da melhor da sessão; à direita, os da referência de cima; no meio, a volta estimada (o tempo da melhor da sessão mais o delta de agora). Na primeira volta da sessão, a estimativa usa a outra referência e diz qual. Num sprint, é a chegada estimada;
- **letra:** Bahnschrift na largura normal, que vem no Windows: semibold nos números, fina e um pouco espaçada nos nomes;
- **sem caixa,** com fundo transparente. Cada traço e número tem uma sombra suave, para ler sobre céu claro;
- **passou do fim da escala:** o número para na ponta e uma seta dupla pisca do lado de fora.

**As referências:**
- **Melhor da sessão:** a sua melhor volta (ou corrida, num sprint) com este carro e classe nesta rota desde que o app abriu. Fica só na memória. A sessão começa quando o app abre, para não zerar a cada reinício de corrida (sugestão do agente, a confirmar).
- **Seu melhor com este carro:** a melhor de sempre, a mesma referência guardada no PC que o delta já usava.
- **Seu melhor com qualquer carro:** a mais rápida de todas as suas referências guardadas nesta rota, com qualquer carro.
- **Volta anterior:** a última volta (ou tentativa) que você terminou nesta rota com este carro, mesmo que mais lenta.
- **Volta importada:** a volta de outro jogador que você importou nesta rota (abaixo, em "Voltas de outros jogadores"). Vale primeiro uma da mesma classe do seu carro; se não houver, a mais rápida de qualquer classe. Em cima da régua aparece "VOLTA DE" e o nome que a pessoa pôs, ou "VOLTA IMPORTADA".
- **Nenhuma:** só a melhor da sessão, e a barra fica mais baixa.

**Na página Delta,** tudo é escolha do jogador e vale na hora para a barra sobre o jogo:
- **Referências:** a de cima, e se mostra o nome de cada uma e a volta estimada;
- **Régua e números:** a escala (±1, ±2 ou ±5 s), as casas decimais (2 ou 3), como a régua acende (progressiva, por igual ou só a ponta), o número (solto, com brilho, ou numa etiqueta), a letra (Bahnschrift ou condensada) e os segundos na régua;
- **Cores:** cinco pares prontos (lima e coral, que é o padrão, verde e laranja, ciano e magenta, azul e amarelo, verde e vermelho), as cores de mais rápido, mais lento, da régua, dos textos e dos tempos, o toque de cor na régua, o brilho e o contorno (sombra suave, que é o padrão, fino, forte ou nenhum);
- **Fundo:** a caixa de fundo (abaixo), própria da barra: sem caixa por padrão;
- **Voltar ao padrão.**

O vermelho do padrão é um coral claro (`#FF6A5C`), mais legível sobre o céu. O par azul e amarelo também serve para quem confunde vermelho e verde.

**Tamanho:** a barra é bem mais larga do que alta (cerca de 4,7 para 1 com tudo à mostra). Ela vem no alto, no meio da tela, com 40% da largura, e a altura segue o que ela mostra. Abaixo de 30% da largura da tela os nomes não se leem, então ela nunca fica menor que isso: um preset de antes já abre com a barra nesse tamanho.

**Fluidez:** a barra usa o mesmo relógio rápido do velocímetro (60 ou 30 quadros por segundo) e só redesenha quando um número muda. O brilho é feito de traços largos e transparentes, sem desfoque, para pesar pouco. O que não se mexe (a caixa, a régua, os segundos, os nomes e os tempos de volta) é desenhado uma vez e guardado; a cada quadro, só os traços acesos, os números e a volta estimada são desenhados por cima. O contorno de cada texto também é guardado.

**Modelos** (pedido do dono em 2026-11-28: modelos para a barra, como o velocímetro tem estilos). Na página Delta › Modelo; todas as outras opções valem para todos:
- **Régua espelhada:** o desenho "A" do dono, o padrão;
- **Duas réguas:** o mockup "B": uma régua para cada referência, com o nome e o tempo parados à esquerda e os segundos embaixo;
- **Régua e marcador:** o mockup "C": a melhor da sessão acende a régua, e a referência de cima vira um triângulo pequeno sobre ela, com o número;
- **Barra cheia e marcador:** como o anterior, mas com uma barra que enche do zero até o delta, no estilo da referência original do dono;
- **Compacta:** só os números: o delta da melhor da sessão grande, uma barra fina, a outra referência e a volta estimada pequenas. Tem metade da largura das outras.

"B" e "C" são os mockups que o dono viu; a barra cheia e a compacta são sugestões do agente.

### Radar do fantasma

Pedido do dono em 2026-11-29, depois de ver mockups do fantasma: o 3D dentro do jogo ficou de fora, porque a maioria joga, ele inclusive, com a câmera de perseguição, onde o fantasma não para no lugar. A visão de cima entrou como uma variação da barra de delta, numa caixa própria, para dar para usar só o radar, só a barra ou os dois. Em 2026-12-04 ganhou o minimapa ([ADR-0029](../docs/adr/0029-fantasma-minimapa-e-setores.md), etapa 1), que virou o modelo padrão; o radar de antes continua como o modelo "De perto".

**Minimapa** (o padrão):
- **A pista inteira vista de cima,** com o norte para cima (ou girada para caber maior, abaixo). O desenho sai de uma volta (ou corrida) desta rota que o app já tem: a da sessão, a anterior, a sua melhor com este carro, com qualquer carro ou a importada. Numa rota que você nunca correu, o mapa se desenha enquanto você anda. Não lê a tela.
- **O fantasma é roxo** (`#9B6BFF`), com a etiqueta "fantasma" ao lado; o seu carro é branco, sem etiqueta. O ponto do fantasma é um pouco maior que o seu, então lado a lado aparece um anel roxo em volta do branco. O fantasma não pinta o mapa: só aparece. Por padrão ele é a **melhor volta da sessão**. Com fantasmas escolhidos para a pista (abaixo), aparecem até três, com as etiquetas "fantasma 1", "fantasma 2" e "fantasma 3".
- **Três setores iguais** do contador de distância do jogo (DistanceTraveled), que é o mesmo no mesmo lugar a cada volta: funciona em qualquer rota, EventLab inclusive. Um setor ganha a cor quando você sai dele: **verde** mais rápido, **vermelho** mais lento, **magenta** (`#FF3DAA`) o melhor da sessão. O setor em que você está fica cinza; os de frente mostram a cor da volta anterior. Na primeira volta de uma rota não há com o que comparar, então tudo fica cinza. Voltar no tempo (rewind) para antes do fim de um setor apaga a cor dele. Verde e vermelho são as cores de mais rápido e mais lento da barra.
- **Comparar setores com** (escolha do dono): a volta anterior (o padrão), a melhor volta da sessão ou o melhor setor da sessão. Nesta última, só aparecem vermelho e magenta.
- **Como o mapa enquadra** (pedido do dono, 2026-12-04, que achou o mapa pequeno na caixa): a opção "Zoom do mapa" da aba Radar escolhe **A pista inteira** (o padrão) ou **Seguindo o carro**.
  - **A pista inteira:** o mapa ocupa quase toda a largura da caixa. Com "Girar a pista para caber maior" (ligada; sugestão), o app procura uma vez por pista, de 5 em 5 graus, o ângulo em que o desenho fica maior, e só gira se ganhar mais de 8%. Aí o norte deixa de ficar para cima. Uma pista que ainda está sendo desenhada não gira.
  - **Seguindo o carro:** o seu carro fica no meio e o mapa anda com ele, sem girar (o norte continua para cima; sugestão). "Do carro até a borda" escolhe a distância exata, de 50 a 1000 m, de 10 em 10 (padrão 250 m). Um fantasma fora do mapa vira uma seta na borda, na cor dele.
- **Tamanho das bolinhas** (pedido do dono: a do fantasma ocupava espaço demais e escondia a distância quando ele estava perto): as bolinhas ficaram menores e acompanham o tamanho do mapa. A opção vai de 50% a 200%. O fantasma 1 continua um pouco maior que o seu carro, para o anel roxo aparecer lado a lado.
- **Os tempos embaixo,** em duas colunas, com o nome em cima e o número maior embaixo: volta atual, estimada (o tempo do fantasma mais a diferença agora, com a diferença colorida), última, melhor da sessão e melhor deste carro nesta pista.
- **Possível melhor:** a soma dos melhores setores da sessão, com cada setor em magenta e a volta de onde veio (v3 = a terceira volta). Só aparece quando os três setores têm tempo.
- **Só na memória:** os tempos dos setores valem desde que o app abriu, por carro e rota; nada é gravado.
- **Uma corrida de ponto a ponto** que você abandona antes do fim não conta para os setores (ela precisa cobrir 97% da rota).

**De perto** (o radar de antes):
- **O que mostra:** o seu carro no meio, um pouco abaixo, andando para cima. O carro da referência fica onde ela estava quando o relógio dela marcava o tempo da sua volta agora, virado como ela estava, e o traçado dela aparece pontilhado à frente. Embaixo, quantos metros ela está à frente ou atrás pelo traçado, e o delta em segundos nas cores de mais rápido e mais lento da barra. Fora do alcance do radar, uma seta na borda aponta para ela.
- **De onde vem:** das mesmas voltas que o delta já usa (as posições a cada 5 unidades da volta). A direção do seu carro sai do movimento dele nos últimos 1,5 m. Como os eixos do jogo são de mão esquerda (a análise 3D já os vira), visto de cima, andando para +Z, o +X fica à direita.
- **Na aba Radar:** ligar o radar no preset, o modelo (Minimapa ou De perto), de quem é o fantasma (por padrão, a melhor da sessão; ou a mesma referência de cima da barra, seu melhor com este carro, com qualquer carro, a volta anterior, a volta importada) e a cor do fantasma. Só no minimapa: zoom do mapa (a pista inteira ou seguindo o carro), do carro até a borda, girar a pista para caber maior, tamanho das bolinhas, comparar setores com, setores coloridos, tempos, possível melhor e "Somar a referência aos fantasmas escolhidos". Só no de perto: quanto ele vê à frente (25, 40 ou 80 m), o traçado, as linhas de distância e os números. As opções do outro modelo somem enquanto ele não está escolhido. Uma prévia mostra o radar ao vivo num evento, ou numa volta inventada.
- **Configurações antigas:** a referência e a cor guardadas antes de 2026-12-04 (a referência da barra e o ciano) ficam para trás; o radar volta ao padrão novo (melhor da sessão, roxo).
- **Lugar:** à esquerda, com 15% por 30% da tela, no fundo das caixas comuns. Atualiza com elas, cerca de 32 vezes por segundo.

**Nos velocímetros e nos pedais** ([ADR-0029](../docs/adr/0029-fantasma-minimapa-e-setores.md), etapa 2, 2026-12-04; o dono notou que o fantasma ainda não aparecia no velocímetro):
- **De que momento:** o que o fantasma fez **no mesmo lugar da pista** em que você está agora (decisão do dono): o giro, a marcha, a velocidade e os pedais dele ali. Funciona mesmo com o fantasma longe. O mapa continua mostrando onde o fantasma está no mesmo tempo de volta.
- **Qual fantasma:** o do radar (aba Radar: por padrão, a melhor volta da sessão; as marcas aparecem a partir da segunda volta). Mesmo com a caixa do radar desligada, a escolha dela vale. A cor também é a do radar.
- **No velocímetro** (pedido do dono): uma **ponta roxa** na borda dos mostradores redondos, no giro do fantasma (e outra na velocidade, no mostrador de velocidade do formato Dois mostradores). Nos outros formatos, uma **linha roxa fina** no giro. A marcha do fantasma num quadradinho roxo no canto da marcha, a velocidade dele em roxo depois da unidade, e a rotação, a potência e o turbo dele em roxo depois dos seus, quando esses números estão ligados. Nas barrinhas de acelerador e freio, um traço roxo. Sem a palavra "fantasma": o roxo já diz de quem é. Desliga em Velocímetro › O que mostra › "Fantasma (em roxo)".
- **Nos pedais** (sugestão aprovada pelo dono): um traço roxo fino em cada barra, no nível do fantasma, e no gráfico o acelerador dele em roxo cheio e o freio em roxo tracejado (só onde ele freia, para não correr um tracejado pelo chão). Cada forma liga sozinha, e há a opção de mostrar só o freio do fantasma (Pedais › Como aparece).
- **Os dados:** desde esta versão, cada ponto das voltas guardadas (a cada 5 unidades) leva também a velocidade, o giro, a marcha, o acelerador, o freio, a potência e o turbo (`LapSample`). Entre dois pontos, os valores são a média ponderada dos dois; a marcha é a do ponto mais perto. Uma volta importada (`.fplap`) já traz tudo.
- **Melhores voltas de antes:** uma melhor volta guardada antes de 2026-12-04 não tem esses valores. Se a mesma volta estiver gravada em LABS › Voltas (botão de gravar ligado na época), o app completa a melhor volta com a gravação ao abrir e guarda de novo, uma vez só (`Telemetry/ReferenceFill.cs`). Sem a gravação, ela continua valendo para a barra, o mapa e os tempos, mas sem as marcas, até você bater esse tempo.

**Fantasmas escolhidos por pista** ([ADR-0029](../docs/adr/0029-fantasma-minimapa-e-setores.md), etapa 3, 2026-12-04):
- **Como escolher** (pedido do dono; o lugar é sugestão aprovada): em LABS › Voltas, cada volta tem um **círculo**, entre a data e "Abrir". Um clique faz dela um fantasma da pista dela ("Usar como fantasma nesta pista"); outro clique tira. Vale para as suas voltas e para as importadas de outros jogadores. A pista é a mesma da lista (mesmo tipo, largada a até 50 m e comprimento parecido).
- **Até três por pista** (sugestão aprovada): o círculo fica cheio, na cor do fantasma, com o número na ordem em que você escolheu. O 2º e o 3º ficam em roxos mais claros, feitos a partir da cor do fantasma (`Ghosts.Shade`). Numa pista com três, o quarto pede para tirar um antes. Tirar o primeiro sobe os outros.
- **No jogo:** numa pista com fantasmas escolhidos, eles **substituem** a referência do radar ("Fantasma de") nessa pista, desde a primeira volta, e o minimapa já vem inteiro. Com um só, a etiqueta é "fantasma"; com mais, "fantasma 1", "fantasma 2" e "fantasma 3". No alto do mapa, "fantasma escolhido" ou "3 fantasmas". A opção "Somar a referência aos fantasmas escolhidos" (aba Radar, desligada por padrão; sugestão) põe a referência do radar depois deles, se couber nos três.
- **O primeiro fantasma** vale também para os velocímetros, os pedais e o radar "De perto", com a estimada e a diferença embaixo do mapa. Os outros só aparecem no minimapa, para não encher as outras caixas (sugestão).
- **Guardado** nas configurações (`Ghosts`, com o arquivo da volta e a pista). Uma volta apagada sai da lista sozinha. "Limpar voltas" nunca apaga uma volta escolhida como fantasma.

### Caixa de fundo

Pedido do dono em 2026-11-28: poder ter ou não uma caixa atrás de cada overlay, com a opacidade, a borda e a espessura dela. Em Overlays › Caixa de fundo, para as caixas comuns:
- **Opacidade da caixa inteira:** de 50% a 100%, com os textos e os desenhos juntos (pedido do dono, 2026-12-04: *"de 50 a 100% está bom"*). Abaixo da metade, a caixa ficaria difícil de ler. O Windows aplica essa opacidade ao pôr a caixa na tela, sem custo; no OBS, a página aplica. As prévias das páginas mostram igual;
- **Fundo:** caixa (o padrão, a do site), sombra suave ou sem caixa;
- **Opacidade do fundo** (0% a 100%; só o fundo, os textos não mudam) e **cor da caixa;**
- **Borda:** com ou sem, a espessura (0,5 a 6 px) e a cor;
- **Faixa lima à esquerda,** como no site. Desligada desde 2026-12-04: o dono achou que ela polui o visual. Quem quiser liga de novo;
- **Cantos:** 2 px por padrão, como no site (o dono escolheu cantos retos), até 12 px.

Sem caixa, ou com uma caixa clara (menos de 55%), os textos ganham uma sombra para ler sobre o jogo. A barra de delta tem a própria caixa, com as mesmas opções (a opacidade da caixa inteira também), na página Delta. O velocímetro já tem fundo e moldura no design dele.

### Leitura da tela (caixas de contexto)

Nos menus, com o jogo na frente e um preset com a caixa "Tunes do Forza Paddock" carregado, o app olha a tela cerca de uma vez por segundo. Com a caixa "Próximas corridas", olha também com o carro parado (abaixo, em "Próximas corridas"). Quando algo muda, ou a cada 3 segundos com ela parada, lê a tela com o OCR que vem no Windows. A imagem fica só na memória: não é salva nem enviada.

**O app lê o jogo por trás das próprias caixas:**
- **Por que elas não podem ser lidas:** a faixa verde-limão da caixa parecia a moldura de um cartão, e a caixa lia o próprio texto. Ela ficava presa no carro anterior (visto pelo dono em 2026-11-27).
- **Por que não basta pintá-las de preto:** uma caixa em cima do nome do carro ou do tune escondia o que o app precisa ler. Ela sumia, o app voltava a ler e ela reaparecia, sem parar (visto pelo dono em 2026-12-01).
- **Como funciona:** só no instante da cópia, o Windows deixa as caixas fora da captura (Windows 10 2004 ou mais novo). Elas continuam aparecendo nos prints. Num Windows mais antigo, o app as pinta de preto, e elas ainda podem piscar ao trocar de carro se estiverem em cima do cartão.
- **Só quando precisa:** cada vez que uma caixa sai da captura, ela some também do que transmite ou grava a tela (Moonlight, OBS). Com o carro parado no mundo, a tela muda o tempo todo e o app lê uma vez por segundo: a caixa de próximas corridas piscava ali (visto pelo dono em 2026-12-04). Por isso só saem da captura as caixas que podem cobrir o que a caixa de tunes e a de notas leem, e só enquanto essa leitura está ligada. A caixa de próximas corridas fica ao lado das listas do jogo e só é pintada de preto na cópia.
- **Comparar sem ler:** para saber se algo mudou, o app compara cerca de 77 mil pontos da tela (em 3440 × 1440) e ignora as áreas das caixas.
- **Tolerância:** uma leitura ruim não esconde a caixa. O app lê de novo logo em seguida e só esconde na segunda falha seguida.

**Telas que ele conhece hoje** (pelos prints do dono, com o jogo em inglês, em 2026-11-27):
- **Lista de carros** ("My Cars", e "Car Select" antes de um evento): o app acha a moldura verde-limão do cartão marcado e lê o modelo e a linha "ano e marca". A moldura precisa ter dois lados da mesma altura, ligados em cima e embaixo, e ser vazada por dentro, com os cantos arredondados. Por isso um carro verde-limão ou a faixa de uma caixa não contam. Sem moldura, vale o carro atual na barra de cima.
- **Tela de tunes:** o nome do tune no topo do painel da esquerda, o carro logo abaixo e o criador acima de "Tuner Rank".
- **Barra de cima:** classe, PI e o carro atual ("A 700 2010 Lamborghini…"), nas duas telas.

O nome lido é comparado com os carros do site: mesmo ano, e as palavras de marca e modelo. Um cartão que corta o nome ("GO LP 670-4 SV") ainda é reconhecido. Se o app não tiver certeza, a caixa não aparece na lista de carros.

**Dados do site:** o app baixa ao abrir o mesmo arquivo que o buscador de tunes do site usa (`/data/browse.json`), já sem as fontes pendentes e sem os tunadores que pediram para sair. A última cópia fica em `%LOCALAPPDATA%\ForzaPaddock\browse.json` e serve sem internet. As novidades do Início vêm do `/data/news.json`, o resumo da página inicial do site (`src/lib/news.ts`), baixado ao abrir e de novo ao voltar ao Início depois de uma hora.

**Falta:** as telas com o jogo em português, porque os rótulos mudam.

### Próximas corridas

[ADR-0030](../docs/adr/0030-overlay-de-proximas-corridas.md), feito em 2026-12-04 e **ainda não testado no jogo**. A caixa mostra as rotas de um campeonato do Horizon Play, uma por quadro. Não vem no preset padrão: ligue em Overlays › Layout ou na aba Overlays › Corridas.

**De onde vêm as rotas.** O app lê duas telas do jogo sem depender das palavras dele, então vale para qualquer idioma (pedido do dono: *"não dá pra generalizar pelo contexto?"*):
- **a inscrição:** duas ou mais rotas uma embaixo da outra, cada uma com os km logo abaixo, e uma fração em cima ("2/3") que diz em qual corrida você entra. O total da fração precisa ser o número de rotas. A classe vem da cor do quadradinho ao lado da fração; só a cor da classe A foi conferida em print;
- **a tela antes da largada:** uma linha curta com a fração ("Event 2/3"), o nome da rota no alto e as voltas e os km de uma volta. A classe vem das linhas "A 700" da lista de pilotos, pela maioria. Só a classe e o PI são lidos: os nomes dos pilotos nunca são lidos nem guardados;
- **o nome lido** é comparado com as 91 rotas de `routes.json` em três passos: o nome inteiro; o nome com pequenos erros do OCR; só as palavras próprias ("Daikoku"), com o tipo da própria linha (com voltas, é circuito). Um nome que não bate com nenhuma rota fica de fora.

**O estado de cada rota:**
- **os estados:** feita (✓), agora (borda lima), próxima e não corrida. Quem entra no meio do campeonato vê as rotas de antes como não corridas;
- **a chegada:** a rota de agora vira feita quando a distância percorrida chega às voltas × uma volta (cerca de 5.920 unidades), e a seguinte vira agora. A tela antes da largada acerta os estados de novo;
- **o fim:** o campeonato acaba 3 minutos depois da última corrida, depois de 90 s andando no mundo aberto, ou sem uma tela nova por 10 minutos.

**Cada quadro:**
- o desenho da rota, com a largada e o sentido. Vem da sua volta mais rápida ali; sem volta, do traçado de `routes.json` nas 14 rotas com os pontos em ordem; nas outras, o quadro mostra só o nome;
- o nome, circuito ou sprint, as voltas e os km;
- o seu melhor ali com o último carro que você dirigiu: a volta, num circuito, ou a corrida inteira, num sprint.

**Carro sugerido** (na inscrição; sugestão do agente, a partir do pedido do dono):
- **quais carros:** os cinco mais rápidos nas suas voltas guardadas, na classe do campeonato. Quando a classe não foi lida, vale a do último carro, e o título diz isso;
- **a conta:** para cada carro, o melhor tempo em cada rota, somado. Num circuito, conta a melhor volta × as voltas da corrida;
- **a ordem:** primeiro os carros com tempo em todas as rotas, com a diferença para o primeiro; depois os que têm só algumas ("2 de 3 rotas");
- **a etiqueta META** marca os carros que estão nas listas meta+ ou meta do site naquela classe.

**Só fora do meta.** O botão fica na própria caixa e aceita clique sobre o jogo. Só a área do botão pega o clique, e o jogo não perde o foco; no resto da caixa, o clique passa para o jogo. A mesma escolha fica nas opções.

**Quando aparece:**
- **onde:** depois de uma tela de campeonato lida, nos menus e com o carro parado (abaixo de 5 km/h e sem o relógio de corrida). Some quando o carro anda;
- **por que com o carro parado:** a inscrição aparece por cima do mundo, com o Data Out ainda mandando pacotes. Por isso, com esta caixa no preset, o app também lê a tela com o carro parado;
- **por quanto tempo:** "Esconder depois de" decide se a caixa some 15, 30 ou 60 s depois da última tela do campeonato, ou se fica nos menus.

**Opções** (aba Corridas):
- **o formato:** B, em lista (o padrão, encostado à direita, que cabe ao lado dos menus em 16:9); A, lado a lado; ou C, foco na de agora;
- **sugerir um carro;**
- **só fora do meta;**
- **esconder depois de.**

**Falta conferir no jogo:**
- o clique no botão: se o cursor aparece e se o jogo perde o foco;
- as cores das outras classes;
- a chegada pela distância, com pacotes de verdade;
- a sugestão de carro com as suas voltas;
- o jogo em português.

### Save do jogo e notas

**O que o app lê do save (só leitura, nunca escreve):** os tunes baixados. Cada um é uma pasta `Tuning_<número do carro>_<data>` no save, com um arquivo `header` que diz o nome do tune e o criador. O formato foi medido pelo FH Companion.

**Qual tune está no carro:** o save guarda isso no perfil do jogador, que é cifrado, e o ADR-0025 proíbe decifrar. Então o app mostra o tune que o jogo gravou por último para aquele carro, porque o jogo regrava a pasta do tune quando ele é usado. A caixa marca como "provável", a não ser que o tune esteja no site.

**O número de cada carro:** o save e o Data Out usam o número do carro no jogo, e o site usa o nome. O app aprende a ligação sozinho, e guarda em `car-ordinals.json`, de dois jeitos:
- um tune baixado que o site lista, com o mesmo criador e quase o mesmo nome, diz qual é o carro daquele número. Quase, porque uma planilha pode corrigir a grafia: no jogo o nome diz "useable", e na planilha, "usable";
- na lista de carros, a barra de cima mostra o carro atual com a classe e o PI. Se o último carro dirigido no Data Out tem a mesma classe e o mesmo PI, aquele número é esse carro.

Enquanto o app não sabe o número de um carro, a caixa de contexto pede para dirigir com ele uma vez, e a caixa "Carro atual" mostra "Carro nº …". Um carro só com tunes que o site não lista, e nunca aberto num menu com a leitura da tela ligada, fica sem nome.

**Caixa "Carro atual":** desde 2026-11-28 mostra o nome do carro e o tune provável (o último que o jogo gravou para aquele número), com o código quando o site lista o tune. O app relê o save a cada poucos segundos, fora da linha da tela, então um tune baixado aparece logo.

**Notas:** a página **Notas** tem os carros do site e uma busca. Os carros com nota vêm primeiro, e "Carro na tela agora" pula para o carro que o jogo está mostrando. Para cada carro há uma nota sobre o carro e uma nota para cada tune dele que está no save. Tudo é salvo na hora, em `notes.json`.

### Análise 3D das voltas

Em **LABS › Análise 3D**, a pista em 3D com "cortinas" de telemetria ao longo da borda. Desde 2026-12-03 fica dentro da janela do app (antes abria outra; o dono: *"Seria mais interessante tudo estar contido dentro da mesma janela"*). O "Abrir" de cada volta da página Voltas leva para cá, com ela como volta A. Pedidos do dono em 2026-11-28: os carros na pista, a linha do tempo comprida com "tocar", vários gráficos ao mesmo tempo e as duas voltas lado a lado.

**A página, de cima para baixo:**
- **As voltas:** "Volta A" e "Volta B" são botões. Cada um abre por cima uma caixa com as pistas e as voltas, que some depois de escolher. Ao lado de cada volta, os botões dela (abaixo). À direita: **Lado a lado** (S), **Telemetria 2D** (G) e **Canais 2D**.
- **Os canais do 3D** (teclas 1 a 8): pedais, equilíbrio, giro, guinada, pneus dianteiros, pneus traseiros, velocidade e **deslize**. **Cada um liga e desliga sozinho:** dá para ver pedais e velocidade juntos.
  - **Deslize:** só aparece onde os pneus passam do **limite** escolhido ao lado (0,50 a 2,00 do limite de aderência; 1,00 por padrão). No Forza, as rodas escorregam um pouco o tempo todo, e um limite mais alto mostra só os escorregões grandes. Roxo quando a frente escorrega mais (sai de frente), laranja quando é a traseira.
  - **Um limite para cada canal que tem limiar** (pedido do dono, 2026-12-04: *"Tudo que tem ali um limiar que eu quero ver só a partir de um tanto"*): com o canal ligado, ao lado dos botões aparece "<canal> ≥", um controle e um "i". Abaixo dele, a cortina some; acima, fica com a altura de sempre. **Equilíbrio** de 0 a 1,00 e **pneus dianteiros** e **traseiros** de 0 a 1,50 do limite de aderência começam em 0 (mostram tudo); **deslize**, como acima. Os canais sem limiar (pedais, giro, guinada, velocidade) não têm controle. As faixas estão em `LIMITS` (`src/telemetry3d/channels.ts`).
- **Batidas** (tecla H, ligadas por padrão; pedido do dono, 2026-12-04: *"Quero que o mapa mostre também onde/quando houve colisão com muro"*): um ícone laranja de choque no mapa onde o carro bateu, cheio para a volta das cortinas e só o contorno para a volta tracejada. Na linha do tempo, uma marca em cada batida (passe o mouse para ver a volta, o tempo e quanto custou; um clique leva ao momento). A legenda conta as batidas de cada volta e mostra qual ícone é de qual volta (o "i" do botão Batidas explica também), e o quadro de valores diz "Batida A · −N km/h" quando o carro está nela.
- **A pista em 3D:** arraste para mover, botão direito para girar, roda para aproximar.
- **Linha do tempo:** ocupa a largura da janela. **Tocar** (ou espaço) faz a volta andar e repete até você pausar; a velocidade vai de 0,25× a 4×. Arrastar a linha, clicar na telemetria 2D ou as setas do teclado (meio segundo) param e levam ao ponto.
- **A linha entre o 3D e o 2D:** arraste para mudar o tamanho de cada um. O 3D fica sempre com pelo menos 160 px.
- **Telemetria 2D** (pedido do dono, 2026-12-03: *"no mesmo estilo visual que o overlay faz, ou seja, só um recorte"*): uma faixa por leitura, com só os últimos 5, 10 ou 20 segundos até o ponto mostrado, a mais nova à direita. Ela anda junto com o 3D. A volta A tem linha cheia; a B é tracejada, no mesmo ponto da pista. À direita, os valores das duas voltas agora.
  - **Canais 2D:** 30 leituras do Data Out, em quatro grupos: piloto, motor, chassi, e pneus e suspensão.
  - **Voltas antigas:** as gravadas antes de 2026-12-03 não têm a maioria delas. Nessas voltas, a faixa diz "não gravado".
- **Ao lado da telemetria 2D:** os valores dos canais do 3D no ponto do carro A, a diferença de tempo e a distância entre os carros. Com a telemetria 2D desligada, esse quadro fica sobre o 3D.
- **As escolhas ficam:** os canais, o lado a lado, as leituras 2D, o recorte, a divisão, os limites e as batidas voltam como estavam na próxima vez. O limite do deslize guardado antes de 2026-12-04 continua valendo.

**As cortinas:**
- **Volta A:** cortinas preenchidas. Cada uma tem em cima uma **linha fina e firme na própria cor**, um pouco mais clara que a cortina, para ler quando várias se sobrepõem. Ela tem 1,6 px na tela em qualquer zoom (o dono achou grossa demais a primeira, uma faixa em metros).
- **Volta B:** uma linha tracejada, um pouco mais clara, na altura dela, nos mesmos pontos da pista.
- **Pedais:** duas cortinas, acelerador em verde e freio em vermelho, uma sobre a outra quando os dois são usados juntos.

**Os carros:** uma seta azul com "A" e uma laranja com "B" mostram onde cada volta estava **no mesmo instante**. A distância entre elas é onde uma ganhou da outra. A linha branca e os valores são do ponto onde o carro A está; o painel diz a diferença de tempo nesse ponto e quantos metros o B está à frente ou atrás.

**Lado a lado:** a volta A à esquerda e a B à direita, cada uma com as cortinas dela, vistas pela mesma câmera: girar ou aproximar mexe nas duas juntas.

**Como o app acha uma batida** (`src/telemetry3d/hits.ts`, com testes): o Data Out não diz quando o carro bate, então a batida sai da velocidade. Nas 444 voltas do dono de 2026-11-27 a 2026-12-03, as freadas chegaram a 2,5 a 3 g, e as batidas perderam 14 a 58 km/h a 6 a 26 g. A regra:
- **é batida** a velocidade caindo 6 g ou mais de um pacote para o outro, ou 5 g ou mais em um décimo de segundo, **e** custando pelo menos 8 km/h;
- **nas voltas gravadas desde 2026-12-03,** que têm as acelerações, também um tranco de 5 g ou mais (de lado ou de frente) que custa pelo menos 3 km/h, como uma raspada no muro. Ainda não foi visto numa volta de verdade;
- **uma batida só:** o que acontece a menos de 1 s do anterior conta como a mesma batida, no ponto do maior tranco.

Pela regra, 94 das 444 voltas têm pelo menos uma batida. Freio forte, zebra e lombada não contam. Um toque leve que quase não custa velocidade também não.

**Como as voltas entram:** só enquanto você grava (pedido do dono em 2026-11-28, para não juntar lixo).
- **Gravar voltas:** o botão na página Voltas, ou o atalho, que funciona com o jogo na frente (Ctrl+Alt+R por padrão; clique no campo "Atalho" e aperte outras teclas, ou Backspace para nenhum). Ao usar o atalho, um aviso aparece por 2,5 s sobre o jogo: "Gravando voltas" ou "Gravação parada".
- **Toda volta ou corrida que você terminar gravando** fica guardada até você apagar. Parado, nada novo é guardado, mas o delta continua: as melhores voltas, que ele usa, são guardadas sempre.
- **Gravar começa desligado** a cada vez que o app abre.

**A página Voltas** (2026-11-30, pedido do dono, que só via as 15 últimas):
- **Todas as voltas:** agrupadas por pista, com os mesmos nomes da análise 3D. A lista tem rolagem própria e só desenha as linhas que aparecem, então aguenta centenas de voltas. No alto, quantas são e quanto espaço ocupam (cerca de 180 KB por volta).
- **Filtros:** pista, carro e só as favoritas.
- **Em cada volta:** a estrela marca como favorita, o círculo escolhe a volta como fantasma da pista (veja "Fantasmas escolhidos por pista"), "Abrir" mostra na análise 3D, a seta exporta a volta num arquivo para outro jogador (abaixo), "Enviar" (só na versão Colaborador) e a lixeira apaga, depois de perguntar. "Melhor" marca a volta mais rápida de cada carro e classe naquela pista.
- **Limpar voltas:** você escolhe o que fica (as favoritas e a melhor volta de cada carro em cada pista; um carro usado em mais de uma classe guarda a melhor de cada uma). A janela diz quantas voltas ficam, quantas serão apagadas e quanto espaço cada grupo ocupa. Não dá para desfazer. Com nada marcado, ela avisa em vermelho que tudo será apagado. As voltas escolhidas como fantasma ficam sempre.
- **O app nunca apaga voltas sozinho.** Até a 0.1.0-beta.1, ele guardava só as 200 mais recentes e apagava as outras sem avisar. Uma versão antiga, se gravar uma volta, ainda faz isso, até com as favoritas.
- **Favoritas:** ficam em `laps/favorites.json`, junto das voltas. Se o arquivo não puder ser lido, o app não grava por cima dele, e "Limpar voltas" não apaga nada.

**Na análise 3D:** cada volta (A e B) tem ao lado os mesmos botões: estrela, exportar, "Enviar" (só na Colaborador) e apagar. As perguntas são as da página Voltas, e as duas janelas se atualizam juntas. Ao apagar a volta A, a análise passa para a mais recente da mesma pista. Na lista, "★" é favorita, "melhor" vem escrito, e uma volta já enviada diz isso.

**Voltas de outros jogadores** (2026-12-04, pedido do dono: *"exportar um 'fantasma' que essencialmente é a telemetria da sua volta pra outro jogador poder carregar lá no app dele e depois usar como referência de delta"*):
- **Exportar:** a seta ao lado de uma volta sua, na página Voltas ou na análise 3D, salva um arquivo `.fplap` onde você escolher. Ele leva a volta como o app grava e, se você quiser, o nome que você escreveu em "Seu nome nas voltas que você exportar" (até 40 letras). Nada mais sobre você vai no arquivo.
- **Importar:** "Importar volta…" no cartão "Voltas de outros jogadores" da página Voltas, ou no alto da escolha da volta A na análise 3D. A volta abre na análise como volta B, se for da mesma pista da A; se não, como volta A.
- **Conferida como dado de fora:** o app só aceita arquivos de até 40 MB, com os campos que ele conhece, números de verdade, linhas do tamanho das colunas, e distância e tempo que nunca voltam. Se algo falha, ele diz o motivo e não guarda nada. A mesma volta duas vezes não entra.
- **Separadas das suas:** ficam na pasta `imported/`, numa lista própria no fim da página Voltas, com "de" e o nome de quem dirigiu (ou "Sem nome"). Nunca contam como o seu melhor, não têm "Enviar", e "Limpar voltas" não mexe nelas. Dá para abrir, apagar e usar como fantasma da pista (o círculo).
- **Onde servem:** na análise 3D, ao lado das suas voltas da mesma pista; na barra de delta e no radar, como a referência "Volta importada" (acima).
- **O app não envia nada:** você manda o arquivo como quiser (Discord, e-mail, pendrive).

**Escolher as voltas:**
- **Volta A:** a caixa mostra as pistas, a corrida por último no topo, e as voltas de cada uma (data, tempo, carro e classe; "melhor" na mais rápida). Cada pista tem o nome do circuito, ou "Circuito 2 · 1,1 km" quando o app não sabe qual é.
- **Nome do circuito:** o app reconhece a pista pelo formato do traçado ([ADR-0021](../docs/adr/0021-pistas-pela-telemetria.md)), comparando com as 90 rotas do jogo que leva dentro dele, sem internet.
  - **"custom":** uma pista que não bate com nenhuma rota leva essa marca (uma rota do EventLab, por exemplo).
  - **Dar nome:** o lápis ao lado do nome de uma pista deixa você escrever o nome que quiser. Ele vale para todas as voltas dessa pista, aqui e na página Voltas, e fica nos ajustes. Em branco, volta ao nome automático.
- **Pistas sem nome:** são numeradas na ordem em que você correu nelas, e reconhecidas pelo ponto de largada. Apagar voltas pode mudar os números, porque eles seguem as voltas que restam.
- **Volta B:** a caixa oferece só voltas da mesma pista da A, ou "nenhuma". Ao trocar a A de pista, a B passa para a melhor volta do mesmo carro nessa pista, ou de outro carro, se não houver.

**O que se vê:**
- **Traçado:** a pista desenhada é o traçado da própria volta A, que fica salvo no arquivo dela. Por isso qualquer volta antiga abre a pista em que foi feita.
- **Câmera:** ao trocar de pista, a câmera vai até ela. Na mesma pista, fica onde você deixou.
- **Altura da cortina:** acompanha o tamanho da pista no mapa, 3% do lado maior, entre 3 e 60 m, para a cortina não ficar enorme numa pista curta.

**WebView2:** a janela usa o WebView2, que já vem no Windows 11. Se ele faltar, o app oferece a página para instalar.

### Controle DualSense

A página **Controle** faz o app sentir a pista nos gatilhos adaptativos e nas mãos, num DualSense (ou DualSense Edge), sem o DSX nem o Race Element ([ADR-0026](../docs/adr/0026-gatilhos-e-vibracao-do-dualsense.md)). No alto fica o status do controle; embaixo, os efeitos ao vivo, que seguem o carro pela telemetria, com um botão de teste para cada um, e o passo a passo para ligar.

#### Efeitos ao vivo

- **Testar ao mudar** (pedido do dono, 2026-12-03): com essa chave ligada, ao soltar um controle de um efeito ligado, o controle toca esse efeito com o valor novo: nos gatilhos, por 3 segundos; no corpo, pela amostra de teste. Começa desligada. As frequências aparecem em hertz, e cada controle tem um "i" que explica o que ele faz.
- **Como ligar:** feche o DSX, deixe o controle no cabo USB, ligue **Efeitos ao vivo** e dirija. O jogo continua recebendo o controle pelo Steam Input. O interruptor começa desligado, e ao abrir o app não escreve nada no controle.
- **L2:**
  - **Peso do freio:** o gatilho endurece do começo ao fim do curso, numa curva. O controle faz a curva sozinho, zona por zona, sem esperar a telemetria.
    - **"Peso no fim do curso":** a força no fundo do curso.
    - **"Curva progressiva":** em 0%, o peso cresce por igual; quanto mais alto, mais leve no começo e mais firme no fim.
    - **Para um freio leve:** o controle tem só 8 níveis de força. Abaixo de uns 50% sobram poucos degraus, e o peso vira um ponto fixo. Para um freio leve e progressivo, use o peso alto e a curva alta.
  - **Vibração quando os pneus começam a escorregar na freada, em reta ou em curva:** faz o que o Race Element faz, medido nos comandos dele.
    - Usa o escorregamento total do pneu, que junta a freada e a curva. Por isso também vibra quando você freia já virando.
    - Começa antes do limite: quando a dianteira ou a traseira passa de 25% dele, para você sentir o carro saindo e não só depois de perder. Só conta com o freio a partir de 3%.
    - A frequência sobe com a soma da dianteira e da traseira: de uma batida lenta (3 Hz) até um zumbido (87 Hz), que chega quando a soma dá 620% do limite. A intensidade fica fixa.
- **R2:**
  - **Peso do acelerador:** um peso leve.
  - **Vibração quando os pneus começam a escorregar no acelerador, patinando ou de lado:** igual à do freio, de 6 a 96 Hz, com o acelerador a partir de 15%.
    - Começa com a traseira passando de 25% do limite. A dianteira só conta a partir de 330%, como no Race Element do dono.
    - A frequência máxima chega quando a soma dá 340%.
    - **Num carro de tração dianteira,** a patinagem da frente quase não vibra com esse padrão. Baixe o "começa quando a dianteira passa de" (sugestão minha).
  - **Aviso de troca de marcha, no ponto ideal:** vibra quando o velocímetro diz para subir a marcha, com o acelerador no fundo. O ponto vem da curva de força que o app aprende de cada carro, um tempo de reação antes. Até aprender, vale o começo da faixa vermelha (90% do giro). Em "Onde sentir": no R2, no corpo do controle ou nos dois. Ele vem antes do tremor de patinagem. Substituiu o zumbido no limitador, a pedido do dono.
- **Corpo do controle** (só pelo cabo):
  - **Zebras e bordas:** vibram do lado em que estão.
  - **Asfalto liso:** não vibra.
  - **Poças d'água.**
  - **Batidas e aterrissagens.**
  - **Opções que começam desligadas:** um toque a cada troca de marcha e o ronco do motor.
- **Ajustes:**
  - cada efeito tem liga/desliga e força;
  - os que vibram têm também a frequência, em Hz: o aviso de troca, as zebras, as poças, as batidas e a troca de marcha. O ronco do motor segue o giro;
  - as duas vibrações de escorregamento têm:
    - intensidade;
    - onde começam, separado para a dianteira e a traseira, em % do limite do pneu;
    - a soma em que chegam à frequência máxima;
    - a frequência no começo e a máxima;
    - o pedal mínimo;
  - há uma força geral da vibração do corpo;
  - **Voltar ao padrão** refaz os efeitos sem mexer no interruptor;
  - tudo fica salvo nas configurações do app.
- **Testar:** um botão por efeito toca o efeito com os ajustes da página, fora da pista. Os dos gatilhos ficam 3 segundos, e as zebras têm um botão para cada lado. O teste das vibrações de escorregamento sobe da frequência do começo até a máxima nesses 3 segundos.
- **Os efeitos de gatilho do próprio jogo:** se o FH6 tiver efeitos de gatilho próprios, desligue-os nas opções de controle do jogo. Com os dois ligados, o jogo e o app brigam pelos gatilhos e um apaga o outro; o HorizonHaptics dá o mesmo aviso. Ainda não sabemos se o FH6 tem essa opção nem o nome dela.
- **Quando os gatilhos ficam livres:**
  - nos menus e nas pausas;
  - depois de 2 segundos sem telemetria;
  - ao desligar a função e ao fechar o app.
- **A vibração do próprio jogo:** a vibração clássica, que o jogo manda pelo Steam, soma com a do app. Se ficar forte demais, baixe-a nas opções do jogo.
- **DSX aberto:** a página avisa. Os dois brigariam pelos gatilhos.
- **O status "Ao vivo"** mostra desligado, esperando o jogo ou dirigindo.

#### Status do controle

- **Nada toca sozinho:** o app só escreve no controle quando você aperta um botão de teste ou "Soltar gatilhos", ou liga os efeitos ao vivo.
- **Gatilhos (L2 e R2):** funcionam pelo cabo e pelo Bluetooth.
- **Vibração do corpo:** só pelo cabo USB. Os dois atuadores tocam como som, nos canais 3 e 4 da placa de som do controle, que precisa estar ligada ("Permitir") e em 4 canais nas configurações de som do Windows. O status e o botão de teste avisam quando ela está desligada ou com poucos canais. Ligá-la não faz o controle tocar som: o app manda silêncio nos canais 1 e 2. Só não a deixe como saída padrão, senão o som do PC vai para o controle.
- **Só os gatilhos:** o app mexe só nos gatilhos. A vibração clássica, a luz e os LEDs continuam com quem já os controla (o Steam Input ou o jogo).
- **Ao fechar:** se o app deixou um efeito nos gatilhos, ele os solta. Se o app travar, tirar o cabo também solta.
- **Escondido:** se o DSX estiver aberto, o HidHide esconde o controle do app, e a página avisa. Feche o DSX; se continuar escondido, desligue o "Device Hiding" no HidHide ou ponha o Forza Paddock na lista de programas liberados.

O app não grava nada do controle no PC; os efeitos ao vivo guardam só as escolhas do jogador, nas configurações.

**Saíram na limpeza da 0.1.1-beta.2** (pedido do dono, 2026-12-03): o laboratório de efeitos de gatilho (com o reenvio a cada segundo, para o teste com o Steam), as amostras de vibração do corpo e a gravação do Race Element. Serviram para medir e comparar, e o que mostraram está no [ADR-0026](../docs/adr/0026-gatilhos-e-vibracao-do-dualsense.md) e abaixo, nas decisões. O código continua no histórico do Git (`git log --all -S DsxRelay`).

### Controle Xbox

A aba **Controle › Xbox** faz o mesmo para os controles do Xbox One e do Xbox Series e o Elite Série 2, pelos quatro motores: o pesado no cabo esquerdo, o leve no cabo direito e um em cada gatilho ([ADR-0028](../docs/adr/0028-vibracao-do-controle-xbox.md), aprovado pelo dono em 2026-12-04).

- **Como chega ao controle:** pelo Windows.Gaming.Input, que já vem no Windows. No teste do dono (Elite 2 no cabo USB, 2026-12-04), os quatro motores vibraram com o FH6 na frente e o app atrás. Pelo adaptador sem fio, pelo Bluetooth e com o Steam Input ainda não foi testado.
- **Desligue a vibração do FH6** (Vibration: Off). Um comando acerta os quatro motores de uma vez, e vale o último que escreveu: com a vibração do jogo ligada, o jogo e o app brigam e um apaga o outro.
- **Ainda em teste (0.1.1-beta.3):** nas duas primeiras voltas do dono, os efeitos ao vivo não chegaram ao controle com o jogo na frente, embora o Windows aceitasse cada envio. A aba avisa o jogador e diz para ligar de novo a vibração do jogo se nada vibrar. O próximo passo é comparar o Windows.Gaming.Input e o XInput dirigindo.
- **Nada toca sozinho:** ao abrir, o app só lê a lista de controles. Ele escreve quando você aperta um botão de teste ou "Parar a vibração", ou liga os efeitos ao vivo (que começam desligados).
- **Teste dos motores:** um botão para cada motor (gatilho esquerdo, gatilho direito, cabo esquerdo, cabo direito) e um para os quatro, a 80% por pouco mais de um segundo.
- **Efeitos ao vivo,** com as mesmas regras do DualSense (`LiveXbox`, no Core):
  - **gatilho esquerdo:** pulso quando os pneus escorregam na freada (travada, ABS), com o mesmo começo do DualSense (25% do limite, freio a partir de 3%). Opção desligada: uma vibração leve que cresce com o freio, no lugar do peso, que o gatilho do Xbox não faz;
  - **gatilho direito:** pulso quando os pneus escorregam no acelerador (o começo do DualSense: traseira a 25%, dianteira a 330%, acelerador a partir de 15%) e o **aviso de troca no ponto ideal**, que vem antes e fica 0,2 s, para o motor ter tempo de girar;
  - **cabos:** zebras e bordas do lado delas, batendo no ritmo da velocidade (de 4 pulsos por segundo até ficar ligado direto); batidas e aterrissagens nos dois cabos, mais fortes do lado da batida, sumindo em 0,22 s; o ronco do motor no cabo direito, como opção desligada.
- **Ritmo no lugar da frequência:** o motor do Xbox só vibra, numa força. Onde o DualSense tem frequência, aqui há pulsos por segundo; a 15 (o máximo) o motor fica ligado direto, porque os pacotes chegam 60 vezes por segundo. Nos escorregamentos, o ritmo sobe com o escorregamento, de 5 ou 6 pulsos por segundo até direto.
- **Ajustes:** força geral, e em cada efeito liga/desliga, força e, onde há, ritmo, onde começa, onde chega ao máximo e o pedal mínimo. **Voltar ao padrão** refaz os efeitos sem mexer no interruptor. Tudo fica nas configurações do app.
- **Quando escreve:** enquanto algum motor deve vibrar, a cada pacote da telemetria (cerca de 60 vezes por segundo) e a cada passo de um teste, mesmo sem mudança. Parado, escreve uma vez só, o zero. Na primeira volta do dono (2026-12-04), os testes mexeram os motores e os efeitos ao vivo não. Naquela versão, o app escrevia só quando a força mudava e de novo a cada 1 s; a suspeita era que outra escrita (a do jogo) apagava a do app. **Na segunda volta**, já com o reenvio, o registro mostrou o app pedindo e mandando vibração centenas de vezes, sem nenhum erro, com o FH6 na frente, e o controle continuou parado. O Windows aceita a escrita, mas ela não chega aos motores enquanto o jogo está na frente e você dirige. O próximo teste está no ADR-0028. Os quatro motores param nos menus e nas pausas, depois de 2 s sem telemetria, ao desligar a função e ao fechar o app.
- **Registro (Abrir registro):** com os efeitos ao vivo ligados, o app grava uma linha por segundo em `%AppData%\ForzaPaddock\diagnostics\xbox-<data>.txt`. Cada linha traz os pacotes (com carro), se o jogo estava na frente, o máximo de freio, acelerador, zebra e escorregamento, os avisos de troca, quantas vezes o app pediu vibração, quantas escritas deram certo ou falharam, e a força máxima pedida a cada motor. Também anota os controles achados, o liga e desliga, os testes e os erros. Um arquivo por vez que o app abre, só depois de ligar os efeitos ou tocar um teste; ficam os 10 mais novos, só neste PC (`Pad/XboxLog.cs`).
- **Com mais de um controle Xbox ligado,** todos recebem.
- **O DualSense e o Xbox** funcionam ao mesmo tempo, cada um na sua aba.

### Linhas entre as opções

Em todas as páginas, uma linha fina separa uma opção da outra, e também as voltas, as listas e os links do OBS (2026-11-30, pedido do dono, que em tela cheia não conseguia seguir uma opção do nome, à esquerda, até o valor, à direita). Na lista de voltas, a linha sob o mouse também fica mais clara. No código, o `Stack` desenha a linha entre duas peças com `IRuled` (chave, controle deslizante, lista, cor e caixa de marcar). Uma `Row` ou um `Stack` entra quando tem `Ruled = true`.

### Idioma

Em **Ajustes → Idioma do app**: Automático (o idioma do Windows), Português ou English. O app reinicia para trocar e volta com as caixas ligadas, se estavam. O idioma do jogo não importa aqui.

### Aviso de versão nova

- **Como sabe:** ao abrir, e a cada 6 horas com o app aberto, ele baixa do site o `/data/app.json`, que traz a versão da release mais nova. Sai só o pedido, como nas novidades das listas; a última resposta fica em `%LOCALAPPDATA%\ForzaPaddock\app.json`.
- **Como avisa:** quando a versão do site é mais nova que a do app, aparece um cartão no alto do Início, com o botão "Baixar a versão nova", e a versão nova aparece no rodapé. Na versão pública, o botão abre a página de download; na Colaborador, baixa direto o `ForzaPaddockColaborador.exe` da release mais nova.
- **Não atualiza sozinho** (sugestão minha, 2026-12-03; o aviso foi pedido pelo dono): o jogador baixa o arquivo, fecha o app e abre o novo. Presets, voltas, ajustes e o código de convite ficam na pasta de dados, então continuam. Um app que troca o próprio `.exe` costuma ser barrado pelo antivírus e pelo Windows.
- **Desde a 0.1.1-beta.2:** quem ainda está na 0.1.0-beta.1 não recebe o aviso e precisa ser avisado por fora.
- **Quando muda:** o `/data/app.json` sai com o site, com a versão de `app/Directory.Build.props`. Ele muda no deploy que vem do merge na `main`, alguns minutos antes de a release ficar pronta ([RUNBOOK §3e3](../docs/RUNBOOK.md)). As versões seguem a ordem do SemVer: 0.1.1-beta.2, 0.1.1-beta.10, 0.1.1.

### Versão Colaborador

É o mesmo app, num `.exe` à parte (`ForzaPaddockColaborador.exe`), para quem o dono do site convidou a mandar voltas ([ADR-0021](../docs/adr/0021-pistas-pela-telemetria.md), etapa 5). O alto da janela diz "Colaborador".

1. **O código:** no alto da página **Voltas**, cole o código de convite que você recebeu e aperte "Confirmar código". O app confere o código no site e mostra de quem ele é.
2. **Gravar:** como sempre, com "Gravar voltas" ou o atalho.
3. **Enviar:** na página Voltas e na análise 3D, cada volta tem "Enviar". Enquanto ela vai, o app mostra "Enviando…" e não deixa enviar a mesma volta de novo. Antes de enviar, você escolhe:
   - **Minha volta:** o seu traçado, do seu jeito;
   - **Benchmark: a linha do jogo:** o carro exatamente em cima da linha de traçado que o jogo sugere, de preferência com o jogo dirigindo sozinho. É a referência com que as outras linhas são comparadas.

   E pode escrever uma observação: o carro, a condição da pista, o que tentou.
4. **Depois:** a volta fica marcada como "Enviada". O dono do site revisa antes de usar, e nada vai ao ar sozinho.

**O que vai:** só a volta escolhida (posições, velocidade, pedais, volante, giro e marcha, com o número do carro, a classe e o PI), o tipo, a observação e o código. Nada da tela, do save ou do seu PC. A versão pública não tem nada disso: ela nem inclui o código de envio.

### O que fica no seu PC

Tudo fica em `%APPDATA%\ForzaPaddock`. A versão pública não envia nada; a versão Colaborador só envia as voltas que você mandar, uma a uma.

| Arquivo ou pasta | O que guarda |
|---|---|
| `settings.json` | Porta, repasse e opções |
| `presets/` | Um arquivo por preset |
| `references/` | Suas melhores voltas, que o delta usa |
| `laps/` | Todas as voltas e corridas gravadas, com todos os canais, para a análise 3D (cerca de 180 KB cada), até você apagar. As favoritas ficam em `laps/favorites.json` |
| `imported/` | As voltas de outros jogadores que você importou, e em `imported/drivers.json` o nome que cada um pôs na sua volta |
| `car-ordinals.json` | Os números dos carros no jogo que o app já aprendeu |
| `notes.json` | Suas notas sobre os carros e os tunes |
| `speedometers/` | Seus designs de velocímetro, um arquivo por design. Os estilos prontos vêm dentro do app |
| `engines.json` | A curva de potência e torque e as relações das marchas de cada carro e tune, aprendidas pelo velocímetro |
| `collab-sent.json` | Só na versão Colaborador: quais voltas você já enviou |
| `diagnostics/` | Só quando você marca "Gravar diagnóstico" (Ajustes → Suporte): os pacotes do jogo como chegam, para estudar o que o jogo manda numa pausa, num rewind ou no mundo aberto. E os registros do controle Xbox (`xbox-<data>.txt`), com os efeitos ao vivo ligados (veja "Controle Xbox") |

Em `%LOCALAPPDATA%\ForzaPaddock` ficam os dados do WebView2, a DLL que o carrega, a última cópia dos dados do site (`browse.json`, `news.json` e `app.json`, a versão mais nova do app) e os nomes de pista que o app já achou para cada volta (`lap-routes.json` e `imported-routes.json`; refeitos sozinhos quando uma versão nova do app conhece outras rotas).

"Abrir com o Windows" grava só na chave `Run` do seu usuário no Registro. Aberto assim, o app começa escondido no ícone perto do relógio.

**Minimizar e fechar** (pedido do dono, 2026-12-04): minimizar deixa o app na barra de tarefas, como qualquer janela, e o X fecha o app. Quem quiser o app rodando escondido liga "O X manda para a bandeja" (Ajustes › Geral). Com essa opção, o X esconde a janela no ícone perto do relógio. Para fechar de verdade, clique com o botão direito no ícone e escolha **Sair**. Trocar de idioma e desligar o Windows sempre fecham o app.

## Para quem programa

O que precisa:
- o [.NET SDK](https://dotnet.microsoft.com/download) 10;
- o Node.js e o pnpm do site, porque o build roda `pnpm app:viewer`, que gera o script da análise 3D a partir de `src/telemetry3d/`.
- **Formatos das rotas:** `Data/routes.json` vem de `pnpm app:routes` e fica no Git. Rode de novo quando `data/manual/routes.yaml`, as linhas de `data/manual/route-lines/` ou os traçados de `data/tracks/` mudarem.
- **Pista nova que o app chama de "custom"** (como o Edo Circuit em 2026-12-04): acrescente a rota em `data/manual/routes.yaml`, gere a linha com uma volta do dono (`pnpm telemetry:lap-line -- <arquivo da volta> <rota>`), rode `pnpm app:routes` e confira com `--routes-check` numa cópia das voltas.

O jogador não precisa instalar nada: o app roda no .NET Framework 4.8, que vem no Windows 10 e 11.

| Comando (na pasta `app/`) | O que faz |
|---|---|
| `dotnet test tests/ForzaPaddock.Core.Tests` | Testes da parte central (sem rede, com telemetria inventada) |
| `dotnet build src/ForzaPaddock.App -c Release` | Gera `src/ForzaPaddock.App/bin/Release/net48/ForzaPaddock.exe`. As DLLs do WebView2 aparecem ao lado, mas o `.exe` sozinho basta, porque elas também vão dentro dele |
| `dotnet build src/ForzaPaddock.App -c Release -p:Edition=Collaborator` | Gera a versão Colaborador, `ForzaPaddockColaborador.exe`, com a pasta `Collab/` (código de convite e envio). Sem essa opção, `Collab/` fica de fora |
| `ForzaPaddockColaborador.exe --collab-api <url>` | Abre a versão Colaborador apontada para outro recebimento, como o de teste do site (`pnpm collab:local`, `http://127.0.0.1:8787`) |
| `ForzaPaddockColaborador.exe --collab-api <url> --collab-selftest <código> <arquivo>` | Sem janela: confere o código, confere que um código errado é recusado e envia a volta gravada mais recente como benchmark. Escreve o resultado no arquivo. Recusa-se a enviar para o site de verdade |
| `ForzaPaddock.exe --preview <pasta> [pasta de voltas]` | Desenha no idioma escolhido em Ajustes (ou em outro, com `--lang pt` ou `--lang en` no fim), com as suas voltas ou as de outra pasta (use uma cópia; só lê). Desenha a janela "Limpar voltas" (`laps-clean.png`) e, na versão Colaborador, a de envio (`collab-send.png`). Com uma cópia das voltas, a lista e a análise mostram os nomes das pistas, e uma pasta `<pasta de voltas>-imported` ao lado entra como as voltas de outros jogadores. Com um `news.json` (o `/data/news.json` do site) na pasta, o Início mostra as novidades, e as listas longas são abertas como num clique em "Mostrar mais" (`main-home-open-end.png`, com as alturas em `news-open.txt`). Desenha em PNG as caixas e cada página da janela, no tamanho normal (`main-<página>.png`), no menor (`narrow-…`) e em tela larga (`wide-…`), com o meio e o fim das páginas longas (e uma imagem por tela nas muito longas, `main-<página>-p1.png`…), com uma corrida inventada, todos os estilos de velocímetro (`speedo-accelerating.png`, `speedo-braking.png`, e com a rotação em número desligada e ligada em `speedo-rpm-number.png`, junto com o painel digital em cada mistura de rotação, potência e turbo), a barra de delta em oito visuais e momentos (`deltabar-looks.png`), o minimapa com um e com três fantasmas, e seguindo o carro a 150 m (`minimap-ghosts.png`; nas páginas, duas voltas da pista mais recente aparecem escolhidas como fantasma, só na foto), a curva de um motor inventado (`engine-curve.png`), a caixa de próximas corridas nos três formatos e em quatro momentos (`races-models.png`) e o servidor do OBS de ponta a ponta (`obs-check.txt`, `obs-frame.png`), para revisar o visual sem o jogo |
| `ForzaPaddock.exe --ocr <pasta> <imagem>…` | Lê prints do jogo como o app lê a tela (moldura, OCR, regras das telas e dados do site) e grava em `<pasta>` o que entendeu e a caixa de tunes que mostraria. Nas telas de campeonato, a linha `races:` do relatório diz o que foi lido (inscrição ou antes da largada, a fração, a classe e as rotas), e `<imagem>-races.png` mostra a caixa de próximas corridas sobre o print. Com `FP_OCR_LINES=1`, o relatório traz também todas as linhas do OCR |
| `ForzaPaddock.exe --perf-bench <pasta>` | Mede quanto cada caixa do seu preset custa por quadro no tamanho da sua tela, com a corrida inventada: desenhar, pôr na janela (fora de todas as telas, nada aparece) e fazer o PNG do OBS, e quantos milissegundos por segundo isso dá dirigindo. Confere também, pixel por pixel, que as partes guardadas da barra de delta e do radar não mudam a imagem. Lê suas configurações, o preset e os velocímetros; não grava nada seu. Escreve `perf-bench.txt` |
| `ForzaPaddock.exe --send-demo <porta>` | Manda três voltas inventadas para a porta, como o Data Out do jogo, para testar a recepção e o repasse |
| `ForzaPaddock.exe --routes-check <pasta de voltas> <relatório>` | Dá nome a cada volta da pasta pelo formato, como a lista e a análise 3D, e escreve no relatório a rota mais perto de cada uma, a nota e se ela passou do limite ("custom"). Só lê as voltas; use uma cópia mesmo assim |
| `ForzaPaddock.exe --preview-3d <pasta> [pasta de voltas]` | Abre a análise 3D e salva imagens em `<pasta>`: os canais, o lado a lado, o deslize, o equilíbrio e os pneus dianteiros com os limites (`analysis-limits.png`), a primeira batida da volta A, se houver, aberta pela marca da linha do tempo (`analysis-hit.png`), a caixa de canais 2D, a telemetria 2D, a caixa de escolher voltas e, se houver outra pista, a troca da volta A de pista. Com uma pasta `<pasta de voltas>-imported` ao lado, a vista fica como no app, com as voltas de outros jogadores: a escolha da volta B com elas (`analysis-picker-imported.png`) e uma delas como volta B (`analysis-imported-b.png`). Sem a pasta de voltas, grava três voltas inventadas em `<pasta>\laps`; com ela, só lê as voltas que estão lá (use uma cópia) |

A CI (`.github/workflows/app.yml`) roda os testes e gera os dois `.exe` (público e Colaborador) como artefato a cada mudança em `app/`. Uma marca `app-v<versão>` publica também a release do GitHub com os dois. A versão fica em `Directory.Build.props` (`VersionPrefix` e `VersionSuffix`), e a página do site a mostra.

### Imagens da página do app

As imagens da página `/app/` do site (`public/app/shots/<idioma>/<nome>.webp`) são recortes das imagens do `--preview` e do `--preview-3d`, uma vez com `--lang pt` e outra com `--lang en`. Em 2026-12-05, a pasta de voltas foi uma cópia só com voltas de carros que o app sabe nomear, com uma pasta `-imported` vazia ao lado, para a lista e a análise mostrarem a pista e o carro. Ao trocar uma imagem, atualize o tamanho dela em `src/lib/app-shots.ts`.

| Imagem | De onde vem |
|---|---|
| `share`, `pad`, `home` | `main-laps.png`, `main-pad.png` e `main-home.png` |
| `obs` | `obs-frame.png` |

Os vídeos (`public/app/clips/<nome>.mp4`, com a imagem de capa `<nome>.webp`) são trechos de gravações do jogo feitas pelo dono em 2026-12-05, com o app ligado ([ADR-0010](../docs/adr/0010-politica-de-fontes.md), atualização de 2026-12-05), e, no caso da `analysis`, de uma gravação da própria janela do app feita por ele em 2026-12-07. Servem aos dois idiomas, porque o jogo e o app estavam em inglês. Os vídeos do app levam o selo "No app", como as imagens (`APP_CLIPS_IN_APP` em `src/lib/app-shots.ts`).
- **Gravações:** 3440 × 1440 a 60 quadros, com o jogo em 16:9 no meio (recorte `crop=2560:1440:440:0`). O contador "GPU:%" do canto, de outro programa, sai com `delogo=x=2390:y=1:w=168:h=38`.
- **Edição (ffmpeg):** `zoompan` com aproximação suave (smoothstep), cortes com `concat`, e saída em 1280 × 720, 30 quadros, H.264 com qualidade por cena (CRF 21) e teto de 3,5 Mbit/s, sem som e com `+faststart`. Até 2026-12-06 era uma taxa fixa de 1,5 Mbit/s, e o jogo em movimento saía borrado e quadriculado (o dono achou "um pouco pixelizada"). As gravações intermediárias, sem perda visível (CRF 12, 60 quadros), ficam guardadas para refazer só essa etapa. A capa é um quadro do próprio vídeo.
- **Loop sem emenda** (pedido do dono, 2026-12-06): os vídeos tocam em loop infinito na página. Cada um começa e termina no mesmo enquadramento, parado por pelo menos 0,6 s, e o último meio segundo se funde (`xfade`) com o primeiro, que então sai do começo. Assim a volta do fim para o início não pula.
- **Gamertags:** nenhum pode aparecer, nem de outros jogadores nem do dono. Nos trechos online, o enquadramento fica só nas caixas do app.

| Vídeo | Gravação | Trechos (s) e enquadramento |
|---|---|---|
| `hero` | `18-04-43` (voltas sozinho, Murciélago) | 1157,5–1161; 427–430; 1203–1206; tela inteira com leve aproximação, começando e terminando um pouco mais perto do velocímetro |
| `delta` | `18-04-43` | 426–432,5, aproxima na barra; 483–487, afasta |
| `ghost` | `18-04-43` | 425–436, aproxima no minimapa e volta |
| `speedo` | `18-04-43` | 1194,5–1200,5 e 1213–1216,5, no painel digital, abrindo e fechando na tela inteira |
| `inputs` | `18-04-43` | 1208,6–1217, da caixa dos pedais para o aviso de escorregamento, e de volta à tela inteira |
| `tunes` | `18-47-03` (corridas online) | 46,6–55,6, só a caixa de tunes, na escolha de carro, aproximando e voltando; capa em 1,7 s |
| `races` | `18-47-03` | 32,5–38, inscrição; 457,8–461,6, fim da corrida, só a caixa e depois a tela preta do fim (sem nomes até cerca de 462,3) |
| `custom` | `18-04-43` | 885,5–895,5, a caixa de próximas corridas arrastada no modo de edição |
| `analysis` | `Recording 2026-12-07 112314.mp4` (a janela do app, 1726 × 1114 a 30 quadros, recorte `crop=1653:930:70:75`, sem a barra lateral e o título) | 12,3–18,3, a câmera desce da pista inteira até uma freada (pedais), aproximando na vista 3D; 57–60,5, lado a lado numa curva fechada (yaw rate), o app inteiro; 145,5–150,5, o deslize numa curva, voltando ao app inteiro; capa no lado a lado |

### Estrutura

```text
app/
├─ Directory.Build.props          # opções comuns (C# atual, nullable, avisos como erro)
├─ src/ForzaPaddock.Core/         # lógica pura, sem Windows (net48 + net10.0)
│  ├─ Telemetry/Packet.cs         # leitura do pacote de 324 bytes do Data Out
│  ├─ Telemetry/LapTracker.cs     # delta por distância, referências por carro e rota, melhor da sessão, volta anterior e qualquer carro, os setores da volta, e o que a referência fez em cada ponto (as marcas do fantasma)
│  ├─ Telemetry/ReferenceFill.cs  # completa as melhores voltas de antes de 2026-12-04 com a gravação da mesma volta em LABS › Voltas
│  ├─ Telemetry/Sectors.cs        # os três setores (ADR-0029): as cores, com o que comparar, os melhores da sessão e o possível melhor
│  ├─ Telemetry/Slip.cs           # patinar, travar, sair de frente ou de traseira, e quando isso vale o aviso
│  ├─ Telemetry/InputTrace.cs     # últimos segundos de pedais e volante
│  ├─ Telemetry/TelemetrySession.cs # junta tudo num Frame; BoxRules diz quando cada caixa aparece
│  ├─ Telemetry/RecordedLap.cs    # volta gravada com todos os canais (formato lido por src/telemetry3d/lap.ts)
│  ├─ Telemetry/LapStore.cs       # os arquivos das voltas e as favoritas; nunca apaga sozinho
│  ├─ Telemetry/SharedLap.cs      # o arquivo .fplap de uma volta exportada, a conferência ao importar e a pasta das importadas
│  ├─ Telemetry/LapLibrary.cs     # voltas por pista, a melhor de cada carro e o que uma limpeza apaga (regras iguais às de lap.ts)
│  ├─ Telemetry/RouteMatcher.cs   # o nome da pista pelo formato (ADR-0021), "custom" e os nomes dados pelo jogador
│  ├─ Look/AppLook.cs             # a aparência da janela que o jogador escolhe (cor de destaque, cantos, sombra, brilho, vidro, letra)
│  ├─ TextFile.cs                 # grava por um arquivo temporário, para nunca deixar meio arquivo
│  ├─ AppVersion.cs               # compara versões do app (0.1.1-beta.2 < 0.1.1-beta.10 < 0.1.1) para o aviso de versão nova
│  ├─ Telemetry/SyntheticDrive.cs # corrida inventada (teste sem o jogo e testes)
│  ├─ Screens/ScreenReading.cs    # regras das telas (linhas do OCR → carro e tune) e a moldura do cartão marcado
│  ├─ Screens/ScreenContext.cs    # a tela lida, com o carro e os tunes do site
│  ├─ Screens/ScreenHold.cs       # se a tela mudou (sem ler) e o que as caixas mantêm entre uma leitura e outra
│  ├─ Catalog/TuneCatalog.cs      # carros e tunes do /data/browse.json: achar o carro, ordenar, julgar o tune, nome da planilha
│  ├─ Catalog/NewsFeed.cs         # as novidades das listas de referência do /data/news.json (o Início)
│  ├─ Garage/Garage.cs            # tunes do save (cabeçalho), tune provável, números dos carros, notas e o que a caixa do carro diz
│  ├─ Speedo/SpeedoDesign.cs      # o design do velocímetro (todas as opções), os estilos prontos e os temas de cores
│  ├─ Speedo/SpeedoReading.cs     # do pacote ao velocímetro: luzes TC, ABS e STAB, setas e luzes de troca, unidades, demonstração
│  ├─ Speedo/EngineCurve.cs       # a curva do motor e as relações das marchas aprendidas, o ponto de troca, a faixa ideal e a redução
│  ├─ Delta/DeltaBar.cs           # a barra de delta: os modelos, todas as opções, as cores prontas, o que ela mostra, a volta estimada e a demonstração
│  ├─ Delta/GhostRadar.cs         # o radar do fantasma: as opções dos dois modelos, onde a referência estava neste tempo de volta, e a demonstração
│  ├─ Delta/Minimap.cs            # o minimapa: o desenho da pista, o seu carro e os fantasmas, os setores e os tempos, e a volta inventada
│  ├─ Delta/GhostChoice.cs        # os fantasmas escolhidos por pista (até três), quais aparecem agora e os roxos mais claros
│  ├─ Pad/TriggerEffect.cs        # os 11 bytes de cada efeito de gatilho do DualSense (formatos de Nielk1, MIT)
│  ├─ Pad/DualSenseReport.cs      # o relatório que muda só os gatilhos, por USB e Bluetooth (com o CRC-32)
│  ├─ Pad/TriggerSamples.cs       # efeitos de gatilho prontos (freio, parede, ABS, patinagem, peso) a partir da força de 0 a 1, e a curva do freio
│  ├─ Pad/Haptics.cs              # a vibração do corpo: os sons, feitos aqui, e a mistura nos canais 3 e 4
│  ├─ Pad/LiveFeel.cs             # os efeitos ao vivo: as escolhas do jogador, os gatilhos e a vibração a partir de cada pacote
│  ├─ Pad/XboxFeel.cs             # o controle Xbox: as escolhas do jogador e os quatro motores a partir de cada pacote, com as regras do DualSense
│  ├─ Races/RouteNames.cs         # o nome lido comparado com as 91 rotas (inteiro, com erros do OCR, só as palavras próprias) e quais rotas dá para desenhar
│  ├─ Races/RaceScreen.cs         # a inscrição e a tela antes da largada pelas linhas do OCR, sem as palavras do jogo: frações, km, voltas, nomes e posições
│  ├─ Races/ClassBadge.cs         # a classe da inscrição pela cor do quadradinho
│  ├─ Races/Championship.cs       # o campeonato: o estado de cada corrida, a chegada pela distância e quando ele acaba
│  ├─ Races/CarPick.cs            # o carro sugerido: o melhor de cada carro em cada rota, somado, com e sem os meta
│  ├─ Races/RacesBoard.cs         # o que a caixa de próximas corridas desenha num momento
│  ├─ Presets/PictureFit.cs       # quando a imagem de uma caixa na tela serve também para o OBS (tamanho e proporção)
│  ├─ Presets/BoxOptions.cs       # o que as caixas mostram: os modelos de pedais e pneus e os avisos de escorregamento
│  └─ Presets/Preset.cs           # presets e JSON
├─ src/ForzaPaddock.App/          # o app Windows (WinForms, net48), com o Core compilado dentro
│  ├─ TelemetryHub.cs             # recebe o UDP só em 127.0.0.1, repassa, alimenta a sessão
│  ├─ Overlay/OverlayWindow.cs    # janela transparente por cima do jogo; cliques passam para o jogo, menos numa área clicável (o botão da caixa de corridas)
│  ├─ Overlay/OverlayManager.cs   # mostra e esconde as caixas pela situação; modo de edição
│  ├─ Overlay/BoxPainter.cs       # desenho de cada caixa, no visual do site
│  ├─ Overlay/BoxPainter.Models.cs # os modelos de pedais e pneus e a caixa de escorregamento
│  ├─ Overlay/BoxPainter.Radar.cs # o radar do fantasma (modelo De perto)
│  ├─ Overlay/BoxPainter.Minimap.cs # o minimapa: a pista inteira ou seguindo o carro, os setores, os pontos, os tempos e o possível melhor
│  ├─ Overlay/BoxPainter.Races.cs # a caixa de próximas corridas nos três formatos, o desenho de cada rota e o carro sugerido com o botão
│  ├─ Overlay/BoxBackground.cs    # a caixa de fundo: caixa, sombra suave ou nada, com opacidade, borda e cantos
│  ├─ Pad/DualSenseHid.cs         # acha o DualSense (HID, SetupAPI) e escreve os relatórios dos gatilhos; avisa se o HidHide o esconde
│  ├─ Pad/PadSpeaker.cs           # toca a vibração do corpo na placa de som do controle (WASAPI, modo compartilhado), só enquanto algo toca
│  ├─ Pad/PadLab.cs               # o controle: procurar, testar um efeito, soltar; e os efeitos ao vivo, em que cada pacote vira gatilho e vibração
│  ├─ Pad/XboxLab.cs              # o controle Xbox pelo Windows.Gaming.Input: a lista, o teste de cada motor e de cada efeito, e os efeitos ao vivo
│  ├─ Pad/XboxLog.cs              # o registro dos efeitos ao vivo do Xbox: uma linha por segundo com o que o app leu e mandou
│  ├─ PerfBench.cs                # --perf-bench: quanto cada caixa custa por quadro na sua tela
│  ├─ Obs/ObsServer.cs            # as caixas para o OBS: um servidor local que manda cada caixa em PNG quando ela muda
│  ├─ Obs/FastPng.cs              # PNG rápido (sem filtro, deflate no nível mais rápido) para as imagens do OBS
│  ├─ Obs/ObsPages.cs             # as páginas que o OBS abre (todas as caixas, ou uma) e a lista de links
│  ├─ Hotkey.cs                   # o atalho de gravar voltas, registrado no Windows
│  ├─ Edition.cs                  # qual app é: o público ou o Colaborador (-p:Edition=Collaborator)
│  ├─ Collab/CollabClient.cs      # só no Colaborador: conferir o código e enviar uma volta ao site (worker/collab.ts)
│  ├─ Collab/CollabUi.cs          # só no Colaborador: o cartão do código na página Voltas e a janela de envio
│  ├─ MainForm.cs, Strings.cs     # janela principal (cabeçalho, páginas, barra de baixo, rodapé), textos em PT-BR e EN e o idioma escolhido
│  ├─ Ui/Theme.cs                 # cores, letras, ícones, cantos e sombra do site, barra de título escura
│  ├─ Ui/Widgets.cs               # peças da janela: cartão, pílula, chave, campo, lista, barra de páginas (que estreita as vagas numa janela estreita)
│  ├─ Ui/NewsList.cs              # a lista de novidades das listas de referência, no Início
│  ├─ Ui/LapList.cs               # a lista de todas as voltas, que desenha só as linhas à vista, com o círculo do fantasma
│  ├─ Ui/LapCleanup.cs            # a janela "Limpar voltas"
│  ├─ Ui/Pages.cs                 # páginas Início, Overlays › Layout, Voltas, Conexão e Ajustes
│  ├─ Ui/Navigation.cs            # a coluna de ícones à esquerda e as abas embaixo
│  ├─ Ui/BoxPage.cs               # as abas de cada overlay (Pedais, Pneus, Derrapagem, Carro, Tunes, Notas, Corridas): mostrar ou não, o exemplo mexendo e as opções
│  ├─ Ui/AppearancePage.cs        # Ajustes › Aparência: a cor de destaque e o visual da janela
│  ├─ Ui/AnalysisPage.cs          # LABS › Análise 3D, dentro da janela
│  ├─ Ui/HelpTip.cs               # o "i" ao lado das opções
│  ├─ Ui/NotesPage.cs             # página Notas
│  ├─ Ui/Dialogs.cs               # perguntas no visual do app (nome do preset, confirmar)
│  ├─ Ui/SpeedoPage.cs            # página Velocímetro: galeria flutuante sobre a prévia ao vivo, e o editor
│  ├─ Ui/EngineChart.cs           # o gráfico da curva do motor: potência, torque, pontos de troca e faixa ideal
│  ├─ Ui/DeltaPage.cs             # página Delta: mostrar ou não, prévia ao vivo e todas as opções da barra
│  ├─ Ui/EditorWidgets.cs         # peças do editor: controle deslizante, caixa de marcar, lista, cor, seção
│  ├─ Ui/BoxStyleRows.cs          # as opções da caixa de fundo (página Overlays e página Delta)
│  ├─ Ui/PadPage.cs               # página Controle › DualSense: o status do controle, os efeitos ao vivo e os botões de teste
│  ├─ Ui/XboxPage.cs              # página Controle › Xbox: o controle, o teste dos quatro motores e os efeitos ao vivo
│  ├─ Ui/HotkeyField.cs           # o campo onde se aperta o atalho
│  ├─ Speedo/SpeedoPainter.cs     # o desenho de todo velocímetro (no jogo, na prévia e na galeria), as marcas roxas do fantasma e a suavização do ponteiro
│  ├─ Speedo/SpeedoStore.cs       # designs (estilos e os seus), o design em uso, unidades e sensibilidade das luzes
│  ├─ Overlay/DeltaBarPainter.cs  # o desenho da barra de delta (no jogo, na prévia e nas imagens) e as cenas da prévia
│  ├─ Overlay/DeltaBarStore.cs    # o visual da barra, guardado nas configurações do app
│  ├─ AnalysisForm.cs             # a análise 3D (WebView2 com a página de src/telemetry3d), na aba LABS; sozinha numa janela só no --preview-3d
│  ├─ Data/routes.json            # os formatos das rotas, gerados por `pnpm app:routes` (vai dentro do .exe)
│  ├─ WebView2Host.cs             # DLLs do WebView2 e script da página carregados de dentro do .exe
│  ├─ Screens/OcrReader.cs        # o OCR do Windows (WinRT, pelo pacote Microsoft.Windows.SDK.Contracts, só referência)
│  ├─ Screens/ScreenWatcher.cs    # olha a tela do jogo nos menus, uma vez por segundo, e lê quando algo muda
│  ├─ Screens/RacesWatch.cs       # as telas de campeonato lidas, os pacotes, e o quadro da caixa de corridas (desenhos, melhores e carro sugerido, em segundo plano)
│  ├─ Screens/SeeThrough.cs       # copia a tela por trás das caixas do app
│  ├─ Screens/CatalogStore.cs     # baixa e guarda os dados do site
│  ├─ Screens/NewsStore.cs        # baixa e guarda as novidades do site (/data/news.json)
│  ├─ Screens/UpdateStore.cs      # pergunta ao site a versão mais nova do app (/data/app.json), para o aviso no Início
│  ├─ Screens/GarageStore.cs      # lê o save (só leitura), aprende os números dos carros, guarda as notas
│  └─ Storage.cs                  # settings, presets, referências e "abrir com o Windows"
└─ tests/ForzaPaddock.Core.Tests/ # xUnit
```

### Decisões de implementação

- **DualSense** ([ADR-0026](../docs/adr/0026-gatilhos-e-vibracao-do-dualsense.md)):
  - **Gatilhos:** o relatório de saída marca como válidos só os bits dos gatilhos (0x04 o direito, 0x08 o esquerdo), então o resto do controle fica com quem já o controla. Por USB é o relatório 0x02; pelo Bluetooth, o 0x31 com número de sequência, a marca 0x10 e o CRC-32 da semente 0xA2 seguida dos bytes 0 a 73. O Windows quer o tamanho de saída do próprio aparelho, e o app completa com zeros. O controle é aberto em modo compartilhado e nada é lido dele.
  - **Efeitos:** os formatos seguem o gerador de John "Nielk1" Klein (MIT), inclusive o arredondamento da rampa. Valores fora da faixa são puxados para dentro, para um efeito calculado ao vivo nunca virar um relatório inválido.
  - **Vibração do corpo:** pelo WASAPI do Windows, por COM escrito à mão, sem biblioteca nova. O app escreve no formato da própria placa (float ou PCM de 16, 24 ou 32 bits), mantém uns 25 ms na fila e para o som depois de 8 s em silêncio.
  - **Achar o controle:** pelos aparelhos HID que o Windows mostra ao app (Sony, 0x0CE6 ou 0x0DF2). Se nenhum aparece, mas o Windows tem um DualSense, o HidHide o está escondendo. A placa de som é procurada em todos os estados, para separar "desligada no Windows" de "ausente"; entradas que sobraram de outra porta USB e não podem ser lidas (0xE000020B) são puladas.
  - **Efeitos ao vivo:**
    - **Onde roda:** cada pacote chega à página pelo `TelemetryHub.PacketSink`, no fio da telemetria e fora da trava da sessão. Junto vai o "suba a marcha agora" do velocímetro (`SpeedoMath.ShiftUp`), calculado dentro da trava. Os cálculos ficam no núcleo (`LiveTriggers`, `LiveHaptics`), testados sem o controle.
    - **Escrita nos gatilhos:** só quando o efeito muda, mais um reenvio a cada 1 s com o carro andando. O app compara com o que ele mesmo mandou por último, então o efeito de um botão de teste fica até o fim do teste, mesmo nos menus.
    - **Curva do freio** (`TriggerSamples.BrakeCurve`):
      - a zona 0, com o gatilho solto, fica livre;
      - as zonas 1 a 9 vão do nível 1 ao "peso no fim do curso", com a fração do curso elevada a 1 + 2 × curva;
      - os arredondamentos vão para longe do zero.
      - Na força máxima com a curva em 50%, os níveis ficam 1, 1, 1, 2, 3, 4, 5, 6 e 8. Antes era uma reta de 1 até a força.
    - **Vibrações de escorregamento** (`LiveTriggers.Slipping` e `SlipShake`, 2026-12-03). A regra foi medida nos comandos que o Race Element mandou ao DSX, ao lado da telemetria:
      - **o número:** o escorregamento total de cada pneu (`TireCombinedSlip`, freada e curva juntas), o maior de cada eixo;
      - **quando liga:** se a dianteira passa do começo dela ou a traseira passa do começo dela, com o pedal no mínimo pedido. O freio usa 25% e 25%, a partir de 3% de pedal; o acelerador usa 330% e 25%, a partir de 15%;
      - **a frequência:** vai em linha reta da "frequência no começo" até a máxima, com a dianteira mais a traseira dividida pela soma da frequência máxima (620% no freio e 340% no acelerador);
      - **a intensidade:** o nível da força (1 a 8), fixo, em todo o curso do gatilho (efeito de vibração a partir da zona 0);
      - **sem segurar:** segue cada pacote, como o Race Element. Com uma espera de 90 ms, o R2 vibrava 8% do tempo em que o Race Element não vibrava;
      - **arquivos salvos antes:** um arquivo das versões anteriores recebe os números novos nesses dois efeitos, mas mantém o liga/desliga. O campo que falta fica marcado como ausente ao ler;
      - **conferido com a gravação** do dono (13 min com o carro 412, de tração integral): o app liga e desliga como o Race Element em 100% dos pacotes, nos dois gatilhos. A frequência fica a 2 Hz (L2) e 3 Hz (R2) da dele na mediana, e até 5 Hz em 90% do tempo;
      - **o que o Race Element manda e o app não copia:**
        - um efeito de resistência ("Feedback", força 0 a 8 junto com o escorregamento) antes de cada vibração, na mesma mensagem. A vibração vem depois e toma o lugar dele, e o dono nunca sentiu resistência;
        - o gatilho livre ("Normal") quando nada escorrega;
        - cerca de 250 mensagens por segundo por gatilho; o app escreve só quando o efeito muda.
      - aviso de troca enquanto o velocímetro manda subir a marcha (acelerador a 80% ou mais, no ponto da curva aprendida, 0,2 s antes); até a curva ser conhecida, o ponto é 90% do giro máximo;
      - cada pulso fica 90 ms, para não piscar entre dois pacotes.
    - **A vibração contínua:** zebras, poças, motor e o aviso de troca no corpo vêm de uma voz só, que suaviza as mudanças em 10 ms. O alvo dela (`RumbleTarget`) é trocado inteiro a cada pacote. A frequência das zebras é o tom de cada batida; a das poças é o corte do ruído, com o nível compensado para não mudar a força. O aviso no corpo pulsa 12 vezes por segundo, para não se confundir com uma zebra. As batidas são toques soltos, com pausa de 150 ms entre elas.
    - **Testes:** os botões usam a mesma síntese do ao vivo (`LiveHaptics.Sample`, `LiveTriggers.Sample`). Um efeito de gatilho testado é solto depois de 3 s, se ainda for ele que está no gatilho.
    - **Ligar o som sem travar a telemetria:** ligar o som do controle pode levar um instante, então isso acontece fora do fio da telemetria. A voz acaba 2 s depois de sair do carro, e a placa de som fecha 8 s depois. Se o som parar debaixo dela (cabo tirado), ela recomeça no pacote seguinte.
    - **Sem controle:** o app procura de novo a cada 5 s, sem escrever.
    - **Simulação com as gravações do dono** (cerca de 50 min na pista, 2026-12-03, antes das vibrações de escorregamento):
      - de 1 a 4 escritas por segundo nos gatilhos;
      - pulso de freio em cerca de 9% do tempo, patinagem em 12 a 15%, limitador em 0,1% (antes de virar o aviso de troca);
      - zebras em 6 a 9%, batidas em menos de 1 por minuto.
      - **Com as vibrações de escorregamento na regra do Race Element** (a gravação de 2026-12-03, 13 min):
        - a do freio fica ligada em 99% do tempo com o freio acima de 3%, com mediana de 37 Hz;
        - a do acelerador fica ligada em 57% do tempo com o acelerador acima de 15%, com mediana de 42 Hz;
        - são cerca de 32 escritas por segundo nos gatilhos.
    - **Gravação do Race Element** (`DsxRelay`, `UdpRelay`, de 2026-12-03 até a limpeza da 0.1.1-beta.2): o app ficava entre o Race Element e o DSX, na porta 6970, repassava tudo nos dois sentidos e anotava cada mensagem ao lado de uma gravação da telemetria. Foi assim que a regra das vibrações de escorregamento foi medida. Saiu do app depois de cumprir o papel; o código está no histórico do Git.
  - **Barra de páginas:** com nove páginas, as vagas de 88 px não cabiam na janela mais estreita (760 px). Agora elas estreitam até 60 px para caber.

- **O que o FH6 manda** (medido pelo FH Companion e conferido nas voltas do dono em 2026-11-27):
  - **"Corrida ligada" (`IsRaceOn`):** fica em 1 sempre que se dirige, também no mundo aberto. Vai a 0 só na pausa e nos menus.
  - **Relógio da volta (`CurrentLap`):** só corre num evento; no mundo aberto fica em 0. É ele que diz se você está numa corrida.
  - **"Distância percorrida" (`DistanceTraveled`):** não vem em metros. Toda volta de qualquer circuito conta cerca de 5.950, e o mesmo ponto da pista dá o mesmo número em todas as voltas, com diferença de poucas unidades. O app usa esse número como "onde" na volta. Os metros saem das posições.
  - **Largada:** o carro anda até a linha com o relógio correndo, e o relógio volta um pouco no "GO".
  - **Zebras e piso** (gravações de 2026-11-27, medido em 2026-12-03):
    - o campo de zebra (`WheelOnRumbleStrip`, bytes 116 a 131) chega sempre zerado;
    - o campo de piso (`SurfaceRumble`, bytes 148 a 163) só assume 0; 0,1; 0,12; 0,24 ou 0,6. Ele vem de um lado por vez, em trechos curtos, e fica em 0 no asfalto liso. Por isso as zebras do app usam esse campo.
  - **Poças** (`PuddleDepth`, bytes 132 a 147): nunca passaram de zero nas gravações.
  - **Aceleração:** inclui a gravidade (a mediana do módulo fica perto de 14 m/s²). Saltos de mais de 20 m/s² entre dois pacotes acontecem cerca de 0,6 vez por minuto, que é o que o app conta como batida ou aterrissagem.
- **Delta:** o tempo é o relógio da volta do jogo, e o ponto da pista é a "distância percorrida" contada desde o início da volta.
  - **Circuito:** a volta fecha quando o número da volta muda no jogo, com o tempo do próprio jogo.
  - **Sprint:** o número fica em 0, então a corrida inteira vira a referência quando o evento termina. Ela só substitui a anterior se tiver o mesmo tamanho (até 3% de diferença) e for mais rápida, ou se for bem mais longa, porque a anterior foi abandonada.
  - **Reconhecer a rota:** o app compara a posição na largada e ao longo do caminho, sem precisar do nome da rota.
- **Pausa e menus:** a volta fica esperando, em vez de acabar.
- **Relógio voltando:**
  - **Rewind:** o carro está onde a volta estava quando o relógio marcava o mesmo tempo, com folga de 8 m. A volta continua dali, e o app apaga o trecho desfeito. Isso funciona mesmo que a "distância percorrida" não volte junto.
  - **Rewind para antes da linha:** o número da volta cai, e o app retoma a volta anterior.
  - **"GO":** o relógio volta no começo da primeira volta, perto de onde o carro largou. A volta começa ali, sem o trecho até a linha.
  - **Relógio abaixo de 1 s:** é reinício ou a próxima corrida de um campeonato.
- **Chegada:** no fim de um sprint, e na última linha de um circuito, o jogo não muda o número da volta, só manda "corrida parada". Uma volta ou um sprint inteiro de qualquer rota conta cerca de 5.950 unidades. Então, com a rota completa (5.920 ou mais) e cerca de 3 s de "corrida parada" (200 pacotes), é a chegada: a volta ou o sprint é gravado na hora. Os 3 s existem porque, no Rivais, o jogo manda 1,2 s de "corrida parada" em cada linha antes da volta seguinte (medido nas gravações do dono em 2026-11-27).
- **Trecho curto não é corrida:** um sprint abandonado só é gravado com 10 s e 200 m ou mais. Assim a aproximação antes do "GO" não vira registro.
- **Quando o evento acaba e o delta some:**
  - a chegada, como acima;
  - o relógio da volta volta a zero (reiniciar, ou a próxima corrida de um campeonato);
  - 150 m dirigindo com o relógio parado, que é o mundo aberto. É mais do que o carro anda antes do "GO";
  - o carro aparece longe de onde estava, mais do que a velocidade explica (50 m de folga), como numa viagem rápida para outro evento;
  - outro carro.
- **App aberto no meio da volta:** a volta não vira referência, porque falta o começo. Mas o delta aparece assim que o carro está no caminho de uma referência sua, a até 15 m e no mesmo sentido. Se o caminho se cruza, vale o ponto com o tempo mais perto do relógio.
- **Fim da volta:** a referência termina na linha, com o tempo da volta dado pelo jogo, e vale até 10 unidades além dela, porque as voltas do mesmo circuito terminam com poucas unidades de diferença.
- **Porta ocupada:** no Windows, um programa escutando em `127.0.0.1` pega os pacotes de outro que escuta em todos os endereços, como o SimHub, e o outro para de receber sem aviso. Por isso o app confere se a porta já tem dono e se recusa a usá-la.
- **Só `127.0.0.1`:** o app só escuta pacotes do próprio PC. Assim o firewall do Windows não pergunta nada. O console (segunda tela) fica para depois.
- **OBS:** ligado em Overlays › As caixas no OBS, o app abre um servidor web na porta 8930, só para este PC. O formato é o do SimHub: um link por caixa (`/box/delta`, `/box/speedometer`…), para uma fonte "Navegador" do OBS. Há também `/layout`, com todas as caixas do preset nos seus lugares, numa camada só.
  - **Como as caixas chegam:** cada caixa é desenhada pelo mesmo código do jogo, no tamanho da cena do OBS escolhido no app (1920 × 1080 por padrão; há tamanhos 16:9, 21:9 e 32:9), e vai em PNG com transparência, por Server-Sent Events, quando muda.
  - **Proporção (2026-11-30, o dono viu as caixas distorcidas numa cena de 3440 × 1440, porque o app só oferecia tamanhos 16:9):**
    - a página nunca estica uma caixa. Se a fonte no OBS tem outra proporção que a escolhida no app, a caixa mantém a forma dentro da área dela e continua do mesmo lado da tela;
    - a imagem da tela só é reaproveitada no OBS quando tem a mesma proporção da que seria desenhada para ele (`PictureFit`). Antes bastava ser grande o bastante;
    - para tudo ficar no mesmo lugar e tamanho, o tamanho no app, a fonte e a cena do OBS devem ser iguais.
  - **Custo:** uma caixa só é desenhada para o OBS enquanto uma página a está olhando.
  - **Fluidez (2026-11-28, o dono viu as caixas "a uns 6 quadros por segundo" nas gravações):**
    - o PNG é feito numa linha própria por caixa, com um codificador rápido (`Obs/FastPng.cs`); a linha da tela só copia a imagem, e uma imagem que não deu tempo de mandar é pulada, sem atrasar as seguintes;
    - cada página do OBS recebe todas as caixas por uma conexão só (`/events?ids=…`): o navegador abre no máximo 6 por endereço, e um preset com mais caixas ficava com algumas paradas;
    - quando a caixa na tela é pelo menos do tamanho da do OBS e tem a mesma proporção, a mesma imagem vai para o OBS, sem desenhar duas vezes;
    - as caixas comuns passaram de 21 para cerca de 32 imagens por segundo: o relógio do Windows bate a cada 15,6 ms, e o antigo intervalo de 33 ms virava 47 ms;
    - o app pede ao Windows para não o deixar mais lento em segundo plano ("modo de eficiência" do Windows 11), já que o jogo fica na frente;
    - o cartão do OBS mostra quantas imagens por segundo cada caixa está mandando, para separar um app lento de um OBS lento;
    - `--obs-bench` (retirado na limpeza da 0.1.1-beta.2) mediu isso com as caixas de verdade. Em 2026-11-28, com o jogo fechado: velocímetro com 60 a 85 por segundo e as caixas comuns com cerca de 31. **Não medido com o jogo e o OBS gravando.**
  - **OBS aberto sem gravar (2026-11-29, o dono perdia 15 a 20 fps no jogo com o app ligado e o OBS aberto com `/layout`):** dentro do OBS, a página só pede a velocidade total enquanto o OBS grava, transmite ou está com o replay buffer ou a câmera virtual ligados. Ela pergunta ao OBS a cada segundo (`window.obsstudio.getStatus`) e muda na hora em que a gravação ou a transmissão começa. Fora disso, cada caixa vai 2 vezes por segundo, o bastante para posicionar no preview, e o app não desenha mais nada para o OBS. Com a fonte escondida no OBS, nada vai. Num navegador comum, ou num OBS que não responde em 3 s, vai tudo. O cartão do OBS avisa quando está nesse modo.
  - **O PNG desfaz a pré-multiplicação** das cores (o jeito que as caixas são desenhadas) na própria linha do PNG, e não na linha da tela.
  - **Sem a tela:** dá para desligar as caixas na tela e deixá-las só no OBS.
  - **Outro PC:** "aceitar outro PC da rede" abre a porta para a rede local (o Windows pergunta sobre o firewall). Só saem imagens das caixas.
- **Peso no jogo (2026-11-29, o dono perdia 15 a 20 fps com o app ligado):**
  - **Janela de cada caixa:** a caixa é desenhada direto na imagem da própria janela, na memória, já no formato que o Windows compõe (cores pré-multiplicadas). Antes, cada quadro virava uma imagem nova, copiada e convertida. E um quadro igual ao que está na tela não é mandado de novo, para o Windows não recompor a tela à toa.
  - **Caixas que mudam pouco:** o carro, os tunes e as notas são desenhados 8 vezes por segundo; os pneus e o aviso de escorregamento, 16; as outras caixas, cerca de 32; o velocímetro e a barra, no relógio rápido, quando algo muda. Uma caixa que acabou de aparecer é desenhada na hora.
  - **Partes paradas guardadas:** na barra de delta e no radar, o que não se mexe é desenhado uma vez e guardado (veja a barra de delta acima).
  - **Prévias da janela:** as prévias animadas das páginas param quando o jogo está na frente.
  - **Janela do jogo:** procurada a cada 10 s (2 s enquanto não acha), e a tela dela, uma vez por segundo.
  - **Medido com `--perf-bench` na tela do dono (3440 × 1440, o preset dele), com o jogo aberto dividindo o processador, então os números variam de uma rodada para outra:**
    - desenhar na tela dirigindo: de cerca de 570 a 770 ms de processador por segundo para 160 a 380 ms;
    - pôr na janela: 3 a 7 vezes mais barato;
    - barra de delta: de 3 a 4 ms para cerca de 1 a 1,4 ms por quadro;
    - OBS aberto sem gravar: de mais 400 a 500 ms por segundo (mais o navegador do OBS decodificando mais de 200 imagens por segundo) para quase nada.
  - **Não medido:** o fps no jogo. Uma janela por cima de um jogo em tela cheia sem borda pode fazer o Windows compor a imagem do jogo, em vez de mandá-la direto para o monitor. Esse custo vem de qualquer overlay que não entra no jogo (SimHub também). Para separar: compare o fps com o app fechado, com o app aberto e o preset descarregado, e com as caixas na tela.
- **Nada no jogo:**
  - o app não lê a memória do jogo e não injeta nada nele;
  - as caixas são janelas próprias;
  - do processo do jogo, o app só usa o nome, para achar a janela dele e saber se ela está na frente.

Os avisos de terceiros estão em [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
