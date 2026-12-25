#!/usr/bin/env python3
"""The script of every line said in the city, with the file each voice goes in."""
import csv
import io
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
HEADER = ROOT / "src/unreal/Source/Maskyr/Public/MaskyrCityLines.h"
TALK = ROOT / "src/unreal/Source/Maskyr/Public/MaskyrTalk.h"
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


def talks(text=None):
    """[(key, [(line_en, line_it), ...])] of the seated talk: six lines, then the answer and the reply."""
    text = text or TALK.read_text(encoding="utf-8")
    body = text[text.index("constexpr Topic Topics[]"):text.index("constexpr int Count=")]
    found = []
    for block in re.split(r'(?=\{"\w+",\{\n)', body)[1:]:
        key = re.match(r'\{"(\w+)"', block).group(1)
        said = re.findall(_PAIR, block)
        # Lines, then question, answer, remark and reply; the player's own are not voiced.
        found.append(("chat_" + key, said[:6] + [said[7], said[9]]))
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
        for kind, lines in talks():
            for number, line in enumerate(lines):
                speaker = ("Seated, second voice", "Seduto, seconda voce") if number < 6 and number % 2 else ("Seated", "Seduto")
                rows.writerow([f"voices/{language}/{kind}_{number}.wav", speaker[column], line[column]])
    return out.getvalue()


if __name__ == "__main__":
    SCRIPT.write_text(script(), encoding="utf-8", newline="\n")
    print(f"Wrote {SCRIPT.relative_to(ROOT)}")
