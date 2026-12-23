# 0038. Vibração completa do controle no tablet durante o streaming, por um app Android pequeno

- **Status:** Aceita. O dono escolheu o escopo (a) em 2026-12-14: *"De acordo a respeito do app de vibração pro tablet."* O que está marcado como sugestão continua sugestão.
- **Mudou em 2026-12-23:** o interruptor geral da vibração e o Testar de cada efeito passaram a valer também para o tablet ([ADR-0043](0043-uma-pagina-de-vibracao.md)).
- **Data:** 2026-12-14
- **Relacionada a:**
  - [ADR-0025](0025-app-de-overlays-no-jogo.md): o app. O item 1 diz "só para Windows" e deixa o console para depois.
  - [ADR-0028](0028-vibracao-do-controle-xbox.md) e [ADR-0034](0034-vibracao-xbox-pelo-relatorio-do-controle.md): a vibração Xbox, o relatório de 9 bytes e as regras.
  - [ADR-0035](0035-ajustes-da-vibracao-xbox-pedidos-pelo-dono.md): os efeitos e os ajustes pedidos pelo dono.
  - [ADR-0026](0026-gatilhos-e-vibracao-do-dualsense.md): o DualSense.
  - [ADR-0032](0032-licenca-polyform-noncommercial.md): a licença.

## Contexto

O dono joga o FH6 no PC e o transmite para um Galaxy Tab S9 Ultra com Sunshine e Moonlight. O controle é um Xbox Elite Series 2, pareado por Bluetooth no tablet. Pelo Moonlight, ele só sente os motores do corpo:

- o Sunshine dele cria um controle de Xbox 360 virtual, que tem dois motores;
- o Android mostra dois vibradores por controle Bluetooth.

Em 2026-12-13 ele descartou a rota de parear o controle no adaptador do PC ("Não dá pra ser pelo A") e perguntou se dava para criar um driver próprio. O estudo do agente concluiu que não é preciso driver. Um app pequeno no tablet pode escrever no controle o mesmo relatório de vibração de 9 bytes que o app do PC já usa ([ADR-0034](0034-vibracao-xbox-pelo-relatorio-do-controle.md)): `03 0F LT RT LG RG duração 00 00`, com os quatro motores, inclusive os dos gatilhos. Para isso ele usa uma função escondida do Bluetooth do Android (`BluetoothHidHost.setReport`), liberada pela biblioteca HiddenApiBypass (Apache-2.0).

**O teste no tablet dele, em 2026-12-14** (app de teste 0.2, fora do repositório, em `C:\Projetos\fh-pad-probe`):

- Aparelho: SM-X910, Android 16, compilação BP4A.251205.006. O controle aparece como `045E:0B22`, por Bluetooth LE, com 2 motores para o Android.
- A função escondida é bloqueada sem a liberação e abre com ela.
- Todos os 99 envios foram aceitos, em 1 a 5 ms cada, e o Bluetooth do tablet respondeu "ok" a cada um.
- Com reenvio a cada 150 ms: 21 de 21. A cada 10 ms: 301 de 301, sem congestionamento.
- O dono sentiu os toques como esperado: os 4 motores, só os gatilhos, só o corpo e cada gatilho sozinho.
- Nos testes de convivência, um relatório que só fala do corpo, igual ao que o Android manda quando um jogo vibra pelo Moonlight, parou o corpo e deixou os gatilhos vibrando até o fim. Palavras dele: *"o corpo começa ativo e depois fica só os gatilhos mesmo"*. Os gatilhos são independentes do corpo.

**O pedido do dono, no mesmo dia:**

> *"Pode mandar ver no app pro android. Dúvida, será que já n vale a pena e dar logo o passo de fazer o app como um todo funcionar no android pra quem é jogador de console? Aproveitar que vai codar um app pra já fazer tudo?"*

**O que o agente apurou para responder.** O estudo foi feito em 2026-12-14, com pesquisa na web, leitura do código e uma revisão crítica:

