# Changelog

Mudanças relevantes do projeto (código, schema de dados, decisões). Mudanças de **dados** das fontes não entram aqui; ficam no histórico do Git e no changelog gerado pelo site.

Formato baseado em [Keep a Changelog](https://keepachangelog.com/pt-BR/1.1.0/).

## [Não lançado]

### Corrigido
- 2026-12-15: **Playlist: a aba Verão levava ao outono** (pedido do dono: _"Corrigir também o site estar abrindo a playlist no outono. Veja o que deu errado."_). O outono (10 a 17 de dezembro) é a semana certa: as datas do artigo da série 8, a tabela do forza.net e as planilhas de LogikJ e Noa Miyako batem. O erro: a frase do forza.net que diz a semana atual parou em "Summer, ends December 10", e
  - **as abas de estação seguiam essa frase:** o ● ficava no verão e o link do Verão era `/playlist/`, que já mostrava o outono; não dava para abrir o verão. Agora as abas marcam e levam à semana ao vivo, e o verão abre `/playlist/s08-summer/`;
  - **o site só trocava de semana quando outro dado mudava:** na virada de 10 de dezembro ficou 13 h no verão encerrado. Agora todo sync grava a semana ao vivo como `current` (`withLiveSeason` em `pipeline/normalize/playlist.ts`), e o primeiro sync de hora em hora depois da virada já publica o site na semana nova.
- 2026-12-15: **Espelhos: marcas de Noa Miyako com sobra** ("Mercedes-Benz -", "Alfa Romeo ·"). A marca vem em inglês e em chinês ("Mercedes-Benz 梅赛德斯-奔驰"); ao tirar o chinês sobrava o traço do meio. Agora fica só a parte em inglês (`makeOf`), com testes.

### Adicionado
- 2026-12-15: **Espelhos mais fáceis de ler** (pedido do dono: _"Coloca elementos de cores pra ajudar na identificação das coisas, lista as tunes numericamente também"_; [ADR-0037](docs/adr/0037-espelho-das-tabelas-das-fontes.md), item 11): número de cada tune, classe e tier coloridos como no resto do site, dificuldade do verde ao vermelho, piso e tração coloridos, barra do tier à esquerda, um tom por carro, tunadores em destaque, colunas de texto longo mais largas, títulos das planilhas em inglês traduzidos e uma legenda das cores.

- 2026-12-14: **A tune de ESV Birdy para o McLaren W1 escondida** (pedido do dono: _"Tem uma tune do esv birdy que tem na planilha e não aparece no site nem na lista nem na página do carro"_). Ela estava lá, mas dentro de "+6 outras tunes": no cartão de cada classe e piso, a tune com código vem primeiro, e as tunes sem código que a tabela de meta recomenda (Noa Miyako não tem códigos) iam para a lista fechada. Agora, abaixo da melhor tune, todas as outras que a tabela de meta recomenda aparecem abertas ("Também recomendadas pela tabela de meta"); só o resto fica em "+N outras tunes". Vale para a lista de tunes e para a página do carro.
- 2026-12-14: **Tabela de Noa Miyako parada desde 2026-12-07** (achado ao investigar o pedido do dono sobre uma tune do McLaren W1 que não aparecia no site). Desde a sincronização de 2026-12-07, as abas da tabela trazem títulos de coluna bilíngues ("制造商 Manufacturer"); o leitor exigia o título exato e marcava a fonte como degradada, e o site ficou com a cópia de 2026-12-07. Agora:
  - **o leitor aceita** um título em chinês seguido do inglês (`findHeader` com `englishGloss`, em `pipeline/lib/table.ts`), com testes; os títulos só em chinês continuam valendo;
  - **a amostra de testes** da Noa foi renovada e inclui a aba de carros novos (新车调校速递);
  - **100 observações novas** da tabela ganharam tradução em `data/manual/translations.yaml` ([ADR-0014](docs/adr/0014-traducao-dos-textos-das-fontes.md));
  - **a fonte passa a `granted`:** Noa Miyako autorizou o uso com a condição de citar a fonte (informado pelo dono em 2026-12-14; [ADR-0016](docs/adr/0016-fontes-publicas-com-opcao-de-saida.md)).

  Numa sincronização local, a tabela inteira foi lida de novo: 38 rankings de carro × classe × piso a mais (como o NISMO 400R em quatro classes e o McLaren Sabre em A), 4 carros subiram e 2 desceram de tier, 61 tunes creditadas a mais e 1 a menos. Os dados do site só mudam na próxima sincronização agendada depois do merge.
- 2026-12-12: **App: o nome do carro escolhido na lista de carros** (pedido do dono: _"Pego um carro pela primeira vez e a caixa "carro" continua mostrando só o número."_; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)). Numa lista de campeonato com limite, o carro de antes (na barra de cima) e o escolhido tinham a mesma classe e PI, e o app não aprendia nada. Agora:
  - **numa lista de carros,** o app olha só o cartão marcado a cada 0,4 s, copiando só uma faixa da tela em volta dele, e lê só o recorte quando ele muda; a leitura liga também com só a caixa Carro no layout;
  - **o cartão marcado quando a lista fecha é o carro escolhido,** e o número novo que o Data Out manda logo depois, com a mesma classe e PI, fica ligado a ele. Com o cartão e a barra de cima mostrando o mesmo carro, é uma prova ("escolhido na lista de carros"); só com o cartão, um palpite com "?" ("escolhido na lista de carros, a confirmar"), que a tela de tunes ou a próxima saída dirigindo confirmam ou corrigem. O número novo nunca é o carro de antes: a lista abre no carro atual, e sair dela sem escolher não ensina nada. Com o mesmo número de antes, só a barra de cima nomeia o carro;
  - **a escolha não passa por cima de provas:** troca uma ligação antiga, um palpite só com a barra de cima concordando, e nunca a tela de tunes ou a sua escolha; só o cartão troca apenas uma ligação antiga do mesmo número e nunca tira um carro de outro número. Quando não troca, o cartão "Carro reconhecido" mostra o carro escolhido com "Usar este carro";
  - **a caixa Carro** pega o nome novo na hora;
  - **um registro** em `diagnostics\cars-<data>.txt`, só com ids de carro e números, diz por que um número foi ou não ligado.
- 2026-12-12: **App: carros com o nome errado na sugestão da caixa de próximas corridas** (pedido do dono: _"como o Salen S7 LM que está sendo colocado na lista da classe A, mas ele é da S1"_; [ADR-0030](docs/adr/0030-overlay-de-proximas-corridas.md)). A classe estava certa; o nome vinha de uma ligação antiga errada. Agora:
  - **só nomes confiáveis:** um palpite aparece com "?", e um palpite que as suas voltas desmentem (a maioria das voltas numa classe abaixo da de fábrica do carro e de todas as do site) ou um número sem carro aparece como "Carro nº …", sem a etiqueta META;
  - **uma limpeza única** (versão 3 do `car-ordinals.json`, com cópia em `car-ordinals.v2.json`) tira as ligações antigas desmentidas, e o palpite pelo save não cria um desmentido. Um palpite pelo save já feito fica (só aparece como "Carro nº …" na caixa): desde 2026-12-11 ele é forte, e o app não o refaria.

  Uma revisão independente do código, no mesmo dia, achou seis casos, todos corrigidos e com testes: sair de uma lista aberta no carro atual ligava o carro de antes ao próximo número novo; uma escolha vista uma vez só valia como prova; uma leitura da tela inteira mais longa que 1 s perdia a escolha (agora vale a olhada anterior, até 2,5 s); a olhada no cartão copiava a tela inteira a cada 0,4 s; uma falha ao gravar o `car-ordinals.json` fechava o app; e uma volta só numa classe abaixo desmentia uma ligação. Conferido com testes novos (carros e números inventados) e nas duas versões do app compiladas; nada disso foi visto no jogo ainda.
- 2026-12-11: **App: os overlays em inglês** (pedido do dono: _"Tudo isso que tem em português nos overlays tem que ter em inglês também, na versão inglês do app."_; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)). Na versão em inglês, nada mais aparece em português sobre o jogo:
  - **o cv** dos velocímetros (e o "CV" do mostrador de potência do Legacy) aparece como **"PS"** em inglês; o valor guardado continua "cv";
  - **o tune de exemplo** da caixa Carro, enquanto você posiciona as caixas, se chama "Dirt rally" em inglês;
  - **a cópia de um estilo de velocímetro** ganha o nome que aparece na tela e "(mine)" em inglês ("Rally (mine)", não mais "Rali (meu)");
  - **a barra de delta mostrava a chave "deltabar.from.Imported"** (nos dois idiomas) na primeira volta com uma volta importada como referência; agora, "VOLTA IMPORTADA" / "FROM IMPORTED LAP". E quando a origem da estimativa não cabe entre os nomes, ela sai: com "SEU MELHOR · CARRO DA CLASSE" à direita, as duas se sobrepunham, em português e em inglês;
  - **os números seguem o idioma do app,** não o do Windows: em português, "−0,73" na barra de delta, no radar e no minimapa (era "−0.73"), "14,5 psi", os tempos dos setores do minimapa e o G do Legacy com vírgula; as rpm com o separador do idioma ("7.250" em português, "7,250" em inglês; antes vinham do Windows). Os tempos de volta e o relógio ficam como na HUD do jogo, com ponto. Isto muda a barra de delta em português que o dono aprovou;
  - **o comprimento da rota** na caixa de próximas corridas segue o velocímetro: em mi com mph (era sempre km);
  - **inglês mais natural** nas caixas e na janela: "ANY CAR IN CLASS" (era "CAR OF THE CLASS"), "CLOCK" no Painel (era "TIME", que parecia tempo de volta), "SUGGESTED CAR", "THEORETICAL BEST" no minimapa e "Theoretical best" na opção (eram três nomes para a mesma volta), "bump stop" embaixo de cada roda na suspensão, o mesmo nome da opção "Count bump-stop hits" e da ajuda (eram três nomes), "overlays" em vez de "boxes", "Search again", "Shortcut", "Font", "limiter", rótulos mais curtos onde eram cortados ("First light (%)", "Your best in class", "Frame rate") e os avisos do modo planilha;
  - na referência do texto "Voltar ao modelo" do velocímetro, a seção se chama "O que mostra" (o texto dizia "O que mostrar").

  Conferido com testes novos e nas imagens do `--preview` em inglês e em português. A janela do app ficou para a entrada seguinte.
- 2026-12-11: **App: a janela em inglês** (a segunda etapa do pedido acima; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)). Na janela do app em inglês:
  - **o "cv"** dos botões da aba Velocímetro e do eixo da curva do motor aparece como "PS"; o tune de exemplo da aba Carro se chama "Dirt rally";
  - **os números e as datas** seguem o idioma do app, não o do Windows: controles deslizantes, inclinação, curva do motor, barra de delta, vibração, datas da lista de voltas e das novidades;
  - **a análise 3D** abre no idioma do app desde o primeiro texto ("No laps recorded yet…" em inglês; antes, o idioma do Windows até as voltas chegarem), com "Sprint" e "Time window" (era "Slice");
  - **a pergunta de instalar o WebView2** usa a janela do próprio app, com os botões no idioma do app (a do Windows os rotulava no idioma do Windows);
  - **erros do Windows** (DualSense, Xbox, alto-falante do controle, OBS, exportar volta) aparecem no idioma do app, com o código, quando o Windows está em outro idioma; os registros guardam a mensagem do Windows;
  - **os avisos de terceiros** (Ajustes › Sobre) continuam em português, com uma linha em inglês que avisa isso;
  - **inglês mais natural na janela** (da revisão do mesmo dia): "Close up (the original radar)" no radar (era "the earlier radar", que parecia o de cima da lista), "Minimum pedal" nos gatilhos do DualSense e do Xbox (era "Only with the pedal past"), "Show the force the driver feels" e "Trail duration" na força G, e a ajuda de "Mark the peak" no drift;
  - **as datas das voltas em inglês** saem como "11 Dec 19:11" (eram "11/12 19:11", que um americano lê como 12 de novembro), no Início, na lista de voltas e no envio do colaborador; em português continuam "11/12 19:11";
  - **as letras maiúsculas** dos títulos pequenos (como "EM USO" e "MEUS DESIGNS") seguem o idioma do app, não o do Windows (num Windows em turco, "In use" virava "İN USE"); as opções de casas decimais da barra de delta mostram "0,00" em português, como a barra;
  - **o nome da versão do dono** ("Forza Paddock Dono" / "Owner") vem do `Strings.cs`, como o do colaborador; 14 textos que nada mais mostrava saíram do `Strings.cs`;
  - **opções apagadas quando não valem**, como as do drift: na força G, o rastro, a duração dele (também com o rastro desligado), a área dos recordes e os picos ficam apagados no visual Minimalista; na suspensão, "Contar batidas no batente" só vale nas Barras e "Duração das linhas" só nas Linhas;
  - **textos que não cabiam na janela menor:** "awaiting game" no estado do DualSense (era "waiting for the game", cortado), "Ruler lighting" na barra de delta (era "How the ruler lights up", cortado), "per second" no lugar de "a second", e o modo planilha com "Fill in", "Shortcut" e "accepting";
  - **visual, nos dois idiomas:** o título das páginas não corta mais a parte de baixo do "p" e do "g" (como em "Upcoming races"); na versão Colaborador, com o título longo na janela menor, a marca COLLABORATOR vai para a linha de cima; "Quadros por segundo" desce para a linha de baixo na janela menor (o botão 30 ficava fora); a dica do atalho de gravar voltas quebra a linha em vez de ser cortada. No `--preview`, a página `narrow-pad` mostra o DualSense (mostrava o Xbox).

  Conferido em todas as páginas do `--preview` em inglês (janela normal e menor) e por amostra em português. A análise 3D não entra no `--preview`: conferida pelo código. A página do modo planilha (versão do dono) também não: conferida pelo código.
