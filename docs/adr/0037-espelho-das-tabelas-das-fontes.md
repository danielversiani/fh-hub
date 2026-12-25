# 0037. Espelho traduzido de cada tabela que entra no site

- **Status:** Aceita
- **Data:** 2026-12-14

## Contexto

O dono pediu (2026-12-14), primeiro para a lista de Noa Miyako, uma página que espelhe a tabela original: os mesmos carros e tunes, na mesma ordem e no mesmo agrupamento, com as mesmas características e observações, tudo traduzido (PT-BR e EN), com link para a planilha original. Depois estendeu o pedido a todas as fontes: *"Não só pra da noa, pra todas as tabelas que entram no site. A ideia é ter ali um espelho com link e créditos para os originais. Pode já fazer o que precisa pra executar isso e por no ar"*. "Idêntica" quer dizer o mesmo arranjo e o mesmo conteúdo, no visual do site, e não uma cópia pixel a pixel.

**O que o site já mostrava das tabelas:** os dados que cada adaptador extrai e cruza (tunes, ranking de meta, listas, tempos de volta, escolhas por evento), espalhados pelas páginas de carro, de tunador, de meta e da playlist. A tabela como o autor a organizou (abas, ordem, colunas, observações, carros ainda não avaliados) não aparecia em lugar nenhum.

**Autorizações** (informadas pelo dono em 2026-12-14, sem data exata):
- Noa Miyako autorizou o uso da tabela, com a condição de citar a fonte: `noa-miyako` passa de `public` a `granted`;
- K1Z Gray autorizou antes, pelo Discord, num chat aberto do servidor da Wrong Hand Drive, junto com os outros tunadores que autorizaram (dono: *"N important tanto a data exata"*): `k1z-gray` passa de `public` a `granted`;
- o Wrong Hand Drive autorizou expressamente, por mensagem: `whd-url` passa de `public` a `granted`;
- aTTaX Johnson e LetzeLU não autorizaram expressamente; o dono entende que eles não se importam. As duas fontes continuam `public` ([ADR-0016](0016-fontes-publicas-com-opcao-de-saida.md)).

**O que as regras aceitas dizem:**
- [ADR-0016](0016-fontes-publicas-com-opcao-de-saida.md): fontes `granted`, `public` e `not-required` vão ao ar com crédito e link; os tunadores de `data/manual/opt-out.yaml` nunca aparecem; quem pede para sair sai.
- [ADR-0010](0010-politica-de-fontes.md), item 4: nada de redistribuição em massa (download das planilhas ou API dos dados agregados).
- ADR-0010, item 5: o site não copia textos de outros guias; usa fatos com as nossas palavras. O [ADR-0014](0014-traducao-dos-textos-das-fontes.md) já liberava as observações traduzidas, com crédito. Um espelho copia a tabela inteira, com os textos dela: precisa de uma exceção.

## Decisão

