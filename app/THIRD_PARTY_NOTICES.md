# Avisos de terceiros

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
