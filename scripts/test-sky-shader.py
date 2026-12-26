"""The sky dome's shader and the values the game gives it (#350). Portable; not an Unreal compile."""
import ast
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[1]
SOURCE=(ROOT/"src/unreal/Editor/sky_material.py").read_text(encoding="utf-8")
CLIENT="".join((ROOT/"src/unreal/Source/Maskyr/Private"/name).read_text(encoding="utf-8")
               for name in ("MaskyrPracticeView.cpp","MaskyrSkyView.cpp")
               if (ROOT/"src/unreal/Source/Maskyr/Private"/name).exists())


def constant(name):
    for node in ast.parse(SOURCE).body:
        if isinstance(node,ast.Assign) and any(isinstance(t,ast.Name) and t.id==name for t in node.targets):
            return ast.literal_eval(node.value)
    raise KeyError(name)


class SkyShaderTests(unittest.TestCase):
    def test_the_game_sets_only_what_the_material_declares_and_sets_all_of_it(self):
        vectors=set(re.findall(r'SkyPaint->SetVectorParameterValue\(TEXT\("(\w+)"\)',CLIENT))
        scalars=set(re.findall(r'SkyPaint->SetScalarParameterValue\(TEXT\("(\w+)"\)',CLIENT))
        self.assertEqual(vectors,set(constant("VECTORS")))
        self.assertEqual(scalars,set(constant("SCALARS")))

    def test_the_shader_compiles(self):
        compiler=os.environ.get("MASKYR_GLSLANG") or shutil.which("glslangValidator")
        if not compiler:self.skipTest("glslangValidator is not installed")
        inputs=["float3 V","float Time"]+["float3 "+n for n in constant("VECTORS")]+["float "+n for n in constant("SCALARS")]
        given=["at","at.x"]+["at"]*len(constant("VECTORS"))+["at.y"]*len(constant("SCALARS"))
        code="float4 Sky(%s)\n{\n%s\n}\nfloat4 main(float3 at:TEXCOORD0):SV_Target\n{\n    return Sky(%s);\n}\n"%(
            ",".join(inputs),constant("SKY"),",".join(given))
        with tempfile.TemporaryDirectory() as work:
            shader=Path(work)/"sky.hlsl";shader.write_text(code,encoding="utf-8")
            built=subprocess.run([compiler,"-D","-V","-S","frag","-e","main",str(shader),"-o",str(Path(work)/"sky.spv")],
                                 capture_output=True,text=True)
            self.assertEqual(built.returncode,0,built.stdout+built.stderr)


if __name__=="__main__":unittest.main()
