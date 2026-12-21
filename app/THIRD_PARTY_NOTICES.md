# Avisos de terceiros

O código do Forza Paddock segue a licença [PolyForm Noncommercial 1.0.0](../LICENSE.md), em nome de danielversiani ([ADR-0032](../docs/adr/0032-licenca-polyform-noncommercial.md)). Este arquivo lista o que vem de outros projetos. Cada um continua com a própria licença.

O app leva dentro dele este arquivo e o texto completo de cada licença abaixo. Eles aparecem em **Ajustes › Sobre**.

## three.js (a pista em 3D)

A análise 3D desenha com o [three.js](https://threejs.org), versão 0.187, que vai dentro do app no `viewer.js`.

Licença MIT, Copyright © 2010-2026 three.js authors.

## Microsoft WebView2 SDK

A análise 3D abre dentro da janela do app pelo [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) da Microsoft. O app leva dentro as peças do SDK que carregam o WebView2, do pacote `Microsoft.Web.WebView2` 1.0.4370.26:
- `Microsoft.Web.WebView2.Core.dll`;
- `Microsoft.Web.WebView2.WinForms.dll`;
- `WebView2Loader.dll`.

Elas seguem a licença BSD que vem no pacote, Copyright (C) Microsoft Corporation. O app também leva os avisos do pacote (`NOTICE.txt`).

O motor do WebView2 (o Runtime) não vai junto: o app usa o que já vem no Windows.

## SkiaSharp e Skia (os velocímetros de luz)

Os velocímetros de luz são desenhados com a [SkiaSharp](https://github.com/mono/SkiaSharp) 3.119.4, da Microsoft e colaboradores (licença MIT), que traz a [Skia](https://skia.org/), do Google (licença BSD de 3 cláusulas). O app leva dentro, sem mudança, as peças dos pacotes `SkiaSharp` e `SkiaSharp.NativeAssets.Win32` e as que elas pedem da própria Microsoft (`System.Memory`, `System.Buffers`, `System.Numerics.Vectors` e `System.Runtime.CompilerServices.Unsafe`, licença MIT). Os textos completos, com os avisos das bibliotecas que a Skia usa, vão dentro do `.exe` e aparecem em Ajustes › Sobre.

## FH Companion

O app usa medições publicadas pelo [FH Companion](https://github.com/Holdi601/FH-Companion) sobre o Data Out do Forza Horizon 6:
- a temperatura dos pneus vem em °F;
- o `IsRaceOn` fica em 1 também no modo livre, e só vai a 0 na pausa e nos menus;
- o `CurrentLap` fica em 0 no modo livre;
- o `DistanceTraveled` dá cerca de 5.950 por volta em qualquer circuito, então não está em metros;
- o relógio da volta volta um pouco no "GO" da largada;
- a classe do carro segue a ordem do PI (0 a 6 = D, C, B, A, S1, S2, R);
- só um programa pode escutar a porta do Data Out;
- as caixas só aparecem com o jogo em "janela sem bordas";
- no save, cada tune baixado é uma pasta `Tuning_<carro>_<data>` com um `header` que traz o nome e o criador (versão 7 do formato).

Para o velocímetro (2026-11-28), a pedido do dono:
- **os limites das luzes TC, ABS e STAB** vêm das medições do FH Companion em 60 voltas: com o freio, o ABS do jogo segura a roda perto de -1,6, e uma roda travada de verdade fica abaixo de -3; acelerando, uma roda de tração passa de 1,5 só em 5% do tempo; nas curvas, a aderência combinada passa de 2 em 9% do tempo e de 3 em 3%;
- **a ideia da organização:** um design com muitas opções, estilos prontos que são só designs, temas de cores por cima e uma luz só acende depois de alguns milissegundos acima do limite.

O ponto de troca aprendido pela curva de cada motor (2026-11-28) também existe no FH Companion. O método do Forza Paddock (as relações pelo giro das rodas e a comparação da potência antes e depois da troca) foi escrito a partir da física, sem olhar o código dele.

Para o radar de força G (2026-12-11), a pedido do dono, que gosta do visual dele:
- **o visual** segue o "Classic circle", o desenho padrão do medidor de força G do FH Companion: a placa redonda escura com aro, os anéis com a escala, os nomes das direções, o rastro azul, a área âmbar dos recordes, os picos nos lados, a força total e as cores do ponto e do alerta;
- **as regras** também: a força em G nos eixos do carro, as amostras acima de 8 G tratadas como batidas, um pico só contando quando a força ficou por 0,25 s, os recordes por carro, a escala pelo maior valor do carro, o alerta de limite só depois de 1 minuto com o carro, a força que o piloto sente como padrão e a suavização de 40%.

O desenho e as regras foram escritos de novo no Forza Paddock (`ForzaPaddock.Core/Dynamics/GForceTracker.cs` e `ForzaPaddock.App/Overlay/BoxPainter.GForce.cs`), sem copiar código do FH Companion. As cores e os valores padrão do "Classic circle" são os padrões do `GMeterDesign` dele (fatos, MIT, crédito acima).

O código do Forza Paddock foi escrito do zero, sem copiar arquivos do FH Companion. Se um trecho dele for copiado no futuro, o aviso abaixo vale para esse trecho.

```text
MIT License

Copyright (c) 2026 Holdi601

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## LapScope (as batidas da caixa de tempos)

Para marcar as voltas com batida (2026-12-15), o app usou fatos publicados pelo [LapScope](https://github.com/darcane/LapScope) (licença MIT) sobre o Data Out do Forza Horizon 6: o pacote não tem campo de volta inválida, então a volta suja só pode ser estimada; a forma da regra dele para o contato (uma aceleração no plano do chão que chega como um tranco, de repente ou muito forte de uma vez, sem contar as aterrissagens); e o limite que ele mesmo aponta, de toques muito leves no muro passarem sem marca. Os números da regra do app (`ForzaPaddock.Core/Hud/HitJudge.cs`) foram medidos nas gravações do dono, e nenhum código do LapScope foi copiado.

## DualSense: efeitos de gatilho de John "Nielk1" Klein

O formato dos efeitos dos gatilhos adaptativos (`app/src/ForzaPaddock.Core/Pad/TriggerEffect.cs`) segue o [TriggerEffectGenerator](https://gist.github.com/Nielk1/6d54cc2c00d2201ccb8c2720ad7538db) de John "Nielk1" Klein: os modos Off, Feedback, Weapon e Vibration, as 10 zonas com força de 3 bits e o arredondamento da rampa. O código do Forza Paddock foi reescrito a partir desse formato, com o aviso abaixo.

```text
MIT License

Copyright (c) 2021-2022 John "Nielk1" Klein

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## DualSense: HorizonHaptics

O [HorizonHaptics](https://github.com/haritha99ch/HorizonHaptics) (licença MIT) mostrou o caminho que o app segue com o DualSense: escrever só os bytes dos gatilhos e tocar a vibração do corpo como som nos canais 3 e 4 da placa do controle, a partir do Data Out. Nenhum código dele foi copiado; os sons das amostras foram feitos do zero. O aviso da página Controle para desligar os efeitos de gatilho do próprio jogo segue a orientação do README dele (2026-12-03).

## DualSense: Race Element e DSX

O [Race Element](https://github.com/RiddleTime/Race-Element) (GPL-3.0) e o DSX são programas que o dono usa. Nenhum código deles é usado. As vibrações de escorregamento começam com os números da configuração do Race Element do dono: o início em 25% do limite e as faixas de frequência. A gravação do Race Element, que ficou no app de 2026-12-03 até a limpeza da 0.1.1-beta.2, só repassava e anotava, no PC do jogador e quando ele pedia, as mensagens que o Race Element manda ao DSX. Com ela, a regra das vibrações de escorregamento foi medida. O formato delas (JSON por UDP, na porta do arquivo de configuração do DSX) é tratado como fato do protocolo.

## DualSense: o formato do relatório

O layout do relatório de saída (IDs 0x02 e 0x31, bits de validade, posição dos gatilhos, sequência e CRC do Bluetooth) é um fato público, documentado, entre outros, pelo driver `hid-playstation` do Linux (GPL-2.0). Só esses fatos foram usados; nenhum código foi copiado.

## Controle Xbox: o relatório de vibração

O app vibra o controle Xbox com o relatório de saída 0x03 ([ADR-0034](../docs/adr/0034-vibracao-xbox-pelo-relatorio-do-controle.md)): o segundo byte diz quais motores o relatório muda (1 cabo direito, 2 cabo esquerdo, 4 gatilho direito, 8 gatilho esquerdo), depois vêm as forças de 0 a 100 do gatilho esquerdo, do gatilho direito, do cabo esquerdo e do cabo direito, a duração em passos de 10 ms, a espera e as repetições. Esse layout é um fato público, aprendido no [X1nput](https://github.com/araghon007/X1nput) (licença MIT) e na [issue 12071 do SDL](https://github.com/libsdl-org/SDL/issues/12071) (licença zlib). Só esses fatos foram usados; nenhum código foi copiado. O resto (onde escrever, o ritmo de reenvio, a ordem dos caminhos) veio dos testes do dono, em 2026-12-12.

## Xbox Elite Series 2: as fotos dos visuais "Xbox (foto)"

Os visuais **Xbox (foto, preto)** e **Xbox (foto, branco)** dos overlays de controle (2026-12-15) usam duas fotos de produto do controle Xbox Elite Series 2, da Microsoft, que o dono mandou:

- o controle preto: https://m.media-amazon.com/images/I/717XTm0moDL.jpg (uma foto de produto na Amazon);
- o Elite Series 2 Core branco: https://cms-assets.xboxservices.com/assets/93/5c/935c4049-96f6-4da7-93ad-c26fed0726d4.jpg (uma foto de produto da Microsoft).

**Elas não têm licença de uso livre.** São fotos de produto com direitos reservados, e mostram o logotipo do Xbox, marca da Microsoft. O agente avisou o dono disso em 2026-12-15, e ele decidiu usá-las assim mesmo: *"só usa, eu arco com os riscos"*. O app as leva recortadas do fundo (a preta também reduzida, de 2000 × 2000 para 1600 × 1124 px; a branca no tamanho dela, 817 × 575) (`app/src/ForzaPaddock.App/Pad/Art/xbox-black.jpg`, `xbox-white.jpg` e as transparências em PNG, feitas por `tools/pad-art/xbox.ps1`), sem outra mudança no conteúdo. Nada mais dessas páginas foi usado: os gatilhos e os arcos por cima das fotos são desenhados pelo app. O Forza Paddock não tem ligação com a Microsoft nem com o Xbox.

## gamepadviewer.com: os gatilhos e as tampas do Xbox (foto)

Desde 2026-12-16, a pedido do dono, as tampas dos visuais Xbox (foto) andam e giram como as do overlay do gamepadviewer.com, e os gatilhos enchem de baixo para cima como o modo de medidor dele. Os números (22 px de vaivém numa tampa de 83 px nos dois eixos, o giro de 22° por eixo sem perspectiva e a zona morta de 0,25) foram lidos no `tester.js` do overlay dele (overlay.gamepadviewer.com/loader/tester.js), que vem do testador de controles do Google, licença Apache 2.0. Só esses fatos foram usados; nenhum código foi copiado. A distância entre cada gatilho e o corpo (num controle de 750 px, 25,4 px no canto de fora, 16,4 px no ponto mais estreito e 19,8 px no canto de dentro) foi medida no desenho do Xbox do overlay (overlay.gamepadviewer.com/loader/xbox-assets/base.svg) e usada na mesma proporção. O formato dos gatilhos segue as referências que o dono mandou (padcraft.shop e gamepadviewer.com), redesenhado pelo app; nenhuma imagem desses sites vai no app.

## Leitura do controle (caixas de controle)

O app lê o DualSense pelos relatórios de entrada do HID (2026-12-12): pelo USB, o relatório 0x01 (analógicos, L2 e R2, o direcional com os botões de forma, L1/R1/Create/Options/L3/R3, PS e o clique do touchpad); pelo Bluetooth, o relatório completo 0x31, com os mesmos campos um byte depois, e o relatório curto 0x01, com os botões antes dos gatilhos. Esse layout é um fato público, documentado, entre outros, pelo driver `hid-playstation` do Linux (GPL-2.0). Só esses fatos foram usados; nenhum código foi copiado. Os outros controles são lidos pelo XInput (`XInputGetState`), uma API da Microsoft documentada por ela; nenhum código de terceiros.

## DualSense Edge: o Fn e os botões traseiros (SDL)

Para os botões do controle nos presets (2026-12-14), o app lê também, no relatório de entrada completo do DualSense (o 0x01 pelo USB e o 0x31 pelo Bluetooth), o byte do PS e do touchpad: o botão do microfone (0x04), o Fn esquerdo (0x10), o Fn direito (0x20), o botão traseiro esquerdo (0x40) e o traseiro direito (0x80) do DualSense Edge (Sony 054C:0DF2). No relatório curto do Bluetooth, o resto desse byte é um contador. Também vem do SDL que o relatório curto é o que o DirectInput entende e que o completo, uma vez pedido, vale até o controle ser desligado; por isso o app não o pede. Esses fatos vêm do arquivo `src/joystick/hidapi/SDL_hidapi_ps5.c` do [SDL](https://github.com/libsdl-org/SDL) (Simple DirectMedia Layer, Copyright (C) 1997-2026 Sam Lantinga, licença zlib). Só os fatos foram usados; nenhum código foi copiado.

## HiddenApiBypass (só no app Android do tablet)

O app Android do tablet (`app/android/`, [ADR-0038](../docs/adr/0038-vibracao-no-tablet-durante-o-streaming.md), item 8) usa a biblioteca [HiddenApiBypass](https://github.com/LSPosed/AndroidHiddenApiBypass), do LSPosed, versão 6.2, para chamar a função escondida `BluetoothHidHost.setReport` do Android, que escreve o relatório de vibração no controle pareado com o tablet. Ela vai só dentro do APK (`app/android/libs/hiddenapibypass-6.2.jar`), com o texto completo da licença em `assets/HiddenApiBypass-LICENSE-Apache-2.0.txt` do APK. O app do PC não a usa nem a leva dentro dele; a saída "Tablet (streaming)" do PC só manda os níveis pela rede.

Licença Apache 2.0.

## Barlow (fonte do velocímetro Legacy)

O velocímetro Legacy desenha na Barlow Medium, normal e itálica (`app/src/ForzaPaddock.App/Fonts/`, embutida no app), a mesma fonte do site. Os arquivos vêm do pacote `@fontsource/barlow` do site, convertidos de WOFF para TTF sem mudar as letras.

Barlow: Copyright 2017 The Barlow Project Authors (https://github.com/jpt/barlow), sob a SIL Open Font License 1.1, sem nome reservado. O texto completo da licença vai junto com as fontes, em `app/src/ForzaPaddock.App/Fonts/OFL.txt`, e também dentro do app.

## Rajdhani, Orbitron, Oswald e Saira (fontes das caixas)

Na escolha de fonte das caixas ("Visual das caixas" e "Visual desta caixa"), o app oferece, além da Barlow Medium, quatro fontes livres que vão dentro dele (`app/src/ForzaPaddock.App/Fonts/`, embutidas no app; OK do dono em 2026-12-15). Os arquivos vêm do repositório do Google Fonts (https://github.com/google/fonts, pasta `ofl/`), sem nenhuma mudança: a Rajdhani SemiBold estática e as versões variáveis da Orbitron, da Oswald e da Saira, das quais o app usa o peso com nome Medium (Orbitron, Oswald) ou SemiBold (Saira).

- Rajdhani: Copyright (c) 2014, Indian Type Foundry. Licença em `Fonts/OFL-Rajdhani.txt`.
- Orbitron: Copyright 2018 The Orbitron Project Authors (https://github.com/theleagueof/orbitron), com nome reservado "Orbitron" (por isso o arquivo vai como veio, sem mudança). Licença em `Fonts/OFL-Orbitron.txt`.
- Oswald: Copyright 2016 The Oswald Project Authors (https://github.com/googlefonts/OswaldFont). Licença em `Fonts/OFL-Oswald.txt`.
- Saira: Copyright 2020 The Saira Project Authors (https://github.com/Omnibus-Type/Saira). Licença em `Fonts/OFL-Saira.txt`.

Todas sob a SIL Open Font License 1.1. O texto completo de cada licença vai junto com as fontes e também dentro do app.

## Doto, Barlow Condensed e Space Mono (fontes do estilo Cartões)

As caixas no estilo Cartões desenham o rótulo e os números com estas três fontes livres, que vão dentro do app (`app/src/ForzaPaddock.App/Fonts/`; OK do dono em 2026-12-19). Os arquivos vêm do repositório do Google Fonts (https://github.com/google/fonts, pasta `ofl/`), sem nenhuma mudança: a Doto variável, da qual o app usa o peso Black, a Barlow Condensed SemiBold e a Space Mono normal e negrito.

- Doto: Copyright 2024 The Doto Project Authors (https://github.com/oliverlalan/Doto). Licença em `Fonts/OFL-Doto.txt`.
- Barlow Condensed: Copyright 2017 The Barlow Project Authors (https://github.com/jpt/barlow). Licença em `Fonts/OFL-BarlowCondensed.txt`.
- Space Mono: Copyright 2016 The Space Mono Project Authors (https://github.com/googlefonts/spacemono). Licença em `Fonts/OFL-SpaceMono.txt`.

Todas sob a SIL Open Font License 1.1. O texto completo de cada licença vai junto com as fontes e também dentro do app.

**Os velocímetros de luz** (2026-12-20) usam as mesmas Saira, Orbitron, Rajdhani e Barlow Condensed, em um arquivo por peso (`src/ForzaPaddock.App/Fonts/Light/`), baixados do Google Fonts e sem mudança: a Skia embutida não escolhe pesos num arquivo de fonte variável. A licença é a mesma (SIL Open Font License 1.1).

**Big Shoulders Display** (2026-12-21, OK do dono): a velocidade em letra fina do velocímetro "Clássico moderno" usa a Big Shoulders Display ExtraLight (peso 200), em `src/ForzaPaddock.App/Fonts/Light/BigShouldersDisplay-200.ttf`, baixada do Google Fonts sem mudança. Copyright 2019 The Big Shoulders Project Authors (https://github.com/xotypeco/big_shoulders), sob a SIL Open Font License 1.1, sem nome reservado. Licença em `Fonts/OFL-BigShoulders.txt`, também dentro do app.