- **Quanto do código serve no Android.**
  - O `ForzaPaddock.Core` (76 arquivos, cerca de 18.900 linhas, 596 testes) não usa nada do Windows e já compila para `net10.0`. Um app .NET para Android poderia usá-lo sem mudança.
  - A parte de desenho tem cerca de 13.000 linhas em GDI+, que não existe no Android. Teria que ser redesenhada (com SkiaSharp, por exemplo), com fontes trocadas: Segoe, Bahnschrift e Consolas não podem ir num app Android.
  - A tela de configurações (WinForms) teria que ser refeita para toque.
- **No console, o controle fica pareado no console.** Nenhum app de celular faz vibrar um controle ligado ao Xbox ou ao PS5. Também não dá para desenhar por cima da imagem da TV, nem ler a tela ou o save.
  - Para quem joga no console, o app seria uma segunda tela: velocímetros, delta, fantasma, voltas, recordes e os avisos de treino em áudio.
  - Vibração no tablet só existe quando o controle está pareado nele, como no streaming do dono.
- **O Data Out no console.**
  - O FH6 manda o mesmo pacote de 324 bytes no Xbox, segundo apps e guias de terceiros de agosto a novembro de 2026. Não há página oficial por plataforma, então a confiança é média-alta.
  - No console são 30 ou 60 pacotes por segundo, contra cerca de 100 a 140 no PC.
  - O FH6 de PS5 sai em 2027-01-26. Nada diz ainda se ele terá Data Out. O FH5 de PS5 provavelmente teve.
  - Fontes: [Forza, documentação do Data Out](https://support.forza.net/hc/en-us/articles/51744149102611-Forza-Horizon-6-Data-Out-Documentation), [Game Informer, 2026-10-08](https://gameinformer.com/2026/10/08/forza-horizon-6-on-ps5-delayed-to-2027-will-launch-alongside-games-first-premium), [guia de console do SIM Dashboard](https://www.stryder-it.de/simdashboard/help/en/For_PS4_and_XBox_One_Gamers/Game_Configuration/Forza_Horizon_6).
- **Concorrência.** Para o FH6 já há vários painéis, a maioria só no iPhone. No Android há SIM Dashboard e TachoDash. Nenhum junta telemetria com as tunes do site, fantasmas, treino por voz e PT-BR.
- **Distribuição.**
  - A Play Store provavelmente recusaria a função escondida, então o app de vibração seria só por arquivo APK.
  - A verificação de desenvolvedor do Google chega aos APKs instalados por arquivo ao longo de 2027. Para o tablet do dono não é preciso conta nenhuma. Para distribuir a outros, uma conta gratuita limitada (até 50 aparelhos) ou a completa (US$ 25, com documento).
  - Um app de console na Play Store exige conta (US$ 25, nome público) e um teste fechado com 12 pessoas por 14 dias. No iPhone, um Mac e US$ 99 por ano.

## Decisão (proposta)

Tudo abaixo é sugestão do agente, salvo o que está marcado como **(dono)**.

1. **Escopo agora (sugestão):** só o app de vibração no tablet, para quem joga no PC e transmite para um aparelho Android com o controle pareado nele.
   - A versão completa para quem joga no console fica para depois, com as condições do item 9. É outro produto, uma segunda tela, e custaria muitas vezes mais.
   - A escolha é do dono: veja as opções em [Perguntas ao dono](#perguntas-ao-dono).
2. **Quem calcula os efeitos: o app do PC.**
   - Ele já calcula os quatro motores a partir do Data Out, com os ajustes da página Controle › Xbox e a curva aprendida de cada motor ([ADR-0035](0035-ajustes-da-vibracao-xbox-pedidos-pelo-dono.md)).
   - Ganha uma saída nova, "Tablet (streaming)", que manda os quatro níveis pela rede de casa.
   - O tablet só recebe e escreve no controle. Os ajustes continuam num lugar só.
3. **O que o tablet faz** (o único pedaço de lógica que existe nos dois lados; fica num arquivo Java pequeno, testado com os mesmos casos dos testes do Core):
   - escreve o relatório quando os níveis mudam;
   - renova a vibração antes de ela acabar sozinha, sem os reenvios de 1 a 3 ms do PC. Esses reenvios existem porque no Windows o FH6 sobrescrevia, e aqui ninguém sobrescreve;
   - cada relatório pede no máximo 0,5 s, então, se tudo travar, o motor para sozinho;
   - descarta pacotes velhos ou fora de ordem;
   - zera tudo depois de um silêncio curto: menus, pausa, Wi-Fi caído ou o PC fechado.
4. **A ligação pela rede:**
   - o PC só envia, por UDP, e nada no PC passa a escutar a rede: sem porta aberta e sem aviso do firewall;
   - o tablet mostra o próprio IP e um código de 6 dígitos em letras grandes, e o jogador digita os dois uma vez na página Controle › Xbox;
   - o tablet só aceita pacotes com o código certo. O primeiro PC que manda um pacote válido fica fixo até o jogador tocar em "Esquecer o PC". Assim, nenhum outro aparelho da rede mexe no controle;
   - **o pacote** (sugestão; 24 bytes, little-endian, porta 5310 por padrão, fora da faixa 5200–5300 que o jogo pede para evitar):

     | Bytes | Campo |
     |---|---|
     | 0–3 | `FPVB` em ASCII |
     | 4 | versão, hoje 1 |
     | 5 | sinais: bit 0 = "zere agora" |
     | 6–7 | validade em ms (uint16): por quanto tempo estes níveis valem |
     | 8–11 | sessão (uint32): número sorteado a cada vez que o app do PC abre |
     | 12–15 | sequência (uint32): cresce a cada pacote da sessão |
     | 16–19 | código de pareamento (uint32, de 0 a 999999) |
     | 20–23 | gatilho esquerdo, gatilho direito, corpo esquerdo e corpo direito, cada um de 0 a 100 |

   - **o ritmo do PC** (sugestão): um pacote quando os níveis mudam e outro a cada 100 ms enquanto algum motor está ligado, com validade de 250 ms. Ao zerar, três pacotes com "zere agora". Parado, um pacote de zeros por segundo, para o tablet mostrar "PC conectado";
   - **o tablet** escreve no máximo um relatório a cada 10 ms, sempre com os níveis mais novos, e a duração do relatório é a validade, até 0,5 s. Pacotes de uma sessão nova substituem a antiga.
5. **Continuam valendo** os itens 1, 3, 4 e 6 do [ADR-0028](0028-vibracao-do-controle-xbox.md):
   - só o Data Out, nada injetado no jogo, nenhum controle virtual e os mesmos efeitos;
   - **o jogador desliga a vibração do FH6** (item 3). Com ela ligada, o Android sobrescreveria os motores do corpo a cada vibração do jogo.
6. **O app Android:**
   - em Java puro, montado com o mesmo script sem Gradle do app de teste (`javac`, `d8`, `aapt2`, `apksigner`), com as ferramentas já instaladas em `C:\Projetos\android-tools`;
   - roda em segundo plano com o Moonlight na frente, como um serviço do tipo "aparelho conectado". O jogador tira o app da economia de bateria da Samsung;
   - mira o Android 16 (SDK 36), o que evita a permissão de rede local que o Android 17 exige;
   - uma tela só: o IP, o código, o estado da ligação, um botão de teste e o registro;
   - em PT-BR e EN.
7. **Onde fica o código (sugestão):** em `app/android/` neste repositório, com as docs e os ADRs juntos.
   - O nome do pacote já é o definitivo (`com.forzapaddock.app`) e a chave de assinatura é real e guardada fora do repositório. Assim, uma versão maior no futuro chega como atualização do mesmo app.
   - Perder essa chave impede atualizações.
8. **Licenças.** Este ADR emenda o item 6 do [ADR-0034](0034-vibracao-xbox-pelo-relatorio-do-controle.md) ("nenhum código de fora"):
   - só no app Android entra a HiddenApiBypass 6.2 (Apache-2.0), com a licença dentro do APK e crédito no `app/THIRD_PARTY_NOTICES.md`;
   - nada de código GPL. Do Moonlight, do Sunshine e dos drivers do Linux, só fatos;
   - o APK vai com a licença do app ([ADR-0032](0032-licenca-polyform-noncommercial.md)).
9. **Para quem joga no console** (sugestão):
   - **Já, e barato** (opcional, ver as perguntas): o app do PC ganha a opção "receber o Data Out de outro aparelho da rede".
     - É para quem joga no Xbox e tem um PC. O app mostra o IP e a porta para pôr no jogo, e as caixas aparecem no navegador do celular ou do tablet pela página que hoje serve o OBS.
     - Sem código Android. Serve também para medir se esse público quer o recurso.
   - **Depois, com condições:** um app Android completo para console, em .NET para Android com SkiaSharp, usando o `ForzaPaddock.Core` sem mudança. Só depois de:
     - testar o Data Out. O dono não tem console. Ele lembrou que o jogo do PC é o mesmo do console e que apps de terceiros já montam painéis com a telemetria do console. O primeiro teste pode, então, ser o FH6 do PC limitado a 30 e a 60 qps, mandando o Data Out para o IP do celular, como um console faria. Um colaborador com Xbox confirma depois (sugestão);
     - saber se o FH6 de PS5 tem Data Out (após 2027-01-26);
     - ver no jogo o que já está construído no PC;
     - um ADR próprio e o OK do dono para as instalações e as contas.
10. **Como chega ao jogador:**
    - para o dono, o APK direto no tablet, como o app de teste;
    - a parte do PC vai na próxima beta, com o OK dele;
    - para outros jogadores, um APK nas releases do GitHub, depois de registrar o pacote na verificação do Google;
    - na Play Store, não.

## Alternativas consideradas

- **Fazer já o app inteiro para console junto (pergunta do dono).** O que os dois têm em comum é cerca de 5% do app de console: receber o UDP, ler o pacote e as regras de vibração. O resto é redesenhar cerca de 13.000 linhas de desenho, uma tela nova para toque, fontes novas, uma instalação grande do .NET para Android, contas de loja e testes num console. Atrasaria em meses uma necessidade que o dono já provou, e somaria uma segunda plataforma enquanto vários recursos do PC esperam o teste no jogo.
- **O tablet lê o Data Out e calcula os efeitos.** Os ajustes e a curva aprendida de cada motor teriam que ser copiados e mantidos em dois lugares, e o PC teria que repassar o Data Out para o tablet. Fica como caminho do app de console, se ele vier.
- **Kotlin com Gradle, ou .NET para Android já:** precisam de downloads grandes e não trazem nada para um app que só repassa bytes.
- **Deixar a vibração do FH6 ligada e o nosso app só nos gatilhos:** contraria o item 3 do ADR-0028 e perde os nossos efeitos no corpo, como a troca de marcha no controle todo do [ADR-0035](0035-ajustes-da-vibracao-xbox-pedidos-pelo-dono.md). Só com emenda e OK do dono.
- **Play Store:** a função escondida e o serviço em segundo plano tornam a aprovação improvável.

## Consequências

- **+** O dono sente os quatro motores, com os gatilhos, jogando pelo tablet. A vibração vem dos mesmos efeitos que ele já ajustou no PC.
- **+** Nada novo para instalar no PC nem no tablet além do próprio app.
- **+** O nome do pacote e a chave definitivos deixam a porta aberta para um app maior.
- **−** A função escondida pode mudar numa atualização do Android ou do Bluetooth da Samsung, sem aviso. O registro do app mostra quando ela some.
- **−** A Samsung pode parar o serviço em segundo plano se o app não for tirado da economia de bateria.
- **−** O ritmo e a parada de segurança existem em Java e em C#. Ficam pequenos e testados com os mesmos casos.
- **−** O CI de hoje só monta o C#. O APK é montado pelo script, e um passo de CI fica como pendência.
- **−** O DualSense no tablet não entra. O relatório dos gatilhos dele por Bluetooth não foi testado, e a vibração fina do corpo só funciona por cabo.

## Perguntas ao dono

1. **Escopo agora.** As opções eram (a) só o app de vibração no tablet (sugestão), (b) o app de vibração mais a opção do PC para receber o Data Out do console, e (c) o app completo de console agora. **Resposta, 2026-12-14:** (a), *"De acordo a respeito do app de vibração pro tablet."*
2. **Onde fica o código:** neste repositório, em `app/android/`. Sugestão; ele não respondeu.
3. **Xbox para testar o Data Out.** **Resposta, 2026-12-14:** *"Eu não tenho console pra poder testar com um, mas me pergunto se n dá pra usar o jogo do PC mesmo pra já testar já que a versão do jogo é idêntica no xbox app e no console ... Eu sei que o jogo no console manda telemetria pq outros apps já conseguem montar esses dashboards em telefones e tablets."* Veja o item 9.

## Atualizações

- **2026-12-14, o lado do PC** (a saída "Tablet (streaming)" do item 2, no escopo (a) que o dono escolheu). O app do PC ganhou, na página Controle › Xbox, a seção **Tablet (streaming)**: liga e desliga, o IP, a porta e o código do tablet, um botão **Testar** e uma linha que diz se o app está enviando, para onde e quantos pacotes por segundo, ou o que falta (IP, porta ou código inválidos) e o erro de envio.
  - **O pacote e o ritmo são os do item 4,** sem mudança: 24 bytes `FPVB`, versão 1; um pacote a cada mudança dos níveis; com algum motor ligado, os mesmos níveis de novo a cada 100 ms, com validade de 250 ms; ao zerar, três pacotes com "zere agora"; parado, zeros uma vez por segundo, desde o primeiro instante. A sessão é sorteada a cada vez que o app abre, e a sequência segue mesmo depois de desligar e ligar a saída (a sessão é a mesma).
  - **Os dois lados conferem o mesmo arquivo:** os testes do Core leem `app/android/protocol/vectors.txt`, o mesmo dos testes Java, e cada caso aceito tem de sair igual do montador do PC.
  - **Segurança, como no caminho do PC (item 3 do [ADR-0034](0034-vibracao-xbox-pelo-relatorio-do-controle.md)):** os motores zeram nos menus e pausas, depois de 2 s sem telemetria, ao desligar a saída (ou ao deixar um campo inválido) e ao fechar o app, que espera até 0,3 s pelos três "zere agora".
  - **Onde fica:** as regras em `ForzaPaddock.Core/Pad/TabletLink.cs` (o pacote, o ritmo e o que vai a cada pacote do Data Out), com testes; o app só cuida do envio, numa linha própria, em `Pad/TabletOutput.cs`. O PC só envia: o soquete nunca é ligado a uma porta pelo app nem lido.
  - **Sugestões do agente, a confirmar com o dono:**
    - a saída usa os efeitos e os ajustes da página, mas não depende do interruptor "Efeitos ao vivo", que fica para um controle ligado no PC (pelo Moonlight, o único controle do PC é o virtual do Sunshine, que o app deixa de lado);
    - os três "zere agora" vão com 20 ms entre eles;
    - o botão Testar liga os quatro motores a 50% por 0,5 s, como o do tablet, e só funciona com a saída ligada; durante o teste, os níveis do jogo esperam;
    - só o IP com quatro números (nada de nome, que pediria uma consulta à rede); o código aceito com ou sem o espaço do tablet ("012 345"); a porta com a mesma regra do tablet (1024 a 65535, fora de 5200 a 5300);
    - o lugar da seção, entre os testes dos motores e os efeitos ao vivo;
    - os botões de teste de cada efeito continuam só no controle do PC.
  - **Não verificado:** compilado sem avisos e conferido com testes do Core; nada foi testado com o tablet, no jogo nem pela rede de verdade (o aviso do firewall do Windows, o Wi-Fi, a demora). A vibração do FH6 precisa estar desligada (item 5).
