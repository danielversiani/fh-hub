# 0044. Campeonatos da comunidade

- **Status:** Proposta (no ar só em endereço não listado, para o organizador avaliar; o que não está entre aspas é sugestão do agente)
- **Data:** 2026-12-25

## Contexto

O dono pediu a seção: _"Vamos começar a montar a sessão de campeonatos personalizados baseados nas corridas do wrong hand drive. Não só o de underground racing, mas as outras também."_ É o módulo M13 do [PRODUCT.md](../PRODUCT.md). Para que serve, nas palavras dele: _"um suporte pra quem quer sair do corriqueiro do jogo e experimentar algo diferente, temático, com carros balanceados e pistas customizadas pensadas pra esses carros"_.

O material é do Wrong Hand Drive (WHD): a planilha pública da Underground Racing League (`whd-url`, já no site), uma planilha pessoal que ele mandou ao dono para o projeto (`whd-cups`) e os comandos públicos do canal dele na Twitch (as regras da Hot Potato). Sobre a planilha pessoal, o dono: _"ele compartilhou comigo pro projeto, mas não é pra ficar público"_.

## Decisão

1. **Uma seção "Campeonatos"**, com uma página por campeonato: o que é, regras, carros com foto, códigos de tune e pintura, carros da polícia e pistas. Os códigos são botões de copiar. É a **última aba** do menu (dono).
2. **Destaque ao organizador e créditos** (dono): "Apresentado por Wrong Hand Drive" no alto, com os canais dele, e quem ajudou nas tunes e nas pistas. Os nomes vêm das planilhas e de `tuners` em `championships.yaml`.
3. **Endereço não listado por enquanto** (dono: _"publica em uma página "secreta" por enquanto pra eu poder mostrar pra ele"_): `CHAMPIONSHIPS_PATH` em `src/lib/site.ts`, com `noindex`, fora do mapa do site, do `llms.txt` e do menu das outras páginas. **Para lançar:** renomear as pastas em `src/pages/` e `public/` e a constante, mostrar a aba em todas as páginas, tirar o `noindex` e devolver a seção ao mapa do site e ao `llms.txt`.
4. **Fonte privada** (`private: true` em `sources.yaml`): o endereço da planilha pessoal nunca entra no repositório. A sincronização o lê da variável de ambiente `SHEET_WHD_CUPS`; sem ela, vale a última leitura. A fonte não aparece em Status das fontes nem em Uso de dados, e as mensagens de erro saem sem o endereço.
5. **Exceção ao [ADR-0037](0037-espelho-das-tabelas-das-fontes.md), item 1:** uma fonte privada não ganha espelho. A `whd-url` continua com o dela.
6. **Uma copa só aparece quando está pronta:** pelo menos dois carros, todos com código de tune. As outras entram sozinhas na sincronização seguinte ao último código, e o site não as anuncia antes.
7. **Textos nossos em `data/manual/championships.yaml`:** resumo, regras com as nossas palavras ([ADR-0010](0010-politica-de-fontes.md), item 5), dificuldade e duração das pistas. Um campeonato novo na planilha aparece só com o nome até alguém escrever o texto. Um campeonato só de regras (Hot Potato) existe só nesse arquivo.
8. **O pacote completo em cada campeonato** (dono: _"Quando clicar em um campeonato tem que ter o pacote todo. Carros, tunes, liveries e pistas."_): o que o organizador divulga fora das planilhas entra em `cars` e `tracks` de `championships.yaml`. As fotos dos carros pintados e os mapas das pistas vêm de imagens do jogo feitas pelo organizador para o campeonato, em `public/championships-6w2k/<id>/` (`<carro>.webp`, ou `<código da tune>.webp` quando o mesmo carro tem várias pinturas, e `<código da pista>.webp`), recortadas sem os títulos e os logotipos; sem foto, vale a do carro do jogo ([ADR-0013](0013-miniaturas-dos-carros.md)).
9. **Sem arte de terceiros:** personagens, filmes e outros jogos aparecem só como nome, sem capas nem logotipos. O **letreiro do próprio evento**, feito pelo organizador, entra no lugar do nome (dono: _"Seria legal tbm separar a logo do evento é usar no site"_): `logo.webp` na pasta do campeonato, recortado do fundo; o nome fica no texto alternativo.
10. **A série Underground vem primeiro, separada das outras** (dono: _"Vamos deixar o underground racing series em primeiro lugar e separado dos demais campeonatos"_): `featured: true`. Na página dela, "Como jogar" e "Polícia" (com regras próprias, `copRules`, e os carros) ficam antes e fora da lista de carros. Com mais de 30 carros, a lista vira linhas finas com miniatura, separadas por tema.
11. **O opt-out vale aqui:** a linha de um tunador ou criador de pista que pediu para sair some ([ADR-0016](0016-fontes-publicas-com-opcao-de-saida.md)); se for o organizador, somem os campeonatos dele.

## Alternativas consideradas

- **Mostrar as copas em preparação:** encheria a página, mas anunciaria planos do WHD antes dele.
- **Copiar os dados à mão para um arquivo nosso:** não acompanharia as trocas de código, comuns enquanto o ritmo dos carros é acertado.
- **Pôr o endereço da planilha em `sources.yaml`, como nas outras fontes:** o repositório é público e a planilha é pessoal.

## Consequências

- O endereço não listado não é um segredo de verdade: o repositório é público, e quem procurar acha a página e os códigos das copas prontas. A planilha, não.
- A sincronização agendada só acompanha a planilha pessoal depois que o dono guardar o endereço no segredo `SHEET_WHD_CUPS` do GitHub.
- Com sete abas ou mais, em telas com menos de 520 px, a seção aberta mostra o ícone aceso no lugar do nome.
- Outros organizadores entram com uma fonte nova e um bloco em `organizers`.
