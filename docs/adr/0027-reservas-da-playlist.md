# 0027. Usar fontes de reserva para a playlist quando a oficial atrasa ou falha

- **Status:** Aceita (decisão do dono, 2026-12-03)
- **Data:** 2026-12-03

## Contexto

- A playlist vem só da tabela oficial do forza.net ([ADR-0009](0009-playlist-fonte-oficial.md)).
- Em 2026-12-03 começou a Série 8 ("Horizon Holidays"). Às 17:07 UTC, 2 h 37 min depois da virada, a tabela ainda não tinha as linhas dela e dizia "City Life - Spring … through December 3". A página não era editada desde 2026-11-24. O site ficou com a semana antiga, marcada "Encerrada" ([RUNBOOK §1b](../RUNBOOK.md#1b-a-playlist-nova-não-apareceu-no-site)).
- Duas fontes que já temos tinham o que faltava:
  - **o artigo oficial da série** no forza.net (`forza.net/news/forza-horizon-6-series-8`), publicado em 2026-11-30. Ele traz o nome da série e as datas de cada estação, como "Earn 15 PTS during the Summer season on the 'Horizon Holidays' Festival Playlist Series. Available from December 3 – December 10". As Séries 5, 6 e 7 seguem o mesmo padrão. **Não traz a lista de eventos;**
  - **a planilha de LogikJ** (fonte `logikj-playlist`, permissão `granted`, [ADR-0020](0020-recomendacoes-do-forza-paddock.md)) já tinha a aba "Series 8 Summer". Cada evento vem com tipo, piso, nome e restrição (ex.: "The Trial (Road) - Sleighing · Modern Rally - Class B"), seguido dos carros que ele recomenda.
- **Quando cada fonte sai:**
  - o forza.net costuma publicar a **série inteira de uma vez**: as 4 semanas da City Life já estavam na tabela em 2026-11-08;
  - LogikJ cria **uma aba por semana**, por volta da quinta da virada: Winter apareceu na primeira sincronização depois da virada (2026-11-19 21:39 UTC), Spring também (2026-11-26 19:03 UTC).
  - Por isso, o atraso que mais pesa é o do forza.net **na estreia de uma série**. Dentro de uma série, as linhas já existem, e o site acha a semana certa pelas datas ([PR #2](https://github.com/danielversiani/fh-hub/pull/2), `liveSeason`).
- **O que LogikJ cobre:** só os eventos que pedem carro. Na City Life - Spring foram 8: o desafio semanal, The Trial, 3 campeonatos, Time Attack, Speed Zone e Speed Trap. A tabela oficial tinha 20 itens; os outros 12 eram desafios diários, foto, caça ao tesouro, recompensas e online. Ele também escreve alguns nomes do seu jeito ("Beamer Me Up" para "Beam Me Up").
- **Regra do dono (2026-12-03):** "Esses dois ou outros podem entrar como backup caso a fonte oficial falhe ou atrase. Depois continuar vendo a fonte oficial e atualizar a página caso haja discrepância. A página oficial leva preferência."

## Decisão

1. **A tabela oficial do forza.net continua sendo a fonte da playlist e sempre vence.** Uma semana que existe na tabela oficial usa só a tabela oficial: eventos, restrições, rotas e recompensas.
2. **Reservas, nesta ordem, só para uma semana que a tabela oficial não tem** (atrasou, ou a fonte falhou e não há último dado bom daquela semana):
   1. **artigo oficial da série** no forza.net: nome da série e datas de cada estação. Mesmo site oficial, permissão `not-required`;
   2. **planilha de LogikJ**, aba "Series &lt;n&gt; &lt;estação&gt;": os eventos que pedem carro, com tipo, piso, nome e restrição (classe e tipo de carro, ou o carro exigido). Permissão `granted`, já usada para o "Recomendado por LogikJ".

   Uma semana usa os eventos de **uma fonte só**, sem misturar listas.
3. **Outras reservas podem entrar depois**, abaixo dessas e com a mesma regra, cada uma com uma ficha em [DATA_SOURCES.md](../DATA_SOURCES.md) e uma permissão que deixe publicar ([ADR-0016](0016-fontes-publicas-com-opcao-de-saida.md)). Candidatas, sem implementação agora:
   - a aba semanal da tabela de Noa Miyako (nomes em chinês, mais difíceis de casar);
   - a leitura da tela da Festival Playlist pelo app, no PC do dono ([ADR-0025](0025-app-de-overlays-no-jogo.md));
   - o preenchimento à mão do plano B do [ADR-0009](0009-playlist-fonte-oficial.md) (`data/manual/playlist-override/`).
4. **O site avisa quando a semana é provisória.** Na página da playlist e no início, vem o aviso: "Eventos provisórios, da planilha de LogikJ. A tabela oficial do forza.net ainda não saiu; o site troca sozinho quando ela sair", com o link e o crédito. Só com o artigo, aparecem o nome da série, a estação, as datas e "os eventos aparecem quando forem publicados".
5. **As sugestões do Forza Paddock funcionam igual** nos eventos provisórios: as mesmas regras ([CURATION.md](../CURATION.md)), sobre a restrição lida da planilha. Os carros de LogikJ continuam aparecendo só como "Recomendado por LogikJ".
6. **O site continua conferindo a fonte oficial.** A vigia da virada ([ARCHITECTURE §5](../ARCHITECTURE.md#5-agendamentos)) só para quando a tabela oficial tiver a semana, e não quando um reserva a trouxer. Depois da virada, cada leitura de 30 min também lê os reservas.
7. **Quando a tabela oficial sai, ela substitui a semana provisória inteira**, na próxima sincronização:
   - eventos que faltavam entram, nomes e restrições passam para os oficiais, e o aviso some;
   - as diferenças entre o reserva e o oficial ficam registradas em `data/review/playlist-backup-diff.json`, para medir a qualidade de cada reserva;
   - um link para um evento provisório (`/playlist/#<evento>`) pode deixar de apontar para o evento, porque o nome oficial pode mudar o endereço. A página abre do mesmo jeito.
8. **Nada de servidores do jogo:** nenhum reserva lê APIs internas, o Creative Hub ou rankings.

## Alternativas consideradas

- **Só esperar o forza.net** (com a vigia do PR #2): é o mais simples, mas na estreia da Série 8 o site ficou horas com a semana antiga.
- **Usar a planilha de LogikJ como fonte principal:** ela é rápida, mas depende de uma pessoa, cobre só os eventos com carro e traz as escolhas dele embutidas (motivo do ADR-0009). Fica como reserva.
- **Tabela de Noa Miyako como primeira reserva:** os nomes em chinês exigem casar evento por evento. Fica como candidata.
- **Sites que copiam a playlist:** já descartados no ADR-0009 (fonte secundária, atraso e direitos).
- **Ler a tela do jogo com o app:** é a fonte mais direta, mas depende de alguém abrir a tela toda semana, e o OCR precisa de conferência. Fica como candidata.
- **APIs ou servidores do jogo:** proibidos.

## Consequências

- **+** Na estreia de uma série, a semana nova aparece no dia da virada, mesmo com o forza.net atrasado.
- **+** O forza.net continua sendo a referência, e a troca para o oficial é automática.
- **+** O registro das diferenças mostra se um reserva merece confiança.
- **−** Uma semana provisória é incompleta: sem desafios diários, foto, caça ao tesouro, recompensas e rotas.
- **−** Depende do ritmo e do formato da planilha de LogikJ. Se ele mudar o layout, a aba é ignorada com aviso, como hoje.
- **−** Mais código: o leitor da planilha passa a ler a coluna de restrição; o interpretador de restrições aceita "Class B"; há um leitor novo para o artigo e um campo novo nos dados da temporada (`DATA_MODEL.md`).
- **−** Mais leituras perto da virada (o artigo e a planilha de LogikJ a cada 30 min, só enquanto o oficial estiver atrasado).
- **Cortesia:** a planilha de LogikJ já está liberada (`granted`), mas vale contar a ele que os eventos dela aparecem como reserva, com crédito.

## Atualizações

- **2026-12-03, implementação** (nada muda na decisão):
  - **Artigo da série:** fonte nova `forza-series`. O endereço muda a cada série (`news/forza-horizon-6-series-<n>`), então a leitura parte da última série vista e sobe até o forza.net responder 404. Ela guarda só o artigo mais novo.
  - **Semanas da planilha de LogikJ:** a fonte `logikj-playlist` passa a ler também a coluna "Restrictions / Car Type" e a escrever a restrição no formato do forza.net ("Class B" → "B Class", "90's" → "1990s", "(A Class)" → "- A Class"). Uma aba "WIP" serve enquanto a semana não tem a aba final. As rotas ficam de fora, porque LogikJ abrevia os nomes.
  - **Montagem** (`pipeline/build/playlist-backups.ts`): só entram semanas **depois** da última da tabela oficial. Sem o artigo, a semana começa no fim da anterior e dura 7 dias. O campo `backup` da temporada diz de onde vieram as datas e os eventos ([DATA_MODEL](../DATA_MODEL.md#playlistseason-e-playlistevent)). Os time attacks ganham o "Time Attack" que o forza.net põe no nome.
  - **Registro das diferenças:** em vez de acumular, `data/review/playlist-backup-diff.json` é recalculado a cada sync para todas as semanas que os dois têm, porque LogikJ guarda as abas antigas. Na primeira leitura (Séries 1 a 7), saíram 59 diferenças: nomes escritos do jeito dele, grupos de carro com outro nome ("Total Buggies and Total Offroad") e eventos sem nome.
  - **Vigia:** `pnpm playlist:watch` passa a responder `idle`, `watch` ou `late`. Em `late`, as leituras de 30 min também leem `forza-series` e `logikj-playlist`.
  - **Primeiro uso real:** por volta de 01:45 UTC de 2026-12-04, o forza.net ainda não tinha a Série 8. A montagem deu a semana "Horizon Holidays - Summer" (3 a 10 de dezembro), com 8 eventos de LogikJ, todas as restrições entendidas, sugestões do Forza Paddock e os recomendados de LogikJ. As outras 3 semanas da série apareceram só com nome e datas.