1. **Um espelho por tabela que entra no site.** Toda fonte ativa com `permission` `granted`, `public` ou `not-required` cuja tabela o site lê ganha uma página com as abas que o site lê, na ordem do original. Hoje são 10: `noa-miyako`, `kleis`, `forza-paddock` (a planilha do próprio dono), `logikj`, `logikj-playlist`, `k1z-gray`, `rivals-meta`, `attax-johnson`, `letzelu-shirakawa` e `whd-url`. Ficam de fora: as fontes oficiais (forza.net) e a Forza Wiki, que não são tabelas de tunes; o `fhstats`, um site e não uma planilha (o dono pode pedir); e o `gbr-ozzy`, que pediu para sair (`denied`).
2. **Onde fica** (dono: *"pode ser um submenu dentro do meta"*): cada espelho em `/meta/<fonte>/` e `/en/meta/<fonte>/`. A página Meta (`/meta/`) continua como está. No topo da Meta e de cada espelho, um submenu "Tabelas" com uma entrada por tabela, que também serve no celular.
3. **O conteúdo:** cada aba com as colunas do original, os títulos como estão escritos (traduzidos quando o site conhece o título), e todas as linhas, na ordem: inclusive as que o resto do site ignora (os carros que Noa Miyako marca 未知, "ainda não avaliado", as linhas de continuação com outros tunadores, linhas sem código). Linhas e colunas vazias saem. Abas que o autor escondeu no original ficam de fora (as semanas antigas de LogikJ), e da planilha do próprio dono só entram as linhas que já estão no site (com data e dificuldade, [ADR-0020](0020-recomendacoes-do-forza-paddock.md)). Linhas de título dentro de uma aba (uma semana, uma classe, um grupo) aparecem como título no meio da tabela. A classe que kleis indica só pela cor da coluna A aparece como o selo de classe do site.
4. **Tradução:**
   - texto em outra língua (hoje, o chinês de Noa Miyako) passa pela memória de tradução do [ADR-0014](0014-traducao-dos-textos-das-fontes.md), com a mesma regra: texto sem tradução fica escondido e vai para `data/review/untranslated-texts.json`; a aba diz quantos textos estão escondidos. Os tempos de volta citados ("白川1:04.3") aparecem por extenso ("Shirakawa 1:04.3");
   - a memória aceita **modelos** para famílias de textos que só mudam num nome ou num número ("车展购入 调校师: {tuner} 调校代码: {code}"): cada `{nome}` é copiado para a tradução;
   - títulos de coluna e nomes de aba vêm de `data/manual/mirror-labels.yaml` (qualquer língua → PT-BR e EN); um título que não está lá aparece como no original;
   - o texto em inglês das planilhas aparece como está, nas duas línguas, como no resto do site; numa planilha em inglês, texto em chinês ou japonês é nome (de pintura, de gamertag) e também fica como está;
   - nomes (gamertags, apelidos da equipe, nomes de tune) aparecem como estão escritos, inclusive em chinês; as palavras ao redor são traduzidas;
   - as palavras da fonte, não a escala do site: a dificuldade "简单" de Noa Miyako vira "Fácil", e o tier fica na escala dela.
5. **Noa Miyako, Apresentação e Temporada traduzidas inteiras** (dono: *"Traduz tudo"*): a Apresentação (texto de abertura, a equipe que mantém a tabela, o texto final sobre como dar retorno, com os números dos grupos QQ) e a Temporada inteira, não só a semana ao vivo (as 29 semanas que a aba tem hoje, com título, datas, recompensas de progresso e todas as linhas). Os botões coloridos de atalho da Apresentação saem: o espelho tem os próprios links para as abas.
6. **Exceção ao [ADR-0010](0010-politica-de-fontes.md), item 5, só para os espelhos.** A base é a decisão do dono e, para as fontes `granted`, a autorização dos autores; para as `public`, o [ADR-0016](0016-fontes-publicas-com-opcao-de-saida.md) (crédito, link e saída a pedido). A exceção vale só para as tabelas listadas no item 1, enquanto continuarem publicáveis; não libera copiar textos de outros guias ou sites.
7. **O item 4 do ADR-0010 continua:** o espelho é uma página para ler. Não há download (CSV, planilha, JSON ligado na página), API nem exportação; os dados do espelho só existem no HTML das páginas e nos arquivos do repositório que montam o site.
8. **Crédito e saída:**
   - no topo, o autor e o nome da planilha, "Abrir o original", a data da última leitura boa e, quando a leitura mais recente falhou, o aviso de que a página mostra a última boa; cada aba tem "Abrir esta aba no original" quando a fonte tem um link por aba (Google Sheets e QQ Docs; as planilhas lidas como arquivo Excel inteiro só têm o link geral);
   - carros e tunadores que o site conhece têm link para as páginas deles;
   - tunadores do opt-out (e os `excludedTuners` da fonte) somem: a linha inteira quando a tabela tem uma tune por linha (o texto mesclado do bloco, como o evento ou o tier, desce para a linha seguinte); quando a linha lista várias tunes, uma por linha dentro das células (aTTaX Johnson), sai a linha de dentro da célula do tunador e das colunas da tune (código, "feita para"), e a linha da tabela sai se não sobrar tune; nas outras tabelas, a célula. Qualquer outra célula, título de coluna ou nome de aba que cite o nome também some (a aba fica como "Aba N"). Na Apresentação de Noa Miyako, todas as contas de um membro da equipe saem juntas. Nomes escritos em chinês ou japonês valem como estão escritos;
   - se o próprio autor da tabela pedir para sair, o espelho dela some inteiro (o nome dele está no crédito e em toda a tabela);
   - uma fonte que vira `denied` ou inativa sai dos espelhos no build seguinte, sem passo manual (o arquivo do espelho é apagado junto com os outros dados dela).
