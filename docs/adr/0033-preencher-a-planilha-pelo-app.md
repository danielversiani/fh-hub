# 0033. Preencher a planilha do Forza Paddock pelo app do dono

- **Status:** Aceita (2026-12-08)
- **Data:** 2026-12-08
- **Substitui em parte:** o [ADR-0020](0020-recomendacoes-do-forza-paddock.md) (item 6: linha sem "Difficulty" também fica de fora).
- **Relacionada a:** [ADR-0020](0020-recomendacoes-do-forza-paddock.md) (a planilha `forza-paddock` e as regras dela), [ADR-0025](0025-app-de-overlays-no-jogo.md) (o app e a leitura da tela), [ADR-0016](0016-fontes-publicas-com-opcao-de-saida.md) (opção de saída dos tunadores).

## Contexto

Pedido do dono em 2026-12-08: _"Queria ver também uma forma de eu conseguir automatizar o preenchimento de tunes naquela planilha do Paddock. Algo que tenha só no meu app que eu possa apertar um atalho e toda tune que eu abrir ele vai buscar as informações na tela e colocar na planilha no lugar certo. Inclusive o sharecode, ele conseguir ver quando eu clico pra mostrar o número e daí ele já copia. A única coisa que eu teria que ajustar manualmente seria dificuldade e notas/observações sobre a tune."_

O que já existe:

