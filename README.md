# GTA V Sounds

Listen to every GTA V soundset sound and copy its names.

Site: https://gtav-sounds.airupt.dev

![Sounds](docs/screenshot.png)

## Features

- 1,638 soundsets with 10,852 sounds: the sound and soundset names scripts pass to `PlaySoundFrontend` and `PlaySoundFromEntity`.
- Play a preview of 7,474 of them. Sounds the game synthesizes at runtime are marked `synth`; they have no audio file.
- Click a sound or soundset name to copy it, or copy a ready `PlaySoundFrontend` line.
- Search sound and soundset names. Matching sounds are highlighted. The search and the open soundset are kept in the URL.

Names the game files store only as a hash show as `0x…`.

## Data

Everything is exported from a local GTA V install with [CodeWalker.Core](https://github.com/dexyfex/CodeWalker). The exporter reads the soundsets from the `dat54` audio files and follows each sound through its chain of wrapper, random and multitrack sounds to the first wave it plays. That wave is decoded from its `awc` container. Soundset and sound names are stored as hashes; they are recovered from the strings in the game scripts. Radio, speech and cutscene audio are left out. `encode.mjs` turns the waves into AAC (`.m4a`, 64 kbps) with [ffmpeg](https://ffmpeg.org).

## Run

```sh
npm install
cp .env.example .env.local
npm run dev
```

`VITE_DATA_URL` points at the published data folder.

## Export and publish the data

Requires Windows, the .NET 11 SDK, ffmpeg, [CodeWalker](https://github.com/dexyfex/CodeWalker) cloned next to this repo (`../CodeWalker`) and GTA V installed. Set `GTAV_DIR` if the game is not in the default Rockstar Launcher folder.

```sh
npm run export
npm run encode
node publish.mjs data stage gtav/sounds/v1/
node publish.mjs data stage gtav/sounds/v1/ go
```

`publish.mjs` writes every data file under a content-hashed name, plus an `index.json` that maps each name to its file. Without `go` it only reports what is new. With `go` it uploads the new files with a one-year immutable cache, then `index.json` last with a five-minute cache. R2 credentials come from `R2_ENDPOINT`, `R2_ACCESS_KEY_ID`, `R2_SECRET_ACCESS_KEY` and `R2_BUCKET`.

## Deploy

```sh
npm run deploy
```

Builds the site and deploys it as a Cloudflare Worker with static assets.

## License

MIT
