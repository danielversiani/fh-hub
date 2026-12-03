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

Nos menus, com o jogo na frente e um preset com a caixa "Tunes do Forza Paddock" carregado, o app olha a tela cerca de uma vez por segundo. Quando algo muda, ou a cada 3 segundos com ela parada, lê a tela com o OCR que vem no Windows. A imagem fica só na memória: não é salva nem enviada.

**O app lê o jogo por trás das próprias caixas:**
- **Por que elas não podem ser lidas:** a faixa verde-limão da caixa parecia a moldura de um cartão, e a caixa lia o próprio texto. Ela ficava presa no carro anterior (visto pelo dono em 2026-11-27).
- **Por que não basta pintá-las de preto:** uma caixa em cima do nome do carro ou do tune escondia o que o app precisa ler. Ela sumia, o app voltava a ler e ela reaparecia, sem parar (visto pelo dono em 2026-12-01).
- **Como funciona:** só no instante da cópia, o Windows deixa as caixas fora da captura (Windows 10 2004 ou mais novo). Elas continuam aparecendo nos prints. Num Windows mais antigo, o app as pinta de preto, e elas ainda podem piscar ao trocar de carro se estiverem em cima do cartão.
- **Comparar sem ler:** para saber se algo mudou, o app compara cerca de 77 mil pontos da tela (em 3440 × 1440) e ignora as áreas das caixas.
- **Tolerância:** uma leitura ruim não esconde a caixa. O app lê de novo logo em seguida e só esconde na segunda falha seguida.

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
- **Toda volta ou corrida que você terminar gravando** fica guardada até você apagar. Parado, nada novo é guardado, mas o delta continua: as melhores voltas, que ele usa, são guardadas sempre.
- **Gravar começa desligado** a cada vez que o app abre.

**A página Voltas** (2026-11-30, pedido do dono, que só via as 15 últimas):
- **Todas as voltas:** agrupadas por pista, com os mesmos nomes da análise 3D. A lista tem rolagem própria e só desenha as linhas que aparecem, então aguenta centenas de voltas. No alto, quantas são e quanto espaço ocupam (cerca de 180 KB por volta).
- **Filtros:** pista, carro e só as favoritas.
- **Em cada volta:** a estrela marca como favorita, "Abrir" mostra na análise 3D, "Enviar" (só na versão Colaborador) e a lixeira apaga, depois de perguntar. "Melhor" marca a volta mais rápida de cada carro e classe naquela pista.
- **Limpar voltas:** você escolhe o que fica (as favoritas e a melhor volta de cada carro em cada pista; um carro usado em mais de uma classe guarda a melhor de cada uma). A janela diz quantas voltas ficam, quantas serão apagadas e quanto espaço cada grupo ocupa. Não dá para desfazer. Com nada marcado, ela avisa em vermelho que tudo será apagado.
- **O app nunca apaga voltas sozinho.** Até a 0.1.0-beta.1, ele guardava só as 200 mais recentes e apagava as outras sem avisar. Uma versão antiga, se gravar uma volta, ainda faz isso, até com as favoritas.
- **Favoritas:** ficam em `laps/favorites.json`, junto das voltas. Se o arquivo não puder ser lido, o app não grava por cima dele, e "Limpar voltas" não apaga nada.

**Na análise 3D:** cada volta (A e B) tem ao lado os mesmos botões: estrela, "Enviar" (só na Colaborador) e apagar. As perguntas são as da página Voltas, e as duas janelas se atualizam juntas. Ao apagar a volta A, a análise passa para a mais recente da mesma pista. Na lista, "★" é favorita, "melhor" vem escrito, e uma volta já enviada diz isso.

**Lista de voltas da análise 3D:**
- **Volta A:** agrupada por pista e carro ("Circuito 2 · 1,1 km · 2004 Maserati MC12 S1", ou o número do carro, se o app ainda não souber o nome), com a pista corrida por último no topo.
- **Pistas:** numeradas na ordem em que você correu nelas, e reconhecidas pelo ponto de largada. Apagar voltas pode mudar os números, porque eles seguem as voltas que restam. O número muda igual na página Voltas e na análise 3D. O nome do evento depende da leitura da tela, que fica para a etapa 3.
- **Volta B:** só oferece voltas da mesma pista da A. Ao trocar a A de pista, a B passa para a melhor volta do mesmo carro nessa pista, ou de outro carro, se não houver.

