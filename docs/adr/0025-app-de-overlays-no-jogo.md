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
  - **Gravador da versão pública (item 3):** o app guarda toda volta ou corrida terminada, com todos os canais a cada cerca de 2 m, só no PC do jogador. Ficam as 200 mais recentes.
  - **Uma página para o app e o site:** o gráfico é uma página em TypeScript com three.js (`src/telemetry3d/`), que o site já usa. O app mostra essa página numa janela própria com o WebView2, o navegador embutido do Windows. O site pode usar a mesma página depois.
  - **WebView2:** já vem no Windows 11 e chega ao Windows 10 com o Edge. Se faltar, o app oferece a página para instalar. As DLLs dele e o script da página vão dentro do `.exe`, que passa a ter cerca de 2 MB e continua sendo um arquivo só.
  - **Nada sai do PC:** a página recebe as voltas do próprio app por mensagens e não carrega nada da internet.
