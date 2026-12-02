# Wavekeeper

A BepInEx mod for Valheim: a windsurf board. Build it with the hammer, grab the wishbone and ride the waves; jump off the swell, chain jumps for a speed rush, leap twice as high over the yellow wave bands, spin tricks in the air, drift and climb the Wave Records.

Mod para Valheim (BepInEx): uma prancha de windsurf. Construa com o martelo, segure a retranca e surfe; pule nas ondas, encadeie pulos para ganhar velocidade, salte duas vezes mais alto sobre as faixas amarelas, faça manobras no ar, drift e suba no Wave Records.

For players, see [package/README.md](package/README.md). That file is also the Thunderstore page.
Para jogadores, veja [package/README.md](package/README.md).

Download: [Thunderstore](https://thunderstore.io/c/valheim/p/DJAventuras/Wavekeeper/) · [Nexus Mods](https://www.nexusmods.com/valheim/mods/5082) · [GitHub Releases](https://github.com/AbsollKeeper/Wavekeeper/releases)

Sister mods / mods irmãos: [Sea Legs](https://github.com/AbsollKeeper/SeaLegs), [Skysail](https://github.com/AbsollKeeper/Skysail), [Tidekeeper](https://github.com/AbsollKeeper/Tidekeeper), [Beastkeeper](https://github.com/AbsollKeeper/Beastkeeper), [Forgekeeper](https://github.com/AbsollKeeper/Forgekeeper).

## Building

`sh build.sh` compiles `src/*.cs` against the game's assemblies and installs the dll, with `data/board.json`, `data/rider.json` and `data/rest.json`, into `BepInEx/plugins/Wavekeeper/` (`sh build.sh nocopy` only compiles). Then `powershell -ExecutionPolicy Bypass -File pack.ps1` builds `dist/Wavekeeper-<version>.zip` from `package/`.

## Board editor

`editor/board/index.html` is the Board Bench: it builds the board from the game's own model parts and poses the rider. Its `data/` folder (the game's parts, exported with `DetailedLog` on and F8 in a world) is not in the repository, because it is the game's own content. The board and the rider poses it saves are `data/board.json` and `data/rider.json`.

## License

MIT
