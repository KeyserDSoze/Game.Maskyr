# Audio

Put files here and rebuild on Windows with `scripts\start-maskyr.ps1 -RebuildGraphics`.
Nothing is required: without files the game keeps its synthetic sounds and has no
music or voices.

WAV only, 16-bit PCM. Use **mono** for anything that comes from a place (voices,
music of an event, effects); stereo suits `music/square.wav` and `music/dusk.wav`.

| File | When it plays | Loops |
| --- | --- | --- |
| `music/square.wav` | all match long, quietly | yes |
| `music/<event>.wav` | while that event is on, from where it happens (`dusk`: everywhere) | yes |
| `voices/it/<event>_<0-5>.wav` | the spoken line, within 22 m of the event | no |
| `voices/en/<event>_<0-5>.wav` | the same in English | no |
| `voices/it/chat_<subject>_<0-7>.wav` | what people sitting together say: 0-5 their talk, 6 the answer to your question, 7 the reply to your remark | no |
| `voices/en/chat_<subject>_<0-7>.wav` | the same in English | no |
| `sfx/<Name>.wav` | replaces the synthetic `Step0`-`Step2`, `Water`, `Wind`, `Market`, `Talk0`-`Talk2`, `CueThreat`, `CueGain`, `CueLoss` or `CueSwing` | as the original |

Events: `crier` `preacher` `charlatan` `auction` `edict` `musicians` `jugglers`
`unveiling` `storyteller` `astrologer` `quarrel` `dice` `tavern` `alms` `patrol`
`procession` `wedding` `funeral` `dance` `merchant` `water` `laundry` `dusk`.

A wrong name or format stops the build and says which file.

## Voices

`voice-script.csv` lists every line with its speaker and file name. Keep each file
under six seconds. After changing the lines in
`src/unreal/Source/Maskyr/Public/MaskyrCityLines.h` or `MaskyrTalk.h`, run
`python3 scripts/city-voices.py`.

## Music

Loops of 30 to 90 seconds that join without a click.

## Licences and Git

Only original or licensed audio. For every file added, record its source, tool and
plan, date and licence in [the asset inventory](../docs/asset-inventory.md). Do not
add non-commercial material (for instance CC BY-NC, or output of a free AI plan
that forbids commercial use). WAV files are stored with Git LFS: run
`git lfs install` once before committing them.
