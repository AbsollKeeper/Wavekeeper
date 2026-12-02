# Wavekeeper

A windsurf board for Valheim. Build it with the hammer, grab the wishbone and ride the waves: steer straight away, jump off the swell, chain jumps for a speed rush and fly over the yellow wave bands.

> *The old skalds tell of Ránvar, who lost his longship to a storm off the Plains and floated home on a single plank with a wolf pelt for a sail. The other Vikings laughed at him, until he passed their drakkars on the next swell. Ægir's daughters, the waves, never let a Wavekeeper sink: they only want to see you jump.*

## What it does

- **A new piece: Windsurf Board.** A small board with a mast and a sail, for one rider. It is faster than a raft and carries nothing. It floats flat and steady, and it does not take damage from landing jumps.
- **Ride it from the water.** Walk or swim up to the board, look at the wishbone (the bar across the sail) or the mast and press **E** ("Let's surf!"). While you surf, your hands are on the sail: no items or food.
- **Direct steering.** Hold left or right and the board leans into the turn within half a second, with no slow rudder build-up. Let go and it goes straight.
- **Wave speed.** On the water the board keeps a good speed in every sail stage even with poor wind: about 5, 7 and 9 m/s. Back reverses at a walking pace (also off a beach), Stop brakes, and when you let go of the board it stops instead of drifting away.
- **Wind angle.** A side wind is the fastest and turns your speed trails **gold**; a tailwind gives about 80%, and head-on about 55% of the base speed. The wave rush always comes on top in full. Moder's power counts as the ideal wind.
- **Jumping.** Hold **Jump** to crouch and load the jump (a small yellow bar fills in 1.2 s, and blinks blue when nearly full), then let go to leap. A full jump can be held for 2 s before it is called off. Jumping never throws you off the board.
- **Wave rush.** Land a real jump (at least 1.2 m high) and you get a speed bonus for a few seconds:
  - each jump adds to the running bonus: a high one (2.5 m or more, or off a yellow band) more, a lower one less;
  - landing again while the bonus still runs is a **combo**, up to **8X** = **+70% speed** (about 15 m/s at full sail);
  - a higher jump, an enemy near you and a longer combo make it last longer (up to 25 s).
  - The bonus shows as one buff icon with the combo stamped over it as a tilted "3X".
  - A high jump lands with a big splash, a sparkle and a chime.
- **Yellow wave bands.** While you sail, a flat yellow band with ">>>" arrows appears ahead of you on the water now and then (more often in a storm). Jump while the board is over the band and the jump goes **twice as high**.
- **Tricks.** After a jump, while the board is in the air, turn it by hand: **A / D** spin it flat, **W / S** flip it forward or back, **Shift + A / D** roll it. It turns only while you hold the key, and keys can be held together. Each full turn is a trick with a made-up name and its points ("+150 Drunken Troll Somersault"), and the board falls a little slower while you turn. Land about flat and the turns add to the wave rush and the combo, and the jump's total shows (points times the rush's X). Land crooked and it's a **BAIL**: a splash, the board slows down and the points are lost, but you stay on.
- **Drift.** Hold the **right mouse button** while turning: the board slides into the turn and throws sparks that go blue, then orange, then purple the longer you hold. Let go for a speed burst, longer for each colour. A jump, a stop or slowing down too much ends it with no burst.
- **Wave Records.** Your best trick jump on each world is kept on your character. Press **I** for the leaderboard of this world (with Recipe Book or Tidekeeper, I opens a wheel to pick it). Riders with the mod who meet pass their best scores to each other, so the board fills up by word of mouth.
- **Steady sail.** The sail stage doesn't change by accident: not for half a second after you land, not while you load a jump, and not in the air (there W / S flip the board). A W or S held from before must be let go first.
- **Speed trails.** Thin white lines stream behind you like in a racing game: two from the tail, one from the mast top and more in the air the faster you go.
- **Wake.** The board leaves a golden foam wake that grows with your speed (none below 2 m/s). Ride in another board's wake for **+25% speed** (slipstream).
- **Board camera.** On the board the camera glides to an over-the-shoulder view. The **arrow keys** move it (left/right, up/down) and it remembers where you put it; the mouse wheel zooms out up to 6 m.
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
| E on the wishbone or mast | Get on the board |
| Forward / Back | Sail stages (stop, slow, half, full) |
| Left / Right | Turn while held |
| Hold Jump, then let go | Load and leap |
| A / D, W / S, Shift + A / D (in the air) | Spin, flip, roll |
| Right mouse button while turning | Drift |
| I | Wave Records |
| Arrow keys (on the board) | Move the camera |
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
| Records / Key | I | Opens Wave Records (shared with Recipe Book and Tidekeeper as a wheel) |
| Records / Scale | 1 | Size of the Wave Records window |
| DetailedLog | false | Writes board details to the BepInEx log (for bug reports) |

---

# Wavekeeper (Português)

Uma prancha de windsurf para Valheim. Construa com o martelo, segure a retranca e surfe as ondas: a prancha vira na hora, pula nas ondas, encadeia pulos para ganhar velocidade e voa sobre as faixas amarelas.

> *Os velhos skalds contam de Ránvar, que perdeu seu barco numa tempestade perto das Plains e voltou para casa boiando numa tábua só, com uma pele de lobo de vela. Os outros vikings riram dele, até ele passar os drakkars deles na onda seguinte. As filhas de Ægir, as ondas, nunca deixam um Wavekeeper afundar: elas só querem ver você pular.*

## O que faz

