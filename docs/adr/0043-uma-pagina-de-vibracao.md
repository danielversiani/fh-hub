# 0043. Uma página só para a vibração dos controles

- **Status:** Aceita. O dono viu o desenho em 2026-12-23 e aprovou com uma mudança: *"O saindo de traseira e saindo de frente é bom deixar a pessoa escolher qual motor ela quer que ative. Esquerdo, Direito, ambos... Fora isso está otimo"*. As regras marcadas "sugestão" são escolhas do agente dentro desse desenho.
- **Data:** 2026-12-23
- **Relacionada a:** [ADR-0026](0026-gatilhos-e-vibracao-do-dualsense.md) (DualSense), [ADR-0028](0028-vibracao-do-controle-xbox.md) (amplia o item 4: o cabo de saindo de frente e de traseira passa a ser escolha), [ADR-0035](0035-ajustes-da-vibracao-xbox-pedidos-pelo-dono.md) (os ajustes de cada efeito), [ADR-0038](0038-vibracao-no-tablet-durante-o-streaming.md) (o interruptor geral e o Testar passam a valer para o tablet) e [ADR-0039](0039-escorregamento-aviso-e-perda.md) (os nomes na tela; a regra do escorregamento não muda e continua Proposta).

## Contexto

A vibração estava em duas abas compridas, DualSense e Xbox, com nomes diferentes para a mesma coisa, textos longos em cada linha e os testes longe dos ajustes. O interruptor "Efeitos ao vivo" não valia para o tablet, e o teste de cada efeito também não chegava a ele: o dono mexeu nos ajustes e achou que o tablet os ignorava.

## Decisão

1. **Uma página, "Vibração"** (dono): no alto do cartão da esquerda se escolhe "Xbox e tablet" ou "DualSense".
2. **A foto do controle mostra onde se sente** (dono): a parte que vibra acende na cor de destaque. No Testar, a luz bate junto com os motores. Clicar num gatilho ou num cabo apaga na lista os efeitos que não vibram ali.
3. **Uma linha por efeito, uma aberta por vez** (dono): nome curto, intensidade e interruptor à vista; o resto abre embaixo, com o Testar ao lado do ajuste.
4. **A faixa "pneu firme, aviso, perdeu"** (dono) desenha a partir de quando o efeito avisa. "Sensibilidade" virou "Quando avisar", e "Frequência", no Xbox, "Ritmo das batidas" (sugestão).
   No mesmo dia, o dono pediu que o DualSense tivesse a mesma cara, com a configuração diferente por trás: *"eu não curto tanto a diferença no estilo visual... n teria como ter a mesma linguagem visual, mas a configuração funcionar diferentemente 'por trás do panos'?"*. O DualSense ganhou o mesmo "Quando avisar" com a faixa. A regra e o padrão da vibração dele não mudaram ([ADR-0026](0026-gatilhos-e-vibracao-do-dualsense.md)): o número só move onde ela começa. A escala é sugestão.
5. **Saindo de frente e saindo de traseira têm "Onde sentir"** (dono): cabo esquerdo, cabo direito ou nos dois. O padrão não muda: frente no direito, traseira no esquerdo (sugestão). Se dois efeitos caem no mesmo cabo, vale o mais forte.
6. **"Vibração ligada" para tudo daquele controle** (sugestão). No Xbox, isso inclui o tablet, que antes ignorava o interruptor. A saída do tablet continua com o interruptor dela, e a ligação segue viva: desligada a vibração, o app manda zeros.
7. **O Testar chega também ao tablet** (sugestão), nos efeitos e nos motores.
8. **Os números finos do DualSense** ficam em "Ajuste fino", e a ligação, os testes dos motores e o passo a passo em "Ligação e testes", os dois fechados (sugestão).
9. **O preset em uso** fica no alto da lista; "Atualizar preset" e "Descartar alterações" só aparecem quando algo mudou (sugestão).

## Alternativas consideradas

- **Mudo, "só este" e volume no cabeçalho de cada efeito,** como em programas de vibração para volantes: recusados pelo dono.
- **Manter as duas abas e só encurtar os textos:** os testes continuariam longe dos ajustes, e o que vibra onde continuaria só em palavras.
- **Migrar quem tem o tablet ligado e o interruptor desligado:** a saída do tablet só existe na versão do dono, e o interruptor dele já estava ligado.

## Consequências

- Um ajuste novo de vibração entra como linha dentro de um efeito, com o "i" e a busca de opções juntos.
- Os presets de vibração salvos antes ganham os lugares padrão de saindo de frente e de traseira.
- A foto usa os recortes que o app já tinha (as fotos dos overlays de controle).
- Falta sentir no jogo: a escolha do cabo, o interruptor geral no tablet e os testes chegando a ele.
