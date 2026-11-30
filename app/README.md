# App Forza Paddock para Windows

Caixas por cima da tela do jogo ([ADR-0025](../docs/adr/0025-app-de-overlays-no-jogo.md)). **Versão beta (0.1.0-beta.1, 2026-11-30):** o download fica na página [`/app/`](https://forzapaddock.racing/app/) do site, e cada versão é uma release do GitHub feita pelo workflow `app` a partir de uma marca `app-v<versão>` (passo a passo no [RUNBOOK §3e3](../docs/RUNBOOK.md)).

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

A organização segue a do Wisp, outro app de telemetria do FH6 que o dono usou como inspiração; o visual é o do site. A organização ficou como sugestão, a confirmar com o dono; os cantos retos foram escolha dele (2026-11-27).
- **Em cima:** o nome da página, uma pílula com o que o app está recebendo (aguardando o jogo, recebendo, menu ou pausa, porta ocupada) e o logo.
- **Embaixo:** uma barra flutuante com as oito páginas, e uma linha que lembra que os dados ficam no PC e diz se as caixas estão ligadas.

| Página | O que tem |
|---|---|
| Início | Cartões com o preset, a última volta e a conexão, e as **novidades nas listas de referência**: o mesmo resumo da página inicial do site, como uma lista (data, o que mudou, carro, classe e piso, antes → depois, tunadores e código). Clicar numa linha abre o carro no site. Pedido do dono em 2026-11-28, no lugar da leitura ao vivo, que saiu |
| Overlays | O preset em uso (carregar, editar as caixas, testar sem o jogo), cada caixa com o que ela mostra, e a lista de presets |
| Velocímetro | O velocímetro configurável (abaixo): se aparece, as unidades, a sensibilidade das luzes, a curva do motor que o app aprendeu e os designs |
| Delta | A barra de delta (abaixo): se aparece nos eventos e todo o visual dela, com uma prévia ao vivo sobre céu claro ou noite |
| Voltas | Gravar voltas (botão e atalho), a análise 3D e as últimas voltas gravadas; "Abrir" abre a análise já nessa volta, "Apagar" tira uma, "Apagar todas" limpa a lista |
| Notas | As notas sobre os carros e os tunes (abaixo) |
| Conexão | Se o Data Out está chegando, as portas, como ligar no jogo, como usar junto com o SimHub e o diagnóstico |
| Ajustes | Abrir com o Windows, carregar o preset ao abrir, só mostrar com o jogo na frente, a pasta dos dados e o "sobre" |

**Visual:**
- fundo `#0d0f10`, cartões `#16191b` e destaque `#caff02`, os mesmos do site;
- títulos em Bahnschrift condensada, que vem no Windows, porque baixar a Barlow do site não estava autorizado; textos em Segoe UI e ícones da Segoe Fluent Icons (ou MDL2 Assets, no Windows 10);
- **cantos retos, como no site** (2 px), escolhidos pelo dono em vez dos cantos redondos do Wisp. Valem para a janela, a análise 3D e as caixas sobre o jogo;
- **sombra dura do site:** os cartões e a barra de páginas têm uma sombra preta reta, deslocada para baixo e para a direita (5 px), e o botão verde-limão também (3 px); ao clicar, ele "afunda" na sombra;
- **barra verde-limão à esquerda,** como nas linhas do site, no cartão principal de cada página e nas caixas sobre o jogo;
- **títulos das páginas e rótulos pequenos em maiúsculas,** na letra condensada, como no site;
- barra de título e barras de rolagem escuras.

### As caixas e quando aparecem

São as primeiras regras do protótipo (`BoxRules` em `src/ForzaPaddock.Core/Telemetry/TelemetrySession.cs`), a ajustar com o dono:

| Caixa | Mostra | Aparece |
|---|---|---|
| Barra de delta | A diferença, ponto a ponto da pista, para a melhor volta da sessão (embaixo da régua) e para a referência que você escolher (em cima), e a volta estimada. Sem caixa, no modelo e no visual escolhidos na página Delta (abaixo) | Com o relógio da volta correndo, isto é, num evento. Some na pausa e no rewind e volta de onde o carro está; no mundo aberto, some |
| Radar do fantasma | A referência da barra vista de cima: o carro dela onde estava neste tempo de volta, o traçado dela à frente, e quantos metros e segundos ela está à frente ou atrás (abaixo, em "Radar do fantasma"). Não vem no preset padrão | Como a barra, num evento |
| Pedais e volante | Três modelos, à escolha em Overlays › Modelos e avisos das caixas: **Telemetria** (o padrão, no estilo de uma referência do dono de 2026-11-28: o rótulo "TELEMETRIA" em pé, o gráfico dos últimos 8 s de acelerador e freio, barras de embreagem, freio e acelerador, e um mostrador redondo com a marcha, a velocidade e o volante como uma marca branca na borda); **Clássico** (a primeira caixa: o gráfico com o volante, duas barras e a marcha e a velocidade no canto); **Volante e pedais** (um volante que gira, a marcha e a velocidade, e os três pedais em barras com a porcentagem; acende "FREIO DE MÃO" quando puxado). A velocidade segue a unidade do velocímetro | Dirigindo |
| Pneus | Dois modelos: **em volta do carro** (o padrão: o carro visto de cima, cada pneu na cor da temperatura, os graus ao lado, e um contorno laranja perto do limite de aderência e vermelho passando dele) ou a **grade 2 × 2** de antes | Dirigindo |
| Escorregamento | Patinando, roda travando, saindo de frente ou de traseira, com um carrinho mostrando as rodas que escorregam e quanto o escorregão custou (−4 km/h). Só para escorregões que valem o aviso (abaixo) | Quando acontece, e por 2 s depois |
| Carro atual | O nome do carro com o ano, a classe, o PI, a tração e os cilindros; embaixo, o tune provável no carro (nome, tunador e, se o site o lista, o código). Enquanto o app não aprendeu o número do carro, mostra "Carro nº …" (veja "Save do jogo e notas") | Por 8 s ao trocar de carro, e com o carro parado |
| Tunes do Forza Paddock | Os tunes do site para o carro, com a escolha do Forza Paddock (★) primeiro, a planilha de onde cada um vem (Noa, Kleis, Attax Johnson, Letz…) e o código de compartilhamento. No topo, o tune que está no carro. Na tela de tunes, diz também se o tune mostrado está no site | Nos menus: na lista de carros (o carro marcado, se o site o conhece) e na tela de tunes |
| Carro, tune e notas | O carro marcado, o tune que está nele (se está no site) e as suas notas sobre o carro e sobre esse tune | Nos menus, com um carro que o site conhece |
| Velocímetro | Velocidade, rotação e marcha no visual escolhido na página Velocímetro (abaixo). Não vem no preset padrão, porque o jogo já tem o dele | Dirigindo |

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
- **Designs:** à esquerda, a galeria com 13 estilos prontos e os seus designs, com "Importar…" e "Exportar…" no fim. No meio, o design grande, em movimento: a telemetria ao vivo quando você dirige, uma demonstração quando não. À direita, o editor, em seis seções (Geral, Mostrador, Cores, Luz e movimento, Moldura e letra, O que mostra).

**Estilos prontos nunca mudam.** Ao mexer em um, o app faz uma cópia sua ("Brilho neon (meu)") e edita a cópia; se o estilo estava em uso, a cópia passa a ser usada. Cada mudança aparece na hora no velocímetro sobre o jogo e é salva quando você para de mexer.

**Formatos:** mostrador redondo, arco, barra, coluna vertical, painel digital e dois mostradores.

**O que dá para mudar:**
- **Mostrador:** o preenchimento da rotação (contínuo, segmentos, blocos ou traços), os segmentos, a espessura, o início e a abertura do arco, o ponteiro (clássico, linha, cunha, luminoso ou nenhum), as marcas e os números, o degradê e onde começa a zona vermelha.
- **Cores:** dez cores, a opacidade do fundo e dez temas de cores prontos.
- **Luz e movimento:** o brilho (que pode acompanhar a rotação), a zona vermelha pulsando, o piscar no limitador, a marcha que "salta" ao trocar e a suavização do ponteiro.
- **Moldura e letra:** moldura (placa, aro de metal, contorno, cantos cortados ou nenhuma), placa de fundo, raio dos cantos, quatro letras que vêm no Windows, itálico e o tamanho da velocidade e da marcha.
- **O que mostra:** velocidade e unidade, marcha, setas de troca, rotação em número, luzes de troca (quantas e em que ponto da faixa ideal começam), potência, pressão do turbo, acelerador e freio, as luzes TC, ABS e STAB e um relógio (hora do PC, tempo de corrida ou da volta; a hora do jogo não vem na telemetria).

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

Pedido do dono em 2026-11-29, depois de ver mockups do fantasma: o 3D dentro do jogo ficou de fora, porque a maioria joga, ele inclusive, com a câmera de perseguição, onde o fantasma não para no lugar. A visão de cima entrou como uma variação da barra de delta, numa caixa própria, para dar para usar só o radar, só a barra ou os dois.
- **O que mostra:** o seu carro no meio, um pouco abaixo, andando para cima. O carro da referência fica onde ela estava quando o relógio dela marcava o tempo da sua volta agora, virado como ela estava, e o traçado dela aparece pontilhado à frente. Embaixo, quantos metros ela está à frente ou atrás pelo traçado, e o delta em segundos nas cores de mais rápido e mais lento da barra. Fora do alcance do radar, uma seta na borda aponta para ela.
- **De onde vem:** das mesmas voltas que o delta já usa (as posições a cada 5 unidades da volta). A direção do seu carro sai do movimento dele nos últimos 1,5 m. Como os eixos do jogo são de mão esquerda (a análise 3D já os vira), visto de cima, andando para +Z, o +X fica à direita.
- **Na página Delta,** no cartão "Radar do fantasma": ligar o radar no preset, de quem é o fantasma (por padrão, a mesma referência de cima da barra; ou a melhor da sessão, seu melhor com este carro, com qualquer carro, a volta anterior), quanto ele vê à frente (25, 40 ou 80 m), o traçado, as linhas de distância, os números e a cor do fantasma. Uma prévia mostra o radar ao vivo num evento, ou numa volta inventada.
- **Lugar:** à esquerda, com 15% por 30% da tela, no fundo das caixas comuns. Atualiza com elas, cerca de 32 vezes por segundo.

### Caixa de fundo

Pedido do dono em 2026-11-28: poder ter ou não uma caixa atrás de cada overlay, com a opacidade, a borda e a espessura dela. Em Overlays › Caixa de fundo, para as caixas comuns:
- **Fundo:** caixa (o padrão, a do site), sombra suave ou sem caixa;
- **Opacidade** e **cor da caixa;**
- **Borda:** com ou sem, a espessura (0,5 a 6 px) e a cor;
- **Faixa lima à esquerda,** como no site;
- **Cantos:** 2 px por padrão, como no site (o dono escolheu cantos retos), até 12 px.

Sem caixa, ou com uma caixa clara (menos de 55%), os textos ganham uma sombra para ler sobre o jogo. A barra de delta tem a própria caixa, com as mesmas opções, na página Delta. O velocímetro já tem fundo e moldura no design dele.

### Leitura da tela (caixas de contexto)

Nos menus, com o jogo na frente e um preset com a caixa "Tunes do Forza Paddock" carregado, o app lê a tela uma vez por segundo com o OCR que vem no Windows. A imagem fica só na memória: não é salva nem enviada.

**As caixas do próprio app saem da captura:** o app pinta de preto o lugar delas antes de ler. Sem isso, a faixa verde-limão da caixa parecia a moldura de um cartão, e a caixa lia o próprio texto: ela ficava presa no carro anterior (visto pelo dono em 2026-11-27).

**Telas que ele conhece hoje** (pelos prints do dono, com o jogo em inglês, em 2026-11-27):
- **Lista de carros** ("My Cars", e "Car Select" antes de um evento): o app acha a moldura verde-limão do cartão marcado e lê o modelo e a linha "ano e marca". A moldura precisa ter dois lados da mesma altura, ligados em cima e embaixo, e ser vazada por dentro, com os cantos arredondados. Por isso um carro verde-limão ou a faixa de uma caixa não contam. Sem moldura, vale o carro atual na barra de cima.
- **Tela de tunes:** o nome do tune no topo do painel da esquerda, o carro logo abaixo e o criador acima de "Tuner Rank".
- **Barra de cima:** classe, PI e o carro atual ("A 700 2010 Lamborghini…"), nas duas telas.

O nome lido é comparado com os carros do site: mesmo ano, e as palavras de marca e modelo. Um cartão que corta o nome ("GO LP 670-4 SV") ainda é reconhecido. Se o app não tiver certeza, a caixa não aparece na lista de carros.

**Dados do site:** o app baixa ao abrir o mesmo arquivo que o buscador de tunes do site usa (`/data/browse.json`), já sem as fontes pendentes e sem os tunadores que pediram para sair. A última cópia fica em `%LOCALAPPDATA%\ForzaPaddock\browse.json` e serve sem internet. As novidades do Início vêm do `/data/news.json`, o resumo da página inicial do site (`src/lib/news.ts`), baixado ao abrir e de novo ao voltar ao Início depois de uma hora.

**Falta:** as telas com o jogo em português, porque os rótulos mudam.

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

Na página **Voltas**, **Análise 3D** abre a pista em 3D com "cortinas" de telemetria ao longo da borda. O "Abrir" de cada volta da lista abre a análise com ela como volta A. Pedidos do dono em 2026-11-28: os carros na pista, a linha do tempo comprida com "tocar", vários gráficos ao mesmo tempo, os gráficos 2D embaixo e as duas voltas lado a lado.

**A janela, de cima para baixo:**
- **Faixa de cima:** a volta A e a volta B, e os gráficos (teclas 1 a 7): pedais, equilíbrio, giro, guinada, pneus dianteiros, pneus traseiros e velocidade. **Cada um liga e desliga sozinho:** dá para ver pedais e velocidade juntos.
- **A pista em 3D:** arraste para mover, botão direito para girar, roda para aproximar.
- **Linha do tempo:** ocupa a largura da janela. **Tocar** (ou espaço) faz a volta andar e repete até você pausar; a velocidade vai de 0,25× a 4×. Arrastar a linha, clicar nos gráficos 2D ou as setas do teclado (meio segundo) param e levam ao ponto. Ao lado ficam **Lado a lado** (S) e **Gráficos 2D** (G).
- **Gráficos 2D:** os mesmos gráficos ao longo da volta, com a diferença de tempo em cima (vermelho: a A perde; verde: a A ganha). À direita, os valores das duas voltas no ponto.

**As cortinas:**
- **Volta A:** cortinas preenchidas. Cada uma tem em cima uma **linha fina e firme na própria cor**, um pouco mais clara que a cortina, para ler quando várias se sobrepõem. Ela tem 1,6 px na tela em qualquer zoom (o dono achou grossa demais a primeira, uma faixa em metros).
- **Volta B:** uma linha tracejada, um pouco mais clara, na altura dela, nos mesmos pontos da pista.
- **Pedais:** duas cortinas, acelerador em verde e freio em vermelho, uma sobre a outra quando os dois são usados juntos.

**Os carros:** uma seta azul com "A" e uma laranja com "B" mostram onde cada volta estava **no mesmo instante**. A distância entre elas é onde uma ganhou da outra. A linha branca e os valores são do ponto onde o carro A está; o painel diz a diferença de tempo nesse ponto e quantos metros o B está à frente ou atrás.

**Lado a lado:** a volta A à esquerda e a B à direita, cada uma com as cortinas dela, vistas pela mesma câmera: girar ou aproximar mexe nas duas juntas.

**Como as voltas entram:** só enquanto você grava (pedido do dono em 2026-11-28, para não juntar lixo).
- **Gravar voltas:** o botão na página Voltas, ou o atalho, que funciona com o jogo na frente (Ctrl+Alt+R por padrão; clique no campo "Atalho" e aperte outras teclas, ou Backspace para nenhum). Ao usar o atalho, um aviso aparece por 2,5 s sobre o jogo: "Gravando voltas" ou "Gravação parada".
- **Toda volta ou corrida que você terminar gravando** fica guardada (as 200 mais recentes). Parado, nada novo é guardado, mas o delta continua: as melhores voltas, que ele usa, são guardadas sempre.
- **Gravar começa desligado** a cada vez que o app abre.
- **Apagar:** cada volta da lista tem "Apagar"; "Apagar todas" pergunta antes e não dá para desfazer.

**Lista de voltas:**
- **Volta A:** agrupada por pista e carro ("Circuito 2 · 1,1 km · Carro 1173 A"), com a pista corrida por último no topo.
- **Pistas:** numeradas na ordem em que você correu nelas, e reconhecidas pelo ponto de largada. O nome do evento depende da leitura da tela, que fica para a etapa 3.
- **Volta B:** só oferece voltas da mesma pista da A. Ao trocar a A de pista, a B passa para a melhor volta do mesmo carro nessa pista, ou de outro carro, se não houver.

**O que se vê:**
- **Traçado:** a pista desenhada é o traçado da própria volta A, que fica salvo no arquivo dela. Por isso qualquer volta antiga abre a pista em que foi feita.
- **Câmera:** ao trocar de pista, a câmera vai até ela. Na mesma pista, fica onde você deixou.
- **Altura da cortina:** acompanha o tamanho da pista no mapa, 3% do lado maior, entre 3 e 60 m, para a cortina não ficar enorme numa pista curta.

**WebView2:** a janela usa o WebView2, que já vem no Windows 11. Se ele faltar, o app oferece a página para instalar.

### Idioma

Em **Ajustes → Idioma do app**: Automático (o idioma do Windows), Português ou English. O app reinicia para trocar e volta com as caixas ligadas, se estavam. O idioma do jogo não importa aqui.

### Versão Colaborador

É o mesmo app, num `.exe` à parte (`ForzaPaddockColaborador.exe`), para quem o dono do site convidou a mandar voltas ([ADR-0021](../docs/adr/0021-pistas-pela-telemetria.md), etapa 5). O alto da janela diz "Colaborador".

1. **O código:** no alto da página **Voltas**, cole o código de convite que você recebeu e aperte "Confirmar código". O app confere o código no site e mostra de quem ele é.
2. **Gravar:** como sempre, com "Gravar voltas" ou o atalho.
3. **Enviar:** na lista, cada volta tem "Enviar". Antes de enviar, você escolhe:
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
| `laps/` | As últimas 200 voltas e corridas gravadas, com todos os canais, para a análise 3D |
| `car-ordinals.json` | Os números dos carros no jogo que o app já aprendeu |
| `notes.json` | Suas notas sobre os carros e os tunes |
| `speedometers/` | Seus designs de velocímetro, um arquivo por design. Os estilos prontos vêm dentro do app |
| `engines.json` | A curva de potência e torque e as relações das marchas de cada carro e tune, aprendidas pelo velocímetro |
| `collab-sent.json` | Só na versão Colaborador: quais voltas você já enviou |
| `diagnostics/` | Só quando você marca "Gravar diagnóstico": os pacotes do jogo como chegam, para estudar o que o jogo manda numa pausa, num rewind ou no mundo aberto |

Em `%LOCALAPPDATA%\ForzaPaddock` ficam os dados do WebView2, a DLL que o carrega e a última cópia dos dados do site (`browse.json` e `news.json`).

"Abrir com o Windows" grava só na chave `Run` do seu usuário no Registro.

## Para quem programa

O que precisa:
- o [.NET SDK](https://dotnet.microsoft.com/download) 10;
- o Node.js e o pnpm do site, porque o build roda `pnpm app:viewer`, que gera o script da análise 3D a partir de `src/telemetry3d/`.

O jogador não precisa instalar nada: o app roda no .NET Framework 4.8, que vem no Windows 10 e 11.

| Comando (na pasta `app/`) | O que faz |
|---|---|
| `dotnet test tests/ForzaPaddock.Core.Tests` | Testes da parte central (sem rede, com telemetria inventada) |
| `dotnet build src/ForzaPaddock.App -c Release` | Gera `src/ForzaPaddock.App/bin/Release/net48/ForzaPaddock.exe`. As DLLs do WebView2 aparecem ao lado, mas o `.exe` sozinho basta, porque elas também vão dentro dele |
| `dotnet build src/ForzaPaddock.App -c Release -p:Edition=Collaborator` | Gera a versão Colaborador, `ForzaPaddockColaborador.exe`, com a pasta `Collab/` (código de convite e envio). Sem essa opção, `Collab/` fica de fora |
| `ForzaPaddockColaborador.exe --collab-api <url>` | Abre a versão Colaborador apontada para outro recebimento, como o de teste do site (`pnpm collab:local`, `http://127.0.0.1:8787`) |
| `ForzaPaddockColaborador.exe --collab-api <url> --collab-selftest <código> <arquivo>` | Sem janela: confere o código, confere que um código errado é recusado e envia a volta gravada mais recente como benchmark. Escreve o resultado no arquivo. Recusa-se a enviar para o site de verdade |
| `ForzaPaddock.exe --preview <pasta>` | Desenha no idioma escolhido em Ajustes. Na versão Colaborador, desenha também a janela de envio (`collab-send.png`). Desenha em PNG as caixas e cada página da janela (`main-<página>.png`, e o meio e o fim das páginas longas), com uma corrida inventada, todos os estilos de velocímetro (`speedo-accelerating.png`, `speedo-braking.png`) a barra de delta em oito visuais e momentos (`deltabar-looks.png`), a curva de um motor inventado (`engine-curve.png`) e o servidor do OBS de ponta a ponta (`obs-check.txt`, `obs-frame.png`), para revisar o visual sem o jogo |
| `ForzaPaddock.exe --ocr <pasta> <imagem>…` | Lê prints do jogo como o app lê a tela (moldura, OCR, regras das telas e dados do site) e grava em `<pasta>` o que entendeu e a caixa de tunes que mostraria |
| `ForzaPaddock.exe --obs-demo <segundos>` | Serve uma barra de delta em movimento na porta 8939 (`/layout`, `/box/delta`), para conferir a página do OBS num navegador sem o jogo |
| `ForzaPaddock.exe --perf-bench <pasta>` | Mede quanto cada caixa do seu preset custa por quadro no tamanho da sua tela, com a corrida inventada: desenhar, pôr na janela (fora de todas as telas, nada aparece) e fazer o PNG do OBS, e quantos milissegundos por segundo isso dá dirigindo. Confere também, pixel por pixel, que as partes guardadas da barra de delta e do radar não mudam a imagem. Lê suas configurações, o preset e os velocímetros; não grava nada seu. Escreve `perf-bench.txt` |
| `ForzaPaddock.exe --obs-bench <pasta>` | Liga as caixas de verdade com a corrida inventada, manda para o OBS na porta 8939 e conta quantas imagens por segundo cada caixa entrega a uma página, só no OBS e também na tela (as caixas aparecem por alguns segundos). Escreve `obs-bench.txt`; não lê nem grava nada seu |
| `ForzaPaddock.exe --send-demo <porta>` | Manda três voltas inventadas para a porta, como o Data Out do jogo, para testar a recepção e o repasse |
| `ForzaPaddock.exe --preview-3d <pasta> [pasta de voltas]` | Abre a análise 3D e salva imagens em `<pasta>`, inclusive trocando a volta A de pista. Sem a pasta de voltas, grava três voltas inventadas em `<pasta>\laps`; com ela, só lê as voltas que estão lá (use uma cópia) |

A CI (`.github/workflows/app.yml`) roda os testes e gera os dois `.exe` (público e Colaborador) como artefato a cada mudança em `app/`. Uma marca `app-v<versão>` publica também a release do GitHub com os dois. A versão fica em `Directory.Build.props` (`VersionPrefix` e `VersionSuffix`), e a página do site a mostra.

### Estrutura

```text
app/
├─ Directory.Build.props          # opções comuns (C# atual, nullable, avisos como erro)
├─ src/ForzaPaddock.Core/         # lógica pura, sem Windows (net48 + net10.0)
│  ├─ Telemetry/Packet.cs         # leitura do pacote de 324 bytes do Data Out
│  ├─ Telemetry/LapTracker.cs     # delta por distância, referências por carro e rota, melhor da sessão, volta anterior e qualquer carro
│  ├─ Telemetry/Slip.cs           # patinar, travar, sair de frente ou de traseira, e quando isso vale o aviso
│  ├─ Telemetry/InputTrace.cs     # últimos segundos de pedais e volante
│  ├─ Telemetry/TelemetrySession.cs # junta tudo num Frame; BoxRules diz quando cada caixa aparece
│  ├─ Telemetry/RecordedLap.cs    # volta gravada com todos os canais (formato lido por src/telemetry3d/lap.ts)
│  ├─ Telemetry/SyntheticDrive.cs # corrida inventada (teste sem o jogo e testes)
│  ├─ Screens/ScreenReading.cs    # regras das telas (linhas do OCR → carro e tune) e a moldura do cartão marcado
│  ├─ Screens/ScreenContext.cs    # a tela lida, com o carro e os tunes do site
│  ├─ Catalog/TuneCatalog.cs      # carros e tunes do /data/browse.json: achar o carro, ordenar, julgar o tune, nome da planilha
│  ├─ Catalog/NewsFeed.cs         # as novidades das listas de referência do /data/news.json (o Início)
│  ├─ Garage/Garage.cs            # tunes do save (cabeçalho), tune provável, números dos carros, notas e o que a caixa do carro diz
│  ├─ Speedo/SpeedoDesign.cs      # o design do velocímetro (todas as opções), os estilos prontos e os temas de cores
│  ├─ Speedo/SpeedoReading.cs     # do pacote ao velocímetro: luzes TC, ABS e STAB, setas e luzes de troca, unidades, demonstração
│  ├─ Speedo/EngineCurve.cs       # a curva do motor e as relações das marchas aprendidas, o ponto de troca, a faixa ideal e a redução
│  ├─ Delta/DeltaBar.cs           # a barra de delta: os modelos, todas as opções, as cores prontas, o que ela mostra, a volta estimada e a demonstração
│  ├─ Delta/GhostRadar.cs         # o radar do fantasma: as opções, onde a referência estava neste tempo de volta, e a demonstração
│  ├─ Presets/BoxOptions.cs       # o que as caixas mostram: os modelos de pedais e pneus e os avisos de escorregamento
│  └─ Presets/Preset.cs           # presets e JSON
├─ src/ForzaPaddock.App/          # o app Windows (WinForms, net48), com o Core compilado dentro
│  ├─ TelemetryHub.cs             # recebe o UDP só em 127.0.0.1, repassa, alimenta a sessão
│  ├─ Overlay/OverlayWindow.cs    # janela transparente por cima do jogo; cliques passam para o jogo
│  ├─ Overlay/OverlayManager.cs   # mostra e esconde as caixas pela situação; modo de edição
│  ├─ Overlay/BoxPainter.cs       # desenho de cada caixa, no visual do site
│  ├─ Overlay/BoxPainter.Models.cs # os modelos de pedais e pneus e a caixa de escorregamento
│  ├─ Overlay/BoxPainter.Radar.cs # o radar do fantasma
│  ├─ Overlay/BoxBackground.cs    # a caixa de fundo: caixa, sombra suave ou nada, com opacidade, borda e cantos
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
│  ├─ Ui/Widgets.cs               # peças da janela: cartão, pílula, chave, campo, lista, barra de páginas
│  ├─ Ui/NewsList.cs              # a lista de novidades das listas de referência, no Início
│  ├─ Ui/Pages.cs                 # páginas Início, Overlays, Voltas, Conexão e Ajustes
│  ├─ Ui/NotesPage.cs             # página Notas
│  ├─ Ui/Dialogs.cs               # perguntas no visual do app (nome do preset, confirmar)
│  ├─ Ui/SpeedoPage.cs            # página Velocímetro: galeria, prévia ao vivo e editor
│  ├─ Ui/EngineChart.cs           # o gráfico da curva do motor: potência, torque, pontos de troca e faixa ideal
│  ├─ Ui/DeltaPage.cs             # página Delta: mostrar ou não, prévia ao vivo e todas as opções da barra
│  ├─ Ui/EditorWidgets.cs         # peças do editor: controle deslizante, caixa de marcar, lista, cor, seção
│  ├─ Ui/BoxStyleRows.cs          # as opções da caixa de fundo (página Overlays e página Delta)
│  ├─ Ui/HotkeyField.cs           # o campo onde se aperta o atalho
│  ├─ Speedo/SpeedoPainter.cs     # o desenho de todo velocímetro (no jogo, na prévia e na galeria) e a suavização do ponteiro
│  ├─ Speedo/SpeedoStore.cs       # designs (estilos e os seus), o design em uso, unidades e sensibilidade das luzes
│  ├─ Overlay/DeltaBarPainter.cs  # o desenho da barra de delta (no jogo, na prévia e nas imagens) e as cenas da prévia
│  ├─ Overlay/DeltaBarStore.cs    # o visual da barra, guardado nas configurações do app
│  ├─ AnalysisForm.cs             # janela da análise 3D (WebView2 com a página de src/telemetry3d)
│  ├─ WebView2Host.cs             # DLLs do WebView2 e script da página carregados de dentro do .exe
│  ├─ Screens/OcrReader.cs        # o OCR do Windows (WinRT, pelo pacote Microsoft.Windows.SDK.Contracts, só referência)
│  ├─ Screens/ScreenWatcher.cs    # captura a tela do jogo nos menus, uma vez por segundo
│  ├─ Screens/CatalogStore.cs     # baixa e guarda os dados do site
│  ├─ Screens/NewsStore.cs        # baixa e guarda as novidades do site (/data/news.json)
│  ├─ Screens/GarageStore.cs      # lê o save (só leitura), aprende os números dos carros, guarda as notas
│  └─ Storage.cs                  # settings, presets, referências, voltas gravadas e "abrir com o Windows"
└─ tests/ForzaPaddock.Core.Tests/ # xUnit
```

### Decisões de implementação

- **O que o FH6 manda** (medido pelo FH Companion e conferido nas voltas do dono em 2026-11-27):
  - **"Corrida ligada" (`IsRaceOn`):** fica em 1 sempre que se dirige, também no mundo aberto. Vai a 0 só na pausa e nos menus.
  - **Relógio da volta (`CurrentLap`):** só corre num evento; no mundo aberto fica em 0. É ele que diz se você está numa corrida.
  - **"Distância percorrida" (`DistanceTraveled`):** não vem em metros. Toda volta de qualquer circuito conta cerca de 5.950, e o mesmo ponto da pista dá o mesmo número em todas as voltas, com diferença de poucas unidades. O app usa esse número como "onde" na volta. Os metros saem das posições.
  - **Largada:** o carro anda até a linha com o relógio correndo, e o relógio volta um pouco no "GO".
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
  - **Como as caixas chegam:** cada caixa é desenhada pelo mesmo código do jogo, no tamanho da cena do OBS (1920 × 1080 por padrão), e vai em PNG com transparência, por Server-Sent Events, quando muda.
  - **Custo:** uma caixa só é desenhada para o OBS enquanto uma página a está olhando.
  - **Fluidez (2026-11-28, o dono viu as caixas "a uns 6 quadros por segundo" nas gravações):**
    - o PNG é feito numa linha própria por caixa, com um codificador rápido (`Obs/FastPng.cs`); a linha da tela só copia a imagem, e uma imagem que não deu tempo de mandar é pulada, sem atrasar as seguintes;
    - cada página do OBS recebe todas as caixas por uma conexão só (`/events?ids=…`): o navegador abre no máximo 6 por endereço, e um preset com mais caixas ficava com algumas paradas;
    - quando a caixa na tela é pelo menos do tamanho da do OBS, a mesma imagem vai para o OBS, sem desenhar duas vezes;
    - as caixas comuns passaram de 21 para cerca de 32 imagens por segundo: o relógio do Windows bate a cada 15,6 ms, e o antigo intervalo de 33 ms virava 47 ms;
    - o app pede ao Windows para não o deixar mais lento em segundo plano ("modo de eficiência" do Windows 11), já que o jogo fica na frente;
    - o cartão do OBS mostra quantas imagens por segundo cada caixa está mandando, para separar um app lento de um OBS lento;
    - `--obs-bench` mede isso com as caixas de verdade (abaixo). Em 2026-11-28, com o jogo fechado: velocímetro com 60 a 85 por segundo e as caixas comuns com cerca de 31. **Não medido com o jogo e o OBS gravando.**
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
