# 0031. Uma seção do LABS para setores, consistência e fantasmas

- **Status:** Proposta
- **Data:** 2026-12-04
- **Relacionada a:** [ADR-0029](0029-fantasma-minimapa-e-setores.md) (o fantasma, o minimapa e os setores), [ADR-0025](0025-app-de-overlays-no-jogo.md) (o app e as caixas sobre o jogo) e [ADR-0030](0030-overlay-de-proximas-corridas.md) (clicar numa caixa sobre o jogo).

## Contexto

Depois de ver a etapa 3 do fantasma (o círculo em LABS › Voltas para escolher até três fantasmas por pista), o dono pediu em 2026-12-04:

- _"Eu acho melhor ter uma aba separada dentro do labs especificamente pra isso. Um espelho do que é o minimapa com os setores e uma área adicional com as informações mais detalhadas, tempos por setor, média, um score de consistência codificado por cores pra ficar fácil de ver onde existe muita inconsistência entre as voltas e onde está consistente"_;
- _"Outra coisa é implementar as novidades de setores no mapa de telemetria 3d também"_;
- um nome para a seção: _"Rivais/Prática? Algo nesse sentido, existe algum nome já convencionado pra esse tipo de coisa?"_;
- sobre o fantasma do minimapa: sem fantasma escolhido, vale o padrão (a melhor volta da sessão ou a volta anterior, conforme a escolha do jogador), e _"clicando no próprio nome de referência abre um dropbox pra mudar"_, de um jeito discreto.

O que já existe:

- **os setores** (ADR-0029): três partes iguais do contador de distância do jogo, iguais em todas as voltas de uma rota, com o cálculo em `Telemetry/Sectors.cs`;
- **as voltas gravadas** em LABS › Voltas, com distância e tempo a cada ponto: dá para tirar os tempos de setor de qualquer volta gravada, inclusive das importadas;
- **o desenho do minimapa** (`BoxPainter.Minimap.cs`), que pode ser reaproveitado numa página;
- **a escolha de fantasmas** em LABS › Voltas (etapa 3 do ADR-0029), guardada nas configurações.

Um mockup de 2026-12-04 mostra a aba, a lista na caixa do minimapa e os setores na análise 3D, com voltas de exemplo.

## Decisão

Cada item diz se é **pedido** do dono ou **sugestão** do agente. Tudo aqui espera a aprovação do dono.

1. **Uma aba nova no LABS** (pedido), ao lado de "Análise 3D" e "Voltas", para uma pista de cada vez. **O nome é do dono.** Em 2026-12-13 ele decidiu, "por enquanto", que ela entra como **"Setores"** na parte nova **"Treino"** do [ADR-0036](0036-aba-de-treino-com-avisos-em-audio.md), fora do LABS (veja Atualizações). Opções que foram dadas, com o que se usa por aí:
   - **"Treino"** (recomendação): no automobilismo, é a sessão de andar, medir e melhorar (treino livre, treino classificatório). Em português soa mais natural que "Prática" e não se confunde com o modo do jogo;
   - **"Rivais":** é o nome do modo do Forza contra o relógio e contra fantasmas, então o jogador liga ao fantasma na hora. O risco é esperar os rankings online do jogo, que o app não lê;
   - **"Cronometragem":** o nome das telas de tempos por setor nas transmissões (o _timing_). Diz bem a tabela, menos o fantasma;
   - **"Sessão":** como nos programas de telemetria (_session analysis_). Neutro, mas pouco convidativo.
2. **Em cima** (sugestão): a pista e o carro, como nos filtros de Voltas, e quantos setores: 3 (os do minimapa), 6 ou 10. Mais setores mostram melhor onde se ganha e se perde, e servem também a um possível melhor mais perto do real.
3. **O mapa** (pedido: _"um espelho do que é o minimapa"_): o mesmo desenho da caixa, grande. Duas formas de pintar os setores, à escolha:
   - **pela volta escolhida na tabela:** verde, vermelho e magenta, como no jogo;
   - **pela consistência:** cada setor na cor da nota dele (item 5), para ver de uma vez onde as voltas variam.
4. **A tabela** (pedido: _"tempos por setor, média"_): uma linha por volta, com o tempo de cada setor e da volta. O melhor de cada coluna em magenta. Embaixo, por setor:
   - **o melhor, a média e a diferença entre os dois** (sugestão);
   - **o possível melhor:** a soma dos melhores setores, como no minimapa.
   - **Quais voltas entram** (sugestão): as do carro e da pista escolhidos, das gravadas. Uma volta com batida ou mais de 7% acima da melhor fica de fora da média e da nota (aparece riscada, e dá para pôr de volta), para um erro não esconder a consistência do resto. As voltas importadas aparecem à parte, embaixo, e também ficam fora da média e da nota.
