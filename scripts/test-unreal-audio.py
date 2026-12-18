#!/usr/bin/env python3
"""No engine needed: deterministic, bounded, original PCM generation contract."""
import importlib.util
import pathlib
import tempfile
import unittest
import wave
import array
import sys

spec=importlib.util.spec_from_file_location("audio",pathlib.Path(__file__).with_name("unreal-audio.py"))
audio=importlib.util.module_from_spec(spec)
spec.loader.exec_module(audio)

class AudioTests(unittest.TestCase):
    def test_asset_set_and_repeatability(self):
        with tempfile.TemporaryDirectory() as first, tempfile.TemporaryDirectory() as second:
            a=audio.generate(pathlib.Path(first))
            b=audio.generate(pathlib.Path(second))
            self.assertEqual(set(a),{"Step0","Step1","Step2","Water","Wind","Market","Talk0","Talk1","Talk2","CueThreat","CueGain","CueLoss","CueSwing"})
            for name in a:
                self.assertEqual(a[name].read_bytes(),b[name].read_bytes())
                with wave.open(str(a[name]),"rb") as wav:
                    self.assertEqual((wav.getnchannels(),wav.getsampwidth(),wav.getframerate()),(1,2,24000))
                    samples=array.array("h",wav.readframes(wav.getnframes()))
                    if sys.byteorder!="little":
                        samples.byteswap()
                    self.assertGreater(max(abs(x) for x in samples),100)
                    self.assertLessEqual(max(abs(x) for x in samples),28000)
                    if name.startswith("Step"):
                        self.assertLessEqual(len(samples),7200)
                        self.assertEqual(samples[0],0)
                        self.assertEqual(samples[-1],0)
                    elif name.startswith("Talk"):
                        self.assertGreaterEqual(len(samples),24000)
                        self.assertLessEqual(len(samples),48000)
                        self.assertEqual(samples[0],0)
                        self.assertEqual(samples[-1],0)
                    elif name.startswith("Cue"):
                        self.assertGreaterEqual(len(samples),2400)
                        self.assertLessEqual(len(samples),14400)
                        self.assertEqual(samples[0],0)
                        self.assertEqual(samples[-1],0)
                    else:
                        self.assertEqual(len(samples),96000)
                        self.assertLess(abs(samples[-1]-samples[0]),1000)
    def test_variants_differ(self):
        with tempfile.TemporaryDirectory() as directory:
            files=audio.generate(pathlib.Path(directory))
            self.assertEqual(len({files[f"Step{i}"].read_bytes() for i in range(3)}),3)
            self.assertEqual(len({files[f"Talk{i}"].read_bytes() for i in range(3)}),3)
            self.assertEqual(len({files[n].read_bytes() for n in files if n.startswith("Cue")}),4)

if __name__=="__main__":
    unittest.main()