- **A planilha** ([DATA_SOURCES.md](../DATA_SOURCES.md#forza-paddock-recomendações-do-próprio-site)): uma aba por classe × piso ("S1 800 - Road", "A 700 - CC"; hoje D 400, C 500, B 600, A 700, S1 800, S2 900 e R 998, só R e S2 sem Dirt e CC). O cabeçalho fica na linha 4: Manufacturer, Model/Car, Tuner, Tune Name, Drivetrain, Power, Weight, Suspension, Tyre Compound, Date Created, Sharecode e Difficulty. A data é dia/mês/ano e o código é escrito "445 475 404". Hoje o dono preenche tudo à mão. **Linha sem "Date Created" fica fora do site** (ADR-0020): é assim que ele marca uma linha como "ainda não pronta".
- **O app já lê a tela de tunes** (ADR-0025), com o OCR do Windows, só na memória: o carro, o nome da tune e o criador, para a caixa de tunes e a de notas. Desde 2026-12-08 ele também lê a raridade e o PI do cartão.
- **As telas** (prints do dono, 2026-12-08, jogo em inglês):
  - **detalhes da tune:** à esquerda, o nome da tune na faixa verde, o carro, o criador, "Tuner Rank", "Date Created" no formato mês/dia/ano do jogo em inglês ("12/01/2026" = 1º de dezembro) e "Popularity". No meio, "Previous" e "New" com a classe e o PI. À direita, a tabela "Car Stat / Previous / New": Top Speed, 0-100, Power, Torque, Weight… e, **só depois de rolar para baixo**, Suspension, Tire Compound e Drivetrain. Embaixo, a fileira de tunes do carro com a moldura verde-limão na tune aberta, cada uma com a sua classe e PI;
  - **o código:** a tecla P ("View Share Code") abre uma janela "Share Code" com os 9 dígitos ("179 646 498") e desfoca o resto da tela. A janela não diz de que tune é o código.

**O ponto do `CLAUDE.md`:** a regra diz _"Não acesse servidores do jogo (APIs internas, raspagem do Creative Hub ou de rankings)"_. Esta proposta não toca servidor nenhum: lê os pixels da tela do próprio dono, como as caixas já fazem, uma tune por vez, só a que ele abriu, só com o modo ligado. **Decisão do dono (2026-12-08):** _"Pra mim não conta. É uma ação voluntária, que eu faria manualmente. Só estou facilitando o meu trabalho. Mas tudo que é selecionado é feito com critério e isso que importa."_ O `CLAUDE.md` passou a registrar essa exceção. O app nunca percorre listas sozinho.

## Decisão

Aprovada pelo dono em 2026-12-08. Cada item diz se é **pedido** do dono, **decisão** dele ou **sugestão** do agente.

1. **Só no app do dono** (pedido): uma terceira edição do app, compilada só para ele (`-p:Edition=Owner`, `ForzaPaddockDono.exe`), com tudo da de colaborador e mais o modo planilha (sugestão). O modo planilha (o atalho, os avisos e o envio) não é compilado na versão pública nem na de colaborador, e o `.exe` do dono não vai para as releases. Só as regras de leitura da tela de detalhes ficam no núcleo comum, onde os testes as cobrem; sozinhas elas não leem nem enviam nada. A chave secreta fica só nas configurações do PC dele, nunca no repositório.
2. **Um atalho** (pedido): liga e desliga o modo planilha (Ctrl+Alt+P por padrão, trocável). Ligado, um aviso pequeno sobre o jogo diz o que o app está fazendo. **Abrir uma tune não basta: a linha só vai para a planilha quando o dono mostra o código (P)**, porque é isso que diz que ele escolheu aquela tune (sugestão). Assim, olhar várias tunes não enche a planilha.
3. **O que o app lê** (pedido; os campos extras são sugestão):
   - da tela de detalhes: o fabricante e o modelo (pelo catálogo, como na caixa de tunes, gravados como "BMW" e "2021 M4 Competition Coupé"), o criador, o nome da tune, a data de criação, a classe e o PI da tune aberta (o cartão com a moldura, ou o "New"), e da coluna "New" da tabela: Power, Weight, Suspension, Tire Compound e Drivetrain;
   - o que está mais para baixo na tabela só é lido quando o dono rola (decisão do dono: _"o leitor de telas vai ter que esperar eu rolar pra baixo"_). O app junta o que leu da mesma tune enquanto ela está aberta. Um tunador costuma ter tunes do mesmo carro com nomes quase iguais ("A Road - Allround Meta", "A Dirt - …", "S1 Road - …"), então só é a mesma tune quando o nome é igual, ou difere só por erro de leitura (o mesmo piso e as mesmas classes e números no nome), e a classe lida com a letra é a mesma. A classe só vale quando foi lida com a letra (o cartão sozinho já leu "100" em vez de "A 700");
   - **o código:** a janela "Share Code" é lida duas vezes (a tela inteira e só a janela, ampliada), e os 9 dígitos só valem se as duas leituras concordarem. Como a janela não diz a tune, o código vai para a tune lida por último, se ela foi vista há menos de 2 minutos. Um segundo código para uma tune que já foi (uma gêmea, com o mesmo nome e a mesma classe) recomeça a leitura do zero.
4. **Em que aba** (decisão do dono): a classe da tune dá a aba ("A 700", "S1 800"…). **O piso vem do nome da tune**, sem teclas (o dono: _"via de regra, o nome da tune fala quando é pra dirt, CC ou ambos"_): as palavras "dirt", "rally" e "trail" vão para Dirt; "CC", "XC", "cross country" e "off-road" para CC; as duas coisas juntas vão para as duas abas; sem nada disso, Road. Testada nas tunes do site com piso conhecido (2026-12-08), a regra acerta 887 de 898 de terra, 271 de 278 de cross-country e 3.124 de 3.150 de asfalto (os erros são nomes como "Heavy Hitters" ou "Rally Tyres" numa tune de asfalto). Um palpite errado, o dono move a linha à mão. A aba precisa existir: o app nunca cria abas (classe X, por exemplo, não tem aba).
5. **Repetida** (sugestão): se o código já está naquela aba, o app completa só as células vazias daquela linha e nunca apaga o que o dono escreveu. Se o código já está em outra aba de piso da mesma classe (o dono moveu a linha, ou ficou com só uma de um par Dirt + CC), o app não cria outra linha e avisa onde ela está. Uma linha nova só entra numa linha da aba que está toda vazia, inclusive "Difficulty": uma dificuldade esquecida numa linha poria a tune no ar sem revisão. **Dificuldade e notas nunca são escritas pelo app** (pedido).
6. **Para a linha não ir ao ar antes da revisão** (decisão do dono: opção A): o app preenche tudo, inclusive "Date Created", e o site passa a deixar de fora também a linha **sem "Difficulty"**. Como a dificuldade é sempre do dono, a linha só entra quando ele a revisa. Em 2026-12-08 as 41 tunes da planilha no site tinham dificuldade, então nenhuma saiu do ar.
7. **Como o app escreve** (sugestão): um **Apps Script** ligado à própria planilha (`tools/sheet-writer/sheet-writer.gs`) e publicado como "app da web" (executa como o dono, acesso "qualquer pessoa"). Ele só aceita pedidos com a chave secreta, só escreve nas abas no formato "<classe> <PI> - <piso>", acha as colunas pelo nome no cabeçalho, nunca escreve "Difficulty" e trava a planilha enquanto escreve. O app copia o script já com a chave dentro, para o dono só colar e publicar. O código é a primeira célula escrita: se uma célula depois dele falhar, a nova tentativa acha a linha pelo código e só a completa, sem criar outra. Se a internet ou o script falhar, a linha fica numa fila no PC e vai depois. Uma linha que o script não consegue escrever (uma aba protegida, por exemplo) é tentada 5 vezes, uma por minuto, e depois sai da fila com um aviso.
8. **Opção de saída** (regra do projeto): tunador em `data/manual/opt-out.yaml` nunca aparece no site. O app do dono leva essa lista dentro e não escreve a linha desses tunadores, para a planilha não guardar o que não vai ao ar (sugestão).
9. **Texto lido é dado, não instrução:** tudo vai para a planilha como texto; um valor que começa com "=", "+", "-" ou "@" ganha um apóstrofo na frente, para nunca virar fórmula (sugestão).

## Alternativas consideradas

- **A API do Google Sheets com login (OAuth) no app:** funciona, mas exige criar um projeto no Google Cloud, a tela de consentimento e guardar tokens no PC. Mais trabalho para o mesmo resultado.
- **Pelo Worker do site:** o app manda a linha ao site, que escreve com uma conta de serviço. Põe mais uma chave no Cloudflare e mais uma peça no caminho, sem ganho para um uso só do dono.
- **Só copiar para a área de transferência:** o app monta a linha e o dono cola. Não precisa de nada novo, mas não é o "automático" que ele pediu.
- **Uma tecla para escolher o piso:** proposta primeiro e descartada pelo dono: o nome da tune já diz.
- **Escrever a linha ao abrir a tune:** encheria a planilha com tunes só olhadas; o código mostrado é o sinal de escolha.

## Consequências

- O dono deixa de digitar carro, tunador, nome, data, potência, peso, suspensão, pneus, tração e código; continua escrevendo a dificuldade e as notas.
- A planilha passa a ter um segundo escritor. Uma leitura errada do OCR vira uma linha errada, por isso a revisão do dono (item 6) continua sendo o que põe a linha no ar.
- O ADR-0020 ganhou uma atualização (linha sem dificuldade fica de fora) e o adaptador `forza-paddock` mudou junto, com testes.
- A data do jogo é lida como mês/dia/ano porque o jogo do dono está em inglês. Com o jogo em português, a ordem e os rótulos mudam e esta leitura precisa de prints novos.
