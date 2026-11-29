# Wavekeeper

A windsurf board for Valheim. Build it with the hammer, grab the wishbone and ride the waves: steer straight away, jump off the swell, chain jumps for a speed rush and fly over the yellow wave bands.

> *The old skalds tell of Ránvar, who lost his longship to a storm off the Plains and floated home on a single plank with a wolf pelt for a sail. The other Vikings laughed at him, until he passed their drakkars on the next swell. Ægir's daughters, the waves, never let a Wavekeeper sink: they only want to see you jump.*

## What it does

- **A new piece: Windsurf Board.** A small board with a mast and a sail, for one rider. It is faster than a raft and carries nothing. It floats flat and steady, and it does not take damage from landing jumps.
- **Ride it from the water.** Walk or swim up to the board, look at the wishbone (the bar across the sail) and press **E** ("Let's surf!").
- **Direct steering.** Hold left or right and the board turns that way at once, with no slow rudder build-up. Let go and it goes straight.
- **Wave speed.** On the water the board keeps a good speed in every sail stage even with poor wind: about 5, 8 and 11 m/s. Let go of the board and it stops instead of drifting away.
- **Jumping.** Hold **Jump** to crouch and load the jump (a small yellow bar fills in 1.2 s, and blinks blue when nearly full), then let go to leap. A full jump can be held for 2 s before it is called off. Jumping never throws you off the board.
- **Wave rush.** Land a real jump (at least 1.2 m high) and you get a speed bonus for a few seconds:
  - higher jumps give more;
  - an enemy near you during the jump gives extra;
  - landing again while the bonus still runs is a **combo** (up to 8x), and each jump **adds** to the running bonus, up to **+200%** (about 15 m/s).
  - The bonus shows as one buff icon with the total, and the combo is stamped over it as a tilted "3X".
  - A high jump lands with a big splash, a sparkle and a chime.
- **Yellow wave bands.** While you sail, a flat yellow band with ">>>" arrows appears ahead of you on the water now and then (more often in a storm). Jump while the board is over the band and the jump goes **twice as high**.
- **Your rider poses.** Your Viking leans on the wishbone, hangs back at speed, crouches to load a jump, stretches out in the air and pulls the sail when leaping. Other players with the mod see the same poses.

## Building the board

Hammer, **Misc** tab, next to a **workbench**:

| Item | Amount |
|---|---|
| Fine wood | 10 |
| Wolf pelt | 4 |
| Silver | 2 |
| Needle | 5 |

The board has 300 health, like the raft. It can be taken apart with the hammer and gives back all its materials.

## Controls

| Key | What it does |
|---|---|
| E on the wishbone | Get on the board |
| Forward / Back | Sail stages (stop, slow, half, full) |
| Left / Right | Turn while held |
| Hold Jump, then let go | Load and leap |
| E again (looking away from the wishbone) | Get off (the board stops) |

## Requirements

- [BepInExPack Valheim](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/)
- **Every player needs the mod**, because the board is a piece in the world. Install it on the server too if you play on a dedicated server.

## Compatibility

- **Sea Legs:** Sea Legs 0.11 and older also offer their side rowing on the board. Sea Legs 0.12 and newer leave the board alone.
- Other mods that change every ship (speed, sails, physics) may also change the board.

## Installation

**r2modman / Thunderstore Mod Manager:** click *Install*. To install a downloaded zip: Settings → *Import local mod*.

**Manual:**
1. Extract the zip.
2. Copy the `plugins/Wavekeeper` folder into `Valheim/BepInEx/plugins/`.
   Result: `Valheim/BepInEx/plugins/Wavekeeper/Wavekeeper.dll`, with `board.json`, `rider.json` and `rest.json` next to it.
3. Launch the game.

To update, delete the old `Wavekeeper` folder before copying the new one.

## Settings (`BepInEx/config/felih.Wavekeeper.cfg`)

| Setting | Default | What it does |
|---|---|---|
| DetailedLog | false | Writes board details to the BepInEx log (for bug reports) |

---

# Wavekeeper (Português)

Uma prancha de windsurf para Valheim. Construa com o martelo, segure a retranca e surfe as ondas: a prancha vira na hora, pula nas ondas, encadeia pulos para ganhar velocidade e voa sobre as faixas amarelas.