**O que se vê:**
- **Traçado:** a pista desenhada é o traçado da própria volta A, que fica salvo no arquivo dela. Por isso qualquer volta antiga abre a pista em que foi feita.
- **Câmera:** ao trocar de pista, a câmera vai até ela. Na mesma pista, fica onde você deixou.
- **Altura da cortina:** acompanha o tamanho da pista no mapa, 3% do lado maior, entre 3 e 60 m, para a cortina não ficar enorme numa pista curta.

**WebView2:** a janela usa o WebView2, que já vem no Windows 11. Se ele faltar, o app oferece a página para instalar.

### Controle DualSense

A página **Controle** faz o app sentir a pista nos gatilhos adaptativos e nas mãos, num DualSense (ou DualSense Edge), sem o DSX nem o Race Element ([ADR-0026](../docs/adr/0026-gatilhos-e-vibracao-do-dualsense.md)). Ela tem duas partes: os efeitos ao vivo, que seguem o carro pela telemetria (etapa 2), e o laboratório, que testa efeitos e amostras fora do jogo (etapa 1).

#### Efeitos ao vivo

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
  - há uma força geral da vibração do corpo, a mesma das amostras do laboratório;
  - **Voltar ao padrão** refaz os efeitos sem mexer no interruptor;
  - tudo fica salvo nas configurações do app.
- **Testar:** um botão por efeito toca o efeito com os ajustes da página, fora da pista. Os dos gatilhos ficam 3 segundos, e as zebras têm um botão para cada lado. O teste das vibrações de escorregamento sobe da frequência do começo até a máxima nesses 3 segundos.
- **Os efeitos de gatilho do próprio jogo:** se o FH6 tiver efeitos de gatilho próprios, desligue-os nas opções de controle do jogo. Com os dois ligados, o jogo e o app brigam pelos gatilhos e um apaga o outro; o HorizonHaptics dá o mesmo aviso. Ainda não sabemos se o FH6 tem essa opção nem o nome dela.
- **Linha "Último envio dirigindo":** mostra o que o app mandou para o L2 e o R2 com o carro andando e quantos envios fez. Se ela mostra o peso, mas o gatilho não muda, outro programa (o jogo, o Steam) está escrevendo por cima.
- **Quando os gatilhos ficam livres:**
  - nos menus e nas pausas;
  - depois de 2 segundos sem telemetria;
  - ao desligar a função e ao fechar o app.
- **A vibração do próprio jogo:** a vibração clássica, que o jogo manda pelo Steam, soma com a do app. Se ficar forte demais, baixe-a nas opções do jogo.
- **DSX aberto:** a página avisa. Os dois brigariam pelos gatilhos.
- **O status "Ao vivo"** mostra desligado, esperando o jogo, dirigindo ou pausado (gravando o Race Element).

#### Gravar os efeitos do Race Element

Para refazer no app o que o Race Element faz com o DSX, e depois comparar os dois. O app fica no meio do caminho: repassa ao DSX tudo o que o Race Element manda, sem mudar nada do que você sente, e anota cada comando junto com a telemetria do jogo.

1. Deixe o DSX e o Race Element abertos, como sempre, com os efeitos de gatilho do Race Element ligados.
2. Aperte **Começar a gravar** no cartão "Gravar os efeitos do Race Element".
3. No Race Element, nas opções do DSX, troque a porta UDP de 6969 para 6970.
4. Dirija de 5 a 10 minutos: freadas fortes, com e sem travar; saídas de curva com e sem patinar; e um pouco de direção normal.
5. Aperte **Parar** e volte a porta do Race Element para 6969. Sem o app no meio, o que vai para a 6970 não chega ao DSX.

- **Enquanto grava:** os efeitos ao vivo do app ficam parados, e o app não escreve nada no controle. O cartão mostra quantos comandos chegaram. Se nenhum chegar em 15 segundos, ele avisa para conferir a porta.
- **Os arquivos** ficam em `%APPDATA%\ForzaPaddock\diagnostics` (botão **Abrir a pasta das gravações**): `<data>.dsx.jsonl`, com os comandos, e `<data>.fpdiag`, com a telemetria do mesmo trecho.
- **Quanto cabe:** cerca de uma hora. O arquivo de comandos para de crescer em 200 MB, e o repasse ao DSX continua. Na primeira gravação, ele encheu em 13 minutos, porque guardava cada resposta do DSX; agora guarda a resposta só quando ela muda.

