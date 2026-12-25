#!/usr/bin/env python3
"""Which files of the audio folder become which sounds of the game. No engine needed."""
import runpy
import wave
from pathlib import Path

_HERE = Path(__file__).resolve().parent
# Replacements for the synthetic sounds, by the name the game asks for.
EFFECTS = ("Step0", "Step1", "Step2", "Water", "Wind", "Market", "Talk0", "Talk1", "Talk2",
           "CueThreat", "CueGain", "CueLoss", "CueSwing")
_ONE_SHOT = ("Step", "Talk", "Cue")


def _asset(relative, spoken):
    """(asset name, looping) for a file, or None when its place or name means nothing to the game."""
    parts, name = relative.parts, relative.stem
    if len(parts) == 2 and parts[0] == "music":
        return ("music_" + name, True) if name == "square" or name in spoken and not name.startswith("chat_") else None
    if len(parts) == 3 and parts[0] == "voices" and parts[1] in ("it", "en"):
        kind, _, number = name.rpartition("_")
        if number.isdigit() and int(number) < spoken.get(kind, 0):
            return f"voice_{parts[1]}_{kind}_{int(number)}", False
        return None
    if len(parts) == 2 and parts[0] == "sfx" and name in EFFECTS:
        return name, not name.startswith(_ONE_SHOT)
    return None


def plan(folder):
    """[(file, asset name, looping)] for the WAV files of the folder; raises naming every bad file."""
    voices = runpy.run_path(str(_HERE / "city-voices.py"))
    spoken = {kind: len(lines) for kind, _, lines in voices["scenes"]()}
    spoken.update({kind: len(lines) for kind, lines in voices["talks"]()})
    wanted, refused = [], []
    for file in sorted(Path(folder).rglob("*")):
        if not file.is_file() or file.name in (".gitkeep", "README.md", "voice-script.csv"):
            continue
        relative = file.relative_to(folder)
        asset = _asset(relative, spoken) if file.suffix.lower() == ".wav" else None
        if asset is None:
            refused.append(f"{relative.as_posix()}: not a name the game knows (see audio/README.md)")
            continue
        try:
            with wave.open(str(file), "rb") as sound:
                if sound.getsampwidth() != 2 or sound.getnchannels() not in (1, 2):
                    refused.append(f"{relative.as_posix()}: save it as 16-bit PCM, mono or stereo")
                    continue
        except (wave.Error, EOFError):
            refused.append(f"{relative.as_posix()}: not a readable 16-bit PCM WAV (from Git? run git lfs pull)")
            continue
        wanted.append((file, asset[0], asset[1]))
    if refused:
        raise ValueError("Audio files refused:\n" + "\n".join(refused))
    return wanted
