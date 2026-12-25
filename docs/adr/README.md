# Registros de Decisão de Arquitetura (ADRs)

Um ADR registra **uma** decisão importante: o contexto, o que foi decidido, as alternativas descartadas e as consequências.
Eles explicam o *porquê* do projeto ser como é. Ver [ADR-0001](0001-registrar-decisoes-com-adrs.md).

## Índice

| # | Decisão | Status |
|---|---|---|
| [0001](0001-registrar-decisoes-com-adrs.md) | Registrar decisões de arquitetura com ADRs | Aceita |
| [0002](0002-site-estatico-sem-banco.md) | Site estático, sem banco de dados na v1 | Aceita |
| [0003](0003-astro-typescript.md) | Astro + TypeScript como stack | Aceita |
| [0004](0004-github-como-fonte-da-verdade.md) | GitHub como fonte da verdade de código e dados | Aceita (público vs. privado pendente) |
| [0005](0005-pipeline-adaptadores.md) | Pipeline com adaptadores por fonte e "último dado bom" | Aceita |
| [0006](0006-identidade-canonica.md) | Identidade canônica de carros, tunadores e tunes | Aceita |
| [0007](0007-i18n.md) | PT-BR + EN com rotas por idioma | Aceita |
| [0008](0008-curadoria-regras-e-ia.md) | Curadoria por regras + camada de IA via Pull Request | Aceita |
| [0009](0009-playlist-fonte-oficial.md) | Festival Playlist a partir da fonte oficial, com curadoria própria | Aceita (substituída em parte por 0027) |
| [0010](0010-politica-de-fontes.md) | Política de fontes: crédito, autorização e remoção | Substituída em parte por 0016 |
| [0011](0011-idioma-docs-e-codigo.md) | Documentação em PT-BR, código em inglês | Aceita |
| [0012](0012-hospedagem-cloudflare-pages.md) | Hospedagem no Cloudflare Pages com deploy limitado | Aceita |
| [0013](0013-miniaturas-dos-carros.md) | Miniaturas dos carros a partir da Forza Wiki, sob as regras de conteúdo da Microsoft | Aceita |
| [0014](0014-traducao-dos-textos-das-fontes.md) | Traduzir os textos das fontes com uma memória de tradução revisada por PR | Aceita |
| [0015](0015-pre-lancamento-com-todas-as-fontes.md) | Pré-lançamento público com todas as fontes, enquanto as autorizações são pedidas | Substituída por 0016 |
| [0016](0016-fontes-publicas-com-opcao-de-saida.md) | Publicar fontes públicas com crédito, e tirar quem pedir para sair | Aceita |
| [0017](0017-ranking-proprio-e-alternativas.md) | Ranking próprio a partir de todas as fontes, com destaque para as alternativas ao meta | Aceita |
| [0018](0018-cerebro-desligado.md) | Marcar tunes fortes demais e fáceis demais como "Cérebro desligado" | Aceita |
| [0019](0019-mundo-animado-e-modo-pista.md) | Mundo animado de blocos (modo pista) com um modo normal | Substituída pelo 0041 |
| [0020](0020-recomendacoes-do-forza-paddock.md) | Recomendações do Forza Paddock, escala de dificuldade de 6 níveis e recomendações por evento | Aceita (substituída em parte por 0033) |
| [0021](0021-pistas-pela-telemetria.md) | Páginas de pista a partir da telemetria do jogo | Aceita (substituída em parte por 0025) |
| [0022](0022-busca-e-assistentes-de-ia.md) | Abrir o site para buscadores e assistentes de IA | Aceita |
| [0023](0023-esbocos-de-pista-pelo-mapa.md) | Esboçar as pistas ainda não gravadas a partir do mapa, com traçados calculados | Aceita |
| [0024](0024-secao-de-guias-para-iniciantes.md) | Seção de Guias: a trilha que o jogo não dá ao iniciante | Aceita |
| [0025](0025-app-de-overlays-no-jogo.md) | Criar o app Forza Paddock para Windows, com overlays sobre o jogo | Aceita |
| [0026](0026-gatilhos-e-vibracao-do-dualsense.md) | Controlar os gatilhos e a vibração do DualSense direto pelo app | Aceita |
| [0027](0027-reservas-da-playlist.md) | Usar fontes de reserva para a playlist quando a oficial atrasa ou falha | Aceita |
| [0028](0028-vibracao-do-controle-xbox.md) | Controlar os quatro motores do controle Xbox pelo app | Aceita (substituída em parte por 0034; item 4 ampliado por 0035) |
| [0029](0029-fantasma-minimapa-e-setores.md) | O fantasma em todos os overlays, o minimapa e os setores | Aceita |
| [0030](0030-overlay-de-proximas-corridas.md) | O overlay de próximas corridas | Aceita |
| [0031](0031-secao-de-setores-e-fantasmas.md) | Uma seção do LABS para setores, consistência e fantasmas | Proposta (o nome e o lugar já decididos: Treino › Setores, pelo ADR-0036) |
| [0032](0032-licenca-polyform-noncommercial.md) | A licença do projeto: código não comercial, textos e imagens reservados | Aceita |
| [0033](0033-preencher-a-planilha-pelo-app.md) | Preencher a planilha do Forza Paddock pelo app do dono | Aceita |
| [0034](0034-vibracao-xbox-pelo-relatorio-do-controle.md) | Vibrar o controle Xbox pelo relatório de vibração, reenviado rápido | Aceita |
| [0035](0035-ajustes-da-vibracao-xbox-pedidos-pelo-dono.md) | Ajustar a vibração do Xbox: aviso de troca no controle todo, intensidade e frequência em cada efeito | Aceita (detalhes sugeridos aguardam o teste no jogo) |
| [0036](0036-aba-de-treino-com-avisos-em-audio.md) | Aba de treino com avisos em áudio, dicas da pista e recordes | Aceita (o que está marcado como sugestão segue como sugestão); etapa 0 construída em 2026-12-13, não vista no jogo |
| [0037](0037-espelho-das-tabelas-das-fontes.md) | Espelho traduzido de cada tabela que entra no site | Aceita |
| [0038](0038-vibracao-no-tablet-durante-o-streaming.md) | Vibração completa do controle no tablet durante o streaming, por um app Android pequeno | Aceita (escopo (a), só o app de vibração; o que é sugestão segue como sugestão) |
| [0039](0039-escorregamento-aviso-e-perda.md) | Separar o aviso da perda nas vibrações de escorregamento do Xbox e do tablet | Proposta (em teste desde 2026-12-17; o DualSense não muda; perguntas E1 a E6 em aberto) |
| [0040](0040-velocimetros-de-luz-com-skia.md) | Velocímetros de luz desenhados com a Skia | Aceita |
| [0041](0041-vidro-e-luz-por-baixo.md) | Identidade "vidro e luz por baixo", sem o mundo animado | Aceita |
| [0042](0042-condicao-da-pista-e-tunagem-em-cada-volta.md) | Condição da pista e tunagem em cada volta | Aceita |
| [0043](0043-uma-pagina-de-vibracao.md) | Uma página só para a vibração dos controles | Aceita |
| [0044](0044-campeonatos-da-comunidade.md) | Campeonatos da comunidade: a seção, o que o site lê da planilha do WHD e quando uma copa aparece | Proposta (aguarda o dono) |

## Como escrever um novo ADR

1. Copie o modelo abaixo para `NNNN-titulo-curto.md` (próximo número livre).
2. Status inicial: **Proposta**. Vira **Aceita** quando o dono do produto aprova.
3. ADRs não são reescritos. Se uma decisão mudar, crie um ADR novo e marque o antigo como **Substituída por NNNN**.
   Fatos de implementação que **não mudam** a decisão (ex.: uma investigação prevista no próprio ADR foi concluída) podem ser acrescentados numa seção final **Atualizações**, com data.
4. Atualize o índice acima.

```markdown
# NNNN. Título no imperativo

- **Status:** Proposta | Aceita | Substituída por NNNN | Rejeitada
- **Data:** AAAA-MM-DD

## Contexto
Qual problema ou força motivou a decisão? Que fatos são relevantes?

## Decisão
O que foi decidido, de forma direta.

## Alternativas consideradas
- **Alternativa A:** por que não.

## Consequências
O que fica mais fácil, o que fica mais difícil, que riscos assumimos.
```
