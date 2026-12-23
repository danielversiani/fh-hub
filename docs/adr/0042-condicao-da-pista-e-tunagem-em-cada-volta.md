# 0042. Condição da pista e tunagem em cada volta

- **Status:** Aceita. As regras marcadas "dono" foram decididas por ele em 2026-12-22, que mandou programar (_"Por mim já pode programar."_). As marcadas "sugestão" são escolhas do agente, a confirmar com ele no jogo.
- **Data:** 2026-12-22
- **Relacionada a:** [ADR-0025](0025-app-de-overlays-no-jogo.md) (item 4: o app só lê a tela, a telemetria e o save), [ADR-0029](0029-fantasma-minimapa-e-setores.md) (o fantasma e as referências), [ADR-0030](0030-overlay-de-proximas-corridas.md) (estende o item 7: a tela passa a ser lida também sem a caixa de corridas), [ADR-0036](0036-aba-de-treino-com-avisos-em-audio.md) (item 8: a lista de recordes). O número 0041 está reservado para a identidade "vidro e luz por baixo", ainda fora desta ramificação.

## Contexto

Uma volta na neve e uma no seco disputavam o mesmo recorde e o mesmo delta, porque a telemetria do jogo não diz a estação nem o clima. A tela do jogo diz, em alguns menus, antes de a corrida começar.

O jogo também não diz qual tunagem está no carro. O app usava a última que o jogo gravou para aquele modelo. O dono tem várias cópias de alguns modelos, cada uma com a sua tunagem, e via dois problemas: o conta-giros errado ao trocar a tunagem no mesmo carro, e notas que não separavam as cópias. Além disso, em 2026-12-22 o save dele foi copiado de volta, e 772 das 774 tunagens ficaram com a hora da cópia: "a última gravada" deixou de dizer qualquer coisa.

## Decisão

### Condição da pista

1. **Cada volta guarda a condição** (dono): a estação e o clima, quando lidos, e o estado que separa os recordes: seco, chuva ou neve.
2. **Recordes, melhor volta e setores são separados por estado** (dono). O delta, o fantasma e a volta B da análise 3D preferem a referência do mesmo estado (sugestão).
3. **O app sempre compara** (dono). Sem referência do mesmo estado, usa a que houver e põe um "!" ao lado do nome dela. O "!" vale para uma referência sem condição (dono) e para uma de outra condição (sugestão). Voltas do mesmo evento nunca levam o "!" entre si.
4. **Voltas antigas ficam "não informado"** (dono). O app não adivinha.
5. **De onde vem a condição:** a inscrição do campeonato (que já era lida), a página do Rivals (só a estação) e o cartão do evento marcado no EventLab (a cor da estação e o desenho do clima). Quando nada foi lido, o jogador escolhe com um toque em LABS › Voltas (sugestão). A escolha vale até o fim daquele evento.
6. **O que cada leitura quer dizer** (sugestão): neve ou inverno é "neve"; qualquer chuva é "chuva"; o resto é "seco" quando a estação ou o clima é conhecido. No EventLab, um desenho de clima que o app não conhece fica "não informado", a não ser no inverno.
7. **Uma leitura vale só para o seu evento** (sugestão): acaba com 30 s de passeio livre ou 30 min sem uso, e uma volta de tamanho diferente do que a tela dizia não a recebe.
8. **A tela é lida nos menus e com o carro parado, com o jogo na frente, mesmo sem overlays** (sugestão, com um ajuste para desligar). A imagem não é guardada nem enviada. Nada do ADR-0025 muda: o app não lê a memória do jogo nem fala com os servidores dele.
9. **O botão de gravar não muda** (dono): ele só decide se a volta inteira fica guardada para o 3D. Melhores voltas e recordes são seguidos sempre.

### Tunagem

10. **Uma identidade só** (dono: voltas, recordes, conta-giros e notas de uma vez): um código feito do criador e do nome da tunagem, o mesmo par que já separava as notas.
11. **Como o app descobre qual está no carro** (sugestão): o jogo regrava a tunagem ao aplicá-la. Se ela foi gravada até 20 min antes de o carro andar, é a que está nele, e o app liga essa tunagem à configuração que a telemetria mostra (carro, PI, tração, cilindros e giro máximo). Dali em diante, a configuração basta para reconhecê-la.
12. **Sem certeza, o app mostra a mais provável com "?"** (sugestão). Muitas tunagens gravadas no mesmo instante são uma cópia do save, e essa hora é ignorada.
13. **Cada tunagem tem a sua curva de motor** (dono), quando o app tem certeza de qual é. Enquanto a curva nova é aprendida, vale a mais parecida do mesmo motor, com as marchas vistas agora, e a página do velocímetro avisa. Uma curva que não bate mais com o que o motor entrega é aprendida de novo (sugestão).
14. **O nome da tunagem não sai do PC** (sugestão): uma volta exportada ou enviada leva a condição, nunca a tunagem.

## Alternativas consideradas

- **Esconder o delta sem uma referência da mesma condição:** recusada pelo dono. O app sempre compara.
- **Adivinhar a condição das voltas antigas pela data:** a estação da semana não diz a do evento (campeonatos e EventLab têm a própria).
- **Ler a chuva pela telemetria:** o Data Out tem a profundidade de poça por roda, que não separa chuva de uma poça no caminho, e não diz neve.
- **Separar as cópias só pelo PI:** duas tunagens de um carro podem ter o mesmo PI. O dono viu o problema nos dois casos.

## Consequências

- A volta gravada e as listas ganham campos opcionais; os arquivos antigos continuam valendo e a versão da volta não muda. O `records.json` passa à versão 2: um app mais velho avisa que o arquivo é mais novo e não mexe nele.
- A corrida solo do festival ainda não é lida: a tela dela não foi vista. Até lá, a escolha manual cobre esse caso.
- O outono do cartão do EventLab ainda não tem a cor medida, e a leitura do Rivals e do EventLab foi conferida só em imagens das transmissões do dono, com o jogo em inglês.
- Duas tunagens do mesmo carro com PI, tração, cilindros e giro máximo iguais só são separadas quando o app vê a troca.
- Um PC sem o leitor de texto do Windows depende da escolha manual.
