# 0025. Criar o app Forza Paddock para Windows, com overlays sobre o jogo

- **Status:** Aceita (decisão do dono, 2026-11-26)
- **Data:** 2026-11-26
- **Substitui em parte:** o [ADR-0021](0021-pistas-pela-telemetria.md), onde ele veta os arquivos do jogo, só para a leitura do save no PC do próprio jogador (item 4).

## Contexto

O dono quer levar o Forza Paddock para dentro do jogo (2026-11-26). As sugestões de tune, as dicas de pilotagem e as ferramentas de telemetria aparecem em caixas por cima da tela do jogo, e o jogador não precisa abrir o site. É uma funcionalidade nova do projeto: o site continua sendo o centro.

O [FH Companion](https://github.com/Holdi601/FH-Companion), um app de código aberto (licença MIT), mostra que isso funciona no PC. Ele desenha por cima do jogo, sabe o carro pela telemetria oficial (Data Out) e lê a tela com o reconhecimento de texto (OCR) do Windows. Ele também mostra quais tunes estão no save do jogo e qual deles está em cada carro.

O FH Companion também mediu os limites:
- **Tela cheia exclusiva:** com o jogo nesse modo, nenhuma janela aparece por cima. O jogo precisa estar em "janela sem bordas".
- **Uma porta, um programa:** só um programa pode escutar a porta do Data Out. Para outro programa receber os dados, o primeiro precisa repassá-los.
- **Letras sozinhas:** o OCR do Windows não lê um caractere isolado, como o "A" do selo de classe.

O Data Out diz o número interno do carro, a classe, o PI e a tração, mas não diz o nome do carro.

**Regras da Microsoft** (lidas em 2026-11-26):
- **Contrato de Serviços:** proíbe "decrypt, hack, emulate, exploit, or reverse engineer any software or other aspect of the Services" e contornar proteções técnicas (seção 8.b).
- **Xbox:** a Microsoft pode procurar no aparelho programas "that enables cheating or tampering" (seção 14.a).
- **Forza:** segundo relatos de jogadores, a política de punições cita modificar arquivos do jogo e rodar programas de trapaça.

Nenhum desses textos fala de ler o save sem alterá-lo, de OCR ou do Data Out. Os arquivos de instalação do jogo vêm cifrados, e decifrá-los é proibido.

O projeto já tem um programa para Windows, o Forza Paddock Recorder (`tools/recorder/`). Ele escuta o Data Out e marca pontos no mapa com uma tecla.

## Decisão

1. **Um módulo novo do projeto.** O app leva os dados do site e ferramentas de telemetria para a tela do jogo. Por enquanto é só para Windows. Para quem joga no console, uma segunda tela (o PC ou o celular recebendo o Data Out do console) fica para depois.
2. **Caixas montadas pelo jogador, guardadas em presets.**
   - **Presets:** o jogador escolhe quais caixas quer, onde ficam e o tamanho de cada uma, e guarda isso num preset. Há a opção de abrir o app com o Windows e carregar o preset sozinho.
   - **Funciona sozinho** (dono, 2026-11-26): depois que o jogador aperta "Carregar preset", o app mostra e esconde cada caixa conforme a situação do jogo, sem outro comando.
   - **Caixas de telemetria:**
     - delta da volta;
     - gráfico de pedais e volante (input trace, como nos simuladores);
     - pneus;
     - aviso de escorregamento (slip);
     - outras depois.
   - **Caixas de contexto:** aparecem enquanto forem úteis, conforme a tela em que o jogador está:
     - **escolha do carro:** o tune aplicado e as notas que o próprio jogador escreveu sobre ele;
     - **escolha do tune:** tunes e tunadores recomendados para aquele carro;
     - **carregamento da corrida:** dicas de pilotagem daquela corrida.
   - **Coach por voz (ideia a polir):** uma voz lê as dicas quando o carro se aproxima de cada curva, e uma tecla liga e desliga a narração.

   Os detalhes de cada caixa serão definidos mais tarde, com o dono.
3. **Duas versões do app, as duas com gravador** (o Recorder de hoje entra no app).
   - **Pública:** o jogador grava voltas de referência e escreve notas de pista e de tune. Tudo fica só no PC dele, como referência pessoal.
   - **Colaboradores:** a mesma coisa, mais um botão para mandar uma volta escolhida ou uma nota para o dono, pelo site.
     - **O que é enviado:** a volta perfeita que pode virar traçado ideal e as notas de dicas que alimentam os guias.
     - **Regras:** é a etapa 5 do [ADR-0021](0021-pistas-pela-telemetria.md) (programa para convidados, ponto de recebimento no site, revisão do dono), agora com as notas de pista.
4. **O que o app lê, sempre no PC do jogador:**
   - **o Data Out:** carro, classe, PI, tração, posição, velocidade, pedais, volante, pneus e escorregamento;
   - **a tela do jogo,** com o OCR do Windows e só em regiões fixas: o nome do evento, o nome do carro e o tune. As imagens não são guardadas nem enviadas;
   - **o save do jogo, só para leitura.** O dono decidiu (2026-11-26): o que as regras não proíbem, o app pode fazer, e elas não falam de ler o save.
     - **O que se lê:** os tunes baixados, com nome e tunador, e qual tune está em cada carro.
     - **Os limites:** o app só lê o que está legível. Não decifra arquivos e não contorna proteções, porque as regras proíbem as duas coisas. Nunca escreve no save, porque isso pode estragá-lo. Se uma atualização do jogo mudar o formato, o app recebe uma versão nova.
     - **Onde fica:** a versão Steam guarda o save na mesma pasta que o FH Companion lê na versão do app Xbox (`C:\XboxGames\GameSave`). O jogo diz o caminho em `%LOCALAPPDATA%\ForzaHorizon6`. Visto no PC do dono em 2026-11-26;
   - **os dados públicos do site:** um arquivo gerado no build (por exemplo `/app/data.json`), baixado quando o app abre. O site continua estático ([ADR-0002](0002-site-estatico-sem-banco.md)).

   O app **nunca:**
   - lê a memória do jogo ou os arquivos de instalação;
   - acessa os servidores do jogo;
   - injeta nada no jogo. O overlay é uma janela própria, transparente, por cima dele.
5. **Uma tabela própria de carros** (`data/manual/car-ordinals.yaml`). Ela liga o número do Data Out ao nosso carro e se preenche sozinha. A pasta de cada tune no save diz o número do carro. O nome do tune e o tunador batem com o nosso catálogo, que diz qual é o carro. O nome do carro na tela, lido pelo OCR, cobre os carros sem tune do catálogo.
   - Cada app aprende a tabela sozinho. A versão dos colaboradores manda o que aprendeu, e a tabela pública passa pela revisão do dono.
6. **A versão pública não envia nada na primeira versão.** O envio de voltas, para um ranking de tunes por tempo, terá um ADR próprio, por três motivos:
   - muda o item 5 do [ADR-0016](0016-fontes-publicas-com-opcao-de-saida.md) ("ligar um tempo de volta a uma tune específica não é objetivo do projeto");
   - precisa do ponto de recebimento;
   - precisa do aceite do jogador no primeiro uso.
7. **Convive com outros programas.** O app repassa o Data Out para outra porta, para o SimHub e outros programas continuarem funcionando.
8. **Distribuição:**
   - **Download:** numa página do app no site. O arquivo fica nas Releases do GitHub, de graça.
   - **Sem assinatura digital** (dono, 2026-11-26): na primeira vez, o Windows mostra o aviso "O Windows protegeu o computador". A assinatura custa dinheiro e pode vir depois.
   - **Versão nova:** o app avisa quando sair uma.
9. **Código:**
   - **Linguagem:** C#, como o Recorder e o FH Companion.
   - **Sem instalação para o jogador:** o app roda no .NET Framework 4.8, que já vem em todo Windows 10 e 11, e por isso é um .exe pequeno.
   - **Build:** o .NET SDK atual compila o app no GitHub Actions e no PC de quem programa.
   - **Peças do FH Companion:** vêm com o aviso de copyright da licença MIT, em `THIRD_PARTY_NOTICES`.
   - **Testes sem rede:** o OCR é testado com capturas de tela salvas, e a telemetria com gravações salvas.

## Etapas

1. **Protótipo, testado pelo dono no PC dele:**
   - as caixas por cima do jogo, que o jogador posiciona, guarda num preset e carrega;
   - as caixas de delta da volta, gráfico de pedais e volante, pneus e escorregamento, além do carro atual (número, classe e PI);
   - o repasse do Data Out para outra porta.
2. **Save e tabela de carros:** o tune aplicado e as notas do jogador.
3. **Reconhecimento das telas** (carro, tune, carregamento) e as caixas de contexto com os dados do site, com o jogo em inglês e em português.
4. **Dicas de pilotagem** na tela de carregamento; coach por voz em teste.
5. **Versão dos colaboradores,** com envio.
6. **Envio de voltas e ranking de tunes,** com ADR próprio.

## Alternativas consideradas

- **Adaptar o FH Companion inteiro:** são cerca de 634 arquivos, com um servidor em Python e comentários em alemão. As notas de carros dele vêm de raspagem dos rankings Rivals, e a tabela de carros vem dos arquivos de instalação e da memória do jogo. Isso fica de fora deste projeto. Copiar só as peças úteis dá menos trabalho.
- **Painéis só quando o jogador aperta uma tecla, como no FH Companion:** o dono prefere caixas que aparecem sozinhas quando são úteis, montadas em presets.
- **Dicas na pista, curva a curva, em texto:** o dono prefere as dicas na tela de carregamento, com o coach por voz como opção.
- **Só OCR, sem ler o save:** cobre menos, porque o tune aplicado só aparece numa tela. O save diz o tune de todos os carros a qualquer momento.
- **Overlay injetado no jogo, como o do Steam ou do Discord:** funcionaria em tela cheia exclusiva, mas mexe no processo do jogo, pode ser visto como trapaça e quebra com atualizações.
- **App em tecnologia web (Electron ou Tauri):** aproveitaria o visual do site, mas é um download bem maior, e as peças do FH Companion estão em C#.

## Consequências

- **Positivas:**
  - os dados do site chegam ao jogador sem ele sair do jogo;
  - o jogador ganha um motivo próprio para instalar o app, e o mesmo app pode enviar voltas mais tarde;
  - a tabela de carros se monta sozinha, sem tirar nada dos arquivos de instalação do jogo.
- **Negativas:**
  - só serve a quem joga no PC, com o jogo em janela sem bordas;
  - mais um programa para manter. O OCR quebra quando o jogo muda uma tela, e a leitura do save quebra quando o jogo muda o formato. Para isso servem as capturas e os arquivos salvos nos testes, e um aviso no próprio app quando a leitura falha;
  - **o save não tem regra escrita:** as regras não falam dele. Se a Microsoft ou a Playground disserem que não pode, a leitura do save sai do app, e o OCR da tela de tunes fica no lugar;
  - **nomes no idioma do jogo:** os nomes de evento e de carro aparecem na tela no idioma em que a pessoa joga. Por isso, as telas precisam ser capturadas em inglês e em português;
  - **avisos de segurança:** sem assinatura, o Windows mostra o aviso na primeira vez, e um antivírus pode desconfiar de um programa que lê a tela e escuta teclas. O código aberto e os arquivos gerados pelo GitHub Actions ajudam a mostrar o que o app faz;
  - **nada do jogo dentro do app:** nem logos, nem imagens, nem textos do jogo. As fotos dos carros seguem o [ADR-0013](0013-miniaturas-dos-carros.md), como no site.

## Atualizações

- **2026-11-26, análise 3D das voltas** (pedido do dono, com uma imagem de referência de telemetria de simulador): um gráfico em 3D da pista com uma "cortina" ao longo da borda. A altura e a cor da cortina mostram um canal da volta: pedais, equilíbrio, giro, guinada, pneus dianteiros, pneus traseiros e velocidade. A volta A é preenchida e contornada em azul; a volta B, para comparar, é contornada em laranja.
  - **Gravador da versão pública (item 3):** o app guarda toda volta ou corrida terminada, com todos os canais a cada cerca de 2 m, só no PC do jogador. Ficavam só as 200 mais recentes; desde 2026-11-30, ficam todas, até o jogador apagar (veja abaixo).
  - **Uma página para o app e o site:** o gráfico é uma página em TypeScript com three.js (`src/telemetry3d/`), que o site já usa. O app mostra essa página numa janela própria com o WebView2, o navegador embutido do Windows. O site pode usar a mesma página depois.
  - **WebView2:** já vem no Windows 11 e chega ao Windows 10 com o Edge. Se faltar, o app oferece a página para instalar. As DLLs dele e o script da página vão dentro do `.exe`, que passa a ter cerca de 2 MB e continua sendo um arquivo só.
  - **Nada sai do PC:** a página recebe as voltas do próprio app por mensagens e não carrega nada da internet.
- **2026-11-27, primeiros testes no jogo:**
  - **Corrida ou mundo aberto:** o app segue o relógio da volta (`CurrentLap`), porque o FH6 manda "corrida ligada" também no mundo aberto. A "distância percorrida" do jogo não está em metros, então serve só para marcar o ponto da volta.
  - **Leitura da tela, começo da etapa 3:** com os prints do dono (jogo em inglês), o app reconhece a lista de carros e a tela de tunes e mostra a caixa "Tunes do Forza Paddock". Os dados vêm do `/data/browse.json`, o arquivo que o buscador de tunes do site já publica, em vez de um `/app/data.json` novo: é o mesmo conteúdo público. O OCR roda só nos menus, com o jogo na frente, uma vez por segundo.
  - **Save e notas, começo da etapa 2:** o app lê do save só os cabeçalhos dos tunes baixados (nome e criador, por número de carro). Qual tune está em cada carro fica no perfil do jogador, que é cifrado, e o app não decifra. A caixa mostra o tune que o jogo gravou por último para o carro, marcado como "provável". A tabela de números dos carros se preenche sozinha no PC do jogador (item 5): pelos tunes do save que o site conhece e pela barra de cima da tela junto com o Data Out. As notas do jogador, por carro e por tune, ficam só no PC.
  - **Gravar diagnóstico:** uma opção, desligada ao abrir o app, grava os pacotes do Data Out como chegam numa pasta do PC. Serve para conferir com dados reais o que o jogo manda numa pausa, num rewind ou no mundo aberto. O arquivo não sai do PC, a não ser que o próprio jogador o envie.
- **2026-11-27, janela com cara de produto** (pedido do dono, com o Wisp como inspiração): a janela principal passa a ter páginas (Início, Overlays, Voltas, Notas, Conexão e Ajustes), trocadas por uma barra flutuante embaixo, com o visual do site: cores, destaque verde-limão, cantos retos de 2 px e sombra dura. Os cantos retos foram escolha do dono, no lugar dos redondos do Wisp, e valem também para as caixas sobre o jogo. A organização do Wisp é sugestão do agente, a confirmar com o dono. Nada muda no que o app lê ou grava.
- **2026-11-28, velocímetro configurável** (pedido do dono, "no estilo do FH Companion"): uma caixa nova, desenhada a partir de um "design" com todas as opções (formato, preenchimento, ponteiro, cores, brilho, moldura, letra e o que mostra), com 13 estilos prontos e os designs do jogador em `speedometers/`. As luzes TC, ABS e STAB saem do escorregamento das rodas no Data Out, com os limites medidos pelo FH Companion. A caixa tem um relógio próprio de até 60 quadros por segundo e só redesenha quando a imagem muda. Continua sendo uma janela do próprio app sobre o jogo: nada é injetado no jogo.
- **2026-11-28, barra de delta** (pedido do dono, que escolheu o desenho "A" entre três mockups): a caixa de delta virou uma barra sem caixa, com uma régua que acende do zero até o delta. Embaixo, a melhor volta da sessão; em cima, uma referência à escolha (seu melhor com este carro, com qualquer carro ou a volta anterior); e a volta estimada. A melhor da sessão e a volta anterior ficam só na memória; as outras são as referências que o app já guardava no PC. O visual inteiro é escolha do jogador, na página Delta. Nada muda no que o app lê ou grava, além de uma opção a mais nas configurações.
- **2026-11-28, troca de marcha pela curva do motor** (pedido do dono): o velocímetro aprende, só pelo Data Out, a potência e o torque de cada carro e tune com o acelerador no fundo, e a relação de cada marcha pelo giro das rodas. A seta de subir, a nova seta de reduzir e as luzes de troca seguem a faixa ideal calculada dessa curva, e não mais uma porcentagem fixa do giro. O app grava um arquivo novo no PC, `engines.json`; nada vem dos arquivos do jogo.
- **2026-11-28, as caixas no OBS** (pedido do dono, "como o SimHub faz"): ligado nos Overlays, o app abre um servidor web local (porta 8930) que manda a imagem de cada caixa, em PNG com transparência, para uma fonte "Navegador" do OBS. Há um link por caixa e um com o preset inteiro. Por padrão, o servidor só responde a este PC; abrir para a rede local (um segundo PC de transmissão) é uma opção desligada, e o Windows pergunta sobre o firewall. Só saem imagens das caixas: nada da telemetria, do save ou da tela do jogo.
  - **Mesmo dia, fluidez:** o dono viu as caixas a poucos quadros por segundo nas gravações. O PNG passou a ser feito fora da linha da tela, com um codificador próprio, e cada página recebe todas as caixas por uma conexão só. O app também pede ao Windows para não reduzir a velocidade dele em segundo plano (a opção de "power throttling" do próprio processo). Nada muda no que sai do PC.
- **2026-11-28, novidades no Início e caixa do carro:**
  - **Novidades:** o Início mostra o resumo das listas de referência da página inicial do site. Ele vem de um arquivo novo do site, `/data/news.json`, gerado com o site pela mesma função da página (`src/lib/news.ts`). É conteúdo público, já sem fontes pendentes e sem tunadores que pediram para sair; o app só o baixa, como o `browse.json`.
  - **Caixa "Carro atual":** passa a mostrar o nome do carro e o tune provável, com o que o app já tinha: a tabela de números dos carros (item 5) e os cabeçalhos dos tunes do save (item 4, só leitura).
- **2026-11-28, análise 3D** (pedidos do dono): os dois carros andando na pista no tempo de cada volta, linha do tempo com "tocar", vários canais de uma vez, gráficos 2D embaixo e as duas voltas lado a lado com a mesma câmera. Tudo continua na página de `src/telemetry3d/`, só com as voltas do PC.
- **2026-11-29, peso no jogo** (o dono perdia 15 a 20 fps com o app ligado, com o OBS aberto e a página `/layout` nele): as caixas são desenhadas direto na imagem da própria janela e só vão à tela quando mudam. As que mudam pouco são desenhadas menos vezes. A barra de delta e o radar guardam o que não se mexe. Para o OBS, a página só pede a velocidade total enquanto o OBS grava ou transmite (ela pergunta ao próprio OBS); fora disso, 2 imagens por segundo. Nada muda no que sai do PC. Fica registrado um limite deste desenho, sem injetar nada no jogo: uma janela por cima de um jogo em tela cheia sem borda pode fazer o Windows compor a imagem do jogo, e isso tem um custo que só o fps no jogo mostra.
- **2026-11-29, a lista "pra fazer depois"** (pedidos do dono de 2026-11-28 e 2026-11-29): modelos para a barra de delta e para a caixa de pedais, pneus e escorregamento redesenhados, o aviso de escorregamento só quando vale (custo em velocidade, intensidade ou duração), e a inclinação da pista nas dicas de troca de marcha. O **radar do fantasma** é uma caixa nova: a referência do delta vista de cima, com a posição dela no mesmo tempo de volta, tirada das voltas que o app já guarda. O fantasma 3D desenhado dentro do jogo foi descartado pelo dono: com a câmera de perseguição ele não fica no lugar, e o app não sabe onde a câmera está. Nada muda no que o app lê ou grava, além de opções novas nas configurações.
- **2026-11-30, beta no site** (pedido do dono): a versão 0.1.0-beta.1 vai ao ar.
  - **Página do app:** `/app/` (e `/en/app/`), ligada pelo Paddock Lab. Tem o download, o que o app faz, a configuração do jogo e o que o app lê e nunca faz.
  - **Distribuição (item 8):** o `.exe` vai como anexo de uma release do GitHub. A release sai sozinha quando uma marca `app-v<versão>` é enviada: o `app.yml` monta as duas versões e publica as duas na release. Os botões do site usam o endereço "latest" do GitHub, que sempre aponta para a release mais nova.
  - **Página dos colaboradores:** fica num endereço próprio (`COLLAB_PAGE_PATH` em `src/lib/site.ts`), fora do menu, do mapa do site, do `llms.txt` e dos buscadores, e o dono a manda a cada convidado. O endereço não é segredo de verdade, porque o repositório é público e o `.exe` Colaborador também está na release. O que protege o envio é o código de convite de cada pessoa.
  - **Novidades na página inicial do app:** o `/data/news.json` passa a ser publicado com o site.
  - **Ainda não:** o aviso de versão nova dentro do app (item 8).
- **2026-11-30, versão Colaborador e idioma** (pedido do dono, para mandar o app a pessoas de outros países):
  - **Idioma:** em Ajustes, o jogador escolhe Automático (o idioma do Windows, como antes), Português ou English. O app reinicia para trocar e volta com as caixas como estavam.
  - **Versão Colaborador (item 3, etapa 5):** é um `.exe` à parte (`ForzaPaddockColaborador.exe`, feito com `-p:Edition=Collaborator`). A versão pública nem compila o código de envio (`Collab/`), então continua sem enviar nada.
  - **Como a Colaborador envia:**
    - a pessoa cola o código de convite que recebeu do dono, na página Voltas;
    - em cada volta da lista aparece "Enviar" (e, desde o mesmo dia, também na análise 3D);
    - antes de enviar, ela diz se é a sua volta ou um benchmark (em cima da linha do jogo) e pode escrever uma observação;
    - a volta vai para o site ([ADR-0021](0021-pistas-pela-telemetria.md), etapa 5) e fica marcada como enviada.
  - **O que não vai:** nada da tela, do save ou do PC, e nada é enviado sozinho.
  - **Ainda não entram na Colaborador:** as notas de pista e a tabela de carros aprendida (item 5).
- **2026-11-30, todas as voltas gravadas** (pedido do dono, depois de gravar uma volta de benchmark em cada circuito): o app guardava só as 200 voltas mais recentes e apagava as outras sem avisar, e a página Voltas só mostrava 15.
  - **Só o jogador apaga:** o limite de 200 saiu. Cada volta ocupa cerca de 180 KB, então mil voltas dão uns 180 MB.
  - **Página Voltas:** mostra todas, por pista, com filtros, favoritas e a melhor de cada carro. "Limpar voltas" apaga as que não forem favoritas nem a melhor de cada carro em cada pista (o jogador escolhe o que fica), mostra antes quantas vão e pede confirmação.
  - **Análise 3D:** ganhou os mesmos botões: favorita, apagar e, só na Colaborador, enviar. A página só pede: quem pergunta, apaga e envia é o app. A versão pública continua sem código de envio.
- **2026-12-01, caixas de tunes e de notas piscando** (visto pelo dono na escolha de carros e de tunes):
  - **Causa:** o app pintava de preto as próprias caixas antes de ler a tela. Com uma caixa em cima do nome do carro ou do tune, como no preset "Padrão", ele não lia mais nada e escondia a caixa. Aí lia a tela de novo, e a caixa voltava. Reproduzido com os prints do dono.
  - **O jogo é lido por trás das caixas:** só no instante da cópia, o app pede ao Windows para deixar as próprias janelas fora da captura (`WDA_EXCLUDEFROMCAPTURE`, do Windows 10 2004 em diante) e depois desfaz. As caixas continuam aparecendo nos prints. Uma gravação da tela inteira pode perdê-las por alguns quadros nos menus, e a fonte "Navegador" do OBS não muda. Só as janelas do app são alteradas, nada do jogo.
  - **Menos leituras:** o OCR roda quando algo muda fora das caixas e, no máximo, a cada 3 segundos com a tela parada. Antes, rodava a cada segundo.
  - **Uma leitura ruim não esconde mais a caixa:** depois dela, o app lê de novo logo em seguida e só esconde na segunda falha seguida. Ao dirigir ou trocar de janela, as caixas somem na hora, como antes.
  - **Onde o Windows não permite:** as caixas continuam pintadas de preto, e o que foi lido antes de elas aparecerem vale enquanto o resto da tela não mudar.
  - **Descartado:** deixar as caixas sempre fora das capturas (elas sumiriam dos prints e das gravações da tela) e copiar a janela do jogo em vez da tela (mexeria com a janela dele).
- **2026-12-03, aviso de versão nova e 0.1.1-beta.2** (pedido do dono, ao pedir a beta 2: *"Seria bom avisar né?"*; item 8):
  - **Como o app sabe:** o site publica `/data/app.json`, com a versão de `app/Directory.Build.props`, a mesma da página de download. O app o baixa ao abrir e a cada 6 horas; sai só o pedido, como no `/data/news.json`.
  - **Como avisa:** um cartão no alto do Início, com "Baixar a versão nova", e a versão nova no rodapé. Na versão pública, o botão abre a página de download; na Colaborador, baixa o `ForzaPaddockColaborador.exe` da release mais nova, para não pôr o endereço da página dos colaboradores dentro do app.
  - **Não atualiza sozinho** (sugestão minha): trocar o próprio `.exe` costuma ser barrado pelo antivírus e pelo Windows, e o jogador perde o controle de quando atualizar.
  - **Limite:** vale da 0.1.1-beta.2 em diante. Quem está na 0.1.0-beta.1 precisa ser avisado por fora.
  - **Limpeza na mesma versão:** saíram os restos de teste da página Controle ([ADR-0026](0026-gatilhos-e-vibracao-do-dualsense.md)) e quatro modos de teste por linha de comando; o "Gravar diagnóstico" foi para Ajustes → Suporte.
- **2026-12-03, a janela do app arrumada de novo** (pedido do dono, sobre o mockup v2: *"pode mandar ver e codar"*):
  - **Menu:** ícones à esquerda (Início, Overlays, LABS, Notas, Conexão, Controle, Ajustes) e, embaixo, uma aba para cada parte da seção. O botão do alto virou "Ligar overlays".
  - **Uma aba por overlay** (Layout, Delta, Radar, Pedais, Pneus, Derrapagem, Carro, Tunes, Notas, Velocímetro): o exemplo no meio, mexendo, e as opções ao lado. O Layout continua sendo o lugar de arrastar as caixas.
  - **Cor de destaque e "i":** em Ajustes › Aparência, a cor do app, com sugestões. Um "i" ao lado das opções abre uma explicação ao passar o mouse. As caixas sobre o jogo não seguem a cor de destaque (têm as cores delas).
  - **Análise 3D dentro da janela** (LABS › Análise 3D; antes abria outra janela). Ela ganhou:
    - a escolha das voltas numa caixa que aparece por cima e some depois de escolher;
    - nomes sem letras maiúsculas forçadas;
    - a linha entre o 3D e a telemetria 2D, que se arrasta para mudar o tamanho de cada um;
    - a telemetria 2D, que toca junto com o 3D, como o overlay: só os últimos 5, 10 ou 20 segundos, com 30 leituras do Data Out em quatro grupos (piloto, motor, chassi, pneus e suspensão), A em linha cheia e B tracejada;
    - o canal **Deslize** no 3D, com um limite que o jogador escolhe (0,5 a 2,0 do limite de aderência), para não mostrar os escorregões pequenos que o Forza tem o tempo todo. Desde 2026-12-04, equilíbrio e pneus também têm limite, e as batidas aparecem no mapa e na linha do tempo. A batida sai da velocidade (e das acelerações, nas voltas novas), porque o Data Out não tem um campo de colisão.

    As escolhas ficam nos ajustes do app.
  - **Arquivo de volta, versão 2:** passa de 18 para 36 colunas (embreagem, freio de mão, potência, torque, turbo, combustível, acelerações, arfagem, rolagem, temperatura e suspensão de cada pneu, ângulos de deriva). Uma volta fica cerca de 2 vezes maior. As voltas antigas abrem, e as leituras novas aparecem como "não gravado". O envio dos colaboradores cabe nos limites (40 colunas, 4 MB).
  - **Nome do circuito pelo formato** ([ADR-0021](0021-pistas-pela-telemetria.md)), na lista de voltas e na análise. O que não bate com nenhuma rota leva a marca "custom" (EventLab), e o jogador pode dar nome a qualquer pista.
  - **Controle ([ADR-0026](0026-gatilhos-e-vibracao-do-dualsense.md)):** "Testar ao mudar" e um "i" em cada controle.
  - **Velocímetro:**
    - os arcos ficam sem caixa por padrão, mas a caixa continua nas opções;
    - os modelos de barra se chamam "Barra horizontal" e "Barra vertical";
    - os modelos aparecem em miniaturas numa caixa de cantos arredondados, por cima do exemplo, à esquerda;
    - todos os modelos e cores que já existiam ficam.
  - **Ainda não:**
    - o modelo "Legacy", igual ao do jogo (falta o dono mandar prints);
    - densidade e animações da janela;
    - o vidro fosco, que só existe na análise 3D;
    - o fundo e o tamanho do texto, que só mudam depois de reiniciar o app.
- **2026-12-04, voltas de outros jogadores** (pedido do dono: *"exportar um 'fantasma' que essencialmente é a telemetria da sua volta pra outro jogador poder carregar lá no app dele e depois usar como referência de delta"*; *"nem que seja só pra comparar pela barra de delta já é bem bom"*):
  - **Exportar:** cada volta do jogador tem um botão de exportar, na página Voltas e na análise 3D. Sai um arquivo `.fplap` com a volta como o app grava e, se o jogador quiser, um nome que ele escreve (até 40 letras). Nada mais sobre ele vai no arquivo.
  - **Importar:** em LABS › Voltas e no alto da escolha da volta A. O app trata o arquivo como dado de fora: até 40 MB, só os campos conhecidos, números de verdade, linhas do tamanho das colunas, distância e tempo que nunca voltam, e o nome sem caracteres de controle.
  - **Separadas das voltas do jogador:** ficam em `imported/`, com o nome de quem dirigiu. Nunca contam como o melhor dele, não são enviadas ao site como dele, e "Limpar voltas" não mexe nelas.
  - **Onde aparecem:** na lista própria da página Voltas, na análise 3D e numa referência nova da barra de delta e do radar, "Volta importada". A barra usa primeiro uma volta importada da mesma classe e, se não houver, a mais rápida de qualquer classe; em cima ela diz "VOLTA DE" e o nome.
  - **O app não envia nada:** o jogador passa o arquivo como quiser. Não há servidor de voltas. É o "fantasma" que sobrou da ideia de 2026-11-29: a volta de outra pessoa como referência do delta, sem desenho dentro do jogo.
- **2026-11-28, caixa de fundo e gravação de voltas** (pedidos do dono): as caixas ganharam opções de fundo (caixa, sombra ou nada, com opacidade e borda). As voltas da análise 3D passaram a ser guardadas só enquanto o jogador grava (botão ou atalho global do Windows), e podem ser apagadas no app.
- **2026-12-05, página de apresentação e aba própria** (pedido do dono: *"monta também uma página de apresentação do app [...] explicando direitinho cada funcionalidade e o problema que ela visa solucionar"*; sobre o lugar no menu, *"pode decidir por mim"*): a página `/app/` vira uma apresentação com capítulos, o problema de cada funcionalidade e imagens tiradas do próprio app. Ela ganha a aba "App" no menu, entre Guias e Lab; o Lab continua com o cartão que leva a ela. A aba própria foi escolha do agente, porque o app já tem página, versão e público próprios. Nada muda no que o app lê ou grava.