#### Laboratório

- **Nada toca sozinho:** o laboratório só escreve no controle quando você aperta Aplicar, Soltar ou uma amostra. Com os efeitos ao vivo ligados, eles tomam o lugar do teste assim que você dirige.
- **Gatilhos (L2 e R2):** escolha um efeito para cada um (freio que endurece no curso, freio com parede no ponto de travar, ABS pulsando, rodas patinando, peso leve no acelerador ou nenhum), a força e, nos que tremem, a frequência. Funcionam pelo cabo e pelo Bluetooth.
- **Vibração do corpo:** oito amostras (zebra de cada lado, asfalto, terra, cascalho, troca de marcha, batida e motor subindo), com a intensidade. Só pelo cabo USB: os dois atuadores tocam como som, nos canais 3 e 4 da placa de som do controle, que precisa estar ligada ("Permitir") e em 4 canais nas configurações de som do Windows. A página avisa quando ela está desligada. Ligá-la não faz o controle tocar som: o app manda silêncio nos canais 1 e 2. Só não a deixe como saída padrão, senão o som do PC vai para o controle.
- **Só os gatilhos:** o app mexe só nos gatilhos. A vibração clássica, a luz e os LEDs continuam com quem já os controla (o Steam Input ou o jogo).
- **Ao fechar:** se o app deixou um efeito nos gatilhos, ele os solta. Se o app travar, tirar o cabo também solta.
- **Escondido:** se o DSX estiver aberto, o HidHide esconde o controle do app, e a página avisa. Feche o DSX; se continuar escondido, desligue o "Device Hiding" no HidHide ou ponha o Forza Paddock na lista de programas liberados.
- **O teste com o Steam:** a página traz o passo a passo. Marque "Reenviar o efeito a cada segundo" para ver se outro programa apaga os efeitos.

O laboratório não grava nada no PC; os efeitos ao vivo guardam só as escolhas do jogador, nas configurações.

### Linhas entre as opções

Em todas as páginas, uma linha fina separa uma opção da outra, e também as voltas, as listas e os links do OBS (2026-11-30, pedido do dono, que em tela cheia não conseguia seguir uma opção do nome, à esquerda, até o valor, à direita). Na lista de voltas, a linha sob o mouse também fica mais clara. No código, o `Stack` desenha a linha entre duas peças com `IRuled` (chave, controle deslizante, lista, cor e caixa de marcar). Uma `Row` ou um `Stack` entra quando tem `Ruled = true`.

### Idioma