5. **A nota de consistência** (pedido, _"codificado por cores"_), por setor e da volta inteira:
   - **a conta** (sugestão, para ajustar depois de ver voltas de verdade): o quanto os tempos de um setor variam entre as voltas (o desvio padrão), em proporção ao tempo do setor. Nota 100 quando não varia nada; cada 0,1% de variação tira 2 pontos;
   - **as cores** (sugestão): verde de 85 para cima, amarelo de 65 a 84, vermelho abaixo de 65. Ao lado da nota, a variação em segundos (por exemplo, "±0,18 s"), que diz mais a quem já entende.
6. **Escolher os fantasmas passa para esta aba** (pedido): na tabela, a coluna "Fantasma" com o círculo de cada volta, como hoje em Voltas (até três por pista, numerados, o 2º e o 3º em roxos mais claros). Em LABS › Voltas, o círculo sai (sugestão: um lugar só para escolher). As voltas importadas entram na tabela com o nome de quem dirigiu.
7. **Sem fantasma escolhido** (decisão do dono): vale o padrão do jogador na aba Radar, "Fantasma de": a melhor volta da sessão (o padrão) ou a volta anterior, entre as outras. É como já funciona.
8. **Trocar o fantasma na própria caixa** (pedido): clicar no nome da referência, no alto do minimapa ("ref: melhor da sessão"), abre uma lista pequena com as referências e os fantasmas escolhidos; um clique escolhe e a lista fecha.
   - **Por que pode não dar** (o mesmo ponto do item 9 do ADR-0030): hoje as caixas deixam o clique passar para o jogo. Para aceitar o clique só no nome, a caixa precisa deixar passar todo o resto, sem tirar o foco do jogo. E o FH6 esconde o cursor enquanto o carro anda: o clique só funcionaria com o jogo pausado ou num menu. Isso precisa de um teste no jogo antes.
   - **Um caminho que sempre funciona** (sugestão): um atalho de teclado, como o de gravar voltas (Ctrl+Alt+R), para passar para a próxima referência, com um aviso curto sobre o jogo.
9. **Os setores na análise 3D** (pedido): na pista em 3D, as marcas de onde cada setor começa e cada setor pintado pela comparação da volta A com a B (verde onde A ganha, vermelho onde perde). Na linha do tempo, os tempos de setor das duas voltas e a diferença. O mesmo número de setores da aba nova.
10. **Como o código se divide** (seguindo o `CONTRIBUTING.md`):
    - **`ForzaPaddock.Core`:** os tempos de setor de uma volta gravada, a média, o melhor, o possível melhor e a nota de consistência. Testado com voltas inventadas;
    - **App:** a página nova, com o desenho do minimapa reaproveitado;
    - **análise 3D** (`src/telemetry3d`): as marcas e as cores dos setores.
11. **Etapas, cada uma com o teste do dono** (sugestão):
    1. a aba, com a tabela, a nota, o mapa e a escolha de fantasmas (que sai de Voltas);
    2. os setores na análise 3D;
    3. trocar o fantasma pelo atalho e, se o teste no jogo deixar, pelo clique na caixa.

## Alternativas consideradas

- **Deixar a escolha do fantasma em Voltas:** funciona, mas a lista de Voltas é para guardar, abrir e mandar voltas. O dono preferiu um lugar próprio, com os tempos ao lado para decidir.
- **Uma nota de consistência pelo tempo da volta inteira:** mais simples, mas não diz onde o jogador varia. Por setor mostra o trecho.
- **Só o clique na caixa, sem atalho:** depende do cursor, que o jogo esconde enquanto o carro anda.

## Consequências

- **Fica mais fácil:** o jogador vê onde perde tempo e onde é irregular, e escolhe o fantasma olhando os tempos.
- **Fica mais difícil:**
  - a nota de consistência é uma régua do app; a conta e as cores precisam de ajuste com voltas de verdade;
  - com 6 ou 10 setores, cada setor é curto, e uma pequena diferença de traçado pesa mais.
- **Riscos:** o clique na caixa pode não funcionar com o jogo em movimento. O atalho cobre esse caso.

## Atualizações

- **2026-12-13, o nome e o lugar:** perguntado se esta aba entraria como "Setores" dentro da parte "Treino" do [ADR-0036](0036-aba-de-treino-com-avisos-em-audio.md) (uma parte nova no menu, com Avisos, Fantasma, Dicas da pista, Recordes e Resumo), o dono respondeu _"beleza, por enquanto pode ser"_. Então a aba sai do LABS e vai para Treino › Setores, por enquanto. O resto deste ADR continua Proposta, esperando a aprovação dele.
