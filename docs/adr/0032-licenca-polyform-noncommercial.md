# 0032. A licença do projeto: código não comercial, textos e imagens reservados

- **Status:** Aceita (o dono escolheu em 2026-12-05)
- **Data:** 2026-12-05
- **Relacionada a:** [ADR-0010](0010-politica-de-fontes.md) (o que é de terceiros e como aparece), [ADR-0016](0016-fontes-publicas-com-opcao-de-saida.md) (fontes publicadas) e [ADR-0025](0025-app-de-overlays-no-jogo.md) (o app distribuído no GitHub).

## Contexto

Até 2026-12-05, o repositório não tinha licença. Sem licença, a lei trata o código como "todos os direitos reservados": qualquer pessoa pode ler o código no GitHub, mas não tem permissão para usar, mudar ou redistribuir. Mesmo assim, a página do app dizia "Código aberto no GitHub".

O dono perguntou em 2026-12-05: _"a gente tem no projeto do github algo sobre licença de uso, direitos autorais, etc? Pq tem muita coisa que a gente usa e coloca referência, mas tem muitas outras coisas que foi adaptado e desenvolvido aqui"_.

Foram oferecidas quatro opções: MIT, GPL-3, "todos os direitos reservados" com o código à vista, e PolyForm Noncommercial. A sugestão do agente foi a GPL-3. O dono escolheu a PolyForm Noncommercial, pela filosofia do projeto: _"Compartilhar conhecimento, mas manter o aspecto não comercial"_.

No mesmo dia, o dono decidiu mais duas coisas:
- o direito autoral fica em nome de **danielversiani**, o nome que o projeto já usa no GitHub e no Pix;
- os textos, guias e imagens próprios do site ficam com **todos os direitos reservados**.

O repositório mistura coisas de donos diferentes:
- o código, escrito no projeto;
- textos e imagens próprios, como os guias, as páginas do site e os prints do app;
- dados das fontes, que são dos tunadores e das planilhas ([ADR-0016](0016-fontes-publicas-com-opcao-de-saida.md));
- informações da Forza Wiki, sob CC BY-SA;
- conteúdo e marcas do jogo, da Microsoft, da Playground e dos fabricantes;
- bibliotecas e fontes tipográficas de terceiros, cada uma com a sua licença.

## Decisão

1. **Código:** [PolyForm Noncommercial 1.0.0](https://polyformproject.org/licenses/noncommercial/1.0.0), no arquivo [`LICENSE.md`](../../LICENSE.md), com o texto oficial sem mudanças.
   - O aviso obrigatório é a linha `Required Notice: Copyright danielversiani (https://forzapaddock.racing)`. Quem redistribuir o código tem que levar junto essa linha e a licença.
   - "Código" é tudo o que faz o projeto funcionar: o site (`src/`), a coleta de dados (`pipeline/`), o Worker (`worker/`), o app para Windows (`app/`), os scripts (`tools/`, `.github/`), os testes e a documentação técnica (`docs/`, READMEs).
   - O que a licença permite: uso pessoal, estudo, pesquisa, testes, hobby e uso por organizações sem fins lucrativos (escolas, entidades beneficentes, órgãos públicos). Nesses usos, a pessoa pode rodar, mudar e redistribuir o código.
   - O que ela não permite: uso comercial. Para isso, é preciso autorização do titular.
2. **Textos, guias e imagens próprios:** todos os direitos reservados ao titular.
   - Entram aqui os guias (`src/content/`), os textos das páginas do site, as imagens de `public/` feitas no projeto (os prints do app, as imagens do cenário, o logo), os relatórios (`reports/`, `research_notes/`) e os textos da curadoria.
   - Citar um trecho com crédito e link é bem-vindo. Para reaproveitar mais do que isso, é preciso pedir.
   - Parte desses textos fica dentro de arquivos de código, como `src/i18n/` e `src/lib/legal.ts`. A licença do código cobre o código em volta, não o texto editorial.
3. **O que não é nosso** fica fora das duas regras e continua com os seus donos:
   - os dados das fontes, que pertencem aos autores, como diz a página Uso de dados;
   - as informações da Forza Wiki, sob CC BY-SA;
   - o conteúdo do jogo (nomes, capturas de tela, vídeos do jogo) e as marcas, usados sob as regras de uso de conteúdo da Microsoft;
   - as bibliotecas e fontes tipográficas, com as próprias licenças (`package.json`, [`app/THIRD_PARTY_NOTICES.md`](../../app/THIRD_PARTY_NOTICES.md)).
4. **Onde isso aparece:**
   - o topo do `LICENSE.md`, com o escopo em PT-BR e em inglês;
   - a seção "Licença" do README;
   - uma seção na página **Uso de dados** do site (`/legal/`);
   - no rodapé de todas as páginas, a linha "© 2026 danielversiani · Licença", com um link para essa seção (o dono aprovou a versão curta em 2026-12-05);
   - o campo `license` do `package.json`;
   - a página do app, onde "Código aberto no GitHub" passa a ser só "Código no GitHub";
   - no app, uma página **Sobre e licenças**, que entra na próxima beta.
5. **Contribuições:** quem manda um PR licencia a contribuição nos mesmos termos do código ([`CONTRIBUTING.md`](../../CONTRIBUTING.md)).

## Alternativas consideradas

- **MIT:** a mais simples e a mais aberta. Não serve à filosofia do dono, porque deixa qualquer pessoa vender o código ou um app feito com ele.
- **GPL-3** (a sugestão do agente): obriga quem redistribui a abrir o código, mas permite uso comercial. O dono quer o oposto.
- **Todos os direitos reservados, com o código à vista:** protege mais, mas ninguém poderia estudar, mudar ou reaproveitar o código, nem para hobby. Isso vai contra o "compartilhar conhecimento".
- **Creative Commons BY-NC para o código:** a própria Creative Commons não recomenda as licenças dela para software. A PolyForm foi escrita para software e cobre também patentes e redistribuição.
- **Uma licença CC também para os textos e imagens:** o dono preferiu deixar os textos e imagens com todos os direitos reservados.

## Consequências

- O projeto deixa de poder dizer "código aberto" ou "open source" sem ressalva. A PolyForm Noncommercial não é uma licença "open source" pela definição da OSI, porque proíbe uso comercial. Basta dizer "código no GitHub": a restrição fica na página Uso de dados, que o rodapé liga, e no próprio LICENSE.md.
- O GitHub pode não reconhecer a licença na lateral do repositório e mostrar "Other" ou "View license". O arquivo continua valendo.
- O titular não fica preso à licença. Ele pode receber doações, vender, dar outra licença a alguém ou trocar de licença no futuro. Uma troca não tira de quem já pegou o código os direitos que recebeu antes.
- As contribuições de outras pessoas entram pela mesma licença. Se um dia o dono quiser usar comercialmente um código que outra pessoa escreveu, vai precisar da permissão dela. Hoje, todo o código veio do projeto. Se isso mudar, dá para adotar um termo de contribuição que dê ao titular o direito de usar contribuições também fora da licença. Isso exigiria um ADR novo.
- O código antigo, de antes de 2026-12-05, estava sem licença e passa a seguir a mesma, porque o titular é o mesmo.
- Os dados de terceiros continuam seguindo o [ADR-0016](0016-fontes-publicas-com-opcao-de-saida.md): a licença do código não dá a ninguém direito sobre as tunes e planilhas.
- Texto informativo, não é parecer jurídico.