> *Os velhos skalds contam de Ránvar, que perdeu seu barco numa tempestade perto das Plains e voltou para casa boiando numa tábua só, com uma pele de lobo de vela. Os outros vikings riram dele, até ele passar os drakkars deles na onda seguinte. As filhas de Ægir, as ondas, nunca deixam um Wavekeeper afundar: elas só querem ver você pular.*

## O que faz

- **Uma peça nova: Windsurf Board.** Uma prancha pequena com mastro e vela, para uma pessoa. É mais rápida que a jangada e não carrega nada. Boia reta e firme, e não toma dano ao cair dos pulos.
- **Suba pela água.** Chegue andando ou nadando, olhe para a retranca (a barra que atravessa a vela) e aperte **E** ("Let's surf!").
- **Direção direta.** Segure esquerda ou direita e a prancha vira na hora, sem o leme ir carregando aos poucos. Soltou, ela segue reto.
- **Velocidade nas ondas.** Na água a prancha mantém uma boa velocidade em cada estágio da vela mesmo com pouco vento: uns 5, 8 e 11 m/s. Soltou a prancha, ela para em vez de ir embora sozinha.
- **Pulo.** Segure **Pular** para agachar e carregar o pulo (uma barrinha amarela enche em 1,2 s e pisca azul quando está quase cheia), depois solte para saltar. Um pulo cheio pode ficar segurado por 2 s antes de ser cancelado. Pular nunca te derruba da prancha.
- **Wave rush.** Caia de um pulo de verdade (pelo menos 1,2 m de altura) e você ganha um bônus de velocidade por alguns segundos:
  - pulos mais altos dão mais;
  - um inimigo perto durante o pulo dá um extra;
  - cair de novo enquanto o bônus ainda corre é um **combo** (até 8x), e cada pulo **soma** ao bônus que está correndo, até **+200%** (uns 15 m/s).
  - O bônus aparece como um ícone de buff com o total, e o combo vem carimbado em cima, inclinado, tipo "3X".
  - Um pulo alto cai com um splash grande, um brilho e um som.
- **Faixas amarelas.** Enquanto você veleja, de vez em quando aparece à sua frente na água uma faixa amarela achatada com setas ">>>" (mais vezes numa tempestade). Pule com a prancha em cima da faixa e o pulo vai **duas vezes mais alto**.
- **Poses do personagem.** Seu viking se apoia na retranca, pende para trás em velocidade, agacha para carregar o pulo, se estica no ar e puxa a vela ao saltar. Outros jogadores com o mod veem as mesmas poses.

## Construindo a prancha

Martelo, aba **Misc**, perto de uma **bancada**:

| Item | Quantidade |
|---|---|
| Fine wood | 10 |
| Wolf pelt | 4 |
| Silver | 2 |
| Needle | 5 |

A prancha tem 300 de vida, igual à jangada. Dá para desmontar com o martelo e ela devolve todo o material.

## Controles

| Tecla | O que faz |
|---|---|
| E na retranca | Subir na prancha |
| Frente / Trás | Estágios da vela (parar, devagar, meia, cheia) |
| Esquerda / Direita | Vira enquanto segura |
| Segurar Pular e soltar | Carrega e salta |
| E de novo (sem olhar para a retranca) | Descer (a prancha para) |

## Requisitos

- [BepInExPack Valheim](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/)
- **Todo jogador precisa do mod**, porque a prancha é uma peça no mundo. Instale no servidor também se jogar em servidor dedicado.

## Compatibilidade

- **Sea Legs:** o Sea Legs 0.11 e anteriores também oferecem a remada lateral na prancha. O Sea Legs 0.12 em diante deixa a prancha em paz.
- Outros mods que mudam todos os barcos (velocidade, velas, física) podem mudar a prancha também.

## Instalação

**r2modman / Thunderstore Mod Manager:** clique em *Install*. Para instalar um zip baixado: Settings → *Import local mod*.

**Manual:**
1. Extraia o zip.
2. Copie a pasta `plugins/Wavekeeper` para `Valheim/BepInEx/plugins/`.
   Resultado: `Valheim/BepInEx/plugins/Wavekeeper/Wavekeeper.dll`, com `board.json`, `rider.json` e `rest.json` do lado.
3. Abra o jogo.

Para atualizar, apague a pasta `Wavekeeper` antiga antes de copiar a nova.

## Configurações (`BepInEx/config/felih.Wavekeeper.cfg`)

| Configuração | Padrão | O que faz |
|---|---|---|
| DetailedLog | false | Escreve detalhes da prancha no log do BepInEx (para relatar bugs) |
