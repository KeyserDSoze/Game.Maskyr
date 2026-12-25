#!/usr/bin/env python3
"""The city catalogue, its voice script and the audio folder rules agree. No engine needed."""
import re
import runpy
import tempfile
import unittest
import wave
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
voices = runpy.run_path(str(ROOT / "scripts/city-voices.py"))
audio = runpy.run_path(str(ROOT / "scripts/user-audio.py"))


def write(path, width=2):
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as sound:
        sound.setnchannels(1)
        sound.setsampwidth(width)
        sound.setframerate(48000)
        sound.writeframes(b"\0" * width * 480)


class CityAudioTests(unittest.TestCase):
    def test_the_client_knows_every_event_the_server_can_name(self):
        server = (ROOT / "src/unity/Assets/Maskyr/Runtime/Rules/VerticalCityProgram.cs").read_text(encoding="utf-8")
        kinds = re.findall(r'"(\w+)"', server[server.index("string[] Kinds="):server.index("public static bool Known")])
        client = voices["scenes"]()
        self.assertEqual([kind for kind, _, _ in client], kinds)
        for kind, _, lines in client:
            self.assertEqual(len(lines), 0 if kind == "dusk" else 6, kind)

    def test_the_seated_talk_has_a_file_for_every_line_but_the_players_own(self):
        talks = voices["talks"]()
        self.assertGreaterEqual(len(talks), 12)
        header = (ROOT / "src/unreal/Source/Maskyr/Public/MaskyrTalk.h").read_text(encoding="utf-8")
        for kind, lines in talks:
            self.assertEqual(len(lines), 8, kind)
            for english, italian in lines:
                self.assertIn(f'{{"{english}","{italian}"}}', header)
        self.assertEqual(dict(talks)["chat_dome"][6][0], "With a hoist and oxen, that went up and down without turning them.")

    def test_the_voice_script_is_up_to_date(self):
        self.assertEqual((ROOT / "audio/voice-script.csv").read_text(encoding="utf-8"), voices["script"](),
                         "run python3 scripts/city-voices.py")

    def test_files_become_the_sounds_the_game_asks_for(self):
        with tempfile.TemporaryDirectory() as folder:
            for name in ("music/square.wav", "music/dance.wav", "voices/it/crier_0.wav",
                         "voices/en/water_5.wav", "voices/it/chat_dome_7.wav", "sfx/Step1.wav", "sfx/Market.wav"):
                write(Path(folder) / name)
            found = {asset: looping for _, asset, looping in audio["plan"](folder)}
        self.assertEqual(found, {"music_square": True, "music_dance": True, "voice_it_crier_0": False,
                                 "voice_en_water_5": False, "voice_it_chat_dome_7": False, "Step1": False, "Market": True})

    def test_a_wrong_name_or_format_is_named_not_ignored(self):
        with tempfile.TemporaryDirectory() as folder:
            write(Path(folder) / "music/finale.wav")
            write(Path(folder) / "voices/it/crier_6.wav")
            write(Path(folder) / "voices/it/chat_dome_8.wav")
            write(Path(folder) / "voices/it/dusk_0.wav")
            write(Path(folder) / "sfx/Step0.wav", width=3)
            (Path(folder) / "music/square.mp3").write_bytes(b"ID3")
            with self.assertRaises(ValueError) as refused:
                audio["plan"](folder)
        for name in ("finale", "crier_6", "chat_dome_8", "dusk_0", "16-bit", "square.mp3"):
            self.assertIn(name, str(refused.exception))

    def test_the_folder_of_the_project_is_acceptable(self):
        folder = ROOT / "audio"
        if any(file.read_bytes().startswith(b"version https://git-lfs") for file in folder.rglob("*.wav")):
            self.skipTest("Audio files not fetched from Git LFS")
        audio["plan"](folder)


if __name__ == "__main__":
    unittest.main()