Em **Ajustes → Idioma do app**: Automático (o idioma do Windows), Português ou English. O app reinicia para trocar e volta com as caixas ligadas, se estavam. O idioma do jogo não importa aqui.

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
| `ForzaPaddock.exe --preview <pasta> [pasta de voltas]` | Desenha no idioma escolhido em Ajustes (ou em outro, com `--lang pt` ou `--lang en` no fim), com as suas voltas ou as de outra pasta (use uma cópia; só lê). Desenha a janela "Limpar voltas" (`laps-clean.png`) e, na versão Colaborador, a de envio (`collab-send.png`). Desenha em PNG as caixas e cada página da janela, no tamanho normal (`main-<página>.png`), no menor (`narrow-…`) e em tela larga (`wide-…`), com o meio e o fim das páginas longas (e uma imagem por tela nas muito longas, `main-<página>-p1.png`…), com uma corrida inventada, todos os estilos de velocímetro (`speedo-accelerating.png`, `speedo-braking.png`) a barra de delta em oito visuais e momentos (`deltabar-looks.png`), a curva de um motor inventado (`engine-curve.png`) e o servidor do OBS de ponta a ponta (`obs-check.txt`, `obs-frame.png`), para revisar o visual sem o jogo |
| `ForzaPaddock.exe --see-through <arquivo>` | Confere se este PC consegue ler o jogo por trás das caixas. Mostra uma caixinha escura no canto de baixo, à esquerda, por cerca de um segundo, copia a tela com ela e por trás dela, e escreve o resultado no arquivo |
| `ForzaPaddock.exe --ocr <pasta> <imagem>…` | Lê prints do jogo como o app lê a tela (moldura, OCR, regras das telas e dados do site) e grava em `<pasta>` o que entendeu e a caixa de tunes que mostraria |
| `ForzaPaddock.exe --obs-demo <segundos>` | Serve uma barra de delta em movimento na porta 8939 (`/layout`, `/box/delta`), para conferir a página do OBS num navegador sem o jogo |
| `ForzaPaddock.exe --perf-bench <pasta>` | Mede quanto cada caixa do seu preset custa por quadro no tamanho da sua tela, com a corrida inventada: desenhar, pôr na janela (fora de todas as telas, nada aparece) e fazer o PNG do OBS, e quantos milissegundos por segundo isso dá dirigindo. Confere também, pixel por pixel, que as partes guardadas da barra de delta e do radar não mudam a imagem. Lê suas configurações, o preset e os velocímetros; não grava nada seu. Escreve `perf-bench.txt` |
| `ForzaPaddock.exe --obs-bench <pasta>` | Liga as caixas de verdade com a corrida inventada, manda para o OBS na porta 8939 e conta quantas imagens por segundo cada caixa entrega a uma página, só no OBS e também na tela (as caixas aparecem por alguns segundos). Escreve `obs-bench.txt`; não lê nem grava nada seu |
| `ForzaPaddock.exe --pad-probe [arquivo] [--silent-test <nome da placa de som>]` | Procura o DualSense sem escrever nada nele: o lado HID (modelo, cabo ou Bluetooth, tamanho do relatório) e a placa de som. Com `--silent-test`, toca por um segundo, em volume zero, na placa cujo nome contém o texto (por exemplo `"Steam Streaming Speakers"`): confere o código de áudio do Windows sem controle e sem som. Escreve no arquivo ou no console |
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
│  ├─ Telemetry/LapStore.cs       # os arquivos das voltas e as favoritas; nunca apaga sozinho
│  ├─ Telemetry/LapLibrary.cs     # voltas por pista, a melhor de cada carro e o que uma limpeza apaga (regras iguais às de lap.ts)
│  ├─ TextFile.cs                 # grava por um arquivo temporário, para nunca deixar meio arquivo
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
│  ├─ Delta/GhostRadar.cs         # o radar do fantasma: as opções, onde a referência estava neste tempo de volta, e a demonstração
│  ├─ Pad/TriggerEffect.cs        # os 11 bytes de cada efeito de gatilho do DualSense (formatos de Nielk1, MIT)
│  ├─ Pad/DualSenseReport.cs      # o relatório que muda só os gatilhos, por USB e Bluetooth (com o CRC-32)
│  ├─ Pad/TriggerSamples.cs       # os efeitos do laboratório (freio, parede, ABS, patinagem, peso) a partir da força de 0 a 1
│  ├─ Pad/Haptics.cs              # a vibração do corpo: os sons das amostras, feitos aqui, e a mistura nos canais 3 e 4
│  ├─ Pad/LiveFeel.cs             # os efeitos ao vivo: as escolhas do jogador, os gatilhos e a vibração a partir de cada pacote
│  ├─ Pad/DsxCapture.cs           # o arquivo da gravação do Race Element (uma linha JSON por mensagem) e a porta do DSX
│  ├─ Presets/PictureFit.cs       # quando a imagem de uma caixa na tela serve também para o OBS (tamanho e proporção)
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
│  ├─ Pad/DualSenseHid.cs         # acha o DualSense (HID, SetupAPI) e escreve os relatórios dos gatilhos; avisa se o HidHide o esconde
│  ├─ Pad/PadSpeaker.cs           # toca a vibração do corpo na placa de som do controle (WASAPI, modo compartilhado), só enquanto algo toca
│  ├─ Pad/PadLab.cs               # o laboratório e os efeitos ao vivo: procurar, aplicar, soltar; cada pacote vira gatilho e vibração
│  ├─ Pad/PadProbeReport.cs       # --pad-probe: o que o app acha do controle, sem escrever nele
│  ├─ Pad/UdpRelay.cs             # repassa mensagens UDP sem mudar nada, nos dois sentidos, só no 127.0.0.1 e no ::1
│  ├─ Pad/DsxRelay.cs             # a gravação do Race Element: o repasse ao DSX, o arquivo dos comandos e a telemetria junto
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
│  ├─ Ui/LapList.cs               # a lista de todas as voltas, que desenha só as linhas à vista
│  ├─ Ui/LapCleanup.cs            # a janela "Limpar voltas"
│  ├─ Ui/Pages.cs                 # páginas Início, Overlays, Voltas, Conexão e Ajustes
│  ├─ Ui/NotesPage.cs             # página Notas
│  ├─ Ui/Dialogs.cs               # perguntas no visual do app (nome do preset, confirmar)
│  ├─ Ui/SpeedoPage.cs            # página Velocímetro: galeria, prévia ao vivo e editor
│  ├─ Ui/EngineChart.cs           # o gráfico da curva do motor: potência, torque, pontos de troca e faixa ideal
│  ├─ Ui/DeltaPage.cs             # página Delta: mostrar ou não, prévia ao vivo e todas as opções da barra
│  ├─ Ui/EditorWidgets.cs         # peças do editor: controle deslizante, caixa de marcar, lista, cor, seção
│  ├─ Ui/BoxStyleRows.cs          # as opções da caixa de fundo (página Overlays e página Delta)
│  ├─ Ui/PadPage.cs               # página Controle: os efeitos ao vivo e o laboratório dos gatilhos e da vibração do DualSense
│  ├─ Ui/HotkeyField.cs           # o campo onde se aperta o atalho
│  ├─ Speedo/SpeedoPainter.cs     # o desenho de todo velocímetro (no jogo, na prévia e na galeria) e a suavização do ponteiro
│  ├─ Speedo/SpeedoStore.cs       # designs (estilos e os seus), o design em uso, unidades e sensibilidade das luzes
│  ├─ Overlay/DeltaBarPainter.cs  # o desenho da barra de delta (no jogo, na prévia e nas imagens) e as cenas da prévia
│  ├─ Overlay/DeltaBarStore.cs    # o visual da barra, guardado nas configurações do app
│  ├─ AnalysisForm.cs             # janela da análise 3D (WebView2 com a página de src/telemetry3d)
│  ├─ WebView2Host.cs             # DLLs do WebView2 e script da página carregados de dentro do .exe
│  ├─ Screens/OcrReader.cs        # o OCR do Windows (WinRT, pelo pacote Microsoft.Windows.SDK.Contracts, só referência)
│  ├─ Screens/ScreenWatcher.cs    # olha a tela do jogo nos menus, uma vez por segundo, e lê quando algo muda
│  ├─ Screens/SeeThrough.cs       # copia a tela por trás das caixas do app
│  ├─ Screens/CatalogStore.cs     # baixa e guarda os dados do site
│  ├─ Screens/NewsStore.cs        # baixa e guarda as novidades do site (/data/news.json)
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
    - **Escrita nos gatilhos:** só quando o efeito muda, mais um reenvio a cada 1 s com o carro andando. O app compara com o que ele mesmo mandou por último, então um efeito do laboratório fica nos menus até você dirigir.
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
    - **Gravação do Race Element** (`DsxRelay`, `UdpRelay`):
      - escuta na 6970, no 127.0.0.1 e no ::1, e manda cada mensagem para a porta do DSX (`%LOCALAPPDATA%\DSX\DSX_UDP_PortNumber.txt`, 6969 se não houver);
      - as respostas do DSX voltam pelo mesmo soquete para quem escreveu por último;
      - primeiro repassa, depois anota: se o arquivo falhar ou passar de 200 MB, o repasse continua;
      - a resposta do DSX (o mesmo estado a cada comando, só a hora muda) é anotada só quando muda fora a hora (`DsxCapture.ReplyKey`);
      - o aviso de porta inalcançável do Windows (`SIO_UDP_CONNRESET`) fica desligado, para o repasse sobreviver ao DSX fechar e abrir;
      - o arquivo `.dsx.jsonl` tem uma linha de cabeçalho (portas, início e o nome do `.fpdiag`) e uma linha por mensagem: hora UTC em ticks, quem mandou (`re` ou `dsx`) e o texto, ou base64 se não for texto. É o mesmo relógio do `.fpdiag`;
      - o app pausa os próprios efeitos ao vivo (`PadLab.Paused`) até parar;
      - **conferido** sem o DSX nem o controle, com um DSX falso numa porta qualquer: o repasse nos dois sentidos, pelo IPv4 e pelo IPv6, a volta depois de o destino fechar e abrir, a porta ocupada e a porta livre depois de parar.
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
