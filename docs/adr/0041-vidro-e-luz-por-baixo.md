# 0041. Identidade "vidro e luz por baixo", sem o mundo animado

- **Status:** Aceita (dono, 2026-12-22: _"Aprovo"_, depois de ver o site real nesta identidade)
- **Data:** 2026-12-22

## Contexto

O dono quis trocar a identidade visual do site e do app. A partir de imagens de referência, definiu a direção em 2026-12-22: um menu que se move e se transforma, _"puxando junto o que vai estar no conteúdo"_; o fundo cinza-esverdeado no site e no app; vidro fosco; e uma luz por baixo como elemento de destaque. Sobre o conceito clicável: _"Conceitualmente ficou bom, estamos na direção certa"_.

Aplicado ao site real, o conceito não combinou com o mundo de blocos do [ADR-0019](0019-mundo-animado-e-modo-pista.md) atrás das páginas. O dono decidiu, no mesmo dia: _"Por enquanto acho que vamos tirar o mundo animado do site. O conceito é legal, mas está infantil demais."_

## Decisão

1. **O mundo animado sai do site** (decisão do dono, "por enquanto"), com o modo pista, o modo normal, o botão do menu e a torre da página inicial. A página inicial passa a ser uma página comum. O código sai do repositório e continua no histórico do Git (`src/world/`, último commit em `main` antes deste ADR). As pistas 3D do Lab e a análise 3D do app não mudam.
2. **Quatro materiais** (sugestão do agente, a partir das referências do dono):
   - **fundo:** degradê cinza-esverdeado com o desenho discreto de uma pista;
   - **vidro fosco:** o menu e o painel da página, uma peça só;
   - **bloco escuro opaco:** cartões, tabelas, códigos e o item escolhido;
   - **luz por baixo:** só no que está escolhido, na ação principal e na busca em uso. Nunca é o único sinal.
3. **O menu do site é uma aba que faz parte do painel.** Ela desliza até a página nova, e o conteúdo entra pelo mesmo lado. No celular, as abas fechadas viram ícones. Quem pede menos movimento ao sistema vê a troca direta.
4. **O vidro é desenhado com o próprio fundo desfocado**, recortado pelo contorno, sem `backdrop-filter`. O painel tem o tamanho da janela, por maior que seja a página.
5. **Cores:** o verde-limão continua sendo o destaque. Roxo não vira luz, porque no app é só do fantasma ([ADR-0029](0029-fantasma-minimapa-e-setores.md)).
6. **No app**, a mesma linguagem, com o menu na lateral, desenhada com o Skia. A implementação vem depois, em etapas.

Este ADR substitui o [ADR-0019](0019-mundo-animado-e-modo-pista.md) inteiro, inclusive o visual de cantos retos e sombras duras do item 5.

## Alternativas consideradas

- **Mundo animado só na página inicial:** foi a recomendação do agente; o dono preferiu tirar.
- **Mundo atrás do vidro em todas as páginas:** dois estilos disputando a atenção, e desfocar uma cena animada custa caro.
- **Luz em todo filtro marcado:** com três fileiras em "Todos", tudo acendia e nada se destacava. "Todos" fica marcado sem luz.

## Consequências

- **Positivas:** uma linguagem só para site e app; o site fica mais leve (sai o 3D de fundo e as imagens paradas); menos código para manter.
- **Negativas:** o site perde a página inicial em volta de pista; o contorno do menu depende de JavaScript (sem ele, o menu continua funcionando, sem o painel de vidro recortado).
- **Imagem de compartilhamento:** `public/og.jpg` refeita nesta identidade, a partir de `scripts/og.html`.

## Atualizações

- **2026-12-23, pedidos do dono ao mandar implementar no site:** as escolhas do Meta (as tabelas e as seções) ficam **todas à vista, em quantas linhas for preciso**, sem barra de rolagem para o lado; e os cards de novidades têm **todos o mesmo tamanho**, sem o card grande. Em telas de até 1024 px, a fileira das seções do Meta fica no alto da página em vez de acompanhar a rolagem, porque ocuparia boa parte da tela (sugestão do agente). Na página Tunes, no celular, cada fileira de filtros continua deslizando com o dedo, porque ela acompanha a página.
