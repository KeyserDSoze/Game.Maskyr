#!/usr/bin/env python3
"""The script of every line said in the city, with the file each voice goes in."""
import csv
import io
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
HEADER = ROOT / "src/unreal/Source/Maskyr/Public/MaskyrCityLines.h"
SCRIPT = ROOT / "audio/voice-script.csv"
_PAIR = r'\{"([^"]*)","([^"]*)"\}'
_SCENE = re.compile(r'\{"(\w+)",' + _PAIR + "," + _PAIR + r",\{(.*?)\}\}", re.S)


def scenes(text=None):
    """[(kind, (speaker_en, speaker_it), [(line_en, line_it), ...])] in the order of the header."""
    text = text or HEADER.read_text(encoding="utf-8")
    body = text[text.index("constexpr Scene Scenes[]"):text.index("// Ticks at thirty")]
    found = []
    for match in _SCENE.finditer(body):
        kind, _, _, speaker_en, speaker_it, lines = match.groups()
        found.append((kind, (speaker_en, speaker_it), re.findall(_PAIR, lines + "}")))
    return found


def script():
    """The CSV text: one row per language and line."""
    out = io.StringIO()
    rows = csv.writer(out, lineterminator="\n")
    rows.writerow(["file", "speaker", "text"])
    for language, column in (("it", 1), ("en", 0)):
        for kind, speaker, lines in scenes():
            for number, line in enumerate(lines):
                rows.writerow([f"voices/{language}/{kind}_{number}.wav", speaker[column], line[column]])
    return out.getvalue()


if __name__ == "__main__":
    SCRIPT.write_text(script(), encoding="utf-8", newline="\n")
    print(f"Wrote {SCRIPT.relative_to(ROOT)}")