9. **Imagens e links de perfil:** imagens que vivem dentro de uma planilha (as fotos de lugar dos desafios de foto e das caças ao tesouro na Temporada de Noa Miyako) não são copiadas; a linha leva para a aba original. Os links de perfil das equipes (Bilibili, Xiaoheihe), quando a planilha os traz, ficam como crédito aos autores.
10. **Dados:** cada adaptador entrega as tabelas como estão (`AdapterOutput.mirror`), e elas ficam no snapshot da fonte, como o resto (a última leitura boa vale também para o espelho). O build traduz, filtra e liga, e grava `data/generated/mirrors/<fonte>.json`. Quando uma aba não pode ser lida (o adaptador avisa), o espelho mantém a última leitura boa dela, no mesmo lugar, com o aviso "última leitura boa"; uma aba que o autor apagou ou escondeu sai sem aviso. A data de leitura no topo só muda numa leitura de verdade.
11. **Ajudas de leitura do site** (dono, 2026-12-15: *"A legibilidade dos espelhos das tabelas não ficou muito boa. Coloca elementos de cores pra ajudar na identificação das coisas, lista as tunes numericamente também"*): por cima do texto do autor, que continua como ele escreveu, o site desenha:
    - **uma coluna "#"** com o número de cada tune da aba, na ordem do original (uma linha com carro, tunador ou código é uma tune; as linhas extras de tunadores de um carro também). Abas sem tunes (eventos, atualizações, apresentação) não ganham número;
    - **cores pelo tipo da coluna**, reconhecido pelo título em inglês: classe e tier preenchidos com as cores do resto do site (as faixas de volta de LetzeLU, Meta, Offmeta, Decent, Average e Slow, na mesma escala), dificuldade em texto do verde (fácil) ao vermelho (muito difícil), piso em contorno (azul asfalto, marrom terra, verde cross country) e tração em texto. A cor segue a palavra como aparece na página; um valor que não é da lista fica sem cor;
    - **uma barra à esquerda** com a cor do tier em que a linha está, **um tom por carro** (o carro e as linhas extras dele juntos), tunadores em verde-limão, carros em negrito e códigos numa caixa;
    - **colunas mais largas** para textos longos (nomes de tune, observações), com rolagem para o lado em vez de linhas altas, e os títulos de coluna das planilhas em inglês traduzidos (Manufacturer, Power, Weight…).

    Uma legenda no topo de cada espelho explica as cores e o número.

## Alternativas consideradas

- **A página Meta virar a tabela espelhada de Noa Miyako:** evitaria mostrar os mesmos dados em duas páginas, mas o dono preferiu manter a Meta e pôr as tabelas num submenu dela.
- **Só acrescentar colunas à página Meta:** não traz as abas de notícias, a Temporada nem os carros não avaliados, e não serve às outras fontes.
- **Resumir a Apresentação de Noa Miyako e mostrar só a semana ao vivo da Temporada** (a sugestão anterior deste ADR, para não abrir exceção ao ADR-0010, item 5): o dono preferiu traduzir tudo.
- **Espelhar só as fontes `granted`:** deixaria de fora tabelas `public` que já aparecem, picotadas, no resto do site; o dono pediu todas.
- **Copiar as imagens das planilhas:** pesa no site e não é texto nem dado; o link para a aba original basta.

## Consequências

- **Positivas:** quem não lê chinês usa a tabela de Noa Miyako inteira; toda tabela que alimenta o site pode ser conferida no arranjo do autor, com o crédito mais visível; os carros e os tunadores do espelho levam às páginas do site.
- **Negativas:**
  - o site fica maior (os dados gerados dos espelhos e as páginas correspondentes) e o build, um pouco mais lento;
  - cada texto novo em chinês espera a rodada de tradução. A Temporada pesa mais: cerca de 880 linhas e 1.300 textos diferentes hoje, e uma semana nova a cada quinta-feira;
  - a exceção ao ADR-0010, item 5, é um precedente; ela vale só para estes espelhos e para fontes que continuam publicáveis;
  - um autor ou tunador da equipe pode não gostar de ver a tabela inteira aqui. Crédito, link para o original e para cada aba, nenhum download e saída rápida reduzem esse risco.

## Atualizações

- **2026-12-25:** o [ADR-0044](0044-campeonatos-da-comunidade.md) (Proposta) abre uma exceção ao item 1: uma fonte privada (`private: true`) não ganha espelho.
