# App Forza Paddock para Windows

Caixas por cima da tela do jogo ([ADR-0025](../docs/adr/0025-app-de-overlays-no-jogo.md)). **Versão beta (0.1.1-beta.4, 2026-12-12; antes vieram a 0.1.1-beta.3, em 2026-12-05, a 0.1.1-beta.2, em 2026-12-03, e a 0.1.0-beta.1, em 2026-11-30):** o download fica na página [`/app/`](https://forzapaddock.racing/app/) do site, e cada versão é uma release do GitHub feita pelo workflow `app` a partir de uma marca `app-v<versão>` (passo a passo no [RUNBOOK §3e3](../docs/RUNBOOK.md)).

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
- Arraste uma caixa para mudá-la de lugar e puxe o canto de baixo à direita para mudar o tamanho. O velocímetro e a barra de delta mantêm o formato do design enquanto você puxa, e a barra não fica mais estreita que 30% da tela, para os nomes caberem.
- Marque ou desmarque as caixas do preset.
- Cada mudança é salva na hora, sem botão de salvar.

As posições são guardadas como fração da tela, então o mesmo preset serve em qualquer resolução.

### A janela do app

A organização é a do mockup v2 que o dono aprovou em 2026-12-03 (antes era a do Wisp, outro app de telemetria do FH6); o visual é o do site.
- **À esquerda:** uma coluna de ícones com as seções: Início, Overlays, LABS, Notas, Conexão, Controle, Apoie o projeto e Ajustes.
- **Em cima:** o nome da página (com a seção em letras pequenas), o botão **Apoie o projeto** (com um coração; pedido do dono em 2026-12-12), uma pílula com o que o app está recebendo (aguardando o jogo, recebendo, menu ou pausa, porta ocupada) e o botão **Ligar overlays**. Numa janela estreita, o "Apoie o projeto" fica só com o coração (o nome aparece ao passar o mouse); na janela mais estreita, com os nomes do menu à mostra, ele sai do alto, porque o menu tem a mesma entrada logo ao lado.
- **Embaixo:** nas seções com mais de uma parte, uma barra flutuante com uma aba para cada uma; e uma linha que lembra que os dados ficam no PC, mostra a versão (e a versão nova, quando sai uma) e diz se os overlays estão ligados.
- **"i" ao lado das opções:** passar o mouse mostra o que a opção faz.

| Seção | Abas e o que têm |
|---|---|
| Início | O aviso de versão nova, quando sai uma (abaixo); cartões com o preset, a última volta e a conexão, e as **novidades nas listas de referência**: o mesmo resumo da página inicial do site |
| Overlays | **Layout:** o preset em uso (carregar, editar as caixas, testar sem o jogo), cada caixa ligada ou desligada e a lista de presets. **Uma aba por overlay** (Delta, Radar, Pneus, Derrapagem, Carro, Tunes, Notas, Corridas, Velocímetro): se aparece no jogo, o exemplo no meio, mexendo, e as opções ao lado. **Comandos** (era "Pedais" até 2026-12-12): os pedais, o controle e o controle do fantasma, uma aba só para os três (abaixo, em "Controle na tela"). **HUD:** as quatro caixas que fazem o papel da HUD do jogo, uma aba só para as quatro, e o botão "Criar preset HUD completa" (abaixo, em "HUD completa"). **Dinâmica:** o ângulo de drift, a força G e a suspensão, uma aba só para os três, com os recordes de força G do carro em uso (abaixo, em "Dinâmica do carro") |
| LABS | **Análise 3D** das voltas, dentro da janela, e **Voltas**: gravar (botão e atalho), a lista de todas as voltas e as voltas de outros jogadores (abaixo) |
| Notas | As notas sobre os carros e os tunes (abaixo) |
| Conexão | Se o Data Out está chegando, as portas, como ligar no jogo e como usar junto com o SimHub |
| Controle | Duas abas. **DualSense:** o status do controle, os efeitos ao vivo com um botão de teste para cada um, "Testar ao mudar" e como ligar. **Xbox:** o controle que o Windows vê, o caminho até ele e a ligação, um teste para cada um dos quatro motores, o teste com o jogo na frente (8 s) e os efeitos ao vivo (abaixo, em "Controle Xbox") |
| Apoie o projeto | Uma página só (pedido do dono em 2026-12-12): quem faz o app e por quê, o Discord e o gamertag do dono, cada um com um botão de copiar, para mandar opinião, erros e ideias, e os botões de doação, os mesmos do site (Pix, Pix mensal, Ko-fi e a página de apoio do site, no idioma do app). O botão com o coração no alto da janela abre esta página |
| Ajustes | **Geral** (abrir com o Windows, carregar o preset ao abrir, o X manda para a bandeja, só mostrar com o jogo na frente, a pasta dos dados), **Aparência** (a cor de destaque, com sugestões, e o resto do visual), **Idioma**, **Suporte** (gravar diagnóstico) e **Sobre** (a versão, a licença e as peças de outros projetos) |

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
| Carro atual | O nome do carro com o ano, a classe, o PI, a tração e os cilindros; embaixo, o tune provável no carro (nome, tunador e, se o site o lista, o código). Enquanto o app não aprendeu o número do carro, mostra "Carro nº …"; um carro que ainda é palpite ganha um "?" pequeno depois do nome (veja "Save do jogo e notas") | Por 8 s ao trocar de carro, e com o carro parado |
| Tunes do Forza Paddock | Os tunes do site para o carro, com a escolha do Forza Paddock (★) primeiro, a planilha de onde cada um vem (Noa, Kleis, Attax Johnson, Letz…) e o código de compartilhamento. No topo, o tune que está no carro. Na tela de tunes, diz também se o tune mostrado está no site | Nos menus: na lista de carros (o carro marcado, se o site o conhece) e na tela de tunes |
| Carro, tune e notas | O carro marcado, o tune que está nele (se está no site) e as suas notas sobre o carro e sobre esse tune. Na tela de tunes aparece sempre, mesmo sem tunes no site e sem notas escritas; se o app ainda não reconheceu o carro, diz isso (pedido do dono, 2026-12-08) | Nos menus, com um carro que o site conhece, e sempre na tela de tunes |
| Velocímetro | Velocidade, rotação e marcha no visual escolhido na página Velocímetro (abaixo). Não vem no preset padrão, porque o jogo já tem o dele | Dirigindo |
| Próximas corridas | As rotas do campeonato do Horizon Play: feita, agora, próxima ou não corrida, com o desenho, as voltas, os km e o seu melhor em cada uma; na inscrição, o carro mais rápido nas suas voltas, com o botão "Só fora do meta". Abaixo, em "Próximas corridas". Não vem no preset padrão | Entre as corridas de um campeonato, nos menus e com o carro parado |
| Voltas | A volta em que você está e quantas são ("2/3"), ou quanto do sprint já foi ("47%"), com uma barra e quanto falta até a chegada. O total de voltas vem da caixa de próximas corridas; sem ela no preset, "2/–". Abaixo, em "HUD completa", como as outras três caixas da HUD. Nenhuma das quatro vem no preset padrão | Num evento (o relógio da volta correndo). Na linha de cada volta, onde o jogo manda um pacote sem esse relógio, fica como estava, para não piscar |
| Tempos | As linhas de tempo da HUD do jogo: Alvo, Volta, Melhor (do evento) e Tempo (da corrida), e a Última, se você quiser, com um "!" na volta em que você voltou no tempo | Num evento, como as Voltas |
| Posição | A sua posição na corrida ("3º") e, por 4 s depois de uma mudança, quantas posições ganhou ou perdeu | Num evento, como as Voltas, quando o jogo manda uma posição |
| Bússola | Para onde o carro aponta, numa régua ou num anel, com os graus | Dirigindo, também no mundo aberto |
| Ângulo de drift | O ângulo entre para onde o carro aponta e para onde ele vai, numa régua como a da barra de delta ou só o número, com o pico do drift. Abaixo, em "Dinâmica do carro", como as outras duas. Nenhuma das três vem no preset padrão | Durante um drift, e por 1,5 s depois; ou sempre, dirigindo (opção) |
| Força G | Um radar de força G no visual do FH Companion: a força agora, o rastro dos últimos segundos, o máximo que o carro já segurou em cada direção e os recordes dele | Dirigindo |
| Suspensão | Quanto a suspensão de cada roda está comprimida, em barras ou em linhas, as batidas no batente e as rodas no ar | Dirigindo |
| Controle | Os seus comandos desenhados num controle: o controle na sua mão, com todos os botões e os dois analógicos, ou o que o jogo recebe. No desenho do DualSense, do Xbox ou no Minimalista. Abaixo, em "Controle na tela". Nenhum dos dois overlays de controle vem no preset padrão | Dirigindo |
| Controle do fantasma | O que o fantasma fazia no mesmo ponto da pista, no mesmo desenho: acelerador, freio, volante, freio de mão, embreagem e marcha | Num evento, como a barra de delta; sem fantasma, diz "SEM FANTASMA" |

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
- **No jogo:** liga a caixa do velocímetro no preset em uso e escolhe as unidades (km/h ou mph; cv, hp ou kW; com o app em inglês, o cv aparece como "PS", o nome do cavalo métrico em inglês) e os quadros por segundo (60 ou 30). Posição e tamanho se ajustam em Overlays › Editar caixas; a altura segue o formato do design.
- **Luzes:** três controles de sensibilidade (TC, ABS e STAB). Ao lado de cada um, o quanto falta agora para a luz acender. Os valores podem ser guardados para o carro que você está dirigindo. O padrão é TC 0, ABS 100 e STAB 0 (escolha do dono em 2026-12-12; era 50 nos três, os limites medidos): o TC e o STAB acendem mais tarde e o ABS mais cedo. Quem nunca mexeu nos três (50, 50 e 50) passa para o padrão novo uma vez, ao abrir o app; valores escolhidos e os de cada carro ficam como estão.
- **Designs:** os 17 estilos prontos e os seus designs, em miniaturas, numa caixa de cantos arredondados por cima do exemplo, à esquerda (pedido do dono, 2026-12-03), com "Importar…" e "Exportar…" no fim. Os arcos prontos ficam sem caixa atrás, soltos sobre o jogo; a placa e a moldura continuam no editor. As barras se chamam "Barra horizontal" e "Barra vertical". No meio, o design grande, em movimento: a telemetria ao vivo quando você dirige, uma demonstração quando não; no canto de cima dele, "Organizar peças" e "Restaurar padrão" (veja abaixo). À direita, o editor, em sete seções (Geral, Mostrador, Cores, Luz e movimento, Moldura e letra, O que mostra, Extras do Legacy).

**Estilos prontos nunca mudam.** Ao mexer em um, o app faz uma cópia sua ("Brilho neon (meu)"; com o app em inglês, "Neon glow (mine)", pelo nome que aparece na tela) e edita a cópia; se o estilo estava em uso, a cópia passa a ser usada. Cada mudança aparece na hora no velocímetro sobre o jogo e é salva quando você para de mexer.

**Formatos:** mostrador redondo, arco, barra, coluna vertical, painel digital, dois mostradores, Legacy e painel completo.

**Legacy** (pedido do dono em 2026-12-03: igual ao velocímetro do jogo; feito em 2026-12-04 a partir dos prints dele, em km/h, e refeito em 2026-12-05 depois da comparação dele: espaço entre os números, outra letra, marcha fora do centro, LC e ABS de tamanhos diferentes e letras retas).

**A letra:** a Barlow Medium (normal e itálica), a mesma do site. É uma fonte livre (SIL Open Font License 1.1) e vai dentro do app (`src/ForzaPaddock.App/Fonts/`, aviso em `THIRD_PARTY_NOTICES.md`), sem nenhum arquivo do jogo. Cada texto é desenhado como contorno e posicionado pela tinta (o desenho da letra), não pela caixa da fonte, para ficar onde está nos prints. A letra do jogo é mais estreita e mais pesada que a Barlow; por isso, a velocidade e a marcha são estreitadas (82%) e engrossadas com um contorno. O traço fica com 0,085 R na velocidade e 0,037 R na marcha, como nos prints. Só famílias inteiras vão no app: uma SemiBold só itálica saía reta em algumas execuções.

**Medido nos prints,** como parte do raio R do arco:
- **o arco:** um pedaço por milhar, aberto embaixo. Cada pedaço começa logo depois do número (2,5°) e termina num gancho curto para dentro. Um traço fino marca o 0. Vai do 0 ao próximo milhar acima da rotação máxima, como no jogo (9 para um motor que corta perto de 8.300). O começo é mais claro, e a zona vermelha (rosa) é um pouco mais grossa;
- **os cinzas são branco transparente,** como no jogo: nos prints, sobre fundos claros e escuros, o branco aparece na mesma proporção. O arco fica com 29%, a unidade com 52% e os números um pouco menos;
- **a zona vermelha:** começa logo depois do pico de potência do motor, aprendido em cada motor, e vai até o fim do mostrador (veja "Zona vermelha" abaixo). Nos prints, começava perto de 7.490 rpm;
- **os números:** os milhares em pé, pequenos (0,074 R de altura), com o meio a 0,89 R;
- **o ponteiro:** de 0,58 R até o arco, claro na ponta. O rastro de onde ele estava há um instante é um borrão suave, como no print 87;
- **LC e ABS:** dois pedaços de anel iguais, de 0,38 a 0,583 R e de ±1,4° a ±38,5°. Apagados, têm um véu claro na borda de fora que some para dentro. As letras são grossas, com 0,06 R de altura e o meio a 0,485 R, e curvam junto com o anel. ABS acende com a luz de ABS do app. O LC fica sempre apagado, porque não se sabe o que o acende no jogo (decisão do dono, 2026-12-04);
- **a marcha:** num anel de 0,226 R, com o algarismo de 0,245 R de altura centrado pela tinta. Na hora de subir a marcha, pela curva do motor (veja "Troca de marcha"), tudo fica rosa e o anel engrossa, com um brilho fraco;
- **a velocidade:** três algarismos de 0,617 R de altura, com a base a 0,989 R abaixo do centro, e os meios a 0,399 R um do outro (o último a 0,718 R à direita), seja qual for a largura do algarismo. Os zeros da frente ficam em branco a 19% ("022");
- **a unidade** (KM/H ou MPH): de 0,128 a 0,261 R abaixo do centro, terminando a 0,989 R à direita.

A velocidade é cortada, não arredondada, como no jogo: nos prints, o jogo mostrava 219 onde as outras caixas do app mostravam 220. Em mph, só a unidade e o número mudam; o mostrador de rotação é o mesmo. O `--preview` desenha o Legacy nos momentos dos prints (`speedo-legacy.png`).

**Extras do Legacy** (pedido do dono em 2026-12-07: o Legacy precisa das opções que os outros têm; dos três mockups, ele pediu as peças de A e B como opções independentes). Sem nenhum extra, o Legacy fica igual ao do jogo. Cada peça fica na seção "Extras do Legacy" do editor:
- **luzes de troca** (ligadas em "O que mostra"): a fileira de pontos dentro do mostrador, uma **coroa** (arco de luzes de 1,075 a 1,14 R, das 10 às 2 horas) ou uma **barra reta** inclinada como os números (1,62 R de largura, a 1,24 R acima do centro);
- **dois mostradores pequenos** à esquerda, um em cima e um embaixo (raio 0,4 R, a 1,46 R do centro), na mesma linguagem do grande (pedaços com gancho, números, ponteiro com rastro), abertos para a esquerda, com o valor embaixo à esquerda:
  - **turbo:** de −10 psi (o vácuo, mais fino) até os 5 psi acima do maior turbo visto, com uma marca rosa nele;
  - **potência:** na unidade escolhida, em centenas, até pouco acima do pico do motor, com uma marca rosa no pico;
  - **força G:** um ponto mostra para onde o peso do carro é jogado (para cima ao frear, para baixo ao acelerar, para fora na curva), com círculos em 1 e 2 g e um rastro curto;
- **TC e STAB no anel:** mais dois pedaços do anel, dos lados de LC e ABS (de ±39,4° a ±76,5°). TC acende em âmbar; STAB em âmbar no aviso e vermelho na derrapagem;
- **acelerador e freio** (ligados em "O que mostra"): dois arcos finos dentro do mostrador, embaixo à esquerda, com a marca roxa do fantasma;
- **setas da marcha:** uma acima do anel acende na hora de subir; uma abaixo, em azul, na hora de reduzir.

O velocímetro abre espaço para as peças: as luzes por cima o deixam mais alto e os mostradores pequenos, mais largo (a caixa sobre o jogo muda de formato sozinha). O maior turbo e o pico de potência vêm da curva do motor (veja "Troca de marcha") ou do que o carro mostrou desde que você entrou nele. Dois estilos prontos usam as peças: **Legacy Coroa** (coroa em cores clássicas, força G e turbo, pedais, TC e STAB no anel) e **Legacy Instrumentos** (barra nas cores do Legacy acendendo das pontas, potência e turbo, setas da marcha). O `--preview` desenha os dois e cada peça sozinha (`speedo-legacy-extras.png`).

**Painel completo** (o mockup "Painel" da rodada 2, aceito pelo dono em 2026-12-04 como ponto de partida e feito em 2026-12-07): um painel largo (1820 × 376, quase 5 por 1) para a parte de baixo da tela. Da esquerda para a direita e de trás para a frente:
- **borboletas de troca** de fibra de carbono, atrás do capô: a "+" acende em verde na hora de subir, a "−" em azul na hora de reduzir (opção "Setas de troca");
- **o capô,** na cor do fundo, com a borda clara e uma costura na cor de destaque (opção "Placa de fundo");
- **as luzes de troca** num arco sobre o mostrador;
- **o mostrador oval,** com aro de metal na cor da moldura, marcas a cada 250 rpm espaçadas pelo comprimento da curva (as altas não ficam espremidas onde o oval desce), os milhares, a zona vermelha, a marca do ponto de troca na cor de destaque, um brilho do 0 até o ponteiro e um ponteiro fino;
- **dentro do mostrador:** a rotação em número, a velocidade grande, a marcha numa moldura (verde na hora de subir, azul na de reduzir) e TC, ABS e STAB;
- **os lados:** turbo e potência à esquerda, com o acelerador e o freio; à direita, o relógio (com o tempo de volta ou de corrida, a hora do PC embaixo).

Cada peça segue as opções e as cores do design; com a letra "Simples", os números usam a Segoe UI Light e os rótulos a Bahnschrift Light, finas como no mockup. As partes paradas (capô, aro, marcas, números, rótulos) ficam guardadas numa imagem por visual e tamanho, e só o resto é desenhado a cada quadro: na tela do dono, com o painel em metade da largura (1720 px), o desenho caiu de 37 ms para 5 ms. O `--preview` desenha o painel em cinco momentos (`speedo-panel.png`).

**Organizar as peças** (pedido do dono em 2026-12-08: *"na parte de dentro fica livre pra organizar do jeito que cabe, sem distorcer o elemento"*, com uma opção de *"restaurar padrão"*). Em "Organizar peças", cada peça do velocímetro ganha uma caixa tracejada, e o nome dela aparece ao passar o mouse:
- **mover:** arraste a peça. Ela gruda (ímã) nas bordas e no meio do velocímetro e nas bordas e no meio das outras peças, e uma linha mostra onde; com Alt, ela anda sem ímã. As setas do teclado a movem de 1 em 1 (com Shift, de 10 em 10);
- **tamanho:** puxe um canto, use a roda do mouse ou + e −. A peça cresce igual nos dois sentidos, nunca esticada, de 25% a 400% do tamanho do modelo;
- **esconder:** Delete ou o botão direito › Esconder. As escondidas ficam embaixo, em "Escondidas:", e voltam com um clique. Esconder aqui é o mesmo que desmarcar em "O que mostra" (os dois ficam sempre iguais). O conta-giros, o mostrador de velocidade do "Dois mostradores" e as borboletas do Painel não têm opção ali e só se escondem aqui;
- **de volta:** o botão direito põe a peça no lugar ou no tamanho do modelo; "Restaurar padrão" põe todas e mostra de novo as que só se escondem aqui;
- **as peças:** conta-giros, velocidade, marcha (com as setas de troca e a marcha do fantasma), luzes de troca, TC/ABS/STAB, acelerador e freio, e cada valor pequeno sozinho: rotação, potência, turbo e relógio. O "Dois mostradores" tem também o mostrador de velocidade; o Legacy, os dois mostradores pequenos; o Painel, as duas borboletas. O fundo, a placa, a moldura e o capô do Painel não se mexem;
- **a caixa não muda:** quando a primeira peça sai do lugar, o formato do velocímetro fica travado (a caixa sobre o jogo não muda de proporção, mesmo ligando outras opções); dentro dele, as peças vão onde você quiser. Os valores pequenos que ficaram no lugar continuam juntos na linha deles. Trocar o formato (de barra para arco, por exemplo) começa do arranjo do formato novo. Sem nada movido, o velocímetro fica exatamente como antes;
- **onde fica:** no próprio design (no arquivo dele, que vai junto ao exportar). Num estilo pronto, a primeira mudança cria a sua cópia, como qualquer outra opção.

O `--preview` desenha o modo de organizar no Rali, como o modelo põe as peças e depois rearranjado (`speedo-arrange*.png`), e passa pelo mouse e pelo teclado de verdade (arrastar, canto, roda, setas, Delete, a bandeja), anotando cada passo em `speedo-arrange.txt`.

**O que dá para mudar:**
- **Mostrador:** o preenchimento da rotação (contínuo, segmentos, blocos ou traços), os segmentos, a espessura, o início e a abertura do arco, o ponteiro (clássico, linha, cunha, luminoso ou nenhum), as marcas e os números e o degradê. Onde a zona vermelha começa não é escolha: logo depois do pico de potência de cada motor (veja "Zona vermelha" abaixo).
- **Cores:** dez cores, a opacidade do fundo e dez temas de cores prontos.
- **Luz e movimento:** o brilho (que pode acompanhar a rotação), a zona vermelha pulsando, o piscar no limitador, a marcha que "salta" ao trocar e a suavização do ponteiro.
- **Moldura e letra:** moldura (placa, aro de metal, contorno, cantos cortados ou nenhuma), placa de fundo, raio dos cantos, cinco letras (quatro que vêm no Windows e a Barlow, a do site, que vem dentro do app), itálico e o tamanho da velocidade e da marcha.
- **Extras do Legacy:** veja acima.
- **O que mostra:** velocidade e unidade, marcha, setas de troca, rotação em número (no painel digital, o número grande da direita; desligada, a potência ou o turbo ficam no lugar, ou a velocidade e a marcha vão para o meio), luzes de troca (quantas, em que ponto da faixa ideal começam, cores clássicas ou as do velocímetro e se acendem das pontas para o meio), potência, pressão do turbo, acelerador e freio, a luz do TC, a do ABS e a do STAB (cada uma liga e desliga sozinha desde 2026-12-12, pedido do dono; TC e ABS eram uma opção só, e um design salvo antes fica como estava; as que ficam ligadas se juntam, sem buraco, e no Legacy cada pedaço do anel fica no seu lugar, o LC junto com o ABS e o TC só com "TC e STAB no anel"), um relógio (hora do PC, tempo de corrida ou da volta; a hora do jogo não vem na telemetria) e o **fantasma em roxo** (ligado por padrão; veja "Radar do fantasma").

**As luzes**, porque o jogo não diz quando as ajudas agem:
- **TC:** uma roda de tração patina com o acelerador apertado;
- **ABS:** uma roda trava com o freio apertado;
- **STAB:** acima de 25 km/h, uma roda que corre de lado passa do limite de aderência (amarelo: perto de escorregar; vermelho: escorregando).

Os limites partem das medições do FH Companion (veja `THIRD_PARTY_NOTICES.md`). Cada controle dobra o limite (0) ou o corta pela metade (100). Uma luz só acende depois de 80 ms acima do limite e só apaga depois de 250 ms abaixo, para não piscar a cada pacote.

**Troca de marcha pela curva do motor** (pedido do dono em 2026-11-28: seguir o torque e a potência de cada motor, e não porcentagens fixas, porque há motores com muito torque em baixa):
- **O que o app aprende,** só com o Data Out e para cada carro e tune (carro, PI, tração, cilindros e giro máximo):
  - a potência e o torque com o acelerador no fundo, em faixas de 100 rpm. Vale o maior valor de cada faixa, o que ignora os cortes do controle de tração. Embreagem acionada e o limitador não contam;
  - a relação de cada marcha, pelo giro das rodas de tração (rad/s) e não pela velocidade, para a patinada não atrapalhar;
  - onde o motor corta: o topo da curva com o pé no fundo. É dele que vem o piscar do limitador.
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
- **Zona vermelha** (pedido do dono em 2026-12-07: de cada motor, sem controle; não é "onde o motor bate no limite"): começa onde a potência, depois do pico, cai 0,5% abaixo dele (o fim do "topo plano" da curva), em todos os velocímetros. Dali em diante, cada giro a mais dá menos potência.
  - **Nos carros de rua,** a linha vermelha é o giro mais alto que as peças aguentam sem parar: as forças nas peças que sobem e descem crescem com o quadrado do giro, os pistões têm uma velocidade-limite e as molas das válvulas deixam de acompanhar o comando ("flutuação"). O pico de potência fica um pouco abaixo dela, e o limitador fica na linha ou um pouco acima.
  - **No jogo,** o Data Out não manda a linha vermelha. No vídeo do dono de 2026-12-07, ela foi medida no conta-giros do jogo (o ângulo onde o rosa começa) em cinco motores, comparada com a curva que o app aprendeu deles no mesmo momento:

    | Carro                          | Máximo | Vermelho no jogo | Pico aprendido | Regra (cai 0,5%) |
    | ------------------------------ | -----: | ---------------: | -------------: | ---------------: |
    | Alfa Romeo Tipo 33/2 Daytona, V8 |  9.000 |            7.500 |          7.450 |      7.670 (+170) |
    | a mesma Alfa, outro V8          | 12.500 |           10.200 |          9.650 |     10.240 (+40) |
    | #2 Audi Sport quattro S1        |  9.500 |            8.900 |          7.950 |      8.490 (−410) |
    | Mazda Furai, V6                |  8.500 |            6.950 |          6.950 |      7.170 (+220) |
    | Mazda Furai, rotativo           | 10.000 |            9.300 |          8.850 |      9.200 (−100) |

    O pico em si errava de 0 a 950 rpm, sempre para baixo. Uma parte fixa do máximo errava até 1.000 rpm (o vermelho foi de 82% a 94% do máximo). A regra do 0,5% ficou a 40–220 rpm em quatro motores e a 410 no Audi; a fórmula do próprio jogo não é conhecida (talvez venha de dados de cada motor que o Data Out não manda). Os prints de 2026-12-04 batem com o primeiro carro (7.490).
  - **O corte:** o jogo manda como rotação máxima o fim do conta-giros, e cada motor corta abaixo dele. Com o pé no fundo, a potência vai a zero ali. Nas voltas do dono, o corte fica de 450 a 850 rpm abaixo do máximo (o 412 no PI 700 corta perto de 8.250 de 9.000). O app toma como corte o topo da curva com o pé no fundo, quando a curva fica pronta ou quando vê o motor cortando ali (5 pacotes no fundo sem potência, na marcha e sem embreagem). A zona vermelha só sai da curva depois que o corte é conhecido, porque aí a curva já passou do pico. O piscar do limitador começa 75 rpm antes do corte.
- **Curva pronta:** quando a maior parte da faixa de 35% a 97% do giro máximo foi acelerada no fundo, até 88% dele pelo menos, ou até onde o motor foi visto cortando. Até lá, a troca e a zona vermelha ficam em 83% do giro máximo (onde o jogo começava a zona nos prints, num conta-giros até 9.000), e a faixa ideal vai de 70% a 100% disso.
- **Na página Velocímetro,** o cartão "A curva do motor" mostra a curva do último carro dirigido: a potência e o torque, os picos, o ponto de troca de cada marcha, a faixa ideal da marcha em uso e o corte, com a zona vermelha no gráfico. Ele tem um botão para esquecer a curva e aprender de novo.
- **Onde fica:** as curvas ficam em `engines.json`, no PC. O app grava quando o carro muda, a cada 30 s aprendendo e ao fechar.

O FH Companion também tem um ponto de troca aprendido. O método daqui (relações pelo giro das rodas e a comparação de potência antes e depois da troca) foi escrito do zero, a partir da física.

**Fluidez:** a caixa do velocímetro tem um relógio próprio, de 60 (ou 30) quadros por segundo. O ponteiro anda um pouco a cada quadro em direção ao último pacote, e o app só redesenha quando algo na imagem mudou.

### Barra de delta

Pedido do dono em 2026-11-28. Ele viu mockups de três desenhos e escolheu o "A", a régua espelhada; as outras opções viraram escolhas do jogador, inclusive as cores, porque o vermelho do primeiro mockup não estava bem legível. No mesmo dia ele achou a barra "grosseira" e alta demais, e mandou como referência visual uma barra de ângulo de drift. A barra ficou mais fina, mais larga e com a letra da referência.

**O desenho:**
- **duas fileiras de traços finos,** no estilo régua (longos, médios e curtos), com os segundos escritos entre elas (−2, −1,5 … +2) e o zero no meio. Mais rápido fica à esquerda, mais lento à direita. Os traços apagados têm um toque das cores, como na referência;
- **os traços acendem do zero até o delta,** com um brilho suave, mais forte na ponta. Um marcador fino (um "I" com a ponta para fora) mostra o ponto exato;
- **embaixo, a melhor volta da sessão;** em cima, a referência que você escolher. Cada número anda pela régua, o de cima menor;
- **numa linha embaixo de tudo,** como na referência: à esquerda, o nome e o tempo da melhor da sessão; à direita, os da referência de cima; no meio, a volta estimada (o tempo da melhor da sessão mais o delta de agora). Na primeira volta da sessão, a estimativa usa a outra referência e diz qual ("VOLTA ESTIMADA · VOLTA ANTERIOR"), quando cabe entre os nomes; quando não cabe (como com "SEU MELHOR · CARRO DA CLASSE" à direita, desde 2026-12-11), fica só "VOLTA ESTIMADA", porque o nome da direita já diz de onde ela vem. Num sprint, é a chegada estimada;
- **letra:** Bahnschrift na largura normal, que vem no Windows: semibold nos números, fina e um pouco espaçada nos nomes;
- **sem caixa,** com fundo transparente. Cada traço e número tem uma sombra suave, para ler sobre céu claro;
- **passou do fim da escala:** o número para na ponta e uma seta dupla pisca do lado de fora.

**As referências:**
- **Melhor da sessão:** a sua melhor volta (ou corrida, num sprint) com este carro e classe nesta rota desde que o app abriu. Fica só na memória. A sessão começa quando o app abre, para não zerar a cada reinício de corrida (sugestão do agente, a confirmar).
- **Seu melhor com este carro:** a melhor de sempre, a mesma referência guardada no PC que o delta já usava.
- **Seu melhor com qualquer carro da classe:** a mais rápida das suas referências guardadas nesta rota, com qualquer carro da mesma classe do carro de agora. Até 2026-12-08 valia qualquer classe; o dono: *"não faz sentido eu rastrear qualquer carro de qualquer classe"*.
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
- **A pista inteira vista de cima,** com o norte para cima (ou girada para caber maior, abaixo). O desenho sai de uma volta (ou corrida) desta rota que o app já tem: a da sessão, a anterior, a sua melhor com este carro, com qualquer carro da classe ou a importada. Numa rota que você nunca correu, o mapa se desenha enquanto você anda. Não lê a tela.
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
- **Na aba Radar:** ligar o radar no preset, o modelo (Minimapa ou De perto), de quem é o fantasma (por padrão, a melhor da sessão; ou a mesma referência de cima da barra, seu melhor com este carro, com qualquer carro da classe, a volta anterior, a volta importada) e a cor do fantasma. Só no minimapa: zoom do mapa (a pista inteira ou seguindo o carro), do carro até a borda, girar a pista para caber maior, tamanho das bolinhas, comparar setores com, setores coloridos, tempos, possível melhor e "Somar a referência aos fantasmas escolhidos". Só no de perto: quanto ele vê à frente (25, 40 ou 80 m), o traçado, as linhas de distância e os números. As opções do outro modelo somem enquanto ele não está escolhido. Uma prévia mostra o radar ao vivo num evento, ou numa volta inventada.
- **Configurações antigas:** a referência e a cor guardadas antes de 2026-12-04 (a referência da barra e o ciano) ficam para trás; o radar volta ao padrão novo (melhor da sessão, roxo).
- **Lugar:** à esquerda, com 15% por 30% da tela, no fundo das caixas comuns. Atualiza com elas, cerca de 32 vezes por segundo.

**Nos velocímetros e nos pedais** ([ADR-0029](../docs/adr/0029-fantasma-minimapa-e-setores.md), etapa 2, 2026-12-04; o dono notou que o fantasma ainda não aparecia no velocímetro):
- **De que momento:** o que o fantasma fez **no mesmo lugar da pista** em que você está agora (decisão do dono): o giro, a marcha, a velocidade e os pedais dele ali. Funciona mesmo com o fantasma longe. O mapa continua mostrando onde o fantasma está no mesmo tempo de volta.
- **Qual fantasma:** o do radar (aba Radar: por padrão, a melhor volta da sessão; as marcas aparecem a partir da segunda volta). Mesmo com a caixa do radar desligada, a escolha dela vale. A cor também é a do radar.
- **No velocímetro** (pedido do dono): uma **ponta roxa** na borda dos mostradores redondos, no giro do fantasma (e outra na velocidade, no mostrador de velocidade do formato Dois mostradores). Nos outros formatos, uma **linha roxa fina** no giro. A marcha do fantasma num quadradinho roxo no canto da marcha, a velocidade dele em roxo depois da unidade, e a rotação, a potência e o turbo dele em roxo depois dos seus, quando esses números estão ligados. Nas barrinhas de acelerador e freio, um traço roxo. Sem a palavra "fantasma": o roxo já diz de quem é. Desliga em Velocímetro › O que mostra › "Fantasma (em roxo)".
- **Nos pedais** (sugestão aprovada pelo dono): um traço roxo fino em cada barra, no nível do fantasma, e no gráfico o acelerador dele em roxo cheio e o freio em roxo tracejado (só onde ele freia, para não correr um tracejado pelo chão). Cada forma liga sozinha, e há a opção de mostrar só o freio do fantasma (Comandos › Pedais › Como aparece).
- **Os dados:** desde esta versão, cada ponto das voltas guardadas (a cada 5 unidades) leva também a velocidade, o giro, a marcha, o acelerador, o freio, a potência e o turbo (`LapSample`). Entre dois pontos, os valores são a média ponderada dos dois; a marcha é a do ponto mais perto. Uma volta importada (`.fplap`) já traz tudo.
- **O volante, a embreagem e o freio de mão** (desde 2026-12-12, para a caixa de controle do fantasma, pedido do dono): cada ponto leva também esses três. O volante fica no arquivo mesmo em 0, para separar "reto" de "não gravado"; a embreagem e o freio de mão soltos (0, quase a volta toda) não são escritos, para o arquivo não crescer à toa. Uma volta importada traz o volante desde a primeira versão do arquivo e a embreagem e o freio de mão desde a versão 2 (2026-12-03). Nada disso vai para o site: o envio dos colaboradores manda o arquivo da volta gravada, que não mudou.
- **Melhores voltas de antes:** uma melhor volta guardada antes de 2026-12-04 não tem esses valores, e uma de antes de 2026-12-12 não tem o volante, a embreagem e o freio de mão. Se a mesma volta estiver gravada em LABS › Voltas (botão de gravar ligado na época), o app completa a melhor volta com a gravação ao abrir e guarda de novo, uma vez só (`Telemetry/ReferenceFill.cs`). Sem a gravação, ela continua valendo para a barra, o mapa e os tempos, mas sem o que lhe falta, até você bater esse tempo.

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
- **Cor da caixa** (a opacidade do fundo fica na aba de cada overlay desde 2026-12-08, abaixo);
- **Borda:** com ou sem, a espessura (0,5 a 6 px) e a cor;
- **Faixa lima à esquerda,** como no site. Desligada desde 2026-12-04: o dono achou que ela polui o visual. Quem quiser liga de novo;
- **Cantos:** 2 px por padrão, como no site (o dono escolheu cantos retos), até 12 px.

Sem caixa, ou com uma caixa clara (menos de 55%), os textos ganham uma sombra para ler sobre o jogo. A barra de delta tem a própria caixa, com as mesmas opções (a opacidade da caixa inteira também), na página Delta. O velocímetro já tem fundo e moldura no design dele.

**A opacidade de cada caixa** (pedido do dono, 2026-12-08: *"Tem coisas que eu quero que tenha mais opacidade, como a caixa do overlay de tunes e outras com menos como o minimapa"*): na aba de cada overlay, **"Opacidade só desta caixa"** solta a caixa da opacidade comum, e **"Opacidade desta caixa"** (50% a 100%) dá a dela. Desmarcado, a caixa volta a seguir a comum. Vale para as caixas comuns e para o radar e minimapa. O velocímetro, que nunca seguiu a comum, ganhou **"Opacidade do velocímetro"** (100% = como antes); a barra de delta já tinha a dela. Vale na tela, no OBS e nas prévias. Fica guardado na própria caixa de fundo (`ownOpacity` em `app.json`).

**A opacidade do fundo de cada caixa** (pedido do dono, 2026-12-08: _"a opacidade do background do overlay, configurar individualmente na sua página de configuração. E daí pode até tirar essa configuração da página inicial do overlay"_): logo abaixo, **"Opacidade do fundo"** (0% a 100%; só o fundo, os textos e desenhos não mudam) é sempre só daquela caixa, nas caixas comuns e no radar e minimapa. Saiu do Layout: cada caixa começa com o valor que era o de todas. Com "Fundo: Sem caixa" no Layout, fica apagada. A sombra dos textos segue o fundo de cada caixa (abaixo de 55%, os textos ganham sombra). O velocímetro e a barra de delta já tinham a deles. Fica em `ownBackground`, na caixa de fundo de `app.json`.

### Leitura da tela (caixas de contexto)

Nos menus, com o jogo na frente e um preset com a caixa "Tunes do Forza Paddock" ou a caixa "Carro atual" carregado, o app olha a tela cerca de uma vez por segundo. Com a caixa "Próximas corridas", olha também com o carro parado, e mais rápido (a cada 0,35 s, por poucos segundos) numa inscrição que não foi lida inteira (abaixo, em "Próximas corridas"). Quando algo muda, ou a cada 3 segundos com ela parada, lê a tela com o OCR que vem no Windows. A imagem fica só na memória: não é salva nem enviada.

**Numa lista de carros** (desde 2026-12-12): enquanto há um cartão com a moldura verde-limão, o app olha só aquele cartão a cada 0,4 s, copiando só uma faixa da tela em volta dele (o cartão e mais um cartão e um quarto de cada lado, numa imagem guardada de uma olhada para a outra; uma moldura fora da faixa volta à leitura da tela inteira). Se a moldura está no mesmo lugar e o cartão parece igual (cerca de 2 mil pontos dele comparados), nada é lido. Se a moldura andou ou o cartão mudou, o OCR lê só o cartão recortado, não a tela inteira. Uma moldura de outro tamanho, uma que sumiu ou um cartão que o recorte não nomeia voltam à leitura da tela inteira, que decide o que há na tela. Assim o app sabe qual cartão estava marcado quando a lista fechou: o carro escolhido (abaixo, em "O número de cada carro"). Nessa olhada, só saem da captura as caixas que estão em cima do cartão, e só quando a leitura dos tunes ou da planilha está ligada; as outras são pintadas de preto. Falta conferir no jogo: o custo de copiar essa faixa a cada 0,4 s em 3440 × 1440 com o OBS, a animação do cartão ao trocar de carro, e quando o Data Out manda o número novo depois da lista (no Autoshow, na garagem e num campeonato).

**O app lê o jogo por trás das próprias caixas:**
- **Por que elas não podem ser lidas:** a faixa verde-limão da caixa parecia a moldura de um cartão, e a caixa lia o próprio texto. Ela ficava presa no carro anterior (visto pelo dono em 2026-11-27).
- **Por que não basta pintá-las de preto:** uma caixa em cima do nome do carro ou do tune escondia o que o app precisa ler. Ela sumia, o app voltava a ler e ela reaparecia, sem parar (visto pelo dono em 2026-12-01).
- **Como funciona:** só no instante da cópia, o Windows deixa as caixas fora da captura (Windows 10 2004 ou mais novo). Elas continuam aparecendo nos prints. Num Windows mais antigo, o app as pinta de preto, e elas ainda podem piscar ao trocar de carro se estiverem em cima do cartão.
- **Só quando precisa:** cada vez que uma caixa sai da captura, ela some também do que transmite ou grava a tela (Moonlight, OBS). Com o carro parado no mundo, a tela muda o tempo todo e o app lê uma vez por segundo: a caixa de próximas corridas piscava ali (visto pelo dono em 2026-12-04). Por isso só saem da captura as caixas que podem cobrir o que a caixa de tunes e a de notas leem, e só enquanto essa leitura está ligada. A caixa de próximas corridas fica ao lado das listas do jogo e só é pintada de preto na cópia.
- **Comparar sem ler:** para saber se algo mudou, o app compara cerca de 77 mil pontos da tela (em 3440 × 1440) e ignora as áreas das caixas.
- **Tolerância:** uma leitura ruim não esconde a caixa. O app lê de novo logo em seguida e só esconde na segunda falha seguida.

**Telas que ele conhece hoje** (pelos prints do dono, com o jogo em inglês, em 2026-11-27):
- **Lista de carros** ("My Cars", e "Car Select" antes de um evento): o app acha a moldura verde-limão do cartão marcado e lê o modelo e a linha "ano e marca". A moldura precisa ter dois lados da mesma altura, ligados em cima e embaixo, e ser vazada por dentro, com os cantos arredondados. Por isso um carro verde-limão ou a faixa de uma caixa não contam. Sem moldura, vale o carro atual na barra de cima.
  - **Com moldura, a barra de cima nunca substitui o cartão** (desde 2026-12-08): ela mostra o carro que você dirige, não o marcado. Era por isso que a M2 aparecia como a M3 GTS dirigida antes (prints do dono).
  - **Cartão não lido:** nos cartões da fileira de cima, o OCR da tela inteira muitas vezes perde o nome. O app então lê só aquele cartão, recortado e aumentado duas vezes.
  - **Nome curto demais:** o OCR do Windows nunca lê um "M2" sozinho, em nenhum tamanho. Sem o modelo, o app usa o ano, a marca e a raridade do cartão ("Rare", "Epic", "Forza Edition"…), e só aceita se um carro só do catálogo bater.
- **Tela de tunes:** o nome do tune no topo do painel da esquerda, o carro logo abaixo e o criador acima de "Tuner Rank".
  - **Modelo não lido** (desde 2026-12-08, a M3 1997 do dono): o OCR também não lê um "M3" sozinho. O modelo só conta quando está colado na linha do ano (uma ou duas linhas); senão vale o ano e a marca. Sem raridade nesta tela, quando há mais de um carro daquele ano e marca, decide o tune da tela (se está no site para um deles) ou o cartão marcado na lista de carros nos 10 minutos antes.
- **Barra de cima:** classe, PI e o carro atual ("A 700 2010 Lamborghini…"), nas duas telas.

O nome lido é comparado com os carros do site: mesmo ano, e as palavras de marca e modelo. Um cartão que corta o nome ("GO LP 670-4 SV", ou "…" no fim) ainda é reconhecido. Desde 2026-12-08 a comparação aceita as trocas comuns do OCR (0 e O, 1, I e L, espaços sumidos como em "M3GTS") e, entre edições do mesmo carro, desempata pela raridade do cartão. Se o app não tiver certeza, a caixa não aparece na lista de carros. Conferido nos prints do dono e nos 681 carros do catálogo (nome inteiro, sem espaços e cortado): nenhum carro errado.

**Dados do site:** o app baixa ao abrir o mesmo arquivo que o buscador de tunes do site usa (`/data/browse.json`), já sem as fontes pendentes e sem os tunadores que pediram para sair. A última cópia fica em `%LOCALAPPDATA%\ForzaPaddock\browse.json` e serve sem internet. As novidades do Início vêm do `/data/news.json`, o resumo da página inicial do site (`src/lib/news.ts`), baixado ao abrir e de novo ao voltar ao Início depois de uma hora.

**Falta:** as telas com o jogo em português, porque os rótulos mudam.

### Próximas corridas

[ADR-0030](../docs/adr/0030-overlay-de-proximas-corridas.md), feito em 2026-12-04 e **ainda não testado no jogo**. A caixa mostra as rotas de um campeonato do Horizon Play, uma por quadro. Não vem no preset padrão: ligue em Overlays › Layout ou na aba Overlays › Corridas. É ela também que dá à caixa de voltas o total de voltas da corrida (desde 2026-12-10, veja "HUD completa").

**De onde vêm as rotas.** O app lê duas telas do jogo sem depender das palavras dele, então vale para qualquer idioma (pedido do dono: *"não dá pra generalizar pelo contexto?"*):
- **a inscrição:** duas ou mais rotas uma embaixo da outra, cada uma com os km logo abaixo, e uma fração em cima ("2/3") que diz em qual corrida você entra. Quando o OCR pega menos rotas que o total da fração (a tela deslizando), o total vem da fração, cada rota vai para o seu lugar pela altura e o lugar não lido fica vazio (desde 2026-12-09; antes a leitura virava um campeonato menor). A fração precisa começar pouco à esquerda das rotas e dizer no máximo 2 corridas a mais do que as lidas: assim o "A 718" do carro na barra de cima não vira "7/8". Uma rota sozinha só vale com o seu "1/1". A classe vem da cor do quadradinho ao lado da fração; só a cor da classe A foi conferida em print;
- **a tela antes da largada:** uma linha curta com a fração ("Event 2/3"), o nome da rota no alto e as voltas e os km de uma volta. A classe vem das linhas "A 700" da lista de pilotos, pela maioria. Só a classe e o PI são lidos: os nomes dos pilotos nunca são lidos nem guardados;
- **o nome lido** é comparado com as 91 rotas de `routes.json` em três passos: o nome inteiro; o nome com pequenos erros do OCR; só as palavras próprias ("Daikoku"), com o tipo da própria linha (com voltas, é circuito). Um nome que não bate com nenhuma rota fica de fora.

**O estado de cada rota:**
- **os estados:** feita (✓), agora (borda lima), próxima e não corrida. Quem entra no meio do campeonato vê as rotas de antes como não corridas;
- **a chegada:** a rota de agora vira feita quando a distância percorrida chega às voltas × uma volta (cerca de 5.920 unidades), e a seguinte vira agora. A tela antes da largada acerta os estados de novo;
- **o fim:** o campeonato acaba 3 minutos depois da última corrida, depois de 30 s andando no mundo aberto, quando a garagem ("My Cars") ou a tela de tunes aparece depois da largada, ou sem uma tela nova por 5 minutos. Uma inscrição que nunca começou acaba em 3 minutos. Até 2026-12-08 eram 90 s no mundo aberto, sem a garagem nem a tela de tunes, 10 minutos sem tela nova, e a inscrição esperava 10 minutos: num campeonato que acabou por falta de jogadores, a caixa ficava presa (visto pelo dono);
- **telas que não voltam atrás:** os resultados depois de uma corrida podem ser lidos como a tela antes da largada. Uma leitura assim nunca traz de volta uma corrida feita nem um campeonato acabado, e não conta como tela nova. Sem uma rota conhecida, essa tela também não começa um campeonato (desde 2026-12-08);
- **sprint é sprint:** o tipo da rota reconhecida vence o número de voltas lido. Um número solto na linha de um sprint fazia o desenho fechar com uma reta entre a chegada e a largada (visto pelo dono em 2026-12-08);
- **a inscrição guardada:** o app guarda a última inscrição lida à parte, por 10 minutos. Se a tela antes da largada não bate com o campeonato da caixa (a inscrição foi lida pela metade, rápido demais, ou o campeonato foi esquecido enquanto você escolhia o carro), ela pega as rotas dessa inscrição quando as duas concordam: o mesmo número de corridas, a mesma rota naquele lugar e nenhuma diferente. Antes de 2026-12-09, a caixa ficava só com a rota daquela corrida (o dono viu isso depois de escolher um carro novo). A inscrição de um campeonato que acabou, ou que começou e foi deixado, não fica guardada. Uma leitura mais curta e sem a fração só completa o campeonato da caixa: cada rota vai para a mesma rota ou para um lugar ainda vazio, na ordem;
- **leitura mais rápida na inscrição:** enquanto ela não foi lida inteira, o app lê a tela a cada 0,35 s, por até 2 s depois dela e no máximo 5 s seguidos, e só com esta caixa no layout. A tela antes da largada e os resultados ficam no ritmo de sempre;
- **um circuito lido como sprint** (rota não lida) termina depois de uma volta; nas voltas que faltam, o campeonato conta como visto e não é esquecido;
- **registro:** com esta caixa no layout, o app anota em `diagnostics\races-<data>.txt` as telas de campeonato lidas, quando a leitura da tela liga e desliga (e por quê) e cada decisão (campeonato novo, rotas tiradas da inscrição, corrida terminada e por quê, campeonato esquecido e por quê). Só ids de rota e números, nunca o texto da tela, que tem os nomes dos pilotos. Uma fração vista e não aceita aparece com o motivo; cada linha tem o dia e a hora. Um arquivo por vez que o app abre, até 20.000 linhas; ficam os 10 mais novos, só neste PC (`Screens/RacesLog.cs`). É ele que diz, num relato, por que uma rota faltou.

**Cada quadro:**
- o desenho da rota, com a largada e o sentido. Vem da sua volta mais rápida ali; sem volta, do traçado de `routes.json` nas 14 rotas com os pontos em ordem; nas outras, o quadro mostra só o nome;
- o nome, circuito ou sprint, as voltas e o comprimento (em km, ou em mi com o velocímetro em mph, desde 2026-12-11);
- o seu melhor ali com o último carro que você dirigiu: a volta, num circuito, ou a corrida inteira, num sprint.

**Carro sugerido** (na inscrição; sugestão do agente, a partir do pedido do dono):
- **quais carros:** os cinco mais rápidos nas suas voltas guardadas, na classe do campeonato. Quando a classe não foi lida, vale a do último carro, e o título diz isso;
- **a conta:** para cada carro, o melhor tempo em cada rota, somado. Num circuito, conta a melhor volta × as voltas da corrida. Desde 2026-12-08 uma linha acima da lista explica o número ("Seu melhor em cada rota, somado nas 3 corridas"): o dono não entendeu o "7:08.1" sozinho;
- **a ordem:** primeiro os carros com tempo em todas as rotas, com a diferença para o primeiro; depois os que têm só algumas ("2 de 3 rotas");
- **a etiqueta META** marca os carros que estão nas listas meta+ ou meta do site naquela classe;
- **só nomes confiáveis** (desde 2026-12-12; o dono via um Saleen S7 LM, carro S2 de fábrica, entre os seus carros da classe A): um carro provado (por você, pela tela de tunes, pela lista de carros com a barra de cima concordando ou ao sair dirigindo) aparece com o nome; um palpite (só o cartão da lista, ou pelo save) ou uma ligação antiga, com um "?" pequeno depois do nome, como na caixa "Carro atual"; um palpite que as suas próprias voltas desmentem, ou um número sem carro, aparece como "Carro nº …", apagado, e sem a etiqueta META. Desmentir é ter a maioria (mais da metade) das voltas daquele número numa classe abaixo da classe de fábrica do carro e de todas as classes em que o site lista tunes dele (sem tune no site, uma classe abaixo da de fábrica ainda vale); uma volta só, com o carro rebaixado para um evento, não desmente. A lista continua com os carros pelas classes em que você correu com eles.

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
- os nomes, o "?" e o "Carro nº …" da sugestão (2026-12-12);
- o jogo em português.

### HUD completa

Pedido do dono em 2026-12-10: *"Criar overlays para servirem como total substituição do hud do jogo, mas naquele estilo modular. Criar uma pra cada elemento que não temos hoje que pode subsituir a hud original."* Feito no mesmo dia e **ainda não visto no jogo**. São quatro caixas novas: **Voltas**, **Tempos**, **Posição** e **Bússola**. Cada uma se liga, se posiciona e tem a opacidade dela, como as outras. Com o minimapa (aba Radar) e o velocímetro (o estilo Legacy é o do jogo), elas podem ficar no lugar da HUD do jogo. O resto desta seção é sugestão do agente, a confirmar com o dono.

**A aba Overlays › HUD** (uma aba para as quatro: com quatro abas a mais, a barra de abas não cabia na janela mais estreita):
- **Criar preset HUD completa:** cria um preset novo, "HUD Forza Paddock" ("HUD Forza Paddock 2", "3"… se já há um preset com esse nome, em maiúsculas ou minúsculas, ou um arquivo de preset com ele), escolhe esse preset e o carrega. Os outros presets não mudam. O "i" ao lado diz o que o preset traz, o que desligar no jogo e o que fica sem substituto (abaixo);
- **a escolha da caixa:** uma fileira de botões (Voltas, Tempos, Posição, Bússola). Embaixo, o mesmo que a aba de cada overlay tem: se aparece no jogo, o exemplo mexendo, as opções com o "i" e a opacidade dela;
- **o exemplo:** a telemetria ao vivo quando você dirige; senão, a corrida inventada de 3 voltas, mexendo, com ultrapassagens. Em "Editar caixas", um momento da volta 2 de 3.

**Onde o preset põe cada caixa** (frações da tela, como a HUD do jogo em 16:9; ajustadas olhando o `hud-preset*.png` do `--preview`):
- Voltas, Tempos e Posição no alto à esquerda, uma embaixo da outra, com a mesma largura (13% da tela), como as linhas do jogo. Os Tempos têm 12,5% da altura para as quatro linhas, cada uma do tamanho de uma linha do jogo (em 3440 × 1440, faixas de cerca de 41 px a cada 45 px, como no quadro das gravações do dono), e a Posição, a altura de uma dessas linhas;
- o minimapa (a caixa do Radar) embaixo à esquerda (14% × 30%), com a Bússola logo acima. O minimapa repete alguns tempos da caixa de tempos: dá para escondê-los na aba Radar, em "Tempos embaixo do mapa";
- **a caixa de próximas corridas,** no lugar dela, a coluna da direita: é ela que dá o total de voltas (abaixo, em "Voltas"), e só aparece entre as corridas, nos menus e com o carro parado. Dá para tirá-la do preset; a contagem fica então "2/–";
- o velocímetro embaixo à direita, sob a coluna das corridas, com 15% da largura. A altura segue o design: o design padrão termina dentro da tela até 21:9. Um design mais alto, como o Legacy, passa um pouco da borda de baixo em 21:9 (2560 × 1080, 3440 × 1440); aí é só subir a caixa em "Editar caixas".

**Ligada num preset seu,** cada caixa da HUD vai para um lugar que não fica em cima das caixas que aparecem junto com ela (os lugares do preset da HUD cairiam sobre a caixa do carro do preset padrão e atravessariam o radar), nem da lista dos carros do jogo ("Time Splits", no alto à direita), que continua ligada:
- Voltas, Tempos e Posição no alto à esquerda, uma embaixo da outra, entre a caixa do carro e a barra de delta do preset padrão (12% da tela de largura, a altura do preset da HUD). Embaixo delas só fica a caixa de notas, que aparece nos menus, nunca num evento;
- a Bússola logo abaixo do lugar do radar (que vai de 44% a 74% da altura), acima da caixa de pedais.

Nenhuma vem no preset padrão. No OBS, os links são `/box/laps`, `/box/times`, `/box/position` e `/box/compass`.

**O que desligar no jogo,** em Configurações › HUD e jogabilidade › HUD (os nomes como aparecem no jogo em inglês):

| Opção do jogo | O que ela esconde | O que fica no lugar |
|---|---|---|
| "Lap Time and Position" | as voltas ou o progresso, os tempos e a posição | Voltas, Tempos e Posição |
| "Speedometer" | o velocímetro | o velocímetro do app (o estilo Legacy é o do jogo) |
| "Map" (opcional) | o minimapa | o minimapa (aba Radar), nos eventos, e a Bússola, no lugar do N do mapa, também no mundo aberto. Deixe o do jogo ligado se quiser ver os outros carros, que o nosso não mostra |

**O que fica sem substituto,** porque o Data Out não manda esses dados:
- **os outros carros:** a lista do alto à direita com os carros, as posições e as diferenças entre eles ("Time Splits"), o radar de proximidade e os nomes sobre os carros. O Data Out manda só o seu carro e a sua posição, nunca os outros; pelo mesmo motivo, o minimapa do app não mostra os outros carros. Deixe "Time Splits" ligado no jogo e, se quiser ver os outros carros no mapa, o "Map" também;
- **o mapa do mundo aberto,** com as estradas, o GPS e a distância até o destino: o Data Out não tem mapa nem rota. O minimapa do app só aparece num evento e é desenhado com as suas voltas;
- **as habilidades, as notificações, a contagem da largada** (os pacotes vêm zerados até o "GO"), **os marcadores de checkpoint e de chegada,** as pontuações de radares, zonas, saltos e drift e os avisos da ANNA e do Forza LINK;
- **o motivo de uma volta não valer:** o jogo marca a volta com rewind, batida ou Auto Drive ("LAP TIME FLAGGED"). O app só vê o rewind.

**Na linha de cada volta,** o jogo manda um pacote com o carro e sem o relógio da volta (nas gravações do dono, os pacotes com o relógio de um lado e do outro da linha ficaram de 23 a 201 ms um do outro). Ali, Voltas, Tempos e Posição ficam com a leitura de antes, com os mesmos números, por até 0,3 s depois do último pacote com o relógio; só o rumo segue o carro. Nunca para outro carro, nem depois de o relógio da corrida voltar (os menus no meio da corrida o mandam como 0; um reinício; o evento seguinte), nem num evento que começou depois. Passando as três gravações com eventos no relógio das caixas, a caixa de voltas piscaria 32 vezes se seguisse só o relógio da volta, como a barra de delta e o radar ainda fazem; assim, nenhuma. Um pacote sem o carro (numa linha dos Rivais, uma gravação tem 1,3 s deles; um rewind) ainda esconde todas as caixas, como antes.

**Voltas:**
- **num circuito:** o título VOLTAS e "2/3", como o jogo: "0/3" no grid, antes de passar pela linha, e "1/3" a partir dela (medido nas gravações do Data Out do dono e no vídeo dele de 2026-12-05). Sem o total, "2/–", como o jogo mostra nos Rivais ("1/-");
- **num sprint:** o título vira PROGRESSO e o número, "47%" (cortado: 100% só na chegada);
- **circuito ou sprint:** vence o que o próprio jogo mostra. O jogo contando voltas, ou o relógio da volta 0,5 s ou mais atrás do da corrida, é um circuito: nele, o relógio da volta recomeça na linha. Passada a linha (mais de 100 das cerca de 5.950 unidades de uma volta), o jogo sem contar voltas e os dois relógios ainda juntos (a menos de 0,05 s um do outro) é um sprint. Isso corrige também o campeonato quando ele fala de outra corrida (a seguinte, um sprint reiniciado, um número solto lido como voltas). Passando as gravações do dono pela sessão (6 circuitos e 4 sprints), nenhum pacote de circuito depois da linha cumpriu a regra do sprint, e nos sprints todos a cumpriram a partir das 100 unidades. Antes disso (no grid e logo depois da linha), vale o campeonato (abaixo); sem ele, uma volta ou um sprint inteiro desta rota que o app já guardou. Numa rota nova e fora de um campeonato, a caixa mostra o progresso até a linha; dali, num circuito, vira "1/–", e num sprint continua no progresso, já sabendo que é um sprint;
- **o progresso:** pela distância percorrida (DistanceTraveled), que é 0 na linha e negativa no grid. A volta tem o comprimento medido entre duas linhas neste evento; antes disso, o de uma volta guardada desta rota, ou as cerca de 5.950 unidades que toda volta do jogo tem. Num sprint, sempre as 5.950: uma corrida guardada começa no lugar dela no grid, atrás da linha;
- **a barra** (opção "Barra de progresso", ligada): um pedaço por volta quando o total é conhecido, senão uma barra só, com a volta ou o sprint. Só no visual Forza Paddock;
- **"faltam 1,5 km"** (opção "Quanto falta", ligada): até a chegada, pelo traçado de uma volta sua (ou de um sprint inteiro) guardada nesta rota; num circuito, só com o total de voltas. Em km e m, ou em mi e ft com o velocímetro em mph. Fica ao lado do número, ou na linha do título quando não cabe;
- **o total de voltas só vem do campeonato, pela caixa de próximas corridas:** o Data Out não diz quantas voltas a corrida tem. O app só acompanha o campeonato do Horizon Play (lê a inscrição e a tela antes da largada com o carro parado; veja "Próximas corridas") com a caixa "Próximas corridas" no layout, porque a tela só é lida com ela no preset (item 7 do [ADR-0030](../docs/adr/0030-overlay-de-proximas-corridas.md)). Por isso o preset da HUD já a traz (sugestão). Sem ela no layout, ou fora de um campeonato lido (Rivais, eventos solo, uma corrida avulsa), o total fica "–" ("2/–");
- **qual corrida do campeonato:** a corrida "agora" dele dá o total e o tipo. O app a toma quando uma corrida começa (o relógio da volta correndo com o da corrida abaixo de 1 s: uma corrida nova ou um reinício), ou quando ainda não tem uma (o app aberto no meio da corrida). Ela vale até a próxima largada: nas linhas de cada volta, numa pausa pelos menus (mesmo passados os 20 s depois dos quais o campeonato pode dar a corrida por terminada) e quando o campeonato passa para a seguinte, um pouco antes da chegada. Como na caixa de corridas, qualquer evento durante um campeonato conta como a corrida "agora" dele.

**Tempos:**
- **as linhas,** cada uma uma opção: **Alvo**, **Volta**, **Última** (desligada: o jogo não tem essa linha), **Melhor** e **Tempo**. No sprint ficam só Alvo e Tempo, como no jogo. No visual Forza Paddock, o nome fica à esquerda, na linha de base do tempo, como nas linhas do jogo. Num sprint, as linhas mostradas se espalham pela altura da caixa, para metade dela não ficar vazia, com as letras do tamanho que teriam com todas as linhas pedidas; elas mudam no máximo uma vez no evento, quando o jogo mostra que é um sprint (acima, em "Voltas"). Numa caixa estreita, os números diminuem até caber. No Legacy, as faixas guardam o tamanho das linhas pedidas, e só as mostradas são desenhadas;
- **Alvo:** o tempo da volta inteira (ou do sprint inteiro) de uma das referências da barra de delta, escolhida em "Alvo": seu melhor com este carro (o padrão), seu melhor com qualquer carro da classe, o melhor da sessão, a volta importada ou nenhum (sem a linha). Sem a referência nesta rota, traços;
- **Volta:** o relógio da volta do jogo;
- **Última e Melhor:** as voltas que o app viu terminar neste evento. Tudo começa de novo num evento novo (reinício, a próxima corrida ou outro carro), e um rewind para antes da linha tira a volta da lista. Com o app aberto no meio da corrida, valem a última e a melhor volta que o jogo manda. No visual Forza Paddock, a Última fica verde quando foi a melhor do evento;
- **Tempo:** o relógio da corrida, desde a largada;
- **casas decimais** (opção, de 1 a 3; 3 como o jogo): os tempos são arredondados ao milésimo e então cortados às casas pedidas. Com 3, ficam como os do minimapa, que também arredonda, e a mesma volta mostra o mesmo tempo nas duas caixas. Com 1 ou 2, as casas a mais são cortadas, não arredondadas. "0:42.094" no visual Forza Paddock; "00:42.094" no Legacy, como no jogo. Sem valor, "-:--.---" ou "--:--.---";
- **o "!"** (opção "Marcar voltas com volta no tempo (!)", ligada): um quadradinho amarelo antes do tempo de uma volta com rewind, na Volta, na Última e na Melhor. É o rewind que o app já via (o relógio volta com o carro onde a volta estava). Batidas e Auto Drive, que o jogo também marca, não chegam pelo Data Out.

**Posição:**
- **o número:** "3º" (em inglês, "3rd"), a posição que o jogo manda. Numa caixa larga e baixa (pelo menos 3,5 vezes mais larga que alta, como a do preset da HUD), uma linha só, como as dos Tempos: "Posição" à esquerda, na linha de base do número, e "3º" à direita; no preset da HUD, os nomes e os números ficam alinhados com os dos Tempos, em 1080p e em 3440 × 1440. Nas outras caixas, o título POSIÇÃO e o número grande;
- **a mudança** (opção "Mostrar ultrapassagens", ligada): por 4 s, ▲ e "+1" em verde ao ganhar, ▼ e "−1" em vermelho ao perder. A posição da largada não conta, nem um rewind que devolve a posição;
- **o que o jogo não manda:** quantos carros há na corrida, então não há "3/12". Nos Rivais e nos eventos solo, ele manda sempre 1, e a caixa mostra "1º".

**Bússola:**
- **Régua** (o padrão): uma faixa com uma marca a cada 15° e as letras a cada 45° (N, NE, L, SE, S, SO, O, NO; o N em verde-limão, os outros pontos cardeais em branco e os do meio mais apagados), que corre quando o carro vira e some nas pontas. Uma marca fixa no meio e, com os graus ligados, uma plaquinha escura embaixo dela com o ponto mais perto e os graus ("N 0°", "SO 242°"; em inglês, "SW 242°"), a letra na mesma cor que tem na régua. As letras embaixo da plaquinha dão lugar a ela, e é ela que mostra a letra para onde o carro aponta: assim o N aparece também com o carro virado para o norte. A plaquinha tem sempre o mesmo tamanho, e a letra e os graus se encontram sempre no mesmo ponto dela. Sem os graus, não há plaquinha e todas as letras aparecem;
- **Anel:** um anel que gira com o carro, como a borda do minimapa do jogo, com uma marca a cada 30°, o N num disco escuro sobre o anel e uma seta branca no meio. Os graus ficam ao lado (numa caixa larga) ou dentro;
- **graus** (opção "Mostrar os graus", ligada): de 0 a 359, no sentido horário a partir do norte; na régua, com o ponto mais perto antes;
- **o norte:** o app toma o eixo +Z do jogo como norte, como no minimapa. Se é o mesmo norte da bússola do jogo não foi conferido.

**Visual Legacy** (Voltas, Tempos e Posição; opção "Visual", com Forza Paddock como padrão). Parecido com a HUD do próprio jogo, como o velocímetro Legacy que o dono pediu, e desenhado pelo app a partir de um quadro das gravações de tela do dono (3440 × 1440), sem nenhuma letra ou imagem do jogo:
- **a letra:** a Barlow Medium Itálica que vai dentro do app (a do velocímetro Legacy), engrossada com um contorno e um pouco estreitada. Se ela não carregar, a Bahnschrift inclinada;
- **Voltas:** "2/3" grande, em itálico, e "Voltas" (ou "Progresso") pequeno à direita, alinhado com o alto do número, como no jogo. O número começa na borda esquerda da caixa; no preset da HUD, fica alinhado com as faixas dos Tempos embaixo dele, como no jogo. Sem faixa e sem barra, como no jogo, e por isso sempre com a sombra forte. "Faltam" vai embaixo do rótulo (o jogo não tem);
- **Tempos:** uma faixa cinza por linha, o nome à esquerda e "00:42.094" à direita, e o "!" num quadradinho amarelo. Numa caixa estreita, as faixas ficam mais baixas, para o nome, o "!" e o tempo caberem lado a lado;
- **Posição:** uma faixa "Posição 3" no alto da caixa, para ficar logo embaixo das faixas dos Tempos, com a seta da mudança antes do número (o jogo não tem);
- **o fundo:** com "Fundo: Caixa", a opacidade do fundo desta caixa vale para as faixas; com "Sombra suave", a sombra suave fica atrás (nos Tempos, só atrás das linhas mostradas); com "Sem caixa", não há faixas, e os textos ganham uma sombra mais forte (as Voltas, que nunca têm faixa, têm sempre essa sombra);
- **os rótulos** seguem o idioma do app, não o inglês do jogo.

**Fluidez:** as caixas da HUD seguem o relógio das caixas comuns: a Bússola cerca de 32 vezes por segundo, os Tempos 16, as Voltas e a Posição 8. Os números (e, no Legacy, também os rótulos) saem de contornos e de pequenas imagens de cada letra, guardados, em vez de serem escritos a cada quadro. Os relógios usam algarismos da mesma largura, para não tremer. O `--preview` desenha cada caixa e o preset inteiro (`box-*.png`, `hud-preset*.png`, `main-hud-*.png`), e `--perf-bench <pasta> hud` mede o preset da HUD (comandos abaixo).

**Falta conferir no jogo:**
- tudo: as caixas só foram vistas em imagens feitas fora do jogo, como as do `--preview`. As gravações do Data Out do dono (2026-11-27 e 2026-12-03), passadas pela sessão, deram as trocas de volta e o progresso esperados, a última e a melhor volta iguais às que o próprio jogo manda, os rewinds marcados, cada circuito e cada sprint reconhecidos e nenhuma piscada na linha;
- o norte (acima);
- a regra do sprint pelos dois relógios em outros eventos além dos gravados;
- se o jogo deixa as voltas com rewind fora da melhor dele;
- o que a HUD dos Rivais mostra antes da primeira linha;
- se a corrida "agora" do campeonato é sempre a que você está correndo;
- o botão "Criar preset HUD completa" fora do `--preview`, onde ele não grava nem carrega o preset.

### Dinâmica do carro

Pedido do dono em 2026-12-11: *"vamos fazer umas opções pra angulo de drift, uma pra um radar de força G e outro pra suspensao. Pra ângulo de drift a gente pode fazer uma versão parecida com o que temos da regua de delta e outra mais simples e minimalista. O radar de força G eu gosto bastante da estética que o forza companion usa"*. Feito no mesmo dia e **ainda não visto no jogo**. São três caixas novas, **Ângulo de drift**, **Força G** e **Suspensão**, numa aba só, Overlays › **Dinâmica** (com três abas a mais, a barra de abas não caberia na janela mais estreita). Tudo sai do Data Out. Nenhuma vem no preset padrão; ligada num preset, cada uma vai para um lugar livre (`Preset.Placement`, frações da tela):
- **o drift** no alto, no meio, embaixo da barra de delta (30% × 11%; era 7% de altura antes de o número ir para baixo da régua, e uma caixa já posicionada continua do tamanho que tinha);
- **a força G** embaixo, à esquerda do velocímetro (11% da largura, quadrada numa tela 16:9). O círculo fica no meio da caixa; numa caixa mais larga que alta, sobra espaço vazio dos lados;
- **a suspensão** à direita, no meio da altura (11% × 17%).

No OBS, os links são `/box/drift`, `/box/gforce` e `/box/suspension`.

**A aba Overlays › Dinâmica:** uma fileira de botões (Ângulo de drift, Força G, Suspensão) e, embaixo, o mesmo que a aba de cada overlay tem: se aparece no jogo, o exemplo mexendo, as opções com o "i" e a opacidade dela. Com a Força G escolhida, vem também o cartão **"Recordes deste carro"**: o carro em uso, quanto tempo você dirigiu com ele, os recordes e o botão **"Zerar os recordes deste carro"**, que pergunta antes e não dá para desfazer. Para as treze abas de Overlays caberem na janela mais estreita, a largura mínima de cada aba caiu de 52 para 46 px (na escala 100%); ali, os nomes mais longos terminam em "…".

**Ângulo de drift:**
- **o ângulo:** entre para onde o carro aponta e para onde ele vai, pela velocidade nos eixos do próprio carro (`atan2(−VelocityX, VelocityZ)`), suavizado em 70 ms. É positivo, com a seta para a direita, com o nariz à direita do caminho, como numa curva para a direita. Abaixo de 20 km/h ou de ré, não vale, e a caixa mostra um traço. O lado foi tirado das gravações do Data Out do dono (nas derrapagens de 10° ou mais, o nariz aponta para dentro da curva em 98,8% a 100% dos pacotes) e **ainda não foi conferido na tela do jogo**;
- **o drift:** começa com o ângulo acima do mínimo (opção "Ângulo mínimo do drift", 10°, de 5° a 30°) por 0,25 s e acaba depois de 0,6 s abaixo dele. O pico do drift fica marcado até 2 s depois do fim;
- **quando aparece** (opção): **durante o drift** (o padrão: aparece no drift e some 1,5 s depois do fim) ou **sempre**, dirigindo. Na aba e em "Editar caixas", aparece sempre, para dar para ver e posicionar, e com as cores do ângulo mínimo escolhido;
- **Régua** (o padrão), parecida com a barra de delta: a régua de −60° a +60° (opção "Escala da régua": ±45°, ±60° ou ±90°, que vale também para o arco do Minimalista), com marcas a cada 5°, os graus escritos entre duas fileiras de marcas, acesa do zero até o ângulo, e a marca do pico com o valor (opção "Marcar o pico", ligada), e o número grande com a seta do lado. Numa caixa estreita, os graus escritos ficam mais espaçados (até só o 0 e as pontas), ou somem quando nem isso cabe, em vez de se sobreporem. Cinza abaixo do mínimo, verde-limão até 75% da escala, amarelo até 92% e vermelho depois;
- **o número** (pedido do dono em 2026-12-11: *"O ângulo de drift na versão régua eu acho que pode ficar em baixo em vez de na esquerda, ou pelo menos dar essa opção de posicionamento, redimensionamento do número, etc."*):
  - **"Posição do número"** (só na Régua; apagada no Minimalista): **embaixo** da régua (o padrão, pedido), que então usa a largura toda, com o número no meio, debaixo do 0; **à esquerda** (o primeiro layout); e, como sugestão, **em cima**, **à direita** ou **sem número** (só a régua e o pico). Com o número em cima, a marca do pico vai para baixo da régua, apontando para cima, para não ficar colada no número;
  - **"Tamanho do número"** (pedido), de 50% a 200% do tamanho normal daquela posição, também no Minimalista (sugestão). O número nunca é cortado: se não cabe, fica do maior tamanho que cabe. Embaixo ou em cima, um número maior deixa a régua mais baixa, até 30% da altura e nunca menos de 40 px (para os graus escritos continuarem legíveis); daí em diante ele para de crescer: na caixa padrão, perto de 140% numa tela 1080p e de 165% numa 1440p. Para um número maior, aumente a caixa. Do lado, ele cabe na altura e deixa metade da largura para a régua. No Minimalista, o número, o arco e a marca do 0° cabem na altura (chega perto de 120% na caixa padrão), e o número com o "°" e a setinha cabem na largura, com a ponta da setinha longe da ponta do arco;
  - **"Setinha do lado"** (sugestão, ligada): a seta ao lado do número, para o lado do drift, nos dois visuais. "Tamanho do número" e "Setinha do lado" ficam apagados na Régua sem número, e "Marcar o pico" no Minimalista;
  - numa caixa alta com o número do lado (ou sem número), as marcas não ficam mais compridas do que o espaço entre elas: a régua fica com o formato de sempre, no meio da altura;
  - numa caixa baixa como a do primeiro padrão (7% da altura da tela), com o número embaixo, o número fica com uns 20 px, a régua com uns 37 px, e os graus escritos e o valor do pico com uns 5 px, bem pequenos; dá para ler, mas a caixa nova (11%) fica bem melhor: quem posicionou o drift antes desta mudança pode aumentar a altura dela em "Editar caixas" ou pôr o número do lado;
- **Minimalista:** sem título, só o número grande, uma setinha para o lado do drift e um arco fino embaixo, que enche com o ângulo. Quando o drift acaba, some devagar em 1,5 s.

**Força G** (o visual "Classic circle" do FH Companion e as regras dele, refeitos com código nosso; veja `THIRD_PARTY_NOTICES.md`):
- **a força:** a aceleração do carro nos eixos dele, em G (dividida por 9,80665), com **suavização** (opção, 40% como no FH Companion; de 0 a 90%). Os recordes usam os valores sem suavizar;
- **força que o piloto sente** (opção, ligada, como no FH Companion): o ponto vai para onde o corpo é jogado, para fora na curva e para a frente na freada. Desligada, o ponto vai para onde o carro acelera. Os nomes das direções (ACEL, FREIO, ESQ, DIR) mudam junto: dizem o que o carro está fazendo com o ponto ali;
- **Clássico** (o padrão): uma placa redonda com aro, quatro anéis com a escala, os nomes das direções, o **rastro** azul dos últimos 2 s (opção, de 1 a 5 s), a **área dos recordes** em âmbar (o máximo que o carro segurou em cada uma de 36 direções), os **picos** nos quatro lados e a força total ("0,94 G"). **Minimalista:** só anéis apagados e o ponto. A placa usa a cor e a opacidade do fundo desta caixa; com "Sem caixa", não há placa;
- **a escala** (opção): **automática** (o padrão: o maior valor segurado pelo carro, com 10% de folga, depois de 20 s dirigindo o carro; antes disso, 2 G) ou fixa em 1, 1,5, 2, 3 ou 4 G;
- **a cor do ponto:** do verde ao vermelho, passando pelo amarelo, conforme a força chega ao fim da escala (opção "Cor pela força", ligada; desligada, branco). Depois de 1 minuto dirigindo o carro, o ponto fica âmbar a partir de 85% do recorde do carro naquela direção e vermelho ao chegar nele, com a opção ligada ou não;
- **os recordes:** só conta uma força segurada (a menor das médias de 100 ms em 0,25 s), então zebras e toques não entram. Uma amostra acima de 8 G é uma batida, e nada conta por 1 s depois dela. Uma batida sem amostra acima de 8 G ainda pode virar recorde (numa gravação do dono, 3,3 G freando numa batida a 119 km/h): é para isso o botão "Zerar os recordes deste carro", que zera o carro nomeado na pergunta, mesmo que o jogo troque de carro com ela aberta. Os recordes ficam por carro em `gforce.json`, gravados a cada 30 s, ao trocar de carro e ao fechar o app. O carro do "Testar sem o jogo" não é um carro do jogo: os recordes dele ficam só na memória, nunca no arquivo;
- **o rastro** guarda só os últimos 5 s, o máximo da opção.

**Suspensão:**
- **o curso:** o `SuspensionTravel` do jogo, de 0 (esticada) a 1 (no batente). Nas gravações do dono, fica entre 0,33 e 0,42 com o carro parado;
- **Barras** (o padrão): quatro barras na posição das rodas (DE, DD, TE e TD, as dianteiras em cima), cada uma enchendo com a compressão, com uma faixa vermelha nos últimos 5% e a marca do maior valor dos últimos 3 s. O nome, o valor e as batidas no batente ficam ao lado de cada barra, do lado de fora, e não embaixo dela, para caberem na altura da caixa. **Linhas:** as quatro rodas como linhas coloridas nos últimos 5 s (opção "Duração das linhas", de 2 a 10 s), DE em rosa, DD em amarelo, TE em verde e TD em branco (nenhuma azul, a cor da roda no ar), com a faixa vermelha no alto e a legenda. A linha é a compressão suavizada, mas uma batida no batente, que quase sempre dura um pacote só, entra pelo valor de verdade e chega à faixa vermelha; uma roda no ar por um instante, ao fundo;
- **unidade** (opção): porcentagem (o padrão) ou milímetros. Os milímetros são o curso vezes o curso total da roda, que o app aprende quando a roda se mexe 10% (nas gravações, de 76 a 163 mm, conforme o carro); até lá, a caixa mostra %. O `SuspensionTravelMeters` do jogo não serve direto: ele dá 0 perto do carro parado, não no fim do curso. **Os milímetros não foram conferidos com a tela de ajuste do jogo**;
- **piscar no batente e no ar** (opção, ligada): a barra fica vermelha a 98% ou mais e azul a 2% ou menos (roda pendurada, por exemplo no ar), por pelo menos 0,3 s;
- **contar batidas no batente** (opção, ligada; só nas Barras): cada chegada ao batente, vindo de menos de 90%. A conta zera a cada volta e no fim do evento; no mundo livre, conta o último minuto.

**Fluidez:** o drift e a força G são desenhados cerca de 32 vezes por segundo, a suspensão 16. A parte parada da placa da força G fica guardada numa imagem. No `--preview`, fora do jogo, nos tamanhos padrão de uma tela 1080p: drift 1,1 ms (na caixa de 11% de altura; 0,7 ms na de 7%, com o número à esquerda), força G 1,1 ms e suspensão 1,2 ms por desenho (`obs-check.txt`). O `--preview` desenha cada caixa em cada visual (`box-drift-ruler.png`, com o número embaixo, e `box-drift-ruler-above.png`, `-left`, `-right`, `-hidden` e `-big`, embaixo a 160%, na caixa padrão de uma tela 3440 × 1440, onde ele cabe inteiro; `box-drift-minimal.png`, `box-gforce-classic.png`, `box-gforce-minimal.png`, `box-suspension-bars.png`, `box-suspension-trace.png`), o número do drift em cada posição e no Minimalista, a 50%, 100% e 200%, sem caixa sobre um céu claro e sem ângulo válido, na caixa padrão e na baixa do primeiro padrão (`drift-places.png`), as três com o preset padrão e o velocímetro sobre um céu escuro e um claro (`dynamics-1080p.png`, `dynamics-1080p-bright.png`) e a aba com cada caixa escolhida (`main-dynamics-<caixa>.png`, `narrow-dynamics-<caixa>.png`). O `--perf-bench` mede cada visual e confere a imagem guardada da placa.

**Falta conferir no jogo:**
- tudo: as caixas só foram vistas nas imagens do `--preview`, com a volta inventada. As regras foram tiradas das gravações do Data Out do dono (2026-11-27 e 2026-12-03, cinco carros);
- o lado do drift (acima);
- os milímetros da suspensão (acima);
- se a escala automática e o alerta de limite da força G ficam bons com carros de verdade, e se o rastro e a suavização acompanham o jogo;
- o botão "Zerar os recordes deste carro" fora do `--preview`, onde ele não zera nada (e o `--preview` não grava o `gforce.json`).

### Controle na tela

Pedido do dono em 2026-12-12: *"incluir os overlays de controle (o que eu já uso, do dual-sense) e vamos fazer um igual, pro xbox, e também um mais simples e minimalista"*, um para os comandos do próprio jogador e outro para os do fantasma, *"inclusive o do fantasma que eu importe de outro jogador"*. Feito no mesmo dia e **ainda não visto no jogo nem com um controle de verdade**. São dois overlays novos, **Controle** e **Controle do fantasma**, com o desenho do DualSense, o do Xbox ou o **Minimalista**. Os comandos gravados do fantasma estão em "Radar do fantasma" (acima); a leitura do controle, no [ARCHITECTURE](../docs/ARCHITECTURE.md).

**A aba Overlays › Comandos** (era "Pedais"): uma fileira de botões (**Pedais**, **Controle**, **Controle do fantasma**) e, embaixo, o mesmo que a aba de cada overlay tem: se aparece no jogo, o exemplo mexendo, as opções com o "i" e a opacidade. Com uma aba a mais, a barra de abas não caberia na janela mais estreita; por isso os três dividem uma. O exemplo é uma demonstração que mexe sozinha; com a fonte "Controle" e um controle ligado ao PC, ele segue os seus dedos enquanto a aba está na tela. Nenhum dos dois vem no preset padrão; ligados num preset, vão para baixo, lado a lado, à esquerda do meio (16% × 17% cada, frações da tela, `Preset.Placement`), longe dos outros overlays. No OBS, os links são `/box/pad` e `/box/ghostpad`.

**Opções:**
- **"Visual"** de cada um: **Automático** (o padrão: o desenho do controle que o app encontrou, DualSense ou Xbox, e o Xbox sem controle ou com outro controle), **DualSense**, **Xbox** ou **Minimalista**. No Controle do fantasma, o Automático segue o visual do Controle, para os dois ficarem iguais lado a lado;
- **"De onde vêm os comandos"** (só no Controle): **Controle** (o padrão: o app lê o controle ligado ao PC, com todos os botões e os dois analógicos; só lê, nunca manda nada ao controle; sem controle, mostra o que o jogo recebe) ou **O que o jogo recebe** (o Data Out: acelerador, freio, volante, freio de mão, embreagem e marcha; serve para qualquer controle e para volante). O app só lê o controle com a fonte "Controle" e, no preset carregado, o Controle ou o Controle do fantasma com os dois visuais no Automático (que tira o desenho do controle encontrado), e só enquanto esse overlay pode aparecer: o jogo mandando dados, com o overlay na tela (e o jogo na frente, se essa opção estiver ligada) ou aberto no OBS, ou ao posicionar os overlays; para 5 s depois. A aba Comandos lê pela mesma regra enquanto mostra o exemplo, então o Automático sai igual na aba e no jogo;
- **"Cor dos destaques"** (gatilhos, LB/RB ou L1/R1, analógicos, touchpad e os botões do meio) e **"Cor dos botões"** (A, B, X, Y ou ✕, ○, □, △ e o direcional): branco (o padrão), lima e azul, e mais verde nos destaques e vermelho nos botões (sugestão do agente); **"Brilho"**: Suave (o padrão), Neon ou Bloom. As três valem para os dois overlays de controle e ficam apagadas no Minimalista, que usa as cores do app;
- **"Fundo atrás do controle"** (desligado): o fundo dos overlays atrás do desenho; desligado, o controle fica solto sobre o jogo. O Minimalista sempre tem o fundo.

**No desenho, os valores do jogo e os do fantasma** (que não têm botões) acendem o A / ✕ com o freio de mão, o LB / L1 com a embreagem e o B / ○ (subir) e o X / □ (descer) por 0,2 s em cada troca de marcha. É uma convenção do app, não o esquema de botões do jogo, e está escrita no "i" e embaixo das opções do Controle do fantasma. As voltas gravadas antes desta versão não têm o volante, o freio de mão nem a embreagem: nelas, essas partes ficam paradas.

**Minimalista** (`BoxPainter.PadMinimal.cs`): só a informação, para ler pequeno. À esquerda, o freio (vermelho) e o acelerador (lima) em barras que enchem, com a porcentagem embaixo e o nome do gatilho em cima (LT/RT, L2/R2 num DualSense, FREIO/ACEL. com os valores do jogo). À direita, o volante numa barra que sai do meio, com a porcentagem e a seta do lado; a marcha grande; o freio de mão e a embreagem, que acendem em laranja e azul. Com um controle de verdade, o analógico direito num quadrado e os botões em duas fileiras (LB/RB, o direcional; A, B, X, Y ou os símbolos do DualSense desenhados, View e Menu); um clique no analógico põe um anel nele. Com os valores do jogo, duas peças "▲ MARCHA" e "▼ MARCHA" acendem nas trocas; no fantasma, a etiqueta roxa "FANTASMA" e as duas setas. Sem nada para mostrar, só o aviso: "SEM CONTROLE", "SEM DADOS DO JOGO" ou "SEM FANTASMA".

**Fluidez:** os dois são desenhados a cada passo do relógio das caixas (cerca de 32 vezes por segundo), para seguir os dedos. No `--preview-pads`, fora do jogo, o Minimalista leva de 0,3 a 0,9 ms por quadro (de 200 × 120 a 410 × 245). `--perf-bench` mede os três visuais dos dois overlays no tamanho padrão da tela (não rodado nesta mudança).

**Falta conferir no jogo:**
- tudo: os overlays só foram vistos nas imagens do `--preview-pads`, com os valores da demonstração. A aba Comandos não foi desenhada (o `--preview`, que abre a janela, não foi rodado nesta mudança);
- a leitura do controle com o jogo na frente, e se ela de fato para e volta pela regra acima (conferida só lendo o código);
- se o Minimalista fica legível no tamanho padrão numa tela 1440p e sobre o jogo.

### Save do jogo e notas

**O que o app lê do save (só leitura, nunca escreve):** os tunes baixados. Cada um é uma pasta `Tuning_<número do carro>_<data>` no save, com um arquivo `header` que diz o nome do tune e o criador. O formato foi medido pelo FH Companion.

**Qual tune está no carro:** o save guarda isso no perfil do jogador, que é cifrado, e o ADR-0025 proíbe decifrar. Então o app mostra o tune que o jogo gravou por último para aquele carro, porque o jogo regrava a pasta do tune quando ele é usado. A caixa marca como "provável", a não ser que o tune esteja no site.

**O número de cada carro:** o save e o Data Out usam o número do carro no jogo, e o site usa o nome. O app aprende a ligação sozinho e guarda em `car-ordinals.json`, desde 2026-12-11 com a origem de cada ligação (se outro programa estiver com o arquivo aberto, a mudança fica na memória e vai junto na próxima). Da mais forte para a mais fraca:
- **escolhido por você:** no cartão "Carro reconhecido" da aba Carro (abaixo). Nada que o app aprende muda a sua escolha;
- **na tela de tunes:** o carro reconhecido na tela, com o nome do tune e o criador, é comparado com os tunes baixados do save. Os números com esse tune podem ser esse carro, menos os já provados como outro carro (por você, pela tela de tunes ou ao sair dirigindo) e os ligados a um carro para o qual o site lista esse mesmo tune (a pasta é a cópia daquele carro). Se sobra um, é ele, mesmo que o site não liste o tune. Se sobram vários (os tunadores repetem nomes), decide a pasta que o jogo acabou de regravar, porque aplicar ou baixar um tune regrava a pasta dele: a mais nova, gravada nos últimos 120 s e mais de 10 s depois das outras; sem isso, nada muda. O criador é comparado sem diferenciar 0 e O, 1, I e L. Esta regra troca só um palpite ou uma ligação antiga, nunca uma prova: o mesmo painel mostra tunes só vistos na busca, e o mesmo nome pode estar em vários carros. Pelo mesmo motivo, com o carro já num número provado, ela só confirma esse número e nunca muda o carro para outro. Até 2026-12-11 ela pulava os números que já tinham carro, e um palpite errado nunca saía. Quando o OCR não lê o modelo e o carro sai do cartão escolhido antes na lista de carros, ele serve para as caixas, mas não ensina número;
- **escolhido na lista de carros** (desde 2026-12-12): o cartão marcado quando a lista de carros fechou é o carro escolhido, se a olhada logo antes de a lista sumir o viu (no máximo 2,5 s antes: uma leitura da tela inteira leva até cerca de 1 s em 3440 × 1440; uma olhada que falhou no meio desfaz a escolha). Se logo depois (até 10 minutos) o jogo manda um número de carro novo, com a mesma classe e PI do cartão, aquele número é esse carro. Também conta a barra de cima, quando ela passa a mostrar outro carro depois da lista (você entrou no carro e voltou a um menu); se o cartão e a barra apontam carros diferentes, nada é aprendido. O número novo nunca é o carro de antes (um modelo tem um número só): a lista abre no carro atual, e sair dela sem escolher deixa ele marcado. Por isso não conta o carro que a barra de cima mostrou antes de a lista fechar, nem o carro ligado ao número de antes. Uma tela de tunes do mesmo carro depois da escolha aceita outro PI (um tune aplicado muda o PI); a de outro carro desfaz a escolha. Com o cartão e a barra de cima mostrando o mesmo carro, é uma prova; esta regra preenche um número sem carro, confirma o mesmo carro e troca uma ligação antiga ou uma "a confirmar"; troca um palpite pelo save ou uma ligação "ao sair dirigindo" só nesse caso; nunca troca a tela de tunes, outra escolha na lista nem a sua escolha. Só a barra de cima, sem o cartão, vale como "ao sair dirigindo". Quando ela não pode trocar, o cartão "Carro reconhecido" mostra o carro escolhido para você decidir com um clique (abaixo). Antes, numa lista de campeonato com limite (A 700, por exemplo), o carro de antes na barra de cima e o escolhido tinham a mesma classe e PI, e o app não aprendia nada: a caixa "Carro atual" ficava só com o número (visto pelo dono em 2026-12-12);
- **ao sair dirigindo:** com o mesmo número de antes, o carro é o mesmo, e só a barra de cima o nomeia (por até 30 minutos); o cartão só concorda. No primeiro pacote com o carro andando, se a classe e o PI batem, aquele número é esse carro. Quando o número de antes não é conhecido (o app abriu nos menus), vale a regra de 2026-12-08: a barra de cima e o cartão, e a classe e o PI batem com um carro só. Uma ligação existente com outro carro, ou o carro já em outro número, só muda quando a barra de cima e o cartão concordam; aí vale até sobre a tela de tunes, nunca sobre a sua escolha;
- **escolhido na lista de carros, a confirmar** (revisão de 2026-12-12): o mesmo que "escolhido na lista de carros", só com o cartão. O app olha o cartão a cada 0,4 s, e quem anda para outro cartão e escolhe entre duas olhadas não é visto; numa lista de campeonato com limite, a classe e o PI não separam os dois. Por isso é um palpite: a caixa "Carro atual" mostra o nome com "?", a tela de tunes corrige, e a próxima saída dirigindo com a barra de cima mostrando o carro, ou uma escolha confirmada pela barra, tiram o "?". Ele preenche um número sem carro e troca só uma ligação antiga do mesmo número; nunca tira um carro de outro número (o cartão "Carro reconhecido" pergunta);
- **palpite pelo nome do tune:** só para um número sem carro. Os tunes baixados com aquele número têm o mesmo criador e o mesmo nome que tunes do site de um carro só; cada um desses tunes está só naquele número, no save inteiro; e cada tune do site está só naquele carro. Desde 2026-12-12, um palpite que as voltas daquele número desmentem (abaixo, em "Próximas corridas") não é feito;
- **antigo:** ligação aprendida antes de 2026-12-11, sem prova conhecida.

**O mesmo tune:** dois nomes são o mesmo tune quando têm os mesmos números ("54.8", "54,8" e "0:54.8" valem pelos dígitos; 54.8 nunca é 54.3, V1.1 nunca é V1.2) e as mesmas palavras, em qualquer ordem, a não ser por um deslize: as palavras que só um dos nomes tem, juntas, são as mesmas letras (só os espaços mudam, como o OCR às vezes faz) ou diferem em uma letra (duas a partir de 10 letras; nenhuma com menos de 5), e nenhuma delas é uma letra sozinha, que é a classe. Assim "useable" (no jogo) é "usable" (na planilha), mas "Handling" nunca é "Allround", "Road" nunca é "Dirt", "A Road" nunca é "B Road", e uma palavra a mais ou a menos faz outro tune. Até 2026-12-11 só as palavras contavam, com 75% em comum, e "54.8" virava "54" e "8": "Road Handling 54.8 Shira Clean (buffed meta)" e "Road Allround 54.3 Shira Clean (buffed meta)", do mesmo criador em carros diferentes, davam 75%, e o 918 do dono aparecia como um Schuppan 962CR. A caixa de tunes continua dizendo se um tune está no site como antes.

**Um número por carro:** ao ligar um carro a um número, os outros números dele saem; se um deles tem uma origem que a nova não pode trocar (a sua escolha, por exemplo), a ligação nova não é feita. Por isso um palpite pelo save também tira um carro de um número antigo. Um par que você esqueceu, ou trocou por outro carro, não volta sozinho.

**Limpeza única de um arquivo antigo:** o `car-ordinals.json` de antes de 2026-12-11 podia ter carros em dois ou três números e ligações feitas por nomes só parecidos. Antes da primeira mudança nele, venha de onde vier (a limpeza, a tela de tunes, a saída dirigindo ou você), o app guarda uma cópia em `car-ordinals.v1.json`, uma vez só; se a cópia não der certo, as mudanças ficam só na memória até ela dar. Na primeira vez que o save e os dados do site estão à mão, o app marca as ligações sem origem como antigas. Um carro em vários números fica só no número que o save prova, se só um prova; uma ligação que o save contradiz (os tunes daquele número provam outro carro) sai; uma que o save prova vira palpite. Logo depois vêm os palpites pelo save dos números sem carro, que podem tirar um carro de um número antigo (acima). As outras ficam antigas até a tela de tunes, a saída dirigindo ou você decidirem. Versões antigas do app continuam lendo o arquivo novo.

**Segunda limpeza única (versão 3, desde 2026-12-12):** assim que as suas voltas estão listadas (só os nomes dos arquivos, que têm o número e a classe), as ligações antigas que as voltas daquele número desmentem saem, sem bloquear o par: a tela de tunes, a lista de carros, a saída dirigindo ou você ainda podem refazê-las. Provas nunca saem, nem um palpite pelo save (revisão de 2026-12-12): desde 2026-12-11 ele é o mesmo tune do mesmo criador, listado só para aquele carro, e o palpite não o refaria; desmentido, ele só aparece como "Carro nº …" na caixa de próximas corridas. Antes da primeira mudança num arquivo da versão 2, o app guarda uma cópia em `car-ordinals.v2.json`, uma vez só, como a do v1. Um arquivo da versão 1 passa pelas duas limpezas, em ordem. Nos dados do dono, só um número caía nessa regra: o do Saleen S7 LM da classe A. Versões antigas do app leem "escolhido na lista de carros" e "a confirmar" como antigo.

**Cartão "Carro reconhecido"** (embaixo, na aba Carro): o número do último carro dirigido, o carro ligado a ele e a origem em palavras ("escolhido por você", "confirmado pela tela de tunes", "escolhido na lista de carros", "aprendido ao sair dirigindo", "escolhido na lista de carros, a confirmar", "palpite pelo nome do tune", "antigo, ainda não confirmado"). Quando a lista de carros escolheu um carro para este número e as regras não deixaram trocar a ligação (ou o carro está em outro número), o cartão mostra o escolhido com **Usar este carro**: vale como "Trocar carro…", com o mesmo aviso se o carro sai de outro número. **Trocar carro…** abre os carros do site com uma busca, e a escolha vira "escolhido por você"; escolher o carro que já está ligado ("Confirmar este carro") confirma um palpite. Se o carro escolhido está em outro número, o app avisa antes de mudá-lo para este. **Esquecer** apaga a ligação, e o app não a refaz sozinho. **Carros aprendidos** lista todos os números com o carro e a origem; qualquer um pode ser esquecido. Cada botão tem o seu "i".

Enquanto o app não sabe o número de um carro, a caixa de contexto pede para dirigir com ele uma vez, e a caixa "Carro atual" mostra "Carro nº …". Um palpite (só o cartão da lista, ou o nome do tune) ou uma ligação antiga aparece na caixa com um "?" pequeno e apagado depois do nome. Quando uma ligação muda, os nomes nas outras partes do app (as escolhas de carro da caixa de próximas corridas, as listas de voltas, a análise, os recordes de força G) mudam junto, sem reabrir o app. Um carro só com tunes que o site não lista, e nunca aberto num menu com a leitura da tela ligada, fica sem nome até você escolher.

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

A aba **Controle › Xbox** faz o mesmo para os controles do Xbox One e do Xbox Series e o Elite Série 2, pelos quatro motores: o pesado no cabo esquerdo, o leve no cabo direito e um em cada gatilho ([ADR-0028](../docs/adr/0028-vibracao-do-controle-xbox.md), aprovado pelo dono em 2026-12-04; o caminho até o controle é o do [ADR-0034](../docs/adr/0034-vibracao-xbox-pelo-relatorio-do-controle.md), aprovado em 2026-12-12).

- **Como chega ao controle** (`Pad/XboxDevices.cs`):
  - o app escreve o relatório de vibração de 9 bytes, `03 0F LT RT LG RG DUR 00 00`, com cada força de 0 a 100 e a duração (`DUR`) de 0,5 s, no aparelho que o próprio XInput abre no controle (a interface XUSB). Abre compartilhado, sem administrador;
  - se o controle recusar, manda o mesmo relatório, com 16 bytes, ao aparelho HID comum do controle (só nos da Microsoft);
  - se nenhum controle aceitar, usa o XInput, que só chega aos cabos. Os efeitos dos gatilhos vão para o cabo do mesmo lado (opção "Efeitos dos gatilhos nos cabos", ligada de início, que só aparece nesse caso). O XInput nunca vai a um controle que recebe o relatório: no cabo, ele zera os gatilhos;
  - serve qualquer controle que o Windows mostre como controle Xbox, de qualquer marca (os de outras marcas ainda sem teste). Controles virtuais (ViGEm) ficam de fora; com um deles ligado, o app não usa o XInput, que não distingue o virtual do de verdade;
  - o Windows.Gaming.Input não vibra mais nada: só dá o nome do controle, se ele é sem fio e o aviso de controle ligado ou desligado. Ele só vibra com o programa na frente (ADR-0034).
- **O que foi conferido:** nos programas de teste do dono (Elite 2, 2026-12-12), os quatro motores vibraram com o FH6 na frente pelo adaptador, pelo Bluetooth e pelo cabo. **Em teste:** os efeitos ao vivo do app ainda não foram vistos no jogo, e a aba avisa. Steam Input ligado e controles de outras marcas também estão sem teste.
- **Desligue a vibração do FH6** (Vibration: Off). Um comando acerta os quatro motores de uma vez: com a vibração do jogo ligada, as duas se misturam.
- **O ritmo** (`Pad/XboxPump.cs`, com as regras em `XboxReport.cs`, no Core): o FH6 escreve a vibração dele por cima sempre que o jogador mexe no controle, mesmo com a vibração do jogo desligada. Por isso, enquanto algum motor está ligado, o app reenvia a cada 1 ms pelo adaptador e pelo cabo e a cada 3 ms pelo Bluetooth. Uma mudança vai na hora. Quando tudo zera, manda zero 3 vezes e para de enviar.
  - Tudo isso roda numa linha só dela ("Xbox motors"), nunca na da telemetria nem na da tela. Ela espera com o temporizador de alta resolução do Windows; sem ele, pede ao Windows o relógio de 1 ms só enquanto algo vibra. Parado, ela dorme até o próximo pedido.
  - Cada envio espera no máximo 50 ms (depois disso é cancelado e conta como atraso). O controle só passa para o próximo caminho se recusar o formato do relatório ou depois de 1 s de falhas seguidas (10 no mínimo); um tropeço curto, como o Bluetooth acordando, não tira o relatório dele. Depois de uma troca por falhas, o app tenta o primeiro caminho de novo 5 s depois, até 3 vezes. Um controle desligado faz o app procurar de novo.
  - Segurança: com um motor ligado e nada pedido por 2 s, a própria linha manda zero. Cada relatório pede no máximo 0,5 s de vibração: se o app travar, o motor para sozinho.
- **Nada toca sozinho:** ao abrir, o app só lê a lista de controles do Windows. Os controles só são abertos depois que você liga os efeitos ao vivo (que começam desligados; se ficaram ligados, ao abrir o app) ou aperta um teste. "Parar a vibração" manda zero só depois que o app abriu o controle (efeitos ao vivo ligados, inclusive ao abrir o app, ou um teste).
- **Caminho e Ligação:** a aba mostra o caminho em uso ("Direto ao controle (4 motores)", "Direto, pela reserva (4 motores)", "Só os cabos (XInput)" ou "Nenhum") e a ligação: Bluetooth pelo nome do aparelho; adaptador sem fio ou cabo USB pelo que o Windows diz do mesmo controle; "Cabo ou adaptador" quando não dá para saber. Antes de abrir o controle, só "Sem fio" ou "Cabo USB", como o Windows lista. Se outro programa pegou ou escondeu o controle (erros 5 e 32 do Windows), a aba diz isso.
- **Teste dos motores:** um botão para cada motor (gatilho esquerdo, gatilho direito, cabo esquerdo, cabo direito) e um para os quatro, a 80% por pouco mais de um segundo.
- **Testar com o jogo na frente (8 s):** a aba conta 8 s, para dar tempo de ir para o jogo. Depois vibram o gatilho esquerdo, o gatilho direito, o cabo esquerdo e o cabo direito, 1,5 s cada, com um bipe antes de cada um. Pelo XInput, que não tem os motores dos gatilhos, a aba avisa que os passos deles vibram o cabo do mesmo lado (com a opção ligada) e a pergunta do fim fala só dos cabos. O registro anota cada passo e se o jogo estava na frente.
- **Efeitos ao vivo,** com as mesmas regras do DualSense (`LiveXbox`, no Core) e os ajustes do [ADR-0035](../docs/adr/0035-ajustes-da-vibracao-xbox-pedidos-pelo-dono.md) (pedido do dono em 2026-12-12; os números são sugestões, ainda não conferidas no jogo):
  - **gatilho esquerdo:** pulso quando os pneus escorregam na freada (travada, ABS), com o mesmo começo do DualSense (25% do limite, freio a partir de 3%). Opção desligada: uma vibração leve que cresce com o freio, no lugar do peso, que o gatilho do Xbox não faz;
  - **gatilho direito:** pulso quando os pneus escorregam no acelerador (o começo do DualSense: traseira a 25%, dianteira a 330%, acelerador a partir de 15%);
  - **aviso de troca no ponto ideal,** em "Onde sentir", como no DualSense: **no controle todo** (o padrão, a pedido do dono), no gatilho direito ou nos dois. No controle todo, os dois cabos dão um tranco curto e firme de 0,2 s a cada vez que o ponto chega, e o gatilho direito fica livre para a tração. O tranco não se repete enquanto o pé fica no fundo depois do ponto (até no limitador): só volta depois que o "trocar agora" some por 0,3 s ou a marcha muda. No gatilho, o aviso dura enquanto o velocímetro mandar trocar, mais 0,2 s para o motor girar, como no DualSense, e passa na frente da tração. Ajustes salvos antes de 2026-12-12 passam para o controle todo, e o ritmo antigo padrão (10 por segundo) passa para o novo (direto);
  - **cabos:** **saindo de frente** no cabo direito (o motor leve), num pulso rápido, e **saindo de traseira** no cabo esquerdo (o motor pesado), num pulso mais lento e forte, os dois ligados de início. Eles usam os números da caixa de escorregamento, sem esperar o aviso dela: vibram a partir de 29 km/h, com o eixo que escorrega acima de 1,1 do limite e 0,35 acima do outro. Diferente da caixa, contam só o escorregamento de lado (o ângulo de deriva), e não o combinado: assim, patinar ou travar em linha reta não vira saindo de traseira ou de frente. Saindo de traseira nunca vibra com o freio de mão puxado. A sensibilidade da aba Derrapagem ajusta esses números (Baixa vibra menos, Alta mais; detalhes no ADR-0035);
  - também nos cabos: zebras e bordas do lado delas, batidas e aterrissagens nos dois cabos, mais fortes do lado da batida, sumindo em 0,22 s, e o ronco do motor no cabo direito, como opção desligada.
- **Frequência = ritmo do pulso:** o motor do Xbox não muda de tom. Onde o DualSense tem frequência em hertz, aqui ela é o ritmo, em pulsos por segundo, de 1 (2 no aviso) a 15, que é "direto": o motor fica ligado, porque os pacotes chegam 60 vezes por segundo. Todo efeito tem a sua.
  - **Zebras:** com "Acompanhar a velocidade" (ligada de início), as batidas aceleram com a velocidade, de 4 por segundo até a frequência escolhida. Desligada, ficam sempre na frequência escolhida.
  - **Batidas:** a frequência é o ritmo dentro da batida (direto = um tranco só).
  - **Ronco do motor e vibração do freio:** direto de início.
- **Escorregamentos que crescem** (freio, tração, saindo de frente e de traseira):
  - a intensidade vai da "Intensidade no começo" até a "Intensidade máxima", e a frequência da "Frequência no começo" até a "Frequência máxima", conforme o pneu escorrega mais. No freio e na tração, o máximo vem quando frente + traseira somam o ajuste "Máximo quando...". Saindo de frente e de traseira chegam ao máximo onde a caixa de escorregamento considera "bem além do limite" (1,9 do limite na sensibilidade média);
  - entre um pulso e outro, o motor não para: cai para 35% do nível;
  - o pulso começa na metade ligada quando o escorregamento começa;
  - com o pedal ainda apertado, o efeito continua 60 ms depois que o escorregamento acaba, para o motor ter tempo de girar.
  - Ajustes salvos antes de 2026-12-12 começam em 45% da intensidade máxima.
- **Força mínima nos gatilhos:** qualquer nível de 1% para cima é espalhado entre 20% e 100%. Assim, um nível fraco ainda gira o motor do gatilho, e um mais forte continua mais forte. É um palpite, a ajustar com o dono.
- **Ajustes:** força geral e, em cada efeito, liga/desliga, intensidade (no começo e máxima, nos que crescem) e frequência (no começo e máxima, nos que crescem). Também os extras de cada um: onde o escorregamento começa, onde chega ao máximo, o pedal mínimo, onde sentir o aviso de troca e se as zebras acompanham a velocidade. **Voltar ao padrão** refaz os efeitos, o lugar do aviso e as zebras, sem mexer no interruptor. Tudo fica nas configurações do app.
- **Quando para:** os quatro motores param nos menus e nas pausas, depois de 2 s sem telemetria, ao desligar a função, no "Parar a vibração", no fim de um teste e ao fechar o app (o app espera até 0,3 s pelo zero, e a linha dos motores manda um último zero ao parar). Até 2026-12-12, o app vibrava pelo Windows.Gaming.Input; nas voltas do dono de 2026-12-04, os efeitos ao vivo não chegaram ao controle com o jogo na frente (a história está no ADR-0028 e no ADR-0034).
- **Registro (Abrir registro):** em `%AppData%\ForzaPaddock\diagnostics\xbox-<data>.txt` (`Pad/XboxLog.cs`), só com números e ids, sem nomes.
  - **Com os efeitos ao vivo ligados,** uma linha por segundo: os pacotes (com carro), se o jogo estava na frente, o máximo de freio, acelerador, zebra e escorregamento, os avisos de troca, quantas vezes o app pediu vibração e a força máxima pedida a cada motor.
  - **Enquanto os motores recebem** (ao vivo ou num teste), outra linha por segundo, "motors": para cada controle, os ids (fabricante:produto), a ligação, o caminho e o formato do relatório aceito, os envios que deram certo, falharam ou passaram de 50 ms, o tempo médio e o maior de um envio, o ritmo, os zeros enviados e o motivo.
  - **Também anota:** os controles achados (ids, ligação, se têm o aparelho do XInput e o HID comum, o caminho escolhido e por quê), os controles virtuais deixados de lado, os erros ao abrir, cada troca de caminho, quando o jogo vai para a frente ou sai dela, o liga e desliga, os testes (com o passo do teste de 8 s) e os erros.
  - Um arquivo por vez que o app abre, só depois de ligar os efeitos ou tocar um teste; ficam os 10 mais novos, só neste PC.
- **Com mais de um controle Xbox ligado,** todos os que aceitam o relatório recebem. Um que só funciona pelo XInput fica parado enquanto outro recebe o relatório: o XInput não sabe qual controle é qual e, no cabo, zeraria os gatilhos do outro.
- **O DualSense e o Xbox** funcionam ao mesmo tempo, cada um na sua aba.

### Linhas entre as opções

Em todas as páginas, uma linha fina separa uma opção da outra, e também as voltas, as listas e os links do OBS (2026-11-30, pedido do dono, que em tela cheia não conseguia seguir uma opção do nome, à esquerda, até o valor, à direita). Na lista de voltas, a linha sob o mouse também fica mais clara. No código, o `Stack` desenha a linha entre duas peças com `IRuled` (chave, controle deslizante, lista, cor e caixa de marcar). Uma `Row` ou um `Stack` entra quando tem `Ruled = true`. Uma `Row` com `Wrap = true` quebra em linhas quando a janela fica estreita, sem separar um grupo (`Group()`: um rótulo e o seu controle); é o caso das unidades da aba Velocímetro, em que "Quadros por segundo" desce para a linha de baixo na janela menor.

### Idioma

Em **Ajustes → Idioma do app**: Automático (o idioma do Windows), Português ou English. O app reinicia para trocar e volta com as caixas ligadas, se estavam. O idioma do jogo não importa aqui.

**Tudo o que aparece segue o idioma do app** (pedido do dono, 2026-12-11: _"Tudo isso que tem em português nos overlays tem que ter em inglês também, na versão inglês do app."_):

- **os textos** vêm de `Strings.cs`, sempre em par PT-BR e inglês; em inglês, as caixas se chamam "overlays", como no site (a caixa de fundo continua "box");
- **os números** seguem o idioma do app, não o do Windows: em português, "0,94", "−0,73" e "7.250 rpm"; em inglês, "0.94", "−0.73" e "7,250 rpm". Vale nas caixas (barra de delta, radar, minimapa, turbo, força G, distâncias) e nos textos com números. Os tempos de volta ("1:42.318") e o relógio ("18:23") ficam iguais nos dois, como na HUD do jogo. Arquivos, JSON, registros e o protocolo do OBS usam sempre o formato fixo (cultura invariante);
- **as unidades:** o cv aparece como "PS" em inglês (o valor guardado continua "cv"), também nos botões da aba Velocímetro e no eixo da curva do motor. Com mph no velocímetro, as caixas de próximas corridas e de voltas e o custo da derrapagem passam para mi e mph; a lista de voltas e a análise 3D continuam em km e km/h (por enquanto);
- **a janela:** as datas da lista de voltas e das novidades, os números dos controles deslizantes e os da curva do motor seguem o idioma do app (as datas das voltas, "11/12 19:11" em português e "11 Dec 19:11" em inglês, com o mês escrito, porque um americano leria 11/12 como 12 de novembro); as maiúsculas dos títulos pequenos também seguem o idioma do app, não o do Windows. A pergunta de instalar o WebView2 usa a janela do próprio app (a do Windows rotularia os botões no idioma do Windows). Um erro do Windows (acesso negado, em uso por outro programa, não encontrado, disco cheio, aparelho desconectado) aparece no idioma do app, com o código, quando o Windows está em outro idioma; nos registros fica a mensagem do Windows;
- **a análise 3D** fala o idioma do app desde o primeiro texto, antes de as voltas chegarem (o app escreve o idioma na página; o do Windows, que o WebView2 usa, pode ser outro);
- **os avisos de terceiros** (Ajustes › Sobre) estão em português, a língua do projeto; em inglês, uma linha avisa isso antes deles, e o texto de cada licença vem em inglês;
- **o que fica no idioma do Windows:** as janelas do próprio Windows (abrir e salvar arquivo, escolher cor);
- **o que não se traduz:** nomes de carros e de tunes, os nomes das rotas (vêm do jogo, em inglês) e o que você mesmo nomeou (presets, designs de velocímetro). A cópia de um estilo pronto ganha o nome no idioma do app na hora em que é feita.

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

### Versão do dono: preencher a planilha

Só no `.exe` do dono do site (`ForzaPaddockDono.exe`), que nunca vai para as releases ([ADR-0033](../docs/adr/0033-preencher-a-planilha-pelo-app.md)). É a versão Colaborador mais o **modo planilha**, que preenche a planilha do Forza Paddock a partir da tela de tunes do jogo.

- **Configuração única** (Configurações › Planilha): "Copiar o script" copia o Apps Script já com uma chave secreta nova; na planilha, Extensões › Apps Script, cole, salve e implante como "App da Web" (executar como "Eu", acesso "Qualquer pessoa"). Cole o endereço que termina em `/exec` e aperte "Testar": o app diz quantas abas de classe o script vê. "Trocar a chave" faz outra chave (o script precisa ser colado de novo).
- **No jogo:** o atalho (Ctrl+Alt+P, trocável na mesma página) liga e desliga o modo. Ligado, abra a tune, role a tabela até "Drivetrain" e aperte P para mostrar o código. Quando a janela do código fecha e a mesma tune volta à tela, a linha vai para a planilha, e um aviso sobre o jogo diz "Na planilha ✓" com a aba.
- **O que o app escreve:** fabricante, modelo (ano e nome do catálogo), tunador (como o site escreve), nome da tune, tração, potência, peso, suspensão, pneus, data de criação e código. A aba é a classe da tune (pelo PI do selo "New" e do cartão com a moldura, lidos de novo ampliados) e o piso que o nome da tune diz ("dirt", "rally" e "trail" vão para Dirt; "CC", "XC", "cross country" e "off-road" para CC; os dois juntos, para as duas abas; nada disso, Road). **Dificuldade e notas nunca:** ficam com você, e a linha só vai para o site depois que tem dificuldade.
- **Código repetido:** o script completa só as células vazias da linha que já tem aquele código; nunca apaga o que você escreveu. Se o código já está em outra aba de piso da mesma classe (você moveu a linha, ou ficou com só uma de um par Dirt + CC), não cria outra linha: o aviso diz "Já está na planilha, em …".
- **Linha nova:** vai para a primeira linha da aba que está toda vazia, inclusive "Difficulty". O código é a primeira célula escrita, então uma escrita que falha no meio é completada na mesma linha na próxima tentativa.
- **Tunes parecidas:** só é a mesma tune quando o nome é igual (ou difere só por erro de leitura: o mesmo piso e as mesmas classes e números no nome) e a classe lida com a letra é a mesma. Assim, "A Road - Allround Meta" e "S1 Road - Allround Meta" do mesmo tunador nunca se misturam, e o código de uma nunca vai com a outra. A classe só vale quando foi lida com a letra.
- **Avisos:** "Código lido", "Código descartado: a tune mudou" (aperte P de novo), "Falta a classe" (fique na tela da tune um instante), "Tunador fora do Forza Paddock" (opt-out: não é escrito), "Já está na planilha, em …" e os erros do script (aba que não existe, chave que não confere).
- **Sem internet ou com o script fora do ar,** a linha espera em `sheet-queue.json` e o app tenta de novo a cada minuto. Uma linha que o script não consegue escrever (aba protegida, por exemplo) é tentada 5 vezes e depois sai da fila com o aviso "A planilha não conseguiu escrever em …".
- **Copiar o script** não deixa a chave no histórico da área de transferência do Windows (Win+V) nem na área de transferência na nuvem.
- **A data:** o jogo em inglês escreve mês/dia/ano; o app converte. Com o jogo em português os rótulos mudam e a leitura precisa de prints novos.

### O que fica no seu PC

Tudo fica em `%APPDATA%\ForzaPaddock`. A versão pública não envia nada; a versão Colaborador só envia as voltas que você mandar, uma a uma.

| Arquivo ou pasta | O que guarda |
|---|---|
| `settings.json` | Porta, repasse e opções |
| `presets/` | Um arquivo por preset |
| `references/` | Suas melhores voltas, que o delta usa |
| `laps/` | Todas as voltas e corridas gravadas, com todos os canais, para a análise 3D (cerca de 180 KB cada), até você apagar. As favoritas ficam em `laps/favorites.json` |
| `imported/` | As voltas de outros jogadores que você importou, e em `imported/drivers.json` o nome que cada um pôs na sua volta |
| `car-ordinals.json` | Os números dos carros no jogo que o app já aprendeu, com a origem de cada ligação e os pares que você esqueceu |
| `car-ordinals.v1.json` | A cópia do `car-ordinals.json` de antes da limpeza de 2026-12-11, feita uma vez só |
| `notes.json` | Suas notas sobre os carros e os tunes |
| `speedometers/` | Seus designs de velocímetro, um arquivo por design. Os estilos prontos vêm dentro do app |
| `engines.json` | A curva de potência e torque e as relações das marchas de cada carro e tune, aprendidas pelo velocímetro |
| `gforce.json` | Os recordes de força G de cada carro (o máximo segurado em cada direção, os picos e o tempo dirigido), para a caixa de força G |
| `collab-sent.json` | Só na versão Colaborador: quais voltas você já enviou |
| `sheet-queue.json` | Só na versão do dono: as linhas que ainda não chegaram à planilha |
| `diagnostics/` | Só quando você marca "Gravar diagnóstico" (Ajustes → Suporte): os pacotes do jogo como chegam, para estudar o que o jogo manda numa pausa, num rewind ou no mundo aberto. E os registros do controle Xbox (`xbox-<data>.txt`), com os efeitos ao vivo ligados ou depois de um teste (veja "Controle Xbox"), e os da caixa de próximas corridas (`races-<data>.txt`), com ela no layout (veja "Próximas corridas"). Desde 2026-12-12 também o dos números dos carros (`cars-<data>.txt`), sempre que há algo a anotar: os cartões e barras de cima lidos nos menus, o carro escolhido quando uma lista de carros fecha, cada número novo e por que foi ou não ligado, as ligações da tela de tunes e as limpezas. Só ids de carro do site e números, nunca o texto da tela; os 10 mais novos ficam, só neste PC (veja "O número de cada carro") |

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
| `dotnet build src/ForzaPaddock.App -c Release -p:Edition=Owner` | Gera a versão do dono, `ForzaPaddockDono.exe`: a Colaborador mais a pasta `Sheet/` (modo planilha, [ADR-0033](../docs/adr/0033-preencher-a-planilha-pelo-app.md)), com o script `tools/sheet-writer/sheet-writer.gs` e o `data/manual/opt-out.yaml` dentro. Só para o PC do dono; o CI não a monta |
| `ForzaPaddockColaborador.exe --collab-api <url>` | Abre a versão Colaborador apontada para outro recebimento, como o de teste do site (`pnpm collab:local`, `http://127.0.0.1:8787`) |
| `ForzaPaddockColaborador.exe --collab-api <url> --collab-selftest <código> <arquivo>` | Sem janela: confere o código, confere que um código errado é recusado e envia a volta gravada mais recente como benchmark. Escreve o resultado no arquivo. Recusa-se a enviar para o site de verdade |
| `ForzaPaddock.exe --preview <pasta> [pasta de voltas]` | Desenha no idioma escolhido em Ajustes (ou em outro, com `--lang pt` ou `--lang en` no fim), com as suas voltas ou as de outra pasta (use uma cópia; só lê). Desenha a janela "Limpar voltas" (`laps-clean.png`), as duas janelas de licença de Ajustes › Sobre (`about-licence.png`, `about-notices.png`) e, na versão Colaborador, a de envio (`collab-send.png`). Com uma cópia das voltas, a lista e a análise mostram os nomes das pistas, e uma pasta `<pasta de voltas>-imported` ao lado entra como as voltas de outros jogadores. Com um `news.json` (o `/data/news.json` do site) na pasta, o Início mostra as novidades, e as listas longas são abertas como num clique em "Mostrar mais" (`main-home-open-end.png`, com as alturas em `news-open.txt`). Desenha em PNG as caixas e cada página da janela, no tamanho normal (`main-<página>.png`), no menor (`narrow-…`) e em tela larga (`wide-…`), com o meio e o fim das páginas longas (e uma imagem por tela nas muito longas, `main-<página>-p1.png`…), com uma corrida inventada, todos os estilos de velocímetro (`speedo-accelerating.png`, `speedo-braking.png`, e com a rotação em número desligada e ligada em `speedo-rpm-number.png`, junto com o painel digital em cada mistura de rotação, potência e turbo; o Legacy com os extras em `speedo-legacy-extras.png`; o painel completo em `speedo-panel.png`), a barra de delta em oito visuais e momentos (`deltabar-looks.png`), o minimapa com um e com três fantasmas, e seguindo o carro a 150 m (`minimap-ghosts.png`; nas páginas, duas voltas da pista mais recente aparecem escolhidas como fantasma, só na foto), a curva de um motor inventado (`engine-curve.png`), a caixa de próximas corridas nos três formatos e em quatro momentos (`races-models.png`), as caixas da HUD sozinhas, no tamanho do preset da HUD numa tela 1080p, em cada visual ou modelo (`box-laps.png`, `box-laps-legacy.png`, `box-times.png`, `box-times-legacy.png`, `box-position.png`, `box-position-legacy.png`, `box-compass.png` e `box-compass-ring.png`), o preset da HUD inteiro em 1920 × 1080, com o minimapa e o velocímetro e sem a caixa de próximas corridas (ela só aparece entre as corridas, com o carro parado), sobre um céu escuro e um claro, no visual do app e no Legacy (`hud-preset.png`, `hud-preset-bright.png`, `hud-preset-legacy.png`, `hud-preset-legacy-bright.png`), a aba HUD com cada caixa escolhida (`main-hud-<caixa>.png`, e `-end` quando a página é longa), as caixas de drift, força G e suspensão em cada visual, as três sobre o jogo e a aba Dinâmica com cada uma escolhida (veja "Dinâmica do carro"), a aba Comandos com cada um dos três escolhido (`main-commands-inputs.png`, `-pad`, `-ghostpad`; veja "Controle na tela") e o servidor do OBS de ponta a ponta (`obs-check.txt`, que mede também quanto cada caixa da HUD e da Dinâmica leva para ser desenhada, e `obs-frame.png`), para revisar o visual sem o jogo |
| `ForzaPaddock.exe --ocr <pasta> <imagem>…` | Lê prints do jogo como o app lê a tela (moldura, OCR, regras das telas e dados do site) e grava em `<pasta>` o que entendeu e a caixa de tunes que mostraria. Nas telas de campeonato, a linha `races:` do relatório diz o que foi lido (inscrição ou antes da largada, a fração, a classe e as rotas), e `<imagem>-races.png` mostra a caixa de próximas corridas sobre o print. Na tela de detalhes de uma tune, a linha `sheet:` diz o que o modo planilha do dono tiraria dela (data, potência, peso, suspensão, pneus, tração, a classe e o PI do selo "New" e do cartão, e o piso pelo nome); na janela do código, `share code:` traz as duas leituras dos 9 dígitos. Com `FP_OCR_LINES=1`, o relatório traz também todas as linhas do OCR e, quando o cartão marcado é lido de novo sozinho, as linhas dessa leitura (`card |`) |
| `ForzaPaddock.exe --preview-speedo <pasta>` | Só as imagens dos velocímetros, bem mais rápido que o `--preview` inteiro: todos os estilos acelerando e freando, o Legacy nos momentos dos prints, o Legacy com os extras e o painel completo (aceita `--lang pt` ou `--lang en` no fim) |
| `ForzaPaddock.exe --preview-pads <pasta>` | Só os overlays de controle, desenhados direto em imagens, sem abrir janela nenhuma (pode rodar com o jogo aberto): o DualSense, o Xbox e o Minimalista parados, em momentos da demonstração, com tudo apertado em cada brilho e em lima, como fantasma e sem entrada, em 480 × 270 e 960 × 540 (o Minimalista nos tamanhos dele), sozinhos (PNG transparente) e em folhas sobre uma cena escura e uma clara; `timing.txt` traz quanto cada desenho leva |
| `ForzaPaddock.exe --perf-bench <pasta> [preset.json \| hud]` | Mede quanto cada caixa do seu preset (ou de um arquivo de preset, ou do preset da HUD com `hud`, que traz também a caixa de próximas corridas) custa por quadro no tamanho da sua tela, com a corrida inventada: desenhar, pôr na janela (fora de todas as telas, nada aparece) e fazer o PNG do OBS, e quantos milissegundos por segundo isso dá dirigindo. Mede também cada caixa da HUD em cada visual ou modelo (Forza Paddock e Legacy; régua e anel), no tamanho do preset da HUD, as caixas de drift, força G e suspensão em cada visual, no tamanho padrão delas (e se a imagem guardada da placa da força G dá o mesmo desenho), e cada estilo pronto de velocímetro (a um quinto da largura da tela; o painel completo, na metade). Confere também, pixel por pixel, que as partes guardadas da barra de delta e do radar não mudam a imagem. Lê suas configurações, o preset e os velocímetros; não grava nada seu. Escreve `perf-bench.txt` |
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
│  ├─ Telemetry/LapTracker.cs     # delta por distância, referências por carro e rota, melhor da sessão, volta anterior e qualquer carro da classe, os setores da volta, e o que a referência fez em cada ponto (as marcas do fantasma)
│  ├─ Telemetry/ReferenceFill.cs  # completa as melhores voltas de antes de 2026-12-04 com a gravação da mesma volta em LABS › Voltas
│  ├─ Telemetry/Sectors.cs        # os três setores (ADR-0029): as cores, com o que comparar, os melhores da sessão e o possível melhor
│  ├─ Telemetry/Slip.cs           # patinar, travar, sair de frente ou de traseira, e quando isso vale o aviso
│  ├─ Telemetry/InputTrace.cs     # últimos segundos de pedais e volante
│  ├─ Telemetry/TelemetrySession.cs # junta tudo num Frame; BoxRules diz quando cada caixa aparece
│  ├─ Hud/HudReading.cs           # o que as caixas da HUD mostram num momento, o alvo escolhido (HudTarget) e o que o app sabe da corrida pelo campeonato (HudRace)
│  ├─ Dynamics/DriftTracker.cs    # o ângulo de drift, quando um drift começa e acaba, e o pico (DriftReading)
│  ├─ Dynamics/GForceTracker.cs   # a força G, o rastro e os recordes de cada carro (GForceReading, GForceRecords e IGForceStore), nas regras do FH Companion
│  ├─ Dynamics/SuspensionTracker.cs # o curso das quatro rodas, o batente, as rodas no ar, as batidas e os últimos segundos (SuspensionReading)
│  ├─ Hud/HudTracker.cs           # a volta mostrada como no jogo, circuito ou sprint, o progresso, quanto falta, a última e a melhor do evento, o "!" do rewind, a posição, o rumo e a leitura mantida no pacote sem relógio de cada linha
│  ├─ Telemetry/RecordedLap.cs    # volta gravada com todos os canais (formato lido por src/telemetry3d/lap.ts)
│  ├─ Telemetry/LapStore.cs       # os arquivos das voltas e as favoritas; nunca apaga sozinho
│  ├─ Telemetry/SharedLap.cs      # o arquivo .fplap de uma volta exportada, a conferência ao importar e a pasta das importadas
│  ├─ Telemetry/LapLibrary.cs     # voltas por pista, a melhor de cada carro e o que uma limpeza apaga (regras iguais às de lap.ts)
│  ├─ Telemetry/RouteMatcher.cs   # o nome da pista pelo formato (ADR-0021), "custom" e os nomes dados pelo jogador
│  ├─ Look/AppLook.cs             # a aparência da janela que o jogador escolhe (cor de destaque, cantos, sombra, brilho, vidro, letra)
│  ├─ TextFile.cs                 # grava por um arquivo temporário, para nunca deixar meio arquivo
│  ├─ AppVersion.cs               # compara versões do app (0.1.1-beta.2 < 0.1.1-beta.10 < 0.1.1) para o aviso de versão nova
│  ├─ Telemetry/SyntheticDrive.cs # corrida inventada (teste sem o jogo e testes), com ultrapassagens (4º, 3º, 2º) e o rumo do carro
│  ├─ Screens/ScreenReading.cs    # regras das telas (linhas do OCR → carro e tune) e a moldura do cartão marcado
│  ├─ Screens/ScreenContext.cs    # a tela lida, com o carro e os tunes do site
│  ├─ Screens/ScreenHold.cs       # se a tela mudou (sem ler) e o que as caixas mantêm entre uma leitura e outra
│  ├─ Catalog/TuneCatalog.cs      # carros e tunes do /data/browse.json: achar o carro, ordenar, julgar o tune, nome da planilha
│  ├─ Catalog/NewsFeed.cs         # as novidades das listas de referência do /data/news.json (o Início)
│  ├─ Garage/Garage.cs            # tunes do save (cabeçalho), tune provável, números dos carros (com a origem e a limpeza única), notas e o que a caixa do carro diz
│  ├─ Garage/TuneNames.cs         # se dois nomes de tune são o mesmo tune: mesmos números e palavras quase iguais
│  ├─ Garage/CarChoice.cs         # qual carro vai ser dirigido: o cartão marcado quando a lista fecha, a barra de cima e o número novo do Data Out
│  ├─ Garage/LinkCheck.cs         # se as suas voltas desmentem um palpite (a maioria numa classe abaixo da de fábrica e das do site)
│  ├─ Speedo/SpeedoDesign.cs      # o design do velocímetro (todas as opções), os estilos prontos e os temas de cores
│  ├─ Speedo/SpeedoParts.cs       # as peças de cada formato e onde o jogador as pôs (centro e tamanho), ou que as escondeu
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
│  ├─ Pad/XboxReport.cs           # o relatório de vibração do Xbox (9 ou 16 bytes), a ligação pelo nome do aparelho, a ordem dos caminhos e o ritmo de reenvio
│  ├─ Pad/PadInputs.cs            # o que as caixas de controle mostram: botões, gatilhos e analógicos; os valores do jogo (ou do fantasma) postos num controle e o pisca da troca de marcha
│  ├─ Pad/PadReports.cs           # a leitura do controle: os relatórios de entrada do DualSense (USB, Bluetooth completo e curto) e o XInput, com a zona morta; e os valores inventados das prévias
│  ├─ Races/RouteNames.cs         # o nome lido comparado com as 91 rotas (inteiro, com erros do OCR, só as palavras próprias) e quais rotas dá para desenhar
│  ├─ Races/RaceScreen.cs         # a inscrição e a tela antes da largada pelas linhas do OCR, sem as palavras do jogo: frações, km, voltas, nomes e posições
│  ├─ Races/ClassBadge.cs         # a classe da inscrição pela cor do quadradinho
│  ├─ Races/Championship.cs       # o campeonato: o estado de cada corrida, a chegada pela distância e quando ele acaba
│  ├─ Races/CarPick.cs            # o carro sugerido: o melhor de cada carro em cada rota, somado, com e sem os meta
│  ├─ Races/RacesBoard.cs         # o que a caixa de próximas corridas desenha num momento
│  ├─ Presets/PictureFit.cs       # quando a imagem de uma caixa na tela serve também para o OBS (tamanho e proporção)
│  ├─ Presets/BoxOptions.cs       # o que as caixas mostram: os modelos de pedais e pneus, os avisos de escorregamento e as opções das caixas da HUD
│  └─ Presets/Preset.cs           # presets e JSON; o preset da HUD (Preset.Hud, com a caixa de próximas corridas) e onde cada caixa vai quando o jogador a liga num preset dele (Placement)
├─ src/ForzaPaddock.App/          # o app Windows (WinForms, net48), com o Core compilado dentro
│  ├─ TelemetryHub.cs             # recebe o UDP só em 127.0.0.1, repassa, alimenta a sessão
│  ├─ Overlay/OverlayWindow.cs    # janela transparente por cima do jogo; cliques passam para o jogo, menos numa área clicável (o botão da caixa de corridas)
│  ├─ Overlay/OverlayManager.cs   # mostra e esconde as caixas pela situação; modo de edição; a corrida do campeonato (voltas e tipo) para a HUD, com a caixa de corridas no layout
│  ├─ Overlay/BoxPainter.cs       # desenho de cada caixa, no visual do site
│  ├─ Overlay/BoxPainter.Models.cs # os modelos de pedais e pneus e a caixa de escorregamento
│  ├─ Overlay/BoxPainter.Radar.cs # o radar do fantasma (modelo De perto)
│  ├─ Overlay/BoxPainter.Minimap.cs # o minimapa: a pista inteira ou seguindo o carro, os setores, os pontos, os tempos e o possível melhor
│  ├─ Overlay/BoxPainter.Races.cs # a caixa de próximas corridas nos três formatos, o desenho de cada rota e o carro sugerido com o botão
│  ├─ Overlay/BoxPainter.Hud.cs   # o que as caixas da HUD dividem: letras pelo contorno (guardado, e em pequenas imagens), relógios, distâncias e as faixas do Legacy
│  ├─ Overlay/BoxPainter.Laps.cs  # a caixa de voltas, nos visuais Forza Paddock e Legacy
│  ├─ Overlay/BoxPainter.Times.cs # a caixa de tempos, nos dois visuais
│  ├─ Overlay/BoxPainter.Position.cs # a caixa de posição, nos dois visuais
│  ├─ Overlay/BoxPainter.Compass.cs # a bússola: régua ou anel
│  ├─ Overlay/BoxPainter.Drift.cs # o ângulo de drift: régua ou minimalista
│  ├─ Overlay/BoxPainter.GForce.cs # o radar de força G, com a placa redonda (a parte parada guardada): clássico ou minimalista
│  ├─ Overlay/BoxPainter.Suspension.cs # a suspensão: barras ou linhas
│  ├─ Overlay/BoxPainter.PadLooks.cs # os controles desenhados, DualSense e Xbox, com o comportamento do overlay HTML do dono
│  ├─ Overlay/BoxPainter.PadMinimal.cs # os dois overlays de controle: qual visual desenhar e o Minimalista
│  ├─ Overlay/PadBoxes.cs         # os comandos dos overlays de controle no exemplo (a demonstração ou os ao vivo) e quem segura a leitura do controle
│  ├─ Overlay/BoxBackground.cs    # a caixa de fundo: caixa, sombra suave ou nada, com opacidade, borda e cantos
│  ├─ Pad/DualSenseHid.cs         # acha o DualSense (HID, SetupAPI) e escreve os relatórios dos gatilhos; avisa se o HidHide o esconde
│  ├─ Pad/PadSpeaker.cs           # toca a vibração do corpo na placa de som do controle (WASAPI, modo compartilhado), só enquanto algo toca
│  ├─ Pad/PadLab.cs               # o controle: procurar, testar um efeito, soltar; e os efeitos ao vivo, em que cada pacote vira gatilho e vibração
│  ├─ Pad/XboxLab.cs              # o controle Xbox: a lista do Windows.Gaming.Input, os testes (inclusive o de 8 s com o jogo na frente) e os efeitos ao vivo, que só pedem à XboxPump
│  ├─ Pad/XboxPump.cs             # a linha que escreve nos controles Xbox: o pedido mais novo, o ritmo de cada ligação, os zeros, a troca de caminho e o fechamento
│  ├─ Pad/XboxDevices.cs          # acha os controles Xbox (interface XUSB e HID comum, sem os virtuais) e escreve o relatório, ou os cabos pelo XInput
│  ├─ Pad/XboxLog.cs              # o registro do Xbox: o que os efeitos ao vivo leram e pediram, e como cada controle recebeu, uma linha por segundo
│  ├─ Pad/PadReader.cs            # lê o controle para as caixas de controle (DualSense pelo HID, os outros pelo XInput), só leitura, só enquanto alguma caixa precisa
│  ├─ PerfBench.cs                # --perf-bench: quanto cada caixa custa por quadro na sua tela
│  ├─ Obs/ObsServer.cs            # as caixas para o OBS: um servidor local que manda cada caixa em PNG quando ela muda
│  ├─ Obs/FastPng.cs              # PNG rápido (sem filtro, deflate no nível mais rápido) para as imagens do OBS
│  ├─ Obs/ObsPages.cs             # as páginas que o OBS abre (todas as caixas, ou uma) e a lista de links
│  ├─ Hotkey.cs                   # o atalho de gravar voltas, registrado no Windows
│  ├─ Edition.cs                  # qual app é: o público, o Colaborador (-p:Edition=Collaborator) ou o do dono (-p:Edition=Owner, ADR-0033)
│  ├─ Sheet/                      # só no app do dono: o modo planilha (SheetMode.cs), a aba dele (SheetPage.cs) e o envio ao Apps Script (SheetClient.cs)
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
│  ├─ Ui/BoxPage.cs               # as abas de cada overlay (Pneus, Derrapagem, Carro, Tunes, Notas, Corridas): mostrar ou não, o exemplo mexendo e as opções (BoxPanel, que as abas Comandos, HUD e Dinâmica também usam)
│  ├─ Ui/BoxPanel.Pad.cs          # as opções dos dois overlays de controle, com as fileiras de botões e de cores que só elas usam
│  ├─ Ui/CommandsPage.cs          # a aba Comandos: os pedais, o controle e o controle do fantasma, um por vez; segura a leitura do controle enquanto mostra o exemplo
│  ├─ Ui/HudPage.cs               # a aba HUD: o botão "Criar preset HUD completa" e as quatro caixas da HUD, uma por vez
│  ├─ Ui/DynamicsPage.cs          # a aba Dinâmica: as caixas de drift, força G e suspensão, uma por vez, e os recordes de força G do carro
│  ├─ Ui/AppearancePage.cs        # Ajustes › Aparência: a cor de destaque e o visual da janela
│  ├─ Ui/AnalysisPage.cs          # LABS › Análise 3D, dentro da janela
│  ├─ Ui/HelpTip.cs               # o "i" ao lado das opções
│  ├─ Ui/NotesPage.cs             # página Notas
│  ├─ Ui/CarRecognition.cs        # o cartão "Carro reconhecido" da aba Carro e as janelas "Trocar carro" e "Carros aprendidos"
│  ├─ Ui/Dialogs.cs               # perguntas no visual do app (nome do preset, confirmar)
│  ├─ Ui/SpeedoPage.cs            # página Velocímetro: galeria flutuante sobre a prévia ao vivo (onde as peças se organizam), e o editor
│  ├─ Ui/EngineChart.cs           # o gráfico da curva do motor: potência, torque, pontos de troca e faixa ideal
│  ├─ Ui/DeltaPage.cs             # página Delta: mostrar ou não, prévia ao vivo e todas as opções da barra
│  ├─ Ui/EditorWidgets.cs         # peças do editor: controle deslizante, caixa de marcar, lista, cor, seção
│  ├─ Ui/BoxStyleRows.cs          # as opções da caixa de fundo (página Overlays e página Delta)
│  ├─ Ui/OwnOpacityRows.cs        # a opacidade só de uma caixa, na aba dela (e a do velocímetro)
│  ├─ Ui/Licences.cs              # Ajustes › Sobre: a licença do app e os avisos de terceiros, lidos de dentro do .exe
│  ├─ Ui/CreatorPage.cs           # página Apoie o projeto: quem faz, os contatos do dono (copiar) e os botões de doação
│  ├─ Creator.cs                  # os contatos do dono e os links de doação (iguais aos DONATE_LINKS de src/lib/site.ts)
│  ├─ Ui/PadPage.cs               # página Controle › DualSense: o status do controle, os efeitos ao vivo e os botões de teste
│  ├─ Ui/XboxPage.cs              # página Controle › Xbox: o controle, o caminho e a ligação, os testes dos motores e o de 8 s, e os efeitos ao vivo
│  ├─ Ui/HotkeyField.cs           # o campo onde se aperta o atalho
│  ├─ Speedo/SpeedoPainter.cs     # o desenho de todo velocímetro (no jogo, na prévia e na galeria), as marcas roxas do fantasma e a suavização do ponteiro
│  ├─ Speedo/EmbeddedFonts.cs     # carrega a Barlow de dentro do .exe para o Legacy
│  ├─ Fonts/                      # a Barlow Medium (normal e itálica) e a licença dela (OFL.txt)
│  ├─ Speedo/SpeedoPainter.Legacy.cs # o Legacy e os extras dele (luzes em coroa ou barra, mostradores pequenos, TC e STAB no anel, pedais, setas)
│  ├─ Speedo/SpeedoPainter.Panel.cs  # o painel completo, com as partes paradas guardadas numa imagem por visual e tamanho
│  ├─ Speedo/SpeedoPainter.Parts.cs  # cada peça desenhada no lugar do jogador: a caixa do modelo levada ao centro dele e escalada igual nos dois sentidos
│  ├─ Speedo/SpeedoStore.cs       # designs (estilos e os seus), o design em uso, unidades e sensibilidade das luzes
│  ├─ Overlay/DeltaBarPainter.cs  # o desenho da barra de delta (no jogo, na prévia e nas imagens) e as cenas da prévia
│  ├─ Overlay/DeltaBarStore.cs    # o visual da barra, guardado nas configurações do app
│  ├─ AnalysisForm.cs             # a análise 3D (WebView2 com a página de src/telemetry3d), na aba LABS; sozinha numa janela só no --preview-3d
│  ├─ Data/routes.json            # os formatos das rotas, gerados por `pnpm app:routes` (vai dentro do .exe)
│  ├─ WebView2Host.cs             # DLLs do WebView2 e script da página carregados de dentro do .exe
│  ├─ Screens/OcrReader.cs        # o OCR do Windows (WinRT, pelo pacote Microsoft.Windows.SDK.Contracts, só referência)
│  ├─ Screens/ScreenWatcher.cs    # olha a tela do jogo nos menus, uma vez por segundo (o cartão marcado de uma lista de carros a cada 0,4 s), e lê quando algo muda
│  ├─ Screens/RacesWatch.cs       # as telas de campeonato lidas, os pacotes, e o quadro da caixa de corridas (desenhos, melhores e carro sugerido, em segundo plano)
│  ├─ Screens/RacesLog.cs         # os registros de texto: o da caixa de corridas em diagnostics\races-<data>.txt (ids de rota e decisões) e o dos números dos carros em cars-<data>.txt (ids de carro e números), nunca o texto da tela
│  ├─ Screens/SeeThrough.cs       # copia a tela por trás das caixas do app
│  ├─ Screens/CatalogStore.cs     # baixa e guarda os dados do site
│  ├─ Screens/NewsStore.cs        # baixa e guarda as novidades do site (/data/news.json)
│  ├─ Screens/UpdateStore.cs      # pergunta ao site a versão mais nova do app (/data/app.json), para o aviso no Início
│  ├─ Screens/GarageStore.cs      # lê o save (só leitura), aprende e corrige os números dos carros (e a limpeza única), guarda as notas
│  └─ Storage.cs                  # settings, presets (e se um arquivo de preset já tem um nome), referências e "abrir com o Windows"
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
  - **Barra de abas:** cada aba tem 92 px e estreita quando não cabem todas. Com a aba HUD (2026-12-10), Overlays tem doze abas, e na janela mais estreita (760 px) cada uma fica com 54 px; o mínimo passou de 56 para 52 px, para a barra não encostar nas bordas da janela.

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

### Licença e avisos de terceiros

O código segue a [PolyForm Noncommercial 1.0.0](../LICENSE.md), em nome de danielversiani ([ADR-0032](../docs/adr/0032-licenca-polyform-noncommercial.md)). Os avisos de terceiros estão em [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

O app mostra tudo isso em **Ajustes › Sobre**, em três cartões:
- a versão e o site;
- a licença, com um resumo e o botão "Ler a licença";
- as peças de outros projetos (three.js, WebView2 SDK, Barlow), com o botão "Ler os avisos completos".

Os textos vão dentro do `.exe`, junto com os avisos de terceiros e as licenças do three.js, do WebView2 SDK (`LICENSE.txt` e `NOTICE.txt`) e da Barlow (o `EmbedExtras` e, para a Barlow, o grupo comum de recursos do `.csproj`). O `LICENSE.md` e a licença do three.js só entram se existirem na hora da compilação. Sem eles, o app mostra o link para o arquivo no GitHub.

A linha de direito autoral do `.exe` (Propriedades › Detalhes) vem do `Directory.Build.props`.
