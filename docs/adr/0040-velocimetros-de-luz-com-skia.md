# 0040. Velocímetros de luz desenhados com a Skia

- **Status:** Aceita. O dono mandou levar os modelos ao app em 2026-12-20 (*"Implementa no app primeiro pra eu começar a testar no jogo"*) e deixou os detalhes com o agente (*"Não precisa confirmar comigo os detalhes, confio em vc."*). A biblioteca e a forma de embuti-la são escolhas do agente.
- **Data:** 2026-12-20
- **Relacionada a:** [ADR-0025](0025-app-de-overlays-no-jogo.md) (o app num `.exe` só, sem instalar nada), [ADR-0029](0029-fantasma-minimapa-e-setores.md) (roxo é a cor do fantasma), [ADR-0032](0032-licenca-polyform-noncommercial.md) (a licença).

## Contexto

O dono escolheu, de uma série de imagens, velocímetros feitos de luz translúcida: brilho que soma na imagem, sombra suave atrás, degradês ao longo de um traço, inclinação em 3D. Eles foram desenhados e aprovados numa maquete em página web. O app desenha tudo com a GDI+ do Windows, que não tem desfoque, nem soma de luz, nem perspectiva. Imitar isso à mão sairia lento e diferente do que ele aprovou.

## Decisão

1. **Só os velocímetros de luz usam a [SkiaSharp](https://github.com/mono/SkiaSharp) 3.119.4** (licença MIT; a Skia, do Google, é BSD). É a mesma família de desenho do navegador, então o que a maquete faz tem correspondente direto. O resto do app continua na GDI+.
2. **O desenho é feito pelo processador,** numa imagem que a GDI+ só copia para a caixa. Nada disputa a placa de vídeo com o jogo por uma segunda via, e a tela e o OBS recebem a mesma imagem.
3. **Continua um `.exe` só.** A parte gerenciada vai como recurso e é carregada na memória; a nativa (11,6 MB, compactada dentro do `.exe`) é gravada uma vez em `%LOCALAPPDATA%\ForzaPaddock\skia\<versão>\`, como o app já faz com a peça do WebView2.
4. **Sem ela, o app segue.** Num Windows de 32 bits ou ARM, ou se a peça não puder ser gravada ou carregada, os modelos de luz somem da galeria e um que estivesse em uso aparece como o primeiro estilo pronto.
5. **O efeito 3D é opção por velocímetro,** desligado de fábrica nos modelos em que a maquete o desliga, com o aviso "Usa mais recursos do computador" (pedido do dono).

## Alternativas consideradas

- **GDI+ com imagens prontas:** rápida, mas as cores livres, os degradês e o 3D exigiriam guardar imagens demais, e o resultado não seria o da maquete.
- **Direct2D:** também faria o brilho, pela placa de vídeo. Seria outra forma de desenhar, com mais código próprio, e disputaria a placa com o jogo.
- **Uma página web por cima do jogo (WebView2):** reaproveitaria a maquete como está, mas um navegador aberto durante a corrida custa mais memória e processador do que o app inteiro.

## Consequências

- O `.exe` fica maior (o número está abaixo, em Medições).
- Entra uma dependência a acompanhar. Trocar de versão troca o nome da pasta da peça nativa, então um arquivo velho nunca é usado.
- Um modelo novo é uma classe nova em `Speedo/Light/`, com as mesmas peças e ajustes dos outros.

## Medições

Medido em 2026-12-20, na versão de teste do dono. O processador estava com 10% a 36% de uso por outros programas.

- O `.exe` passou de 8,3 MB para 17,5 MB.
- O tempo por quadro foi medido com `--preview-speedo <pasta> light`, no tamanho que cada modelo tem numa tela de 3440 px de largura. São 4 segundos da volta de demonstração a 60 quadros por segundo, e a tabela mostra a média de cada um:

| Modelo | Plano | 3D |
|---|---|---|
| Arco com caixa | 7,7 ms | 17,1 ms |
| Moldura de luz | 6,5 ms | 13,8 ms |
| Barra dobrada | 6,2 ms | 12,9 ms |
| Monocelha | 6,4 ms | 12,9 ms |
| Anel de fios | 5,0 ms | 9,4 ms |
| Painel holográfico | 9,7 ms | 25,1 ms |

O 3D vem desligado. Com ele ligado, o Painel holográfico não cabe em 60 quadros por segundo, e a opção de 30 quadros resolve. Falta medir com o jogo aberto.