- **Uma peça nova: Windsurf Board.** Uma prancha pequena com mastro e vela, para uma pessoa. É mais rápida que a jangada e não carrega nada. Boia reta e firme, e não toma dano ao cair dos pulos.
- **Suba pela água.** Chegue andando ou nadando, olhe para a retranca (a barra que atravessa a vela) ou para o mastro e aperte **E** ("Let's surf!"). Surfando, suas mãos estão na vela: nada de itens ou comida.
- **Direção direta.** Segure esquerda ou direita e a prancha entra na curva em meio segundo, sem o leme ir carregando aos poucos. Soltou, ela segue reto.
- **Velocidade nas ondas.** Na água a prancha mantém uma boa velocidade em cada estágio da vela mesmo com pouco vento: uns 5, 7 e 9 m/s. Trás dá ré devagar (até para sair da praia), Parar freia, e quando você solta a prancha ela para em vez de ir embora sozinha.
- **Ângulo do vento.** Vento de lado é o mais rápido e deixa os rastros **dourados**; vento por trás dá uns 80%, e de frente uns 55% da velocidade base. O wave rush sempre soma inteiro por cima. O poder do Moder conta como vento ideal.
- **Pulo.** Segure **Pular** para agachar e carregar o pulo (uma barrinha amarela enche em 1,2 s e pisca azul quando está quase cheia), depois solte para saltar. Um pulo cheio pode ficar segurado por 2 s antes de ser cancelado. Pular nunca te derruba da prancha.
- **Wave rush.** Caia de um pulo de verdade (pelo menos 1,2 m de altura) e você ganha um bônus de velocidade por alguns segundos:
  - cada pulo soma ao bônus que está correndo: um alto (2,5 m ou mais, ou de uma faixa amarela) soma mais, um mais baixo soma menos;
  - cair de novo enquanto o bônus ainda corre é um **combo**, até **8X** = **+70% de velocidade** (uns 15 m/s com a vela cheia);
  - pulo mais alto, inimigo por perto e combo maior fazem durar mais (até 25 s).
  - O bônus aparece como um ícone de buff com o combo carimbado em cima, inclinado, tipo "3X".
  - Um pulo alto cai com um splash grande, um brilho e um som.
- **Faixas amarelas.** Enquanto você veleja, de vez em quando aparece à sua frente na água uma faixa amarela achatada com setas ">>>" (mais vezes numa tempestade). Pule com a prancha em cima da faixa e o pulo vai **duas vezes mais alto**.
- **Manobras.** Depois de um pulo, com a prancha no ar, gire ela na mão: **A / D** giram deitada, **W / S** dão cambalhota para frente ou para trás, **Shift + A / D** rolam de lado. Ela só gira enquanto você segura a tecla, e dá para segurar várias juntas. Cada volta completa é uma manobra com um nome inventado e pontos ("+150 Drunken Troll Somersault"), e a prancha cai um pouco mais devagar enquanto gira. Caia mais ou menos reto e as voltas somam no impulso da onda e no combo, e aparece o total do pulo (pontos vezes o X do impulso). Caia torto e é **BAIL**: um splash, a prancha perde velocidade e os pontos somem, mas você continua em cima.
- **Drift.** Segure o **botão direito do mouse** enquanto vira: a prancha desliza na curva e solta faíscas que ficam azuis, depois laranja, depois roxas quanto mais tempo você segura. Solte para ganhar um impulso de velocidade, mais longo a cada cor. Um pulo, parar ou perder muita velocidade acaba o drift sem impulso.
- **Wave Records.** Seu melhor pulo com manobras em cada mundo fica guardado no personagem. Aperte **I** para ver o placar deste mundo (com o Recipe Book ou o Tidekeeper, o I abre uma roda para escolher). Surfistas com o mod que se encontram passam os melhores pontos um pro outro, e o placar vai enchendo no boca a boca.
- **Vela firme.** O estágio da vela não muda sem querer: nem meio segundo depois de cair na água, nem enquanto carrega o pulo, nem no ar (lá W / S giram a prancha). Um W ou S que já estava apertado antes precisa ser solto primeiro.
- **Rastros de velocidade.** Linhas brancas finas saem atrás de você como num jogo de corrida: duas da traseira, uma do topo do mastro e mais no ar quanto mais rápido você vai.
- **Esteira.** A prancha deixa uma esteira de espuma dourada que cresce com a velocidade (nada abaixo de 2 m/s). Andar na esteira de outra prancha dá **+25% de velocidade** (vácuo).
- **Câmera da prancha.** Na prancha a câmera desliza para uma vista por cima do ombro. As **setas** movem ela (esquerda/direita, cima/baixo) e ela lembra onde você deixou; a rodinha do mouse afasta até 6 m.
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
| E na retranca ou no mastro | Subir na prancha |
| Frente / Trás | Estágios da vela (parar, devagar, meia, cheia) |
| Esquerda / Direita | Vira enquanto segura |
| Segurar Pular e soltar | Carrega e salta |
| A / D, W / S, Shift + A / D (no ar) | Giro, cambalhota, rolada |
| Botão direito do mouse enquanto vira | Drift |
| I | Wave Records |
| Setas (na prancha) | Movem a câmera |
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
| Records / Key | I | Abre o Wave Records (dividido com o Recipe Book e o Tidekeeper numa roda) |
| Records / Scale | 1 | Tamanho da janela do Wave Records |
| DetailedLog | false | Escreve detalhes da prancha no log do BepInEx (para relatar bugs) |
