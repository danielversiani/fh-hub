# App Forza Paddock para Windows

Caixas por cima da tela do jogo ([ADR-0025](../docs/adr/0025-app-de-overlays-no-jogo.md)). Esta é a **etapa 1, o protótipo**: as caixas de telemetria, os presets e o repasse do Data Out.

## Para quem joga

1. **No jogo:**
   - Configurações › HUD e jogabilidade › **Data Out**: Ligado, IP `127.0.0.1` e uma porta (por exemplo `5300`);
   - nas opções de vídeo, o jogo em **janela sem bordas**. Em tela cheia exclusiva, nenhuma janela aparece por cima do jogo.
2. **No app:**
   - a mesma porta em "Porta do Data Out", e depois **Aplicar**;
   - **Carregar preset.** As caixas aparecem e somem sozinhas, conforme a situação do jogo.
3. **SimHub:** se ele já recebe o Data Out, ele ocupa a porta. O app avisa quando isso acontece e não toma a porta. Há duas saídas:
   - usar no app a porta para onde o SimHub repassa (no PC do dono, `5301`);
   - mandar o jogo para o app e pôr a porta do SimHub em "Repassar".
4. **Testar sem o jogo** inventa uma corrida, para você ver e posicionar as caixas.

**Editar caixas:** mostra todas as caixas do preset, mesmo sem o jogo.
- Arraste uma caixa para mudá-la de lugar e puxe o canto de baixo à direita para mudar o tamanho.
- Marque ou desmarque as caixas do preset.
- Depois clique em **Salvar**.

As posições são guardadas como fração da tela, então o mesmo preset serve em qualquer resolução.

### As caixas e quando aparecem

São as primeiras regras do protótipo (`BoxRules` em `src/ForzaPaddock.Core/Telemetry/TelemetrySession.cs`), a ajustar com o dono:

| Caixa | Mostra | Aparece |
|---|---|---|
| Delta da volta | Diferença para a sua melhor volta (ou corrida, num sprint) com o mesmo carro e classe, metro a metro | Durante um evento cronometrado |
| Pedais e volante | Gráfico dos últimos 8 s: acelerador, freio e volante; marcha e velocidade | Dirigindo |
| Pneus | Temperatura (°C) e aderência de cada pneu | Dirigindo |
| Escorregamento | Patinando, roda travando, saindo de frente ou de traseira | Quando acontece, e por 1,5 s depois |
| Carro atual | Número do carro no jogo, classe, PI, tração e cilindros | Por 8 s ao trocar de carro, e com o carro parado |

Com "Só mostrar com o jogo na frente" marcado, as caixas somem quando você troca de janela.

**Ainda não calibrado:**
- as faixas de temperatura dos pneus (azul abaixo de 60 °C, verde de 85 a 105 °C, vermelho acima de 120 °C);
- os limites de escorregamento.

As duas coisas são palpites iniciais, a conferir com voltas de verdade. O nome do carro chega na etapa 2, com a tabela de carros.

### O que fica no seu PC

Tudo fica em `%APPDATA%\ForzaPaddock`. O app não envia nada.

| Arquivo ou pasta | O que guarda |
|---|---|
| `settings.json` | Porta, repasse e opções |
| `presets/` | Um arquivo por preset |
| `references/` | Suas melhores voltas, que o delta usa |

"Abrir com o Windows" grava só na chave `Run` do seu usuário no Registro.

## Para quem programa

Precisa do [.NET SDK](https://dotnet.microsoft.com/download) 10. O jogador não precisa instalar nada: o app roda no .NET Framework 4.8, que vem no Windows 10 e 11.

| Comando (na pasta `app/`) | O que faz |
|---|---|
| `dotnet test tests/ForzaPaddock.Core.Tests` | Testes da parte central (sem rede, com telemetria inventada) |
| `dotnet build src/ForzaPaddock.App -c Release` | Gera `src/ForzaPaddock.App/bin/Release/net48/ForzaPaddock.exe`, um arquivo só |
| `ForzaPaddock.exe --preview <pasta>` | Desenha as caixas e a janela em PNG, para revisar o visual sem o jogo |
| `ForzaPaddock.exe --send-demo <porta>` | Manda três voltas inventadas para a porta, como o Data Out do jogo, para testar a recepção e o repasse |

A CI (`.github/workflows/app.yml`) roda os testes e gera o `.exe` como artefato a cada mudança em `app/`.

### Estrutura

```text
app/
├─ Directory.Build.props          # opções comuns (C# atual, nullable, avisos como erro)
├─ src/ForzaPaddock.Core/         # lógica pura, sem Windows (net48 + net10.0)
│  ├─ Telemetry/Packet.cs         # leitura do pacote de 324 bytes do Data Out
│  ├─ Telemetry/LapTracker.cs     # delta por distância, referências por carro e rota
│  ├─ Telemetry/Slip.cs           # patinar, travar, sair de frente ou de traseira
│  ├─ Telemetry/InputTrace.cs     # últimos segundos de pedais e volante
│  ├─ Telemetry/TelemetrySession.cs # junta tudo num Frame; BoxRules diz quando cada caixa aparece
│  ├─ Telemetry/SyntheticDrive.cs # corrida inventada (teste sem o jogo e testes)
│  └─ Presets/Preset.cs           # presets e JSON
├─ src/ForzaPaddock.App/          # o app Windows (WinForms, net48), com o Core compilado dentro
│  ├─ TelemetryHub.cs             # recebe o UDP só em 127.0.0.1, repassa, alimenta a sessão
│  ├─ Overlay/OverlayWindow.cs    # janela transparente por cima do jogo; cliques passam para o jogo
│  ├─ Overlay/OverlayManager.cs   # mostra e esconde as caixas pela situação; modo de edição
│  ├─ Overlay/BoxPainter.cs       # desenho de cada caixa, no visual do site
│  ├─ MainForm.cs, Strings.cs     # janela principal, textos em PT-BR e EN
│  └─ Storage.cs                  # settings, presets, referências e "abrir com o Windows"
└─ tests/ForzaPaddock.Core.Tests/ # xUnit
```

### Decisões de implementação

- **Delta por distância:**
  - **Circuito:** a volta fecha quando o número da volta muda no jogo, com o tempo do próprio jogo.
  - **Sprint:** o número fica em 0, então a corrida inteira vira a referência quando o evento termina. Ela só substitui a anterior se tiver o mesmo tamanho (até 3% de diferença) e for mais rápida, ou se for bem mais longa, porque a anterior foi abandonada.
  - **Reconhecer a rota:** o app compara a posição na largada e ao longo do caminho, sem precisar do nome da rota.
  - **Rewind:** apaga os pontos depois do trecho para onde o jogo voltou.
- **Porta ocupada:** no Windows, um programa escutando em `127.0.0.1` pega os pacotes de outro que escuta em todos os endereços, como o SimHub, e o outro para de receber sem aviso. Por isso o app confere se a porta já tem dono e se recusa a usá-la.
- **Só `127.0.0.1`:** o app só escuta pacotes do próprio PC. Assim o firewall do Windows não pergunta nada. O console (segunda tela) fica para depois.
- **Nada no jogo:**
  - o app não lê a memória do jogo e não injeta nada nele;
  - as caixas são janelas próprias;
  - do processo do jogo, o app só usa o nome, para achar a janela dele e saber se ela está na frente.

Os avisos de terceiros estão em [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