- 2026-12-11: **App: o carro errado na caixa Carro** (print do dono: a caixa dizia "1993 Schuppan 962CR" com ele no Porsche 918 Spyder, *"A identificação dos carros no overlay de 'carro' ainda está falhando muito."*; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **nomes de tune comparados de verdade:** os tunadores repetem o mesmo nome em vários carros, mudando só um número. Agora dois nomes só são o mesmo tune com os mesmos números (54.8 nunca é 54.3) e as mesmas palavras, a não ser por um deslize de uma ou duas letras (outra palavra ou outra letra de classe é outro tune). Antes "54.8" virava "54" e "8", e um tune do 918 que o site não lista passava por um do Schuppan, do mesmo criador;
  - **cada ligação guarda de onde veio:** escolhida por você, confirmada pela tela de tunes, aprendida ao sair dirigindo, palpite pelo nome do tune ou antiga. Uma origem mais fraca nunca troca uma mais forte, e nada troca a sua escolha;
  - **a tela de tunes corrige os palpites** (ideia do dono): antes ela pulava os números que já tinham carro. Ela troca só palpites e ligações antigas, nunca uma prova, e pula os números provados como outro carro e os de um carro para o qual o site lista o mesmo tune. Com o mesmo tune em vários números, decide a pasta que o jogo acabou de regravar ao aplicar o tune. Quando o carro sai do cartão escolhido antes, e não da leitura, ela não aprende nada;
  - **o palpite pelo save** só vale quando o tune está num número só do save e num carro só do site;
  - **limpeza única do `car-ordinals.json` antigo**, com uma cópia em `car-ordinals.v1.json` feita antes da primeira mudança, venha de onde vier: um carro em vários números fica no que o save prova, e as ligações que o save contradiz saem. As sem prova ficam como antigas;
  - **"?" na caixa Carro** depois do nome de um carro que ainda é palpite;
  - **cartão "Carro reconhecido" na aba Carro:** o número do carro dirigido, o carro ligado e a origem, com "Trocar carro…" (que também confirma um palpite, e avisa antes de tirar o carro de outro número), "Esquecer" e "Carros aprendidos";
  - os nomes dos carros no resto do app mudam junto quando uma ligação muda, sem reabrir;
  - o `--preview` não grava mais os arquivos da garagem (números dos carros e notas).

  Conferido com testes novos (nomes inventados) e nas imagens do `--preview`; falta ver no jogo, e a limpeza ainda não rodou no arquivo do dono.
- 2026-12-09: **App: próximas corridas só com a rota da corrida 1** (print do dono: *"acho que é quando eu pego um carro novo"*; [ADR-0030](docs/adr/0030-overlay-de-proximas-corridas.md)):
  - **a inscrição lida pela metade** (a tela deslizando quando você sai dela para escolher o carro) virava um campeonato menor e tomava o lugar do certo. Agora a fração dá o total, cada rota vai para o seu lugar e a leitura só completa o campeonato que já está na caixa;
  - **a inscrição esquecida ou vista rápido demais:** o app guarda a última inscrição lida por 10 minutos, e a tela antes da largada pega as rotas dela quando concordam;
  - **leitura mais rápida** enquanto a inscrição não foi lida inteira (a cada 0,35 s, por até 2 s depois dela e no máximo 5 s seguidos);
  - **o PI do carro lido como fração** ("A 718" como "7/8") quando a fração de verdade não era lida: a fração agora precisa estar junto das rotas;
  - **um circuito lido como sprint** não faz mais o campeonato ser esquecido nas voltas que faltam;
  - **uma volta de um circuito não lido encerrava mais de uma corrida,** por causa do pacote sem relógio que o jogo manda em cada linha de chegada;
  - **velocidades** ("km/h") não contam mais como comprimento de corrida;
  - **registro novo** em `diagnostics\races-<data>.txt`, com a caixa no layout: o que foi lido e o que o app decidiu, só com ids de rota e números.

  Conferido com testes novos e `--ocr` nos prints antigos; falta ver no jogo.
- 2026-12-08: **App: reconhecimento dos carros nos menus** (apontado pelo dono com prints: *"a identificação de carros está muito falha"*; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **a M2 aparecia como a M3 GTS:** quando o nome do cartão marcado não era lido, o app usava o carro da barra de cima, que é o carro dirigido, não o escolhido. Agora a barra de cima nunca substitui o cartão;
  - **o carro da fileira de cima sem lista de tunes:** o OCR da tela inteira perdia o nome desses cartões. O app lê de novo só o cartão marcado, recortado e aumentado;
  - **nomes que o OCR não lê:** o OCR do Windows nunca lê um "M2" sozinho. Sem o modelo, o app usa o ano, a marca e a raridade do cartão, se só um carro bater. A comparação também aceita 0/O, 1/I/L e espaços sumidos ("M3GTS"), e desempata as edições pela raridade;
  - **carros que ficavam "carro #…":** o app aprende o número do carro também na tela de tunes (pelo tune com o mesmo nome e criador no save) e ao sair dirigindo (pela classe e o PI do carro escolhido nos menus). Cada carro fica com um número só;
  - **a M3 1997 não reconhecida na tela de tunes** (segundo teste do dono): o OCR também não lê "M3" sozinho, e o app tomava o nome do tune pelo modelo. Sem o modelo, vale o ano e a marca; com dois carros do mesmo ano e marca, decide o tune da tela (se está no site) ou o cartão marcado antes na lista de carros.

  Conferido nos prints do dono (`--ocr`: M4 Competition, as duas M3 GTS e a M2 certas), em 40 prints antigos (sem diferença) e nos 681 carros do catálogo; falta ver no jogo.
- 2026-12-08: **App: caixa de notas sumida na tela de tunes** (dono: *"pelo menos as notas sobre o carro abra, mesmo que não tenham notas escritas"*): na tela de tunes ela aparece sempre, mesmo sem tunes no site, e diz quando o carro ainda não foi reconhecido.
- 2026-12-08: **App: próximas corridas** (apontados pelo dono; [ADR-0030](docs/adr/0030-overlay-de-proximas-corridas.md)):
  - **sprint desenhado como circuito,** com uma reta entre a chegada e a largada: um número solto na linha do sprint virava voltas. O tipo da rota reconhecida agora vence;
  - **caixa presa** depois de um campeonato que acabou por falta de jogadores: o campeonato agora acaba com 30 s no mundo aberto (eram 90 s), com a garagem vista depois da largada, ou em 3 minutos numa inscrição que nunca começou;
  - **caixa ainda presa** no segundo teste do dono, que foi da última corrida para a tela de tunes: a tela de tunes também encerra um campeonato começado; os resultados lidos como "tela antes da largada" não trazem de volta uma corrida feita nem um campeonato acabado; uma tela sem rota conhecida não começa campeonato; e sem tela nova o fim vem em 5 minutos (eram 10).
- 2026-12-07: **Vídeos da página do app no iPhone e no Safari** ([ADR-0012](docs/adr/0012-hospedagem-cloudflare-pages.md)): o Safari pede um vídeo em pedaços e não toca quando o servidor manda o arquivo inteiro, e os arquivos estáticos do Cloudflare respondiam assim. Agora os vídeos passam pelo Worker, que devolve só o pedaço pedido. Conferido no ambiente do Cloudflare rodando localmente (`wrangler dev`) e com testes; falta ver num iPhone.
- 2026-12-05: **App: caixas que voltavam ao lugar ou cortavam o desenho ao editar** (apontado pelo dono antes de gravar os vídeos da página do app):
  - **a barra de delta e o velocímetro** ficavam com qualquer formato enquanto o canto era puxado, e a barra ficava mais estreita que o mínimo (30% da tela). Em "Terminar edição", voltavam de repente ao formato e ao tamanho do design. Agora mantêm o formato enquanto você puxa, a barra não passa do mínimo, e a caixa fica onde e como você soltou;
  - **o desenho cortado:** o velocímetro e a barra de delta só eram desenhados de novo quando o ponteiro ou os números mudavam, e por isso mostravam a imagem antiga, cortada ou pequena, até mexerem. Agora toda caixa é desenhada de novo assim que muda de tamanho;
  - **a posição:** o app lê a posição da caixa direto do Windows quando você a solta, e desenhar a caixa nunca a muda de lugar.

  Conferido com um teste do próprio programa (formato, largura mínima, desenho novo e posição); falta conferir com o mouse, no jogo.
- 2026-12-04: **App: "Rotação em número" não mudava nada no painel digital** (apontado pelo dono, que usa um painel digital próprio): esse formato sempre mostrava a rotação grande à direita. Agora segue a opção. Desligada, a potência ou o turbo ficam no lugar e, sem nenhum dos dois, a velocidade e a marcha vão para o meio. Os outros formatos já seguiam a opção. O `--preview` desenha cada estilo com ela desligada e ligada (`speedo-rpm-number.png`).
- 2026-12-04: **App: carros da análise 3D apagados ao longe:** a névoa da cena escurecia as setas A e B quando a câmera ficava longe, numa rota comprida. Agora as setas, as letras e as batidas não pegam névoa.
- 2026-12-04: **App: "Mostrar mais" nas novidades do Início** (visto pelo dono na lista da Noa Miyako, com 120 mudanças): a lista aberta passava do fim do cartão, e a barra de rolagem parava onde a lista fechada acabava. Quando uma parte da página cresce (uma lista aberta, um texto com uma linha a mais), a página inteira agora se arruma de novo. O `--preview` tira uma foto do Início com as listas abertas (`main-home-open-end.png`) e anota as alturas em `news-open.txt`.
- 2026-12-04: **README do app:** o caminho `%LOCALAPPDATA%\ForzaPaddock\app.json` aparecia estragado.
- 2026-12-03: **Playlist nova sem entrar no site** (avisado pelo dono, na estreia da Série 8 "Horizon Holidays"). Eram dois atrasos somados:
  - o forza.net ainda não tinha publicado a semana nova na tabela oficial (às 17:07 UTC, 2 h 37 min depois da virada, a página dizia "City Life - Spring … through December 3");
  - o `sync` agendado "de hora em hora" roda só umas 3 vezes por dia no GitHub (8 h entre execuções em média) e estava havia 25 h sem rodar. Mesmo com o forza.net em dia, a semana nova podia levar um dia para chegar.

  Agora, de 48 h antes do fim da semana até a semana nova aparecer, a execução do `sync` fica de vigia: lê a playlist do forza.net a cada 30 min, repete o sync completo a cada 2 h e começa sozinha a execução seguinte (`.github/scripts/sync.sh`, `pnpm playlist:watch`). No dia da virada, o site também passa para a semana nova às 14:30 UTC em vez de só no dia seguinte, quando a tabela já tem as datas dela. Ver [RUNBOOK §1b](docs/RUNBOOK.md#1b-a-playlist-nova-não-apareceu-no-site).
- 2026-12-01: **App: caixas de tunes e de notas piscando nos menus** (apontado pelo dono; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)): uma caixa em cima do nome do carro ou do tune escondia o que o app precisa ler. Agora o app lê o jogo por trás das próprias caixas. Também lê menos vezes quando nada muda e só esconde a caixa depois de duas leituras ruins seguidas. Falta conferir no jogo.
- 2026-11-30: **App: voltas antigas apagadas sem avisar** ([ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)): a cada volta gravada, o app apagava as mais antigas e guardava só as 200 mais recentes. Agora ele guarda todas, e só o jogador apaga. A 0.1.0-beta.1 ainda tem esse limite.
- 2026-11-30: **App: caixas distorcidas no OBS em cenas 21:9** (apontado pelo dono, com uma cena de 3440 × 1440):
  - **tamanhos novos** em "Tamanho da cena do OBS": 2560 × 1080, 3440 × 1440 e 3840 × 1600 (21:9), e 3840 × 1080 e 5120 × 1440 (32:9), além dos 16:9;
  - **a página do OBS nunca estica uma caixa:** com o tamanho errado no app, ela mantém a forma e continua do mesmo lado da tela. Antes, a barra de delta e o velocímetro ficavam 34% mais largos numa cena 21:9 com um tamanho 16:9;
  - **a imagem da tela** só vai para o OBS quando tem a mesma proporção; senão, a caixa é desenhada de novo.
- 2026-11-28: **App: caixas travando no OBS** (o dono viu as caixas "a uns 6 quadros por segundo" nas gravações):
  - o PNG de cada caixa é feito numa linha própria, com um codificador rápido, e a tela do app só copia a imagem;
  - cada página do OBS recebe todas as caixas por uma conexão só. O navegador abre no máximo 6 por endereço, e um preset com mais caixas deixava algumas paradas;
  - a imagem da tela vai direto para o OBS quando é pelo menos do mesmo tamanho, sem desenhar a caixa duas vezes;
  - as caixas comuns passaram de 21 para cerca de 32 imagens por segundo;
  - o app pede ao Windows para não deixá-lo mais lento em segundo plano;
  - o cartão do OBS mostra as imagens por segundo de cada caixa.

  Medido sem o jogo (`--obs-bench`); ainda falta conferir com o jogo e o OBS gravando.
- 2026-11-28: **App: tamanhos da cena do OBS ilegíveis** (dono): os botões "1280 × 720", "1920 × 1080" e "2560 × 1440" cortavam o texto. Cada opção agora tem a largura do próprio texto.
- 2026-11-27: **App: sprints e a última volta dos circuitos entram na hora** (apontado pelo dono): na chegada, o jogo só manda "corrida parada", sem mudar o número da volta. O app tratava isso como pausa e só gravava quando você saía do evento ou começava outro. A última volta de um circuito às vezes se perdia. Agora a rota completa (cerca de 5.950 unidades) mais 3 s de "corrida parada" contam como a chegada. A aproximação antes do "GO" não vira mais um registro de 40 m.
- 2026-11-27: **App: caixa de tunes presa no carro anterior** (apontado pelo dono): a captura da tela pegava a própria caixa, e a faixa verde-limão dela passava pela moldura do cartão marcado. Agora o app apaga as próprias caixas da captura, e a moldura precisa ser um retângulo vazado de verdade.
- 2026-11-27: **Análise 3D: pedais em duas cortinas** (dono): o acelerador e o freio têm cada um a sua cortina, verde e vermelha, que se sobrepõem quando os dois são usados juntos. Antes, uma cortina só mostrava o maior dos dois.
- 2026-11-27: **App: delta, presets e análise 3D**, apontados pelo dono nos primeiros testes no jogo ([ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **Corrida ou mundo aberto:** o app passa a usar o relógio da volta, que só corre num evento. Antes usava o tempo de corrida, que também corre no mundo aberto, e por isso a caixa de delta continuava correndo fora do evento.
  - **"Distância percorrida" do jogo:** não está em metros. Toda volta dá cerca de 5.950 em qualquer circuito, como o FH Companion já tinha medido e as voltas do dono confirmaram. O app passa a usá-la só como "onde" na volta, e os metros saem das posições.
  - **Pausa e rewind:** a volta fica esperando na pausa. No rewind, o app acha o ponto da volta em que o relógio marcava o mesmo tempo e continua dali, inclusive num rewind para antes da linha. Antes, o rewind descartava a volta.
  - **Quando o delta some:** reinício ou próxima corrida (o relógio volta a zero), 150 m dirigindo no mundo aberto, uma viagem rápida (o carro aparece longe) ou troca de carro.
  - **App aberto no meio da volta:** o delta aparece assim que o carro está no caminho de uma volta sua já gravada.
  - **Fim da volta:** o delta não some mais nos últimos metros antes da linha.
  - **Posição das caixas:** cada mudança no modo de edição é salva na hora. O botão "Salvar", que era fácil de esquecer, saiu.
  - **Análise 3D:**
    - a altura da cortina acompanha o tamanho da pista no mapa. Antes ela era calculada pela "distância" do jogo, igual em todas as pistas, e ficava enorme numa pista curta;
    - a lista de voltas fica agrupada por pista e carro, e a volta B só oferece voltas da mesma pista;
    - ao trocar de pista, a câmera vai até ela;
    - cada volta nova guarda também o comprimento em metros.
  - **Gravar diagnóstico:** uma opção nova grava os pacotes do jogo como chegam, só no PC, para conferir o que o jogo manda numa pausa, num rewind e no mundo aberto.

- 2026-11-22: **Dados da tabela de Noa Miyako** (caso do Rallye Golf, apontado pelo dono):
  - **Dificuldade:** 中等 aparecia como "Fácil"; agora é "Médio" ([ADR-0020](docs/adr/0020-recomendacoes-do-forza-paddock.md)). Afeta 129 linhas.
  - **Células de texto formatado:** o leitor da planilha (QQ Docs) agora entende o texto formatado. Entram 268 observações que estavam de fora e 48 linhas do ranking cujo nome do carro estava formatado. As observações novas foram traduzidas ([ADR-0014](docs/adr/0014-traducao-dos-textos-das-fontes.md)), e as pistas Irokawa, Satta, Tateyama, Ito, Rurikoji, Nangan e Chiheisen passam a ser reconhecidas nos tempos.
  - **Versão nova de uma tune:** quando a aba de atualizações registra uma tune mais nova que a data do código mostrado, o cartão avisa que o código pode ser da versão anterior e indica o gamertag (6 tunes hoje, entre elas a do Golf).
  - **Datas das tunes** (dono, mesmo dia): a data da tune aparecia como "atualizada em" e se confundia com as atualizações das planilhas. Agora ela fica no campo "Publicada" do cartão. Nas novidades, a tune da atualização aparece em destaque com a data da mudança na planilha, inclusive quando o código vem de outra fonte (o Golf de CaiGou YYY). O aviso de versão nova também aparece nas listas de tunes, e uma tune publicada na semana anterior à atualização conta como a versão nova.
  - **Novidades só com as tunes da lista** (dono, mesmo dia): ao abrir a novidade de uma planilha, aparecem só as tunes que aquela planilha lista para o carro. As de outras fontes ficam na página do carro.
- 2026-11-22: **Traçado otimizado da Shirakawa na T4 e na T7**, a partir do desenho do dono ([ADR-0023](docs/adr/0023-esbocos-de-pista-pelo-mapa.md)): nas duas curvas, a linha vem encostada no lado de fora e vira só no começo da curva, em vez de cruzar cedo e colar no lado de dentro. A saída da T4 é a mesma do "curva a curva". Na T7, ela atravessa a T6 para a direita, segue o muro e faz o ápice na borda do asfalto. A dica da curva 4 no guia ganhou essa orientação.

### Alterado
- 2026-12-12: **App: as luzes TC, ABS e STAB do velocímetro** (pedidos do dono: _"Deixar o padrão de configuração dos assists assim"_ e _"TCS e ABS estão em um checkbox juntos, tem que ter a opção de ligar/desligar cada um desses individualmente"_; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **padrão novo da sensibilidade:** TC 0, ABS 100 e STAB 0 (era 50 nos três). Quem nunca mexeu nos três (50, 50 e 50) passa para o padrão novo uma vez, ao abrir o app; quem escolher 50, 50 e 50 depois disso fica com eles. Os valores guardados para cada carro não mudam;
  - **"Luz do TC" e "Luz do ABS"** no lugar de "Luzes TC e ABS", em Velocímetro › O que mostra. Um design salvo antes fica como estava (as duas ligadas ou as duas desligadas), e o arquivo continua legível pela versão anterior do app. As luzes que ficam ligadas se juntam, sem buraco; no Legacy, cada pedaço do anel fica no seu lugar (o LC vai junto com o ABS, e o TC só aparece com "TC e STAB no anel"). Na bandeja de "Organizar peças", TC/ABS/STAB continua uma peça só.

  Conferido com testes novos (o design antigo, o novo e a ida e volta do arquivo) e pela compilação. Não visto no jogo nem nas imagens do `--preview`.
- 2026-12-12: **App: a vibração do Xbox com os ajustes do DualSense** (pedido do dono depois de um teste curto no jogo: _"O shift cue no xbox tem que ter as mesmas opções do dualsense... somente no gatilho ou um bump no controle todo (que pra mim deve ser o default)"_ e _"ele ativa bem menos os gatilhos e a intensidade não está sendo variável... Tem que ter sliders de intensidade e frequência pra cada uma daquelas opções"_; [ADR-0035](docs/adr/0035-ajustes-da-vibracao-xbox-pedidos-pelo-dono.md)):
  - **aviso de troca, "Onde sentir":** no controle todo (um tranco curto e firme nos dois cabos), no gatilho direito ou nos dois. O padrão é o controle todo, também para quem já tinha ajustes salvos, e aí o gatilho direito fica livre para a tração. Nos cabos, o aviso virou um tranco de 0,2 s ("direto") a cada vez que o ponto chega: não se repete com o pé no fundo depois do ponto, nem no limitador, e só volta depois que o "trocar agora" some por 0,3 s ou a marcha muda. No gatilho, dura enquanto o velocímetro mandar trocar, como no DualSense. Quem tinha o ritmo padrão antigo (10 por segundo) passa para o novo;
  - **intensidade e frequência em cada efeito:** freio escorregando, vibração do freio, tração escorregando, aviso de troca, zebras, batidas e ronco do motor. No Xbox, a frequência é o ritmo do pulso, em pulsos por segundo, até "direto". As zebras ganharam "Acompanhar a velocidade" (ligada, como antes), com a frequência como máximo; nas batidas, a frequência é o ritmo dentro da batida;
  - **dois efeitos novos nos cabos, ligados de início:** **saindo de frente** (cabo direito, pulso rápido) e **saindo de traseira** (cabo esquerdo, pulso mais lento e forte; nunca com o freio de mão puxado). Eles usam os números da caixa de escorregamento, sem esperar o aviso dela, mas só no escorregamento de lado (o ângulo de deriva): patinar ou travar em linha reta não conta. Têm botões de teste;
  - **gatilhos mais ativos e com força variável:** nos escorregamentos (freio, tração, frente e traseira), a intensidade sobe da "Intensidade no começo" até a "Intensidade máxima" junto com a frequência. Entre um pulso e outro, o motor cai para 35% em vez de parar. O pulso começa ligado quando o pneu começa a escorregar e, com o pedal ainda apertado, continua 60 ms depois, para o motor girar. Nos gatilhos, qualquer nível de 1% para cima vai de 20% a 100%. Antes, o pulso desligava metade de cada batida (até 100 ms no começo do escorregamento), sempre na mesma força, e um escorregamento curto podia não ser sentido. Ajustes salvos antes começam em 45% da intensidade máxima;
  - **o teste do aviso de troca** toca três avisos, como na pista. O registro anota onde fica o aviso e se as zebras acompanham a velocidade.

  Conferido com testes novos no Core (lugar do aviso e padrão nos arquivos antigos, o tranco que não se repete com o pé no fundo, intensidade crescendo, o pulso que não zera, a força mínima, zebras fixas e acompanhando a velocidade, frente e traseira, patinar e travar em linha reta sem vibrar os cabos, os limites de cada ajuste e um arquivo antigo) e pela compilação das duas versões. **Não conferido no jogo**, nem nas imagens do `--preview`. Os números (35%, 20%, 60 ms, 0,3 s, os ritmos e as forças de frente e traseira) são sugestões a ajustar com o dono. A sensibilidade da aba Derrapagem também vale para saindo de frente e de traseira no Xbox. O DualSense não mudou.
- 2026-12-12: **App: a vibração do controle Xbox com o jogo na frente** (pedido do dono: _"Vamos voltar a trabalhar no suporte pra controle xbox e fazer os gatilhos funcionarem com o feedback tatil personalizado que fizemos no app"_; [ADR-0034](docs/adr/0034-vibracao-xbox-pelo-relatorio-do-controle.md), aprovado pelo dono no mesmo dia):
  - **o caminho novo:** o app escreve o relatório de vibração do controle (os quatro motores, gatilhos inclusive) no aparelho que o próprio XInput abre, sem administrador e sem driver. Se o controle recusar, vai pelo aparelho HID comum; se nenhum controle aceitar, pelo XInput, só nos cabos, e os efeitos dos gatilhos passam para os cabos (opção nova, ligada de início). O Windows.Gaming.Input, que só vibra com o programa na frente, ficou só para a lista de controles;
  - **reenvio rápido:** o FH6 escreve por cima sempre que o jogador mexe no controle. Enquanto algo vibra, o app reenvia a cada 1 ms pelo adaptador e pelo cabo e a cada 3 ms pelo Bluetooth, numa linha própria, fora da telemetria e da tela. Quando tudo zera, manda zero 3 vezes e para. Cada relatório pede no máximo 0,5 s de vibração, e a linha zera sozinha se nada for pedido por 2 s;
  - **na aba Controle › Xbox:** "Caminho" e "Ligação" (cabo USB, adaptador sem fio, Bluetooth ou "cabo ou adaptador"), o aviso quando outro programa pegou ou escondeu o controle, e o botão **"Testar com o jogo na frente (8 s)"**: 8 s para ir ao jogo, depois cada motor por 1,5 s, com um bipe antes. Saíram os textos que diziam que o teste funcionava com o jogo na frente e que os efeitos ao vivo não chegavam ao controle;
  - **controles de outras marcas** que o Windows mostra como controle Xbox entram, sem teste; os virtuais (ViGEm) ficam de fora. Com mais de um controle, todos os que aceitam o relatório recebem; um que só funciona pelo XInput fica parado enquanto outro recebe o relatório;
  - **o registro** (`xbox-<data>.txt`) ganhou os controles achados, o caminho de cada um e uma linha por segundo com como cada envio chegou (certos, falhas, atrasos, tempo médio e maior, ritmo, zeros e o motivo), só com números e ids. O nome do controle saiu do registro.

  Conferido só em programas de teste à parte (o Elite 2 do dono, com o FH6 na frente, pelo adaptador, pelo Bluetooth e pelo cabo) e com testes novos no Core. O app em si ainda não foi visto no jogo, nem a duração de 0,5 s por relatório (os testes usaram 2,55 s). Falta medir numa sessão longa: processador, bateria do controle e Bluetooth.
- 2026-12-08: **App: "Seu melhor com qualquer carro" é da mesma classe** (dono: *"não faz sentido eu rastrear qualquer carro de qualquer classe"*): na barra de delta e no radar, a referência passou a ser a melhor volta com qualquer carro da classe do carro de agora. Os nomes dizem "qualquer carro da classe".
- 2026-12-08: **App: o tempo do carro sugerido explicado** (dono: o "7:08.1" era *"pouco informativo"*): uma linha acima da lista diz que é o seu melhor em cada rota, somado nas corridas do campeonato.
- 2026-12-08: **App: dois detalhes do velocímetro, junto com a organização das peças:**
  - **na barra horizontal,** a segunda linha pequena mostra todos os valores ligados; antes, o terceiro e o quarto (por exemplo turbo e relógio, com rotação e potência ligadas) não apareciam;
  - **no Legacy e no Painel,** a unidade (KM/H ou MPH) some junto com a velocidade quando ela é desligada; antes, ficava sozinha.
- 2026-12-07: **App: a zona vermelha de cada motor, sem controle** (pedido do dono: "específica de acordo com cada motor", "dinâmica", e não um controle que o jogador ajusta; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **a zona vermelha começa logo depois do pico de potência de cada motor,** em todos os velocímetros: onde a potência já caiu 0,5% abaixo do pico (o fim do "topo plano" da curva). Dali em diante, cada giro a mais dá menos potência. O app acha esse ponto na curva do motor, depois de ver o motor passar dele até o corte. Até lá, a zona começa em 83% do máximo;
  - **por que ali:** nos carros de rua, a linha vermelha é o giro mais alto que as peças aguentam sem parar, e o pico de potência fica um pouco abaixo dela. O jogo não manda a linha vermelha no Data Out. No vídeo do dono de 2026-12-07, ela foi medida no conta-giros do jogo em cinco motores (Alfa Romeo Tipo 33/2 Daytona com dois V8, #2 Audi Sport quattro S1, Mazda Furai com V6 e com rotativo): de 6.950 a 10.200 rpm, de 82% a 94% do máximo. A regra do 0,5% ficou a 40–220 rpm em quatro deles e a 410 no Audi; o pico em si errava até 950 rpm, e uma parte fixa do máximo, até 1.000;
  - **o corte de cada motor:** cada motor corta numa rotação própria, abaixo da rotação máxima que o jogo manda (o fim do conta-giros). Com o acelerador no fundo, a potência vai a zero ali. Nas voltas do dono, o corte fica de 450 a 850 rpm abaixo do máximo: o 412 no PI 700 corta perto de 8.250 de 9.000, e o 1335 perto de 7.750 de 8.500. O app aprende o corte como o topo da curva com o pé no fundo, quando a curva fica pronta ou quando vê o motor cortando ali (5 pacotes);
  - **o controle "Zona vermelha a partir de" saiu** do editor. Os velocímetros salvos com ele abrem normalmente;
  - **o piscar do limitador** agora vem do corte aprendido. Antes, só piscava a 98,5% do máximo, uma rotação que o motor quase nunca alcança;
  - **um motor que corta abaixo de 88% do máximo** também tem a curva aprendida, depois de ser visto cortando. Antes, a curva dele nunca ficava pronta;
  - **o cartão "A curva do motor"** mostra o corte e o começo da zona vermelha em texto, e os dois no gráfico.

  Conferido com os testes e nas imagens do `--preview-speedo`; falta conferir no jogo.
- 2026-12-07: **Página do app: vídeo da análise 3D e vídeos mais nítidos.**
  - **Análise 3D:** a imagem de exemplo deu lugar a um vídeo de 14 s, em loop sem emenda, feito de uma gravação da janela do app pelo dono, com duas voltas reais dele: a câmera desce da pista inteira até uma freada, as duas voltas passam lado a lado por uma curva fechada e, no fim, aparece o deslize da traseira numa curva. Como é do app e não do jogo, leva o selo "No app".
  - **Qualidade** (o dono achou os vídeos "um pouco pixelizados"): a taxa fixa de 1,5 Mbit/s deixava o jogo em movimento borrado e quadriculado. Agora cada cena recebe a qualidade de que precisa, até 3,5 Mbit/s. Os vídeos passaram a ter de 2,3 a 4,8 MB e continuam carregando só quando aparecem na tela.
  - **Legendas:** "curva fechada" no lugar de "grampo", que pouca gente usa.
- 2026-12-06: **Página do app com texto de apresentação e vídeos do jogo.**
  - **Texto** (pedido do dono, 2026-12-06: *"Venda, sem falsas promessas nem exageros, mas com foco no potencial"*): a página fala para quem é leigo em telemetria, mas quer evoluir como piloto. Cada funcionalidade diz o que o jogador ganha com ela. "Por que um app" explica a lacuna que o app fecha: o jogo só mostra o tempo no fim, e é difícil saber o quanto cada acerto e cada erro mudou a volta, e por quê; a telemetria espalhada pela barra de delta, pelo velocímetro e pelo controle mostra isso na hora. A barra de delta destaca as duas referências à escolha, as corridas de ponto a ponto e o fato de não se perder na pausa nem no retroceder. O minimapa diz logo que funciona nas pistas do EventLab. O velocímetro destaca a troca de marcha pela curva de potência de cada motor e a velocidade de entrada e de saída da curva comparada com a do fantasma. Os pedais destacam ver se o acelerador e o freio estão progressivos. A análise 3D destaca a telemetria em cima da pista, mais fácil de entender que um gráfico.
  - **"Sinta o limite"** sai dos cartões do fim e vira uma funcionalidade inteira do capítulo "Na pista": sentir o limite da aderência antes de perder o carro, as zebras do lado certo e a hora de trocar de marcha no controle. O foco é a resposta tátil, e não um controle: o DualSense aparece como o controle de hoje, e a página diz que a ideia é levar para outros. Uma pergunta nova diz qual controle usar e que não precisa de programa nem driver extra.
  - **Termos:** "overlays" no lugar de "caixas", "barra de delta" no lugar de "régua". A página não cita outros programas pelo nome, a não ser o OBS e o Steam: "outro app de telemetria" no lugar do nome de um deles.
  - **Vídeos** (pedido do dono, que gravou os overlays em uso): oito das imagens de exemplo viram vídeos curtos, com cortes e zoom, feitos das gravações dele. São a abertura, a barra de delta, o fantasma, o velocímetro, os pedais, os tunes, as próximas corridas e a edição dos overlays.
  - Sem som e com 1,5 a 2,0 MB cada. Cada vídeo só carrega e toca quando aparece na tela, em loop sem emenda: o fim volta para o começo no mesmo enquadramento, com meio segundo de fusão.
  - Quem pede menos movimento no sistema vê a imagem parada, com os controles.
  - Nenhum gamertag aparece, e o contador de desempenho do canto foi apagado ([ADR-0010](docs/adr/0010-politica-de-fontes.md), atualização de 2026-12-05).
  - A análise 3D, as voltas, o DualSense, o OBS e o Início continuam com as imagens do app, agora com o selo "No app" no lugar de "Exemplo".
- 2026-12-05: **Página do app com um texto mais direto** (o dono achou que a página tinha *"uma pegada meio 'apologetic'"*): a página passa a dizer o que o app faz, e não o que ele deixa de fazer.
  - A faixa de destaques mostra: grátis, a telemetria oficial (60 vezes por segundo), 14 velocímetros e 3 fantasmas por pista.
  - "O que o app lê e o que ele nunca faz" vira "Como ele funciona", com um parágrafo só.
  - O passo 2 da instalação, o fim da página e "O problema" de cada função ficam com uma frase cada.
  - As perguntas vão de 6 para 4. Sai "É um app oficial?", que o rodapé já responde, e sai a do aviso do Windows, que está no passo 2. "O app mexe no jogo?" vira "É seguro usar?".
  - O tamanho do download passa a "cerca de 3 MB", como na beta 3.
  - As imagens e as legendas delas, com o selo "Exemplo", ficam até os vídeos do jogo chegarem.
- 2026-12-05: **Página do app e aba "App" no menu** (pedido do dono: *"uma página de apresentação do app [...] explicando direitinho cada funcionalidade e o problema que ela visa solucionar"*; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)): a `/app/` vira uma apresentação em capítulos (na pista, nos menus, depois da corrida, além da tela). Cada funcionalidade diz o problema que resolve e o que o app faz, com uma imagem tirada do próprio app (`public/app/shots/<idioma>/`, tamanhos em `src/lib/app-shots.ts`). As voltas mostradas são voltas reais; as caixas de tunes, corridas e pedais usam os dados de demonstração do app, e a legenda avisa. O app sai de dentro do Lab no menu e ganha a aba "App"; o Lab mantém o cartão que leva a ela.
- 2026-12-04: **App: minimapa maior, com zoom e seguindo o carro** (pedidos do dono, que achou o mapa pequeno, os tempos difíceis de ler e a bolinha do fantasma grande demais):
  - **o mapa maior** na caixa. Com "Girar a pista para caber maior" (ligada), a pista inteira gira uma vez para o ângulo em que fica maior;
  - **"Zoom do mapa: seguindo o carro":** o carro no meio e o mapa andando com ele, com a distância do carro até a borda escolhida de 50 a 1000 m. Um fantasma fora do mapa vira uma seta na borda;
  - **bolinhas menores,** proporcionais ao mapa, com a opção "Tamanho das bolinhas" (50% a 200%);
  - **os tempos em duas colunas,** com o número maior.
- 2026-12-04: **App: caixas sem a faixa lima e com opacidade da caixa inteira** (pedidos do dono): a faixa lima à esquerda das caixas vem desligada, inclusive nas configurações já salvas; quem quiser liga de novo em Overlays › Caixa de fundo. E uma nova **opacidade da caixa inteira**, de 50% a 100%, com textos e desenhos, na tela e no OBS. A opacidade de antes continua, agora com o nome **opacidade do fundo**. A barra de delta ganha as duas na página Delta.
- 2026-11-29: **Modelo 3D das pistas no visual escuro do app** (dono: "sem o verde e o azul"; [ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)): chão quase preto que some ao longe e céu do preto no horizonte ao cinza escuro no alto, no lugar do chão verde e do céu azul. A grama da beira da pista também ficou escura; a pista e o cenário mantêm as cores.
- 2026-11-29: **App mais leve no jogo** (dono: perdia 15 a 20 fps com o app ligado; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **OBS aberto sem gravar:** a página `/layout` (ou `/box/…`) só pede a velocidade total quando o OBS grava, transmite ou está com o replay buffer ou a câmera virtual ligados. Fora disso, 2 imagens por segundo por caixa, o bastante para posicionar. Antes, com o OBS só aberto, o app fazia mais de 200 PNGs por segundo e o navegador do OBS desenhava todos;
  - **cada caixa** é desenhada direto na imagem da própria janela, e um quadro igual ao da tela não é mandado de novo;
  - **caixas que mudam pouco** (carro, tunes, notas, pneus, escorregamento) são desenhadas menos vezes por segundo;
  - **barra de delta e radar:** o que não se mexe é desenhado uma vez e guardado (a imagem continua idêntica, conferido pixel por pixel);
  - **prévias da janela** param quando o jogo está na frente;
  - medido na tela do dono: desenhar as caixas dirigindo caiu de cerca de 570 a 770 ms de processador por segundo para 160 a 380 ms. O fps no jogo não foi medido;
  - `--perf-bench` mede o custo de cada caixa do preset na tela do jogador.
- 2026-11-29: **App: a lista "pra fazer depois" do dono** ([ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **modelos da barra de delta:** a régua espelhada continua o padrão; entram as duas réguas e a régua com marcador (os mockups "B" e "C"), a barra cheia e a compacta;
  - **radar do fantasma:** uma caixa nova com a referência da barra vista de cima, sozinha ou junto com a barra, configurada na página Delta. O fantasma 3D dentro do jogo ficou de fora (câmera de perseguição);
  - **modelos da caixa de pedais:** telemetria (o padrão), clássico (a primeira caixa) e volante e pedais;
  - **pneus:** em volta do carro visto de cima, com o contorno da aderência, ou a grade de antes;
  - **escorregamento:** só avisa quando o escorregão vale (custa velocidade fora do freio, passa bem do limite ou dura), mostra quanto custou e as rodas que escorregam, com sensibilidade e tipos à escolha;
  - **subidas e descidas na troca de marcha:** as luzes se antecipam pela subida da rotação, e numa subida que tira velocidade a seta de reduzir vem mais cedo. O ponto de troca continua o da curva do motor.
- 2026-11-29: **Análise 3D: linha do topo das cortinas fina** (dono: "muito grossas"): virou uma linha de 1,6 px na tela, firme e um pouco mais clara que a cortina, em qualquer zoom.
- 2026-11-28: **App: Início com as novidades das tabelas de tunes** (pedido do dono): no lugar da leitura ao vivo, a página mostra o mesmo resumo da página inicial do site, como uma lista no estilo do fh6meta: data, o que mudou, carro, classe e piso, antes → depois e tunadores. Clicar numa linha abre o carro no site. Para isso:
  - o resumo saiu da página inicial para `src/lib/news.ts`, usado pela página e por um arquivo novo, `/data/news.json`;
  - o app baixa esse arquivo ao abrir e guarda a última cópia.

  **Só funciona depois que o site for publicado com esse arquivo**; antes disso, o Início diz que ainda não tem as novidades.
- 2026-11-28: **App: caixa "Carro atual" com o nome e o tune** (pedido do dono): mostra o nome do carro com o ano (quando o app já aprendeu o número dele) e, embaixo, o tune provável, que é o último gravado no save para aquele carro, com o tunador e, se o site o lista, o código.
- 2026-11-28: **Análise 3D, pedidos do dono:**
  - **os carros:** uma seta para cada volta, A e B, onde cada uma estava no mesmo instante;
  - **linha do tempo:** comprida, com "Tocar", que repete até pausar, e velocidade de 0,25× a 4×;
  - **vários gráficos ao mesmo tempo:** cada cortina tem em cima uma linha sólida na própria cor, e a volta B vira uma linha tracejada;
  - **gráficos 2D** embaixo da pista, com a diferença de tempo, ao lado dos valores no ponto;
  - **lado a lado:** a volta A e a volta B em duas vistas que giram e aproximam juntas.
- 2026-11-28: **App: a caixa de pedais e volante ganhou o visual de uma referência do dono:**
  - o rótulo "TELEMETRIA" em pé;
  - o gráfico de acelerador e freio;
  - barras de embreagem, freio e acelerador;
  - um mostrador redondo com a marcha, a velocidade e o volante na borda.

  No preset padrão ela fica mais larga e mais baixa.
- 2026-11-28: **App: barra de delta mais fina e mais larga,** a partir de uma referência do dono:
  - traços finos com os segundos entre as fileiras;
  - nomes e tempos numa linha embaixo;
  - a letra Bahnschrift na largura normal;
  - uma sombra suave no lugar do contorno grosso.

  Ela vem com 40% da largura da tela.
- 2026-11-28: **App:** as voltas para a análise 3D não são mais guardadas sozinhas; agora é preciso gravar.
- 2026-11-28: **App:** a caixa "Delta da volta" virou a barra de delta. No preset padrão ela fica no alto, no meio, com 30% da largura da tela, e nunca fica menor que um quinto da largura.
- 2026-11-27: **App: janela nova, com cara de produto** (pedido do dono, com o Wisp como inspiração; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **organização do Wisp:** cabeçalho com o nome da página, uma pílula com o que o app está recebendo e o logo; páginas de cartões com um rótulo verde-limão, título e uma linha de explicação; chaves liga-desliga; e uma barra flutuante embaixo para trocar de página. Sugestão do agente, a confirmar com o dono;
  - **cantos retos, como no site** (escolha do dono, no lugar dos cantos redondos do Wisp): 2 px, com a sombra dura do site nos cartões e no botão verde-limão, a barra verde-limão à esquerda e títulos em maiúsculas. As caixas sobre o jogo e a análise 3D também ficaram com cantos retos;
  - **cores e letras do site:** fundo #0d0f10, cartões #16191b, destaque #caff02; títulos em Bahnschrift condensada (vem no Windows) e textos em Segoe UI. Barra de título e barras de rolagem escuras;
  - **seis páginas:** Início (velocidade, marcha, giro e pedais ao vivo, o carro, a situação e o delta; e cartões de overlays, última volta e conexão), Overlays (preset em uso, cada caixa com o que mostra, e os presets), Voltas (a análise 3D e as últimas voltas, cada uma com "Abrir", que abre a análise nessa volta), Notas (a antiga janela "Notas dos carros", agora uma página), Conexão (estado do Data Out, portas, como ligar no jogo, SimHub e diagnóstico) e Ajustes;
  - a análise 3D ganhou as mesmas cores, abas em pílula e a barra de título escura;
  - `--preview` grava uma imagem por página (`main-<página>.png`).
- 2026-11-25: **Abas por pulseira do "Comece aqui"**, revisadas pelo dono ([ADR-0024](docs/adr/0024-secao-de-guias-para-iniciantes.md)):
  - **corrida a corrida:** cada aba mostra o evento que vale a pulseira (o jogo define o carro) e as corridas que ela libera, pelo nome, com a restrição de cada uma (classe e grupo de carro) e um carro que entra nela. Depois vem uma caixa de tunes por carro, com as corridas em que ela serve;
  - os dados ficam em `data/guides/festival-races.yaml` (restrição e pulseira de 64 corridas, do guides4gamers), e a tabela sai de `<festival-races unlock="…">` (`src/lib/guide-races.ts`). Um teste confere se cada carro sugerido entra na restrição da corrida;
  - correções que isso trouxe: a verde libera corridas de classe B, não C e D; a azul já libera classe A; a amarela libera as primeiras corridas de classe B, uma para cada brinde; o Airfield Trail pede carro de rali (o Celica, não o Jimmy);
  - carros que o jogador já tem primeiro (iniciais, brindes, Ford GT, Beat, RS200); carro para comprar só quando nenhum dos seus entra. Escolhas do dono: Viper 2008, Audi R8 2013 ou Corvette 2020, Lancia Delta S4, Lexus LFA Forza Edition, Porsche 911 GT2 RS e Lotus Exige WTAC; City E-II com aviso; DLC só como menção; 787B e Tomica "mais tarde";
  - **caixas de tunes** (`src/lib/guide-picks.ts`): só tunes fáceis de guiar (powerbuilds e tunes marcados como difíceis ficam de fora). Vêm primeiro os tunes fixados (`pick`), depois as escolhas do Forza Paddock, os que mantêm a tração original e os fáceis; `skip` tira um tune da caixa. Cada tune diz se é escolha do Forza Paddock, se mantém ou troca a tração, qual pneu usa e se é fácil, quando a fonte informa;
  - nota sobre pneu de rali ou off-road nos dois pisos até a classe B, e o guia fala direto, sem "segundo as fontes";
  - 2026-11-26: o dono conferiu no jogo as corridas de asfalto (todas iguais à fonte). Entram o Nissan GT-R 2012 no Narai-Juku e no Satta Sprint, o Corvette Stingray 2020 como primeira opção no Ito Sprint e o Viper com o tune do LetzeLU no Hokubu Circuit; "Track Life" passa a ser só os tipos "Track"; o guia diz que corrida sem classe aceita qualquer classe, que as corridas de rua não têm restrição de carro e que os touge só travam a classe.

### Adicionado
- 2026-12-15: **Alerta automático de fonte com problema** (a tabela de Noa Miyako ficou `degraded` de 2026-12-07 a 2026-12-14 sem ninguém saber). Agora:
  - **o `sources-status.json` guarda desde quando** cada fonte está com problema (`unhealthySince`), e o campo some quando ela volta ao normal;
  - **depois de cada passada do sync agendado,** uma fonte `degraded` ou `failing` há mais de 24 h ganha uma issue no GitHub ("Fonte com problema: …", rótulo `alerta de fonte`), atribuída ao dono, que o GitHub avisa por e-mail e pelo app. A issue é editada se o erro mudar e fechada sozinha, com um comentário, quando a fonte voltar;
  - **sem custo nem segredo novo:** usa o token do próprio workflow (`issues: write` no `sync.yml`);
  - **`pnpm source-alerts --dry-run`** mostra o que o alerta faria agora, sem escrever nada ([RUNBOOK §2](docs/RUNBOOK.md#2-alerta-fonte-x-falhando)).

  Conferido com testes sem rede (regras, texto da issue e chamadas ao GitHub simuladas) e com uma leitura real, só de consulta, das issues do repositório. Nenhuma issue de verdade foi aberta ainda: o primeiro alerta real só vem quando uma fonte passar 24 h com problema.
- 2026-12-14: **Espelho de cada tabela que entra no site** (pedido do dono: _"Não só pra da noa, pra todas as tabelas que entram no site. A ideia é ter ali um espelho com link e créditos para os originais"_; [ADR-0037](docs/adr/0037-espelho-das-tabelas-das-fontes.md)). Em Meta, um submenu "Tabelas" leva a uma página por tabela (`/meta/<fonte>/`), com as abas que o site lê, na ordem do original, todas as colunas e linhas (inclusive as que o resto do site ignora, como os carros que Noa Miyako ainda não avaliou), traduzidas onde o original está em chinês, com o autor, "Abrir o original", link para cada aba quando a fonte tem, e a data da última leitura boa. São 10 tabelas: Noa Miyako (com a Apresentação e a Temporada inteiras), kleis, Forza Paddock, LogikJ (online e playlist), K1Z Gray, Rivals Meta Sheet, aTTaX Johnson, LetzeLU e Underground Racing League. Detalhes:
  - **tradução:** pela memória de tradução, agora com modelos (`{nome}`) para textos que só mudam num nome ou número; títulos de coluna e nomes de aba em `data/manual/mirror-labels.yaml`; texto sem tradução fica escondido, e a aba diz quantos;
  - **opt-out:** tunadores que pediram para sair somem também dos espelhos; uma fonte `denied` ou inativa sai dos espelhos sozinha;
  - **sem download:** nada de CSV, planilha ou API (ADR-0010, item 4);
  - **imagens** das planilhas não são copiadas; a linha leva à aba original;
  - **autorizações:** K1Z Gray (pelo Discord, num chat aberto do servidor da Wrong Hand Drive) e a Wrong Hand Drive (por mensagem) passam a `granted`, segundo o dono, sem data exata; aTTaX Johnson e LetzeLU continuam `public`.
- 2026-12-12: **App 0.1.1-beta.4** (pedido do dono: _"Pode publicar outra versão do beta com isso que fizemos até aqui, do jeito que está mesmo."_, para mandar a outras pessoas testarem e darem opinião). Leva tudo o que o app ganhou desde a beta 3, descrito nas entradas abaixo e nas de Corrigido e Alterado:
  - a HUD do jogo em overlays (Voltas, Tempos, Posição e Bússola) e o preset "HUD completa";
  - drift, força G e suspensão, na aba Dinâmica;
  - os overlays Controle e Controle do fantasma, na aba Comandos;
  - os extras do velocímetro Legacy, o velocímetro "Painel" e a organização das peças do velocímetro;
  - a zona vermelha de cada motor, as luzes TC, ABS e STAB separadas e a opacidade de cada caixa;
  - a vibração do controle Xbox pelo relatório do próprio controle ([ADR-0034](docs/adr/0034-vibracao-xbox-pelo-relatorio-do-controle.md)), com os ajustes do [ADR-0035](docs/adr/0035-ajustes-da-vibracao-xbox-pedidos-pelo-dono.md);
  - o reconhecimento dos carros, as correções da caixa de próximas corridas e os overlays e a janela em inglês;
  - "Apoie o projeto" e a licença em Ajustes › Sobre;
  - **no site:** a página do app conta 17 velocímetros prontos (eram 14), e a regra do [ADR-0033](docs/adr/0033-preencher-a-planilha-pelo-app.md) item 6 vai ao ar: linha da planilha sem "Difficulty" fica de fora;
  - **ainda não visto no jogo:** quase tudo isso foi conferido com testes e nas imagens do `--preview`, como cada entrada diz. É uma beta para colher opinião (o dono: _"Se tiver algum bug ou erro não tem problema, beta serve pra isso mesmo."_);
  - **ficam de fora:** a versão do dono, com o modo planilha ([ADR-0033](docs/adr/0033-preencher-a-planilha-pelo-app.md)), que não vai para as releases; as pistas medidas por vídeo e os guias, que esperam o dono.
- 2026-12-12: **App: a base dos overlays de controle** (pedido do dono: _"incluir os overlays de controle (o que eu já uso, do dual-sense) e vamos fazer um igual, pro xbox, e também um mais simples e minimalista"_, com uma variação para os comandos do próprio jogador e outra para os do fantasma, _"inclusive o do fantasma que eu importe de outro jogador"_; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md) e [ADR-0029](docs/adr/0029-fantasma-minimapa-e-setores.md)). Esta entrada é só a parte dos dados; os desenhos e as opções vêm em seguida:
  - **leitura do controle para os overlays de controle:** o app lê os botões, os gatilhos e os analógicos do DualSense (pelo HID, por USB e Bluetooth) e de qualquer outro controle pelo XInput. Só lê: nada é escrito no controle, sem administrador, só enquanto uma caixa de controle precisa. Com um DualSense e outro controle ligados, vale o que se mexeu por último. Sem controle, ou com a fonte "jogo", a caixa mostra o que o jogo recebe pelo Data Out: acelerador e freio nos gatilhos, volante no analógico esquerdo, freio de mão no A / Cruz, embreagem no LB / L1 e a troca de marcha piscando no B / Círculo (subir) e no X / Quadrado (descer). Essa ligação é uma convenção do app, não o esquema de botões do jogo, que não foi conferido;
  - **comandos do fantasma gravados nas voltas (volante, embreagem, freio de mão):** cada ponto das referências guarda também esses três, e o fantasma das marcas (o mesmo do velocímetro e dos pedais) vira o controle do fantasma. As voltas importadas trazem o volante desde a primeira versão do arquivo, e a embreagem e o freio de mão desde a versão 2. As melhores voltas de antes são completadas com a gravação da mesma volta em LABS › Voltas, quando existe, uma vez só; sem ela, o fantasma delas aparece sem o volante até você bater o tempo. O arquivo da volta gravada e o envio dos colaboradores não mudaram;
  - **valores inventados** para as prévias e o editor: os gatilhos sobem e descem, os analógicos giram e os botões acendem um de cada vez.

  Conferido com testes novos (relatórios do DualSense montados byte a byte, XInput, a troca de marcha, as voltas com e sem os comandos). **Não conferido:** nada com um controle de verdade nem no jogo: a leitura do DualSense Edge do dono por USB e Bluetooth, o XInput com o jogo na frente, o Steam Input e o DSX ligados, e se o relatório curto do Bluetooth aparece.
- 2026-12-12: **App: os overlays Controle e Controle do fantasma** (o mesmo pedido do dono, sobre a base acima):
  - **dois overlays novos:** o **Controle**, com os seus comandos (aparece dirigindo), e o **Controle do fantasma**, com os do fantasma no mesmo ponto da pista, também o de uma volta importada (aparece num evento, como a barra de delta, e diz "SEM FANTASMA" quando o evento não tem um). Nenhum dos dois vem no preset padrão; ligados num preset, ficam embaixo, lado a lado, à esquerda do meio. No OBS, `/box/pad` e `/box/ghostpad`;
  - **visuais:** Automático (o desenho do controle encontrado), DualSense, Xbox ou **Minimalista**, só a informação: os gatilhos em barras com a porcentagem, o volante, a marcha, o freio de mão, a embreagem e, com um controle de verdade, o analógico direito e os botões. O do fantasma segue o do Controle no Automático;
  - **opções:** de onde vêm os comandos (o controle, só lido, ou o que o jogo recebe, que serve também para volante), a cor dos destaques, a cor dos botões, o brilho (Suave, Neon, Bloom) e o fundo atrás do desenho;
  - **a aba "Pedais" virou "Comandos"**, com uma fileira de botões: Pedais, Controle e Controle do fantasma. O exemplo mexe sozinho e, com um controle ligado, segue os seus dedos;
  - o app só lê o controle com a fonte "Controle" e um overlay que precisa dele no preset carregado (o Controle, ou o do fantasma com os dois visuais no Automático, que tira o desenho do controle encontrado), e só enquanto esse overlay pode aparecer: o jogo mandando dados com o overlay na tela (e o jogo na frente, se essa opção estiver ligada) ou aberto no OBS, ou ao posicionar os overlays. Para 5 s depois disso. A aba Comandos lê pela mesma regra enquanto mostra o exemplo, então o Automático do fantasma sai igual na aba e no jogo.

  Conferido com testes novos (as opções, os valores de antes e quebrados, os lugares sem sobrepor os outros overlays, quando cada um aparece) e nas imagens do `--preview-pads` do Minimalista, em quatro tamanhos, nos dois idiomas, sobre um céu escuro e um claro. **Não conferido:** nada no jogo nem com um controle de verdade; a aba Comandos não foi desenhada (o `--preview` abre a janela e não foi rodado); o `--perf-bench` dos três visuais não foi rodado; se a leitura do controle de fato para e volta no app aberto (a regra acima só foi conferida lendo o código).
- 2026-12-12: **App: "Apoie o projeto"** (pedido do dono: _"um botão pra isso, levar para doações (apoie o projeto, em vez de apoie o criador)"_ e _"aba que vc cria tipo um sobre mim onde tem meu contato do discord (…), meu gamertag (…) e mais direcionamento pra doação"_; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **o botão no alto da janela,** com um coração, à esquerda da pílula do que o app recebe. Numa janela estreita fica só o coração, com o nome ao passar o mouse; na janela mais estreita, com os nomes do menu à mostra, ele sai do alto (o menu tem a mesma entrada logo ao lado), para não cortar o nome da página;
  - **a parte nova do menu,** logo depois de Controle, com uma página só: quem faz o app e por quê (feito por um fã, por amor ao jogo; gratuito, sem anúncios), o Discord e o gamertag do dono, cada um com um botão de copiar, para mandar opinião, erros e ideias, e o "cafezinho": Pix, Pix mensal e Ko-fi, os mesmos links e nomes do site, e a página de apoio do site, no idioma do app. Os links ficam em `Creator.cs`, uma cópia dos `DONATE_LINKS` de `src/lib/site.ts`.

  Conferido só pela compilação: a janela não foi aberta nem desenhada (nada do `--preview` nesta entrada), então o botão nas larguras da janela, a página e os botões de copiar e abrir links ainda estão por ver.
- 2026-12-11: **App: drift, força G e suspensão** (pedido do dono: _"vamos fazer umas opções pra angulo de drift, uma pra um radar de força G e outro pra suspensao. Pra ângulo de drift a gente pode fazer uma versão parecida com o que temos da regua de delta e outra mais simples e minimalista. O radar de força G eu gosto bastante da estética que o forza companion usa"_; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **ângulo de drift:** o ângulo entre para onde o carro aponta e para onde ele vai, numa **régua** como a da barra de delta (com o pico marcado) ou **minimalista** (o número e um arco fino). Aparece durante um drift, ou sempre, dirigindo. Numa régua estreita, os graus escritos se espaçam em vez de se sobreporem;
  - **o número da régua embaixo dela** (pedido do dono, depois de ver as imagens: _"O ângulo de drift na versão régua eu acho que pode ficar em baixo em vez de na esquerda, ou pelo menos dar essa opção de posicionamento, redimensionamento do número, etc."_): por padrão, o número fica embaixo da régua, que usa a largura toda. Opções novas: **"Posição do número"** (embaixo, em cima, à esquerda, à direita ou sem número), **"Tamanho do número"** (50% a 200%, também no Minimalista; nunca é cortado, fica menor quando não cabe) e **"Setinha do lado"**. A caixa padrão do drift ficou mais alta (11% da altura da tela, era 7%); uma caixa já posicionada fica como está. Da revisão do mesmo dia: com o número embaixo ou em cima, o tamanho passou a valer até perto de 140% na caixa padrão numa tela 1080p e 165% numa 1440p (antes parava em 130%: a régua agora pode descer a 30% da altura, nunca abaixo de 40 px); numa caixa baixa como a do primeiro padrão, o valor do pico aparece (sumia); no Minimalista, o número grande com a setinha e a sombra da marca do 0° não saem mais da caixa;
  - **força G:** um radar no visual "Classic circle" do FH Companion, com o rastro dos últimos segundos, a área âmbar com o máximo que o carro segurou em cada direção, os picos e a escala pelo carro. Os recordes ficam por carro no `gforce.json` (menos os do carro do "Testar sem o jogo"), com o botão **"Zerar os recordes deste carro"**, que zera o carro nomeado na pergunta;
  - **suspensão:** quanto cada roda está comprimida, em **barras** ou **linhas**, em % ou em mm, piscando no batente e com a roda no ar, e as batidas no batente por volta. Nas linhas, uma batida de um pacote só chega à faixa vermelha;
  - **a aba Overlays › Dinâmica,** com as três caixas, uma por vez, e as opções de cada uma. As abas de Overlays ficaram um pouco mais estreitas na janela mais estreita, para as treze caberem;
  - links novos no OBS: `/box/drift`, `/box/gforce` e `/box/suspension`.

  Conferido com testes novos e nas imagens do `--preview`; falta ver no jogo, conferir o lado do drift na tela e os milímetros da suspensão na tela de ajuste.
- 2026-12-10: **App: a HUD do jogo em overlays** (pedido do dono: _"Criar overlays para servirem como total substituição do hud do jogo, mas naquele estilo modular"_; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **quatro caixas novas,** cada uma ligada e posicionada como as outras: **Voltas** ("2/3" num circuito, "47%" num sprint, com uma barra e quanto falta), **Tempos** (Alvo, Volta, Melhor do evento e Tempo da corrida, e a Última como opção, com um "!" na volta com rewind), **Posição** ("3º", com "+1" ou "−1" por 4 s depois de uma ultrapassagem) e **Bússola** (régua ou anel, com os graus, também no mundo aberto; na régua, o ponto mais perto junto dos graus, como "SO 242°"). Os tempos são arredondados ao milésimo, como no minimapa;
  - **visual Legacy** para Voltas, Tempos e Posição, parecido com a HUD do jogo e desenhado pelo app com a Barlow, sem nada do jogo;
  - **a aba Overlays › HUD:** as quatro caixas, uma por vez, e o botão **"Criar preset HUD completa"**, que cria, escolhe e carrega um preset com elas, o minimapa e o velocímetro nos lugares da HUD do jogo, e a caixa de próximas corridas. O "i" diz o que desligar no jogo ("Lap Time and Position", "Speedometer" e "Map") e o que fica sem substituto: a lista dos outros carros com as posições e as diferenças ("Time Splits", que fica ligado no jogo) e os outros carros no minimapa, porque o Data Out manda só o seu carro e a sua posição, e também o mapa do mundo aberto e as habilidades;
  - **num preset seu,** cada caixa da HUD vai para um lugar longe das outras: Voltas, Tempos e Posição no alto à esquerda, entre a caixa do carro e a barra de delta, longe da lista dos carros do jogo, e a Bússola abaixo do radar;
  - **o total de voltas** vem só do campeonato que a caixa de próximas corridas lê na tela, e só com ela no layout: a tela continua sendo lida só com ela ([ADR-0030](docs/adr/0030-overlay-de-proximas-corridas.md), item 7). Por isso o preset da HUD a traz; sem ela, "2/–". A corrida do campeonato vale da largada até a próxima, também numa pausa longa pelos menus;
  - **circuito ou sprint** pelos dois relógios do jogo, que corrigem também um campeonato que fala de outra corrida;
  - **sem piscar na linha:** no pacote sem o relógio da volta que o jogo manda em cada linha, Voltas, Tempos e Posição ficam como estavam (até 0,3 s);
  - **ainda suposição:** o norte da bússola (o +Z do jogo);
  - o `--preview` desenha cada caixa e o preset da HUD sobre um céu escuro e um claro (`box-laps.png`…, `hud-preset*.png`), e o `--perf-bench` aceita um preset (um arquivo ou `hud`) e mede cada caixa da HUD em cada visual.

  Conferido com testes novos, com as gravações do Data Out do dono (o "0/3" no grid e o "1/3" depois da linha, como no jogo; cada circuito e cada sprint reconhecidos; nenhuma piscada na linha) e nas imagens do `--preview`; falta ver no jogo.
- 2026-12-08: **App: opacidade do fundo em cada overlay** (pedido do dono: _"a opacidade do background do overlay, configurar individualmente na sua página"_): na aba de cada overlay (as caixas comuns, o radar e o minimapa), "Opacidade do fundo" de 0% a 100% vale só para aquela caixa. O controle saiu do Layout; cada caixa começa com o valor que era o de todas. A sombra dos textos segue o fundo de cada caixa. Vale na tela, no OBS e nas prévias. Falta ver no jogo.
- 2026-12-08: **App: opacidade de cada caixa** (pedido do dono: a caixa de tunes mais opaca, o minimapa menos): na aba de cada overlay, "Opacidade só desta caixa" e um controle de 50% a 100%; desmarcado, a caixa segue a opacidade comum. O radar e minimapa também, e o velocímetro ganhou "Opacidade do velocímetro". Vale na tela, no OBS e nas prévias. Falta ver no jogo.
- 2026-12-08: **App do dono: preencher a planilha do Forza Paddock** ([ADR-0033](docs/adr/0033-preencher-a-planilha-pelo-app.md), aprovado pelo dono no mesmo dia):
  - **uma terceira versão do app**, `ForzaPaddockDono.exe` (`-p:Edition=Owner`), só no PC do dono e fora das releases: a de colaborador mais o **modo planilha**. A versão pública e a de colaborador não levam nada dele;
  - **o modo:** um atalho (Ctrl+Alt+P, trocável) liga e desliga. Ligado, o app lê a tela de detalhes de cada tune aberta: o carro (pelo catálogo), o criador (escrito como no site), o nome, a data de criação, a classe e o PI (o selo "New", lido de novo ampliado, e o cartão com a moldura), e na tabela, coluna "New", potência, peso e, depois de rolar, suspensão, pneus e tração. Junta o que leu da mesma tune entre as telas;
  - **o código:** quando o dono aperta P, a janela "Share Code" é lida duas vezes e os 9 dígitos só valem se as duas leituras concordarem. O código vai para a tune vista logo antes e só é aceito quando a mesma tune aparece de novo depois da janela. Aí a linha vai para a aba da classe e do piso (o piso sai do nome da tune; "dirt" e "CC" juntos vão para as duas abas);
  - **a planilha:** um Apps Script colado na própria planilha (`tools/sheet-writer/`) recebe as linhas com uma chave secreta gerada pelo app. Acha as colunas pelo nome, completa só células vazias de um código repetido, nunca escreve "Difficulty" e grava tudo como texto, a data no fuso da planilha. Escreve uma linha nova só numa linha toda vazia (inclusive "Difficulty"), o código primeiro (uma falha no meio é completada na mesma linha) e nunca de novo quando o código já está em outra aba de piso da mesma classe. Sem internet, a linha fica numa fila no PC e vai depois; uma linha que o script não consegue escrever é tentada 5 vezes, uma por minuto. Tunador que saiu do site (opt-out) não é escrito;
  - **avisos sobre o jogo:** modo ligado ou desligado, código lido, código descartado (a tune mudou), classe faltando e "Na planilha ✓" com a aba. Uma página "Planilha" nas configurações guarda o endereço, copia o script com a chave, testa o caminho e mostra a fila;
  - **tunes parecidas não se misturam:** só é a mesma tune com o nome igual (ou que difere só por erro de leitura) e a mesma classe lida com a letra, então o código de "A Road - Allround Meta" nunca vai com "S1 Road - Allround Meta". Achado numa revisão: no site há 72 pares de tunes do mesmo carro e tunador com nomes parecidos;
  - conferido nos 3 prints do dono (detalhes, tabela rolada e código): tudo lido certo. Falta ver no jogo e na planilha de verdade.
- 2026-12-08: **Planilha do Forza Paddock: linha sem "Difficulty" fica fora do site** ([ADR-0033](docs/adr/0033-preencher-a-planilha-pelo-app.md) item 6, opção A; [ADR-0020](docs/adr/0020-recomendacoes-do-forza-paddock.md)): como o app do dono agora preenche a data, é a dificuldade, que só ele escreve, que põe a linha no ar. As 41 tunes publicadas em 2026-12-08 tinham dificuldade: nenhuma saiu. Quando a regra foi ao ar (2026-12-12, com a beta 4 do app), duas tunes publicadas estavam sem dificuldade (aba S1 800 Road, linhas 19 e 20): saem do site até o dono preencher a dificuldade.
- 2026-12-08: **App: organizar as peças do velocímetro** (pedido do dono: *"na parte de dentro fica livre pra organizar do jeito que cabe, sem distorcer o elemento"*, com *"restaurar padrão"*; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **"Organizar peças"** no canto de cima do exemplo: arrastar cada peça (com ímã nas bordas, no meio e nas outras peças; Alt sem ímã; setas de 1 em 1, Shift de 10 em 10), mudar o tamanho pelo canto, pela roda ou por + e − (igual nos dois sentidos, de 25% a 400%), esconder com Delete ou o botão direito e trazer de volta pela bandeja "Escondidas:". A bandeja e "O que mostra" mexem nas mesmas opções;
  - **as peças:** conta-giros, velocidade, marcha (com as setas e a marcha do fantasma), luzes de troca, TC/ABS/STAB, pedais e, cada um sozinho, rotação, potência, turbo e relógio; mais o mostrador de velocidade do "Dois mostradores", os mostradores pequenos do Legacy e as borboletas do Painel. Vale para os oito formatos, o Legacy incluído;
  - **o formato da caixa** trava quando a primeira peça sai do lugar; trocar o formato do design começa do arranjo dele. **"Restaurar padrão"** (com confirmação) põe tudo de volta;
  - sem nada movido, cada estilo fica igual, pixel por pixel, ao de antes (conferido nos 17 estilos, em 148 imagens). O tempo de desenho não mudou (Painel 3,4 ms, Legacy 3,9 a 6,2 ms no `--perf-bench`);
  - o `--preview` tira fotos do modo de organizar (`speedo-arrange*.png`) e passa pelo mouse e pelo teclado de verdade, anotando em `speedo-arrange.txt`.

  Conferido nas fotos, no teste do mouse e com 9 testes novos; falta usar no app e conferir no jogo.
- 2026-12-07: **App: extras do velocímetro Legacy e o velocímetro "Painel"** (pedidos do dono; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **Legacy:** luzes de troca em coroa ou em barra reta sobre o mostrador (além da fileira de pontos), dois mostradores pequenos à esquerda (turbo com a marca do maior turbo visto, potência em centenas com a marca do pico do motor, ou força G com um ponto e um rastro), TC e STAB no anel da marcha, acelerador e freio em arcos finos e setas acima e abaixo da marcha. Cada peça liga e desliga sozinha, numa seção nova do editor, "Extras do Legacy". O velocímetro fica mais alto ou mais largo conforme as peças. Estilos prontos novos: "Legacy Coroa" e "Legacy Instrumentos";
  - **luzes de troca em todos os formatos:** cores clássicas (verde, amarelo, vermelho) ou as do velocímetro, e a opção de acender das pontas para o meio;
  - **Painel completo:** formato novo, largo, para a parte de baixo da tela, com capô, luzes de troca, mostrador oval, mostradores dos lados, pedais e borboletas de troca que acendem. Estilo pronto "Painel". As partes paradas ficam guardadas numa imagem: na tela de 3440 de largura, com o painel em metade dela, o desenho caiu de 37 ms para 5 ms por quadro;
  - **`--preview-speedo <pasta>`** desenha só os velocímetros (com `speedo-legacy-extras.png` e `speedo-panel.png`), e o `--perf-bench` mede cada estilo pronto.

  Conferido nas imagens do `--preview-speedo` e com os testes; falta conferir no jogo.
- 2026-12-05: **App: licença em Ajustes › Sobre** ([ADR-0032](docs/adr/0032-licenca-polyform-noncommercial.md)). A página Sobre ganhou dois cartões: a licença do app (PolyForm Noncommercial 1.0.0, em nome de danielversiani), com "Ler a licença", e as peças de outros projetos (three.js, Microsoft WebView2 SDK e Barlow), com "Ler os avisos completos". Os textos das licenças vão dentro do `.exe`. O `THIRD_PARTY_NOTICES.md` ganhou o three.js e o WebView2 SDK, e a linha de direito autoral do `.exe` passou a ser "Copyright danielversiani (PolyForm Noncommercial 1.0.0)".
- 2026-12-05: **Licença do projeto** ([ADR-0032](docs/adr/0032-licenca-polyform-noncommercial.md), escolha do dono). O código passa a seguir a [PolyForm Noncommercial 1.0.0](LICENSE.md), em nome de danielversiani: uso pessoal, estudo, hobby e organizações sem fins lucrativos podem usar, mudar e redistribuir; uso comercial precisa de autorização. Os textos, guias e imagens próprios ficam com todos os direitos reservados, e o que é de terceiros (dados das fontes, Forza Wiki, conteúdo do jogo, bibliotecas) fica fora da licença. A licença aparece no README, numa seção nova da página Uso de dados, num link "Licença" no rodapé do site e no `package.json`. A página do app trocou "Código aberto no GitHub" por "Código no GitHub".
- 2026-12-05: **App 0.1.1-beta.3** (pedido do dono: "compila essa versão mais atualizada que temos e já publica lá no site como nova versão do beta"). Leva tudo o que o app ganhou desde a beta 2, descrito nas entradas abaixo:
  - a janela nova, com a análise 3D dentro dela;
  - o minimapa, os fantasmas escolhidos por pista e as voltas de outros jogadores;
  - a caixa "Próximas corridas" e o velocímetro Legacy;
  - a vibração do controle Xbox e o minimizar e fechar como numa janela comum;
  - **na página do app no site:** o minimapa, os fantasmas e as próximas corridas, e o velocímetro com 14 estilos;
  - **controle Xbox, ainda em teste:** nas duas primeiras voltas do dono, os efeitos ao vivo não chegaram ao controle com o jogo na frente. A aba Xbox do app avisa isso e diz para ligar de novo a vibração do jogo se nada vibrar;
  - **ficam de fora:** as pistas medidas por vídeo e os guias, que esperam o dono.
- 2026-12-04: **App: velocímetro Legacy, igual ao do jogo** (pedido do dono em 2026-12-03; prints dele de 2026-12-04, em km/h). Um formato novo e um estilo pronto com o mesmo nome:
  - **como no jogo:** o arco fino com a zona rosa, a marcha num anel que fica rosa na hora da troca, LC e ABS em cima, e a velocidade em três algarismos com os zeros da frente apagados;
  - **sem nada do jogo:** o app desenha na Barlow, a fonte livre do site (SIL Open Font License 1.1), que vai dentro do app, a partir das medidas dos prints;
  - **refeito em 2026-12-05,** depois da comparação do dono com os prints: os algarismos sem espaço a mais entre eles, na Barlow estreitada e engrossada até o traço do jogo; a marcha centrada pela tinta; LC e ABS do mesmo tamanho, com as letras curvas acompanhando o anel; o arco em um pedaço por milhar, terminando num gancho para dentro; os cinzas em branco transparente, como no jogo; e o rastro do ponteiro como um borrão suave;
  - **a velocidade é cortada, como no jogo:** 219, onde as outras caixas mostravam 220;
  - **o anel da marcha** segue a curva do motor aprendida, como as outras luzes de troca;
  - **o LC fica sempre apagado** (decisão do dono): não se sabe o que o acende no jogo;
  - o `--preview` desenha os momentos dos prints (`speedo-legacy.png`). **Falta ver no jogo.**
- 2026-12-04: **App: caixa "Próximas corridas"** (pedido do dono; [ADR-0030](docs/adr/0030-overlay-de-proximas-corridas.md), aprovado com "Pode começar"):
  - **as rotas do campeonato do Horizon Play,** lidas na inscrição e na tela antes da largada, em qualquer idioma: o app usa as frações ("2/3"), os km, as voltas e os nomes das 91 rotas, não as palavras do jogo;
  - **um quadro por rota:** o desenho (da sua volta mais rápida ou do traçado do app), o estado (feita, agora, próxima ou não corrida), as voltas, os km e o seu melhor ali;
  - **na inscrição, o carro sugerido:** os mais rápidos nas suas voltas guardadas, na classe do campeonato, com um botão "Só fora do meta" clicável sobre o jogo;
  - **três formatos** (B, em lista, o padrão; A, lado a lado; C, foco na de agora) e "Esconder depois de";
  - **não pisca no Moonlight nem no OBS:** no primeiro teste do dono, ela piscava. A cada leitura da tela, uma vez por segundo com o carro parado, o app tirava as caixas da captura. Agora a caixa de corridas só é pintada de preto na cópia, e só as caixas de tunes e de notas saem da captura, quando a leitura delas está ligada;
  - lida nos 7 prints do dono (as duas inscrições e a tela antes da largada certas; nada nas outras quatro). **Falta conferir no jogo:** o clique, as cores das outras classes, a chegada pela distância e o jogo em português.
- 2026-12-04: **App: minimizar e fechar como uma janela comum** (pedido do dono): minimizar deixa o app na barra de tarefas (antes, ele sumia para a bandeja) e o X fecha o app. A bandeja virou opção em Ajustes › Geral, "O X manda para a bandeja", desligada de início; com ela, fechar de verdade é pelo botão direito no ícone, **Sair**.
- 2026-12-04: **App: vibração do controle Xbox e do Elite Série 2** (pedido do dono; [ADR-0028](docs/adr/0028-vibracao-do-controle-xbox.md), aprovado depois do teste dele com o Elite 2):
  - **nova aba Controle › Xbox,** ao lado da do DualSense: o controle que o Windows vê, um botão de teste para cada um dos quatro motores e os efeitos ao vivo, que começam desligados;
  - **com as regras do DualSense:** pulso no gatilho esquerdo quando os pneus escorregam na freada, no direito quando patinam e no ponto ideal de troca, zebras no cabo do lado delas e batidas nos dois cabos. O ritmo dos pulsos sobe com o escorregamento;
  - **é preciso desligar a vibração do FH6** (Vibration: Off): um comando acerta os quatro motores, e com os dois ligados um apaga o outro;
  - **depois da primeira volta do dono** (os testes vibraram, os efeitos ao vivo não), o app reenvia os motores a cada pacote enquanto algo vibra e grava um registro por segundo do que leu e mandou (botão "Abrir registro"). Os botões de teste dos motores passaram a ocupar duas linhas, porque o quinto não cabia na janela estreita.
- 2026-12-04: **App: fantasmas escolhidos por pista, até três** ([ADR-0029](docs/adr/0029-fantasma-minimapa-e-setores.md), etapa 3):
  - **em LABS › Voltas, um círculo em cada volta** (sua ou importada) a escolhe como fantasma da pista dela. Até três por pista, numerados na ordem; o 2º e o 3º em roxos mais claros;
  - **no jogo,** os escolhidos substituem a referência do radar nessa pista, desde a primeira volta, e o minimapa já vem inteiro. Com mais de um, as etiquetas "fantasma 1", "2" e "3". Uma opção na aba Radar soma a referência a eles;
  - **o primeiro** vale também para os velocímetros, os pedais e o radar "De perto";
  - uma volta apagada sai da lista sozinha, e "Limpar voltas" nunca apaga uma volta escolhida como fantasma.
- 2026-12-04: **Proposta: o overlay de próximas corridas** ([ADR-0030](docs/adr/0030-overlay-de-proximas-corridas.md), Proposta), pedido do dono: um quadro por rota do campeonato (feita, agora, próxima), lido na tela de inscrição e na tela antes da largada (os prints do dono mostraram que as telas de carregamento não têm a lista), com o desenho da rota, nunca a imagem do jogo. Três formatos no mockup. O dono decidiu que os três viram opção e pediu, no lugar do "seu carro mais rápido", uma caixa de sugestão de carro pela média das voltas dele, com um botão para tirar os meta. Os nomes das rotas nos prints batem com os do app.
- 2026-12-04: **Proposta: uma seção do LABS para setores, consistência e fantasmas** ([ADR-0031](docs/adr/0031-secao-de-setores-e-fantasmas.md), Proposta), pedido do dono: uma aba nova com o mapa do minimapa, os tempos por setor de cada volta, a média e uma nota de consistência em cores. A escolha dos fantasmas passa para lá, os setores entram na análise 3D, e um clique no nome da referência, no minimapa, troca o fantasma. O nome da aba é do dono (sugestão: "Treino"). Com mockup.
- 2026-12-04: **App: o fantasma nos velocímetros e nos pedais** (o dono notou que ele ainda não aparecia no velocímetro; [ADR-0029](docs/adr/0029-fantasma-minimapa-e-setores.md), etapa 2):
  - **o que o fantasma fez no mesmo lugar da pista** em que você está, em roxo: uma ponta na borda dos mostradores redondos e uma linha fina nos outros formatos, no giro dele; a marcha, a velocidade, a rotação, a potência e o turbo dele, pequenos, junto dos seus; um traço nas barrinhas de pedal. Desliga em Velocímetro › O que mostra;
  - **na caixa dos pedais:** um traço roxo em cada barra e, no gráfico, o acelerador do fantasma em roxo cheio e o freio tracejado. Cada forma liga sozinha, e dá para mostrar só o freio do fantasma;
  - **o fantasma é o do radar** (por padrão, a melhor volta da sessão: as marcas aparecem a partir da segunda volta), e a cor também;
  - **as voltas guardadas passam a levar velocidade, giro, marcha, pedais, potência e turbo** em cada ponto. As melhores voltas de antes ganham esses valores da gravação da mesma volta em LABS › Voltas, quando existe; sem ela, ficam sem as marcas até você bater o tempo.
- 2026-12-04: **App: minimapa do fantasma, com setores** (pedidos do dono; [ADR-0029](docs/adr/0029-fantasma-minimapa-e-setores.md), etapa 1):
  - **o radar do fantasma ganha o modelo Minimapa,** que vira o padrão: a pista inteira vista de cima, o seu carro em branco e o fantasma em roxo com a etiqueta "fantasma". O mapa sai de uma volta desta rota que o app já tem e, numa rota nova, se desenha enquanto você anda. Sem leitor de tela;
  - **três setores iguais** pintados quando você sai de cada um: verde mais rápido, vermelho mais lento, magenta o melhor da sessão. O jogador escolhe comparar com a volta anterior (padrão), a melhor volta da sessão ou o melhor setor da sessão;
  - **tempos embaixo** (atual, estimada, última, melhor da sessão, melhor com este carro nesta pista) e o **possível melhor**, a soma dos melhores setores;
  - **o radar de antes continua** como o modelo "De perto". O fantasma passa a ser, por padrão, a melhor volta da sessão, e a cor dele, roxo: a referência e o ciano guardados antes voltam ao padrão.
- 2026-12-04: **App, análise 3D: limites e batidas** (pedidos do dono; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **um limite para cada canal com limiar:** equilíbrio e pneus dianteiros e traseiros ganharam o controle que só o deslize tinha. Abaixo dele, a cortina some;
  - **batidas:** um ícone laranja de choque no mapa onde o carro bateu, marcas na linha do tempo (um clique leva ao momento), a contagem na legenda e "Batida A · −N km/h" no quadro de valores. Tecla H liga e desliga. A batida sai da velocidade, porque o Data Out não diz quando o carro bate (regra no README do app).
- 2026-12-04: **App: voltas de outros jogadores** (pedido do dono; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **exportar:** um botão em cada volta, na página Voltas e na análise 3D, salva um arquivo `.fplap` com a volta e, se o jogador quiser, o nome dele;
  - **importar:** em LABS › Voltas ou na escolha da volta A. O arquivo é conferido antes de entrar, e as voltas ficam numa pasta e numa lista à parte, com o nome de quem dirigiu;
  - **na barra de delta e no radar,** a referência nova "Volta importada": primeiro a da mesma classe, se não houver, a mais rápida;
  - o app não envia nada: o jogador manda o arquivo como quiser.
- 2026-12-03: **App: a janela arrumada de novo, com a análise 3D dentro dela** (pedido do dono, sobre o mockup v2; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md), [ADR-0021](docs/adr/0021-pistas-pela-telemetria.md), [ADR-0026](docs/adr/0026-gatilhos-e-vibracao-do-dualsense.md)):
  - **menu de ícones e abas embaixo:** Início, Overlays, LABS, Notas, Conexão, Controle e Ajustes à esquerda, com uma aba para cada parte embaixo. O botão do alto virou "Ligar overlays";
  - **uma aba por overlay:** o exemplo mexendo no meio e as opções ao lado;
  - **cor de destaque e "i":** a cor de destaque em Ajustes › Aparência, com sugestões, e um "i" ao lado das opções;
  - **LABS › Análise 3D, dentro da janela,** com:
    - a escolha das voltas numa caixa por cima;
    - o nome do circuito pelo formato, com "custom" para o resto e um nome que o jogador pode dar;
    - o canal de deslize, com limite;
    - a telemetria 2D tocando junto (5, 10 ou 20 s, 30 leituras do Data Out);
    - a divisão entre o 3D e o 2D, que se arrasta;
  - **arquivo de volta, versão 2:** 36 colunas;
  - **Controle:** "Testar ao mudar";
  - **velocímetro:** arcos sem caixa por padrão, "Barra horizontal" e "Barra vertical", e a galeria de modelos flutuando sobre o exemplo;
  - **novos comandos:** `pnpm app:routes`, que gera os formatos das rotas para o app, e `--routes-check`;
  - **Edo Circuit (2026-12-04):** a pista nova passa a ter nome no app. A linha vem de uma volta do dono (`data/manual/route-lines/`, novo comando `pnpm telemetry:lap-line`), porque a lista do labsgg ainda não a tem.
- 2026-12-03: **Playlist provisória quando o forza.net atrasa** ([ADR-0027](docs/adr/0027-reservas-da-playlist.md), pedido do dono depois da estreia da Série 8). Se a tabela oficial ainda não tem a semana nova, o site a monta com reservas:
  - nome da série e datas do artigo oficial da série no forza.net (fonte nova `forza-series`);
  - os eventos com carro da aba da semana na planilha de LogikJ (`logikj-playlist`), com tipo, piso, nome e restrição, e as mesmas sugestões do Forza Paddock.

  A playlist e o início mostram o aviso "Eventos provisórios". A vigia da virada continua até a tabela oficial ter a semana, e ela substitui a provisória inteira. As diferenças entre cada reserva e o oficial ficam em `data/review/playlist-backup-diff.json`. Campo novo `backup` na temporada (`DATA_MODEL.md`); `pnpm playlist:watch` responde `idle`, `watch` ou `late`.
- 2026-12-03: **App 0.1.1-beta.2: aviso de versão nova e limpeza** (pedidos do dono; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md), [ADR-0026](docs/adr/0026-gatilhos-e-vibracao-do-dualsense.md)):
  - **aviso de versão nova:** o app pergunta ao site a versão mais nova, ao abrir e a cada 6 horas, no `/data/app.json` (novo, feito com o site a partir de `app/Directory.Build.props`). Quando há uma, o Início mostra um cartão com "Baixar a versão nova", e o rodapé mostra a versão. O app não se atualiza sozinho (sugestão minha). Vale da 0.1.1-beta.2 em diante;
  - **limpeza da página Controle:** saíram o laboratório de efeitos de gatilho, as amostras de vibração do corpo, a gravação do Race Element e a linha "Último envio dirigindo". O "Como usar sem o DSX" virou "Como ligar", e o texto do fim ficou curto, para o jogador;
  - **"Gravar diagnóstico"** foi da página Conexão para Ajustes → Suporte;
  - **modos de teste retirados:** `--see-through`, `--obs-demo`, `--obs-bench` e `--pad-probe`;
  - **página de download:** o DualSense entrou na lista do que o app tem.
- 2026-12-03: **App: vibrações de escorregamento no estilo do Race Element e gravação do Race Element** (pedido do dono; [ADR-0026](docs/adr/0026-gatilhos-e-vibracao-do-dualsense.md)):
  - **as vibrações de escorregamento:** o pulso do freio e o tremor da patinagem viraram vibrações que fazem o que o Race Element faz, medido na gravação do dono:
    - usam o escorregamento total do pneu (freada e curva juntas);
    - começam antes do limite (25% dele na dianteira ou na traseira);
    - ficam mais rápidas com a soma dos dois eixos: de 3 a 87 Hz no freio e de 6 a 96 Hz no acelerador.

    Na gravação, ligam e desligam como o Race Element em 100% dos pacotes, com a frequência a 2 ou 3 Hz da dele. Cada uma tem na página: onde começa em cada eixo, onde chega à frequência máxima, as duas frequências, a intensidade e o pedal mínimo;
  - **gravar o Race Element:** um cartão novo põe o app no meio, entre o Race Element e o DSX. Ele repassa tudo sem mudar o que o jogador sente e anota cada comando com a telemetria, para refazer e comparar os efeitos. O jogador troca a porta do DSX no Race Element para 6970 enquanto grava;
  - o `--preview` agora tira uma imagem por tela nas páginas muito longas.

  O dono gravou 13 minutos; a gravação guardava cada resposta do DSX e encheu os 200 MB, então agora guarda a resposta só quando ela muda. Falta o teste A/B no jogo.
- 2026-12-03: **App: efeitos ao vivo no DualSense** (etapa 2, aprovada pelo dono; [ADR-0026](docs/adr/0026-gatilhos-e-vibracao-do-dualsense.md), agora aceita). Com **Efeitos ao vivo** ligado na página Controle, o controle segue o carro pela telemetria:
  - **L2:** peso do freio e um pulso quando a roda trava ou o ABS age;
  - **R2:** peso leve, tremor quando a roda de tração patina e zumbido no limitador;
  - **corpo do controle:** zebras e bordas do lado delas, poças e batidas;
  - **opções desligadas no começo:** a troca de marcha e o ronco do motor, pedido do dono;
  - **asfalto liso não vibra**, também pedido do dono.

  Cada efeito tem liga/desliga e força, tudo salvo. O interruptor começa desligado.

  **Aviso de troca e ajuste fino** (segundo teste do dono):
  - o zumbido no limitador virou um aviso de troca no ponto ideal, aprendido por carro, no R2, no corpo ou nos dois;
  - cada efeito que vibra ganhou frequência, além da força;
  - um botão por efeito o toca fora da pista;
  - a página mostra o que o app mandou para os gatilhos com o carro andando e avisa para desligar os efeitos de gatilho do próprio jogo, que podem apagar os do app.

  **Freio progressivo:** depois do primeiro teste no jogo, em que o dono sentiu o freio "fixo num ponto pré-determinado", o peso do freio virou uma curva até o "peso no fim do curso", com um ajuste de "Curva progressiva", também no laboratório. O peso padrão subiu para 75%. Os gatilhos ficam livres nos menus, nas pausas, após 2 s sem telemetria e ao fechar, e a página avisa se o DSX está aberto. Falta testar no jogo.
- 2026-12-02: **App: laboratório do controle DualSense** (pedido do dono; [ADR-0026](docs/adr/0026-gatilhos-e-vibracao-do-dualsense.md), proposta): a página nova **Controle** testa, fora do jogo, efeitos nos gatilhos L2 e R2 (freio que endurece, parede no ponto de travar, ABS, patinagem, peso no acelerador) e oito amostras de vibração do corpo, com força e intensidade. O app só escreve no controle quando o jogador aperta um botão e mexe só nos gatilhos; a vibração do corpo toca como som nos canais 3 e 4, só pelo cabo. Inclui o passo a passo do teste sem o DSX e `--pad-probe`, que procura o controle sem escrever nele. A barra de páginas agora estreita as vagas para caber na janela mais estreita. Testado pelo dono em 2026-12-03 com o DualSense Edge pelo USB: gatilhos e vibração funcionam e, com o DSX fechado, o jogo recebe o controle e o efeito continua nos gatilhos. A página avisa quando a placa de som do controle está desligada no Windows.
- 2026-11-30: **App: todas as voltas, favoritas e limpeza** (pedidos do dono; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **página Voltas com todas as voltas** (antes, só as 15 últimas), por pista, com filtros de pista, carro e favoritas, quantas são e quanto espaço ocupam;
  - **favoritas:** uma estrela em cada volta, na lista e na análise 3D;
  - **"Limpar voltas"**, no lugar de "Apagar todas": guarda as favoritas e a melhor volta de cada carro em cada pista (dá para desmarcar cada opção) e mostra antes quantas voltas vão e quanto espaço isso libera;
  - **análise 3D:** botões para marcar como favorita, enviar (só na versão Colaborador) e apagar cada volta, e o nome do carro quando o app o conhece;
  - **apagar uma volta** agora pede confirmação;
  - **linha fina entre as opções** em todas as páginas, para seguir cada uma da esquerda à direita em tela cheia;
  - `--preview` também desenha o app na menor janela e em tela larga, com voltas de outra pasta e em outro idioma (`--lang`).
- 2026-11-30: **App para Windows em beta no site** ([ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **página `/app/`** (e `/en/app/`), ligada pelo Paddock Lab, com o download da versão 0.1.0-beta.1, a configuração do jogo, o que o app faz e o que ele lê e nunca faz;
  - **página dos colaboradores,** fora do menu, do mapa do site e dos buscadores, com o download da versão Colaborador e o passo a passo para enviar voltas;
  - **releases do GitHub:** uma marca `app-v<versão>` faz o workflow `app` publicar os dois `.exe`, e os botões do site apontam para a release mais nova;
  - **`/data/news.json`:** as novidades das listas de referência, que a página inicial do app mostra, agora vão ao ar com o site.
- 2026-11-30: **Recebimento de voltas de colaboradores no site** ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md), etapa 5):
  - **`worker/`:** o site recebe as voltas em `/api/collab/*`, num Worker do Cloudflare com Workers KV. É a única parte não estática do site, e o resto continua servido como arquivos;
  - **`pnpm collab`:** o dono convida (`invite`), lista (`invites`), cancela (`revoke`), baixa as voltas para `collab-inbox/<rota>/` (`pull`, fora do Git) e as apaga do servidor (`delete`). O nome de quem enviou fica interno;
  - **`pnpm collab:local`:** um recebimento de teste no próprio PC;
  - **no Cloudflare:** o namespace KV `forzapaddock-collab`. A chave do dono fica só no `.env` dele, e o site guarda apenas a impressão digital dela (SHA-256, no `wrangler.jsonc`) ([RUNBOOK §3e2](docs/RUNBOOK.md));
  - **`/api/collab/status`:** diz se o armazenamento e a chave estão ligados, sem mostrar valores.
- 2026-11-30: **Versão Colaborador do app e escolha de idioma** ([ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md), item 3):
  - **idioma do app:** Automático, Português ou English, em Ajustes, nas duas versões;
  - **`ForzaPaddockColaborador.exe`:** o colaborador cola o código de convite e envia a volta que quiser, como "minha volta" ou "benchmark" (em cima da linha de traçado do jogo), com uma observação. A versão pública não inclui o código de envio.
- 2026-11-28: **App: as caixas no OBS,** como no SimHub (pedido do dono):
  - um link por caixa para uma fonte "Navegador" do OBS, e um link com todas as caixas do preset nos seus lugares, numa camada só, com fundo transparente;
  - dá para deixar as caixas só no OBS, sem elas na tela, e para aceitar o OBS de um segundo PC da rede.
- 2026-11-28: **App: caixa de fundo configurável** para as caixas: caixa, sombra suave ou nada, com opacidade, cor, borda e espessura, faixa lima e cantos. A barra de delta tem a sua, sem caixa por padrão.
- 2026-11-28: **App: gravar voltas para a análise 3D só quando você quiser,** com um botão e um atalho que funciona com o jogo na frente (Ctrl+Alt+R por padrão, configurável). Um aviso aparece sobre o jogo. Também dá para apagar uma volta, ou todas.
- 2026-11-28: **App: troca de marcha pela curva do motor** (pedido do dono: seguir o torque e a potência, não porcentagens fixas):
  - **o velocímetro aprende,** para cada carro e tune, a potência e o torque com o acelerador no fundo e a relação de cada marcha. Isso fica guardado no PC, em `engines.json`;
  - **a seta verde** aparece onde a marcha seguinte passa a puxar mais forte, e **a nova seta azul** quando uma marcha abaixo puxaria bem mais;
  - **as luzes de troca** enchem pela faixa ideal de cada marcha e piscam no ponto de troca;
  - **um gráfico novo na página Velocímetro** mostra a curva, os picos e o ponto de troca de cada marcha;
  - até a curva ficar pronta, vale a zona vermelha do design, como antes.
- 2026-11-28: **App: barra de delta nova** (pedido do dono; ele escolheu o desenho "A" entre três mockups; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **uma régua horizontal** cujos traços acendem com brilho neon do zero até o delta, e o número anda por ela;
  - **duas referências com nome:** embaixo, a melhor volta da sessão (desde que o app abriu); em cima, à escolha, o seu melhor com este carro, com qualquer carro ou a volta anterior;
  - **a volta estimada,** menor, embaixo de tudo;
  - **sem caixa por padrão;** fundo, cores, escala, casas decimais, brilho, contorno e o jeito de acender são escolhas do jogador, na página nova "Delta", com prévia ao vivo. O vermelho do padrão virou um coral mais legível, e há cinco pares de cores prontos.
- 2026-11-28: **App: velocímetro configurável** (pedido do dono, "no estilo do FH Companion, com várias opções"; [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **uma caixa nova sobre o jogo,** ligada na página nova "Velocímetro". Ela tem um relógio próprio de 60 (ou 30) quadros por segundo, e o ponteiro anda suave entre os pacotes;
  - **seis formatos:** mostrador redondo, arco, barra, coluna, painel digital e dois mostradores;
  - **13 estilos prontos** (entre eles um no visual do site) e **dez temas de cores**;
  - **um editor com seis seções:** mostrador, cores, luz e movimento, moldura e letra, e o que mostra (velocidade, marcha, seta de troca, rotação, luzes de troca, potência, turbo, pedais, luzes TC, ABS e STAB, relógio). Mexer em um estilo pronto cria uma cópia sua; os designs ficam em `speedometers/`, e dá para importar e exportar;
  - **as luzes TC, ABS e STAB** usam os limites medidos pelo FH Companion, com um controle de sensibilidade para cada uma, que pode ser guardado por carro;
  - unidades km/h ou mph e cv, hp ou kW.
- 2026-11-27: **App: caixa "Carro, tune e notas", janela de notas e mais na caixa de tunes** (pedidos do dono, [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **caixa nova:** o carro marcado, o tune que provavelmente está nele (o último que o jogo gravou no save) e as notas do jogador sobre o carro e sobre esse tune;
  - **janela "Notas dos carros":** busca entre os carros do site, um atalho para o carro que está na tela e notas por carro e por tune, salvas na hora;
  - **caixa de tunes:** mostra no topo o tune que está no carro e, em cada tune, de qual planilha ele vem (Noa, Kleis, Attax Johnson, Letz…);
  - **"Car Select":** a escolha de carro antes de um evento também é reconhecida;
  - **save do jogo:** o app lê só os cabeçalhos dos tunes baixados, sem escrever nada, e aprende o número de cada carro no jogo.
- 2026-11-27: **App: leitura da tela e caixa de tunes** (início da etapa 3 do [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md), com os prints do dono):
  - nos menus, o app lê a tela com o OCR do Windows, sem guardar a imagem. Ele reconhece a lista de carros, pelo cartão marcado com a moldura verde-limão, e a tela de tunes, onde lê o nome do tune, o carro e o criador;
  - a caixa nova "Tunes do Forza Paddock" mostra os tunes do site para o carro, com a escolha do Forza Paddock primeiro e o código de compartilhamento. Na tela de tunes, ela diz se o tune mostrado está no site;
  - os dados vêm do `/data/browse.json` do site, baixado quando o app abre e guardado para usar sem internet;
  - por enquanto só com o jogo em inglês; faltam os prints em português.
- 2026-11-26: **App Forza Paddock para Windows, etapa 1 (protótipo)** ([ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md), aceito pelo dono no mesmo dia):
  - **caixas sobre o jogo, em presets:** o jogador posiciona e redimensiona as caixas e salva o preset. Depois de "Carregar preset", cada caixa aparece e some sozinha conforme a situação. Há as opções de abrir com o Windows e de carregar o preset ao abrir;
  - **caixas de telemetria:** delta da volta (contra a melhor volta ou corrida do próprio jogador, com o mesmo carro e classe, guardada só no PC dele), gráfico de pedais e volante, pneus (temperatura e aderência), escorregamento (patinando, travando, saindo de frente ou de traseira) e o carro atual (número, classe, PI e tração);
  - **Data Out:** o app recebe só do próprio PC e repassa para outra porta (SimHub). Ele recusa uma porta que outro programa já usa, em vez de tomar os pacotes dele;
  - **um único `.exe` de cerca de 90 KB,** sem instalar nada (.NET Framework 4.8), com testes em xUnit e CI própria (`app.yml`);
  - "Testar sem o jogo", e as opções `--preview` e `--send-demo` para revisar e testar sem o jogo.
- 2026-11-26: **Análise 3D das voltas no app** (pedido do dono, [ADR-0025](docs/adr/0025-app-de-overlays-no-jogo.md)):
  - **gravador:** toda volta ou corrida terminada fica salva no PC do jogador com todos os canais a cada cerca de 2 m (as 200 mais recentes);
  - **o gráfico:** a pista em 3D, com uma "cortina" de telemetria ao longo da borda. A altura e a cor mostram pedais, equilíbrio, giro, guinada, pneus dianteiros, pneus traseiros ou velocidade (teclas 1 a 7);
  - **comparação:** duas voltas, A em azul e B em laranja, com um cursor que mostra os valores e a diferença de tempo no ponto;
  - **uma página para o app e o site:** a página fica em `src/telemetry3d/` (three.js) e roda no app pelo WebView2. As DLLs dela e o script vão dentro do `.exe` (cerca de 2 MB);
  - `--preview-3d` grava três voltas inventadas e salva imagens da análise.
- 2026-11-22: **Seção de Guias** ([ADR-0024](docs/adr/0024-secao-de-guias-para-iniciantes.md)):
  - páginas `/guides/` e `/en/guides/`, com guias em Markdown (`src/content/guides/`), selo "conferido no jogo em…" e lista de fontes;
  - "Guias" aparece no menu e no `llms.txt` quando houver um guia publicado;
  - primeiro guia, ainda rascunho: **"Comece aqui: as três trilhas do FH6"**, em PT-BR e EN, com camadas de detalhe que abrem e fecham (pulseiras, carimbos, os 15 celeiros, os 9 carros tesouro, os eventos de qualificação com o carro de cada um, carros baratos de classe C, bônus de créditos, casas e PS5);
  - caixas de tunes dentro do guia, puxadas do catálogo (`<tune-picks>`);
  - abas coloridas por pulseira, da amarela à dourada, com carros grátis ou baratos e tunes de cada classe; baralho de cartões para os 15 celeiros e os 9 carros tesouro (`<card-deck>`), pronto para receber os screenshots; revisão do dono (prioridade ao Discover Japan, ABS ligado, casas só depois, Horizon Stunt Party);
  - pesquisa em `reports/Guias para iniciantes no FH6.md`;
  - rascunhos num endereço não listado, `/guides/draft/<guia>/`, para revisão no celular (`noindex`, fora do menu e do sitemap).
- 2026-11-21: **Esboços de pista pelo mapa** ([ADR-0023](docs/adr/0023-esbocos-de-pista-pelo-mapa.md)):
  - `pnpm tracks:sketch -- --route=<id>` desenha uma pista ainda não gravada a partir da imagem da rota, com o tamanho tirado da distância da corrida.
  - A pista sai plana e de largura única, com dois traçados calculados: "Curva a curva" (o clássico de cada curva isolada) e "Otimizado" (a volta mais rápida para um carro típico, que sacrifica curvas quando compensa).
  - Notas automáticas onde os dois traçados diferem.
  - Primeiro protótipo: **Shirakawa Circuit**, publicado no Paddock Lab, já com os pontos de passagem do dono: cortes pela grama nos checkpoints da T1–T4 e da T7, preparação da T6 e da T7, e ápice tardio na T8. Ficam em `linePins` no cenário. As linhas e a pista saem lisas (direção suavizada, interpolação `spline`, preço por ondulação), e os checkpoints aparecem sem número enquanto nem todos estão posicionados (`checkpointNumbers`). No modo "Dirigir", o carro segue o traçado otimizado (`drive: true`).
  - **Correções de passagem:**
    - a lista do labsgg lia as voltas do cartão seguinte;
    - o chão do modelo 3D formava platôs com degraus longe da pista.
- 2026-11-21: **Busca e assistentes de IA** ([ADR-0022](docs/adr/0022-busca-e-assistentes-de-ia.md)):
  - `sitemap.xml` gerado no build, com os pares PT/EN; `robots.txt` aberto a todos os robôs.
  - `/llms.txt` com o resumo do site para assistentes de IA.
  - Descrições próprias para carros, tunadores, pistas e seções.
  - Prévia de compartilhamento (Open Graph) com imagem e ícone do site.
  - hreflang com endereços completos e dados estruturados na home.
  - Página de status fora das buscas.
  - Passo a passo do Search Console e do Web Analytics no RUNBOOK §10c.
- 2026-11-21: **Página sem "pulos" (CLS):** os painéis da home no modo pista andam por `transform`, e a lista de tunes reserva o espaço enquanto carrega ([ADR-0022](docs/adr/0022-busca-e-assistentes-de-ia.md)).
- 2026-11-15: **"Comparar com o vídeo"** na página da pista: a volta medida, recortada em vídeo curto servido pelo site, toca em loop ao lado do modelo. Um só play/pausa e a barra da volta movem os dois juntos. Novo campo `lapVideo` no cenário; recorte da Irokawa em `public/tracks/irokawa-circuit-road-race/volta.mp4` ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)).
- 2026-11-15: **Irokawa conferida com um vídeo de cenário e telemetria sincronizados:** túnel coberto no lugar do viaduto curto, muro alto do grampo, placas de seta maiores, chão que acompanha a pista sem deixá-la "flutuando", passagens pela grama visíveis (suavização menor) e, pelas vistas de lado, muro de concreto na saída da T1, esferas de gás em fila antes do CP6 e arquibancadas antes do grampo. Ferramenta de desenvolvimento para renderizar o modelo a partir de uma pose da telemetria ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)).
- 2026-11-15: **Irokawa medida contra o vídeo:** a câmera da visão "Dirigir" ficou igual à do jogo (o carro aparece do mesmo tamanho e na mesma altura) e as larguras da pista subiram cerca de 8%. Nas retas, as bordas do modelo ficam a até 0,6 m das do vídeo. A T1 ficou com a largura real (15–17 m), e a volta de referência passa pela grama junto ao muro no ápice, como no jogo: a posição na pista (gravada e nas linhas do guia) agora aceita valores fora do asfalto. O alargamento antes do CP6 e as esferas de gás desse trecho também entraram. Ferramenta de desenvolvimento para renderizar o modelo em qualquer metro e sobrepor ao vídeo (RUNBOOK §3e, [ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)).
- 2026-11-14: **Pistas em 3D, navegação:** o carro da visão "Dirigir" não treme mais (desliza entre os pontos, em velocidade constante, e inclina nas subidas). A vista livre funciona como um mapa: arrastar move, botão direito ou Ctrl gira, a roda aproxima em direção ao cursor e o duplo clique foca; há uma dica na tela. Na página da pista, o fundo animado do site fica parado ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)).
- 2026-11-14: **Paddock Lab** ([PRODUCT §5.6](docs/PRODUCT.md)): seção nova de protótipos ("Lab" no menu, `/lab/`), com aviso de trabalho em andamento e botão "Dar opinião" (issue no GitHub com o título começado). Primeiro projeto: as pistas em 3D; a **Irokawa Circuit** vai ao ar como protótipo. A página da pista mostra o aviso e libera o modelo 3D ao sair dela ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)).
- 2026-11-14: **Irokawa revisada pelo vídeo** (protótipo, não publicado):
  - a visão "Dirigir" usa a câmera do jogo (2 m de altura, 8,6 m atrás, 67°) e mostra um carro de referência;
  - a pista fica no lugar certo: a posição do carro, lida em 38 quadros, entra em `drivenLine`;
  - a cambagem fica nivelada até haver medida confiável;
  - saiu o "caroço" entre o CP7 e o CP8, que era do terreno e não da telemetria;
  - os checkpoints estão nas posições exatas;
  - entraram pintura na pista, cones, área asfaltada, guard-rail, muros de grade e de concreto, e a linha "Volta gravada" (desligada ao abrir).

  No formato de cenário, entram `drivenLine`, `camber`, `markings`, `edgeWidth`, acostamento `paved` e os tipos `cones` e `concrete-wall`. A largura de um trecho vale até outro trecho mudá-la ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)).
- 2026-11-14: **Checkpoints e guia de traçado no modelo 3D** (protótipo, não publicado): bandeiras de checkpoint nas posições lidas do HUD do vídeo; linhas pintadas na pista com setas ✓/✗ e textos por sequência de curvas; primeiro rascunho na Irokawa (T4 → T5 → reta) ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)).
- 2026-11-14: **Modelo 3D realista das pistas (protótipo, não publicado):** página `/tracks/<rota>/` com o modelo em three.js (traçado medido, elevação, cambagem e cenário anotado a partir de vídeo), modos "Vista livre" e "Dirigir", perfil de elevação e lista de curvas. Primeiro rascunho: Irokawa Circuit. Só vai ao ar com `published: true` ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)).
- 2026-11-14: **Pistas pela telemetria** ([ADR-0021](docs/adr/0021-pistas-pela-telemetria.md)): `pnpm telemetry:record` grava o Data Out do jogo (repassado pelo SimHub) e `pnpm telemetry:process` reconhece a rota pelo formato, mede traçado, elevação, inclinação, cambagem, curvas, retas, saltos e lombadas, e grava `data/tracks/<rota>.json`. As 8 primeiras pistas foram medidas; a página do site vem depois.
- 2026-11-14: **Recomendações do Forza Paddock** (planilha do dono): selo "Recomendada pelo Forza Paddock" e primeira posição na classe × piso; linhas sem data ficam de fora ([ADR-0020](docs/adr/0020-recomendacoes-do-forza-paddock.md)).
- 2026-11-14: **Escala de dificuldade de 6 níveis** no site todo (Cérebro desligado, Muito fácil, Fácil, Médio, Difícil, Muito difícil); a de Noa Miyako sobe um degrau.
- 2026-11-14: **Recomendações por evento na Playlist**, de LogikJ e de Noa Miyako, com o nome de quem recomendou, antes das sugestões automáticas do site.
- 2026-11-14: **Playlist na temporada certa:** as estações seguem a ordem Verão → Outono → Inverno → Primavera (as datas das outras semanas estavam trocadas), e o site usa a temporada cujas datas cobrem o dia se o forza.net demorar a virar.
- 2026-11-14: **Novidades que abrem no lugar:** clicar numa novidade mostra a tune atualizada e as outras tunes do carro na classe, sem sair da página inicial. Torre do modo pista mais larga, com foto e textos maiores ([ADR-0019](docs/adr/0019-mundo-animado-e-modo-pista.md)).
- 2026-11-14: **Filtros por tipo de carro, tração original e raridade** na aba Tunes (também nas alternativas). O tipo "Electic Domestics" da lista oficial passa a ser lido como "Eclectic Domestics".
- 2026-11-14: **Tunadores a bordo** na página "Uso de dados": LogikJ e K1Z Bard.
- 2026-11-10: **LogikJ** passou a `granted` (autorização expressa do autor); K1Z Bard também está a bordo.
- 2026-11-10: **Lançamento:** saiu o aviso de pré-lançamento e o `noindex` (o site pode ser indexado). O pedido de remoção, correção ou crédito fica só na página "Uso de dados".
- 2026-11-10: **Domínio próprio:** forzapaddock.racing (e www) no Cloudflare, declarado no `wrangler.jsonc`; todas as páginas apontam o endereço novo como canônico; o `workers.dev` continua funcionando ([ADR-0012](docs/adr/0012-hospedagem-cloudflare-pages.md), RUNBOOK §10b).
- 2026-11-10: **Modo pista, acabamento:** sombras, grama em faixas, linhas e marcas na pista, alambrados, carros detalhados que freiam, inclinam e soltam fumaça, equipes de box, fiscais, arquibancada com "ola" atrás da reta oposta, balão ([ADR-0019](docs/adr/0019-mundo-animado-e-modo-pista.md), Atualizações).
- 2026-11-10: **Modo pista** ([ADR-0019](docs/adr/0019-mundo-animado-e-modo-pista.md)):
  - mundo animado de blocos (paddock, circuito, pessoas, carros com pit stop) atrás de todo o site;
  - página inicial com logo 3D, manifesto fixo e uma volta completa no circuito ao rolar;
  - novidades e playlist numa torre de cronometragem fixa;
  - a câmera voa entre páginas;
  - **modo normal** no menu: mesmo site sobre uma imagem parada, sem animação.
- 2026-11-10: **Visual em blocos:** cantos retos, sombras duras, menu fixo translúcido, filtros fixos e a foto do carro esmaecida atrás do nome.
- 2026-11-09: **Novidades da página inicial com o mesmo visual para todas as fontes** (`SourceNews.astro`): card grande com foto para o maior destaque e cards menores com foto, com as mesmas regras de ordem para todas. Toda atualização aparece, para melhor ou para pior (quedas e saídas incluídas), sem limite de cards por fonte. Mudanças anteriores do mesmo carro ficam num histórico em linhas finas.
- 2026-11-09: **T0.5 de Noa Miyako conta como voto de Meta** no ranking do Forza Paddock (dono): 34 carros passam de Off-meta para Meta (ex.: S1 asfalto: Viper ACR, Centenario, AG 961, Aventador SVJ, Huracán STO, R8 LMS). As escolhas do Forza Paddock aparecem nos Destaques qualquer que seja o tier.
- 2026-11-09: **Foco em alternativas ao meta** ([ADR-0017](docs/adr/0017-ranking-proprio-e-alternativas.md)).
  - **Fontes novas:** `fhstats` (lista de meta online e estatísticas de Rivais), `logikj` (escolhas online) e `attax-johnson` (lista por classe). Os nomes abreviados dessas fontes ficam em `data/manual/car-aliases.yaml`.
  - **Ranking do Forza Paddock** (Meta+, Meta, Off-meta, Nicho, Outros), calculado a partir de todas as fontes em `data/generated/roles.json`. Ele substitui o tier de Noa Miyako como ranking principal na lista de tunes, na página do carro e nas sugestões da playlist. Cada carro mostra as evidências.
  - **"Alternativas competitivas ao meta atual"** na aba Tunes: a lista completa, da mais forte para a menos forte. Em cima, a caixa **Destaques**: escolha do Forza Paddock (`data/manual/featured-picks.yaml`), achados recentes (o site agora guarda quando viu cada carro pela primeira vez) e sleepers.
  - **Etiquetas:** Rivais, Achado recente, Sleeper e Escolha do Forza Paddock. **Nicho** e correções de tier à mão (`data/manual/tier-overrides.yaml`).
  - **Datas** nas tunes e nas sugestões da playlist.
- 2026-11-09: **"Cérebro desligado"** ([ADR-0018](docs/adr/0018-cerebro-desligado.md)): selo automático para a tune fácil e recomendada de carros Meta+, e marcação manual em `data/manual/brain-afk.yaml`.
- 2026-11-09: **Página inicial:**
  - manifesto no topo, com botão para as alternativas;
  - novidades separadas por fonte (tabela de Noa Miyako, listas e planilhas de tunes), só quando há atualização detectada, com as palavras da própria fonte;
  - o registro de mudanças ignora o que vem do nosso processamento.
- 2026-11-09: **Navegação:** menu fixo e translúcido ao rolar; filtros da aba Tunes e atalhos da página Meta fixos abaixo dele. **Página do carro** com a foto atrás do nome, em degradê.
- 2026-11-09: **Limpeza:** saíram textos, estilos e funções que sobraram de versões anteriores das páginas (cerca de 50 chaves de tradução sem uso, selos de papel antigos e a ordem pelo tier de Noa Miyako). As amostras de teste do fhstats foram reduzidas ao corte padrão.
- 2026-11-08: **Nova regra de fontes** ([ADR-0016](docs/adr/0016-fontes-publicas-com-opcao-de-saida.md)): fontes públicas da comunidade entram com crédito (`permission: public`, no lugar de `prelaunch`), e quem pede para sair vai para `data/manual/opt-out.yaml` (tunador) ou `denied` (planilha inteira). Página "Uso de dados" e aviso do topo atualizados.
- 2026-11-08: **Rivais** (fonte `rivals-meta`): o 1º e o 2º carro mais usados no topo de cada ranking de Rivais, por pista, classe e piso, em `data/generated/rivals.json` (uso no site em discussão). **Raridade manual** (`data/manual/car-rarity.yaml`): os 25 carros de tesouro/celeiro como Lendário e o BRZ Forza Edition, confirmados no jogo pelo dono.
- 2026-11-08: **Página "Uso de dados"** (`/legal/`, link no rodapé): não reivindicamos a posse de nada, o site compila informações públicas, como pedir remoção ou correção, e a situação da autorização de cada fonte. **GBR Ozzy saiu do projeto a pedido do autor**; kleis passou a `granted` (autorização expressa).
- 2026-11-08: **Pré-lançamento** ([ADR-0015](docs/adr/0015-pre-lancamento-com-todas-as-fontes.md)): o site público passa a mostrar as fontes dos tunadores (`permission: prelaunch`) enquanto as autorizações são pedidas, com aviso em todas as páginas, link para pedir remoção e sem indexação em buscadores. Nome do site: **Forza Paddock**.
- 2026-11-08: **Fase 1 (parte 4): terceira revisão do dono.**
  - **Observações traduzidas** ([ADR-0014](docs/adr/0014-traducao-dos-textos-das-fontes.md)): as 170 observações em chinês de Noa Miyako com texto (as outras 119 eram só tempos) e 10 nomes de tune, em português e inglês, sem o link "Traduzir". Texto novo sem tradução fica escondido e listado em `data/review/untranslated-texts.json`.
  - **Português em todo o site:** tipos de evento ("Acrobacia de RP · Radar"), tipos de carro ("Hot hatch retrô"), recompensas ("Superroleta", "Buzina"), pneus, "Playlist do Festival", metas em km/h e metros, e os desafios da série ao vivo (`data/manual/playlist-texts.yaml`).
  - **Fotos dos carros** (fonte `fandom-images`, [ADR-0013](docs/adr/0013-miniaturas-dos-carros.md) aceita): 666 de 667 carros, com o aviso da Microsoft no rodapé.
  - **Bloco de doação** ("Projeto feito por fãs") no início e "♥ Apoie" no menu.
  - **Celular:** menu com linha própria de seções e linhas da lista de tunes em duas linhas; nenhuma página rola para o lado em 375 px.
  - **Noa Miyako** com o nome completo e no masculino/neutro em todos os textos.
  - **Piso das tunes:** pneu de rali indica terra; especialidade de tunador (`data/manual/tuner-surfaces.yaml`, SR1 Rain = terra) para tunes sem nenhuma pista de piso.
- 2026-11-08: **Fase 1 (parte 3): segunda revisão do dono.**
  - **Tração de fábrica** (fonte `fandom-drivetrain`, Forza Wiki): 666 de 667 carros. Provas "Total FWD/RWD/AWD" passam a ter sugestões.
  - **Indicações de Noa Miyako viram tunes**: tunador recomendado sem código aparece como tune ("busque o gamertag no jogo"), em vez de "ainda não há tune". Corrige a contradição do Peel P50.
  - **Colunas da tabela de Noa Miyako na tune**: tração, pneu, estilo, dificuldade, observações (com link para traduzir) e tempos citados nas observações, com o nome da pista em inglês (`data/manual/track-aliases.yaml`).
  - **Sugestões da playlist**: até 4 Meta, 3 Off-meta, 2 Purista e 2 Meme por evento; Meme só em campeonatos; dificuldade e estilo em cada sugestão; eventos agrupados por tipo, com linha divisória.
  - **Lista de tunes**: como obter o carro em português (com aviso de Leilão), tunes separadas por piso, tunador em destaque, classe/PI de fábrica no rodapé, sem filtro Meme.
  - **Página do tunador** no mesmo formato da lista de tunes (a "Nota" saiu de vez).
  - **Visual** inspirado no forza.net (preto, grafite e verde-limão), com títulos menores.
  - Proposta de miniaturas dos carros ([ADR-0013](docs/adr/0013-miniaturas-dos-carros.md)).
- 2026-11-08: **Raridade dos carros** (fonte `fandom-rarity`, Forza Wiki, CC BY-SA): 641 de 667 carros. Provas com restrição de raridade passam a ter sugestões, só com carros de raridade conhecida. Selo de raridade nas listas e na página do carro; crédito à wiki no rodapé. Correção: um número no fim do nome ("Peugeot 207 Super 2000") não é mais confundido com o ano.
- 2026-11-08: **Fase 1 (parte 2): revisão visual e regras do dono.**
  - Tier de Noa Miyako em tudo (T3 para quem não está na tabela); Meta/Off-meta só pelo tier; Meme por lista de carros; nenhuma sugestão quando a elegibilidade não pode ser verificada; nota numérica fora do site.
  - Novidades na página inicial (abas de atualização e de carros novos de Noa Miyako + mudanças de tier detectadas pelo sync).
  - Aba única "Tunes" com carros que se expandem em cartões por classe × piso; ordem do meta ao filtrar por classe.
  - Playlist em blocos no estilo do jogo, com abas por estação, contagem regressiva e sugestões ao tocar no bloco.
  - Visual novo: fontes Barlow/Barlow Condensed e cor de detalhe que muda com a estação ao vivo.
- 2026-11-08: **Fase 1 (parte 1).**
  - Fonte `forza-playlist` (Festival Playlist oficial) e interpretador de restrições: 597 de 604 linhas entendidas.
  - Fonte `noa-miyako`: leitura da API interna do QQ Docs (protobuf, sem login), com 684 posições de meta por classe × piso.
  - Curadoria por regras (`pipeline/curate/`, `data/curation/config.yaml`): nota, confiança e categorias (Meta, Off-meta, Purista, Meme) por tune, e sugestões por evento da playlist.
  - Changelog de dados entre sincronizações (`changelog/<AAAA-MM>.json`).
  - Páginas em PT-BR e EN: playlist por temporada, página de cada carro, lista de carros com filtros, tunadores, busca de tunes (island Preact) e meta por classe × piso; o início mostra a playlist da semana e as mudanças recentes.
  - Testes: interpretador de restrições, temporadas, curadoria e adaptadores novos (89 no total).
- 2026-11-08: **Fase 0 (fundação).**
  - Pipeline de dados em TypeScript (`pnpm sync`): fetchers `google-csv`, `google-xlsx` e `forza-net`, mais adaptadores para forza-cars (roster oficial, lista mestre), gbr-ozzy, kleis, k1z-gray, letzelu-shirakawa e whd-url.
  - Normalização (classe, piso, tração, pneus, tags de build, share code) e identificação de carros em cascata: alias → exato → marca+modelo → subconjunto → fuzzy.
  - Saídas separadas: `data/` (público, só fontes autorizadas) e `.cache/preview/` (todas), além de snapshots de "último dado bom" e freio contra queda de linhas.
  - Testes (Vitest) sobre amostras reais das fontes; `pnpm validate`; workflows `ci.yml` e `sync.yml` (de hora em hora, `--public-only`).
  - Site base Astro em PT-BR (raiz) e EN (`/en/`): início com números de cobertura e página de status das fontes.
- 2026-11-08: documentação inicial: produto, arquitetura, 12 ADRs, fontes de dados, modelo de dados, curadoria, runbook, glossário, guia de contribuição e instruções para agentes de IA.
