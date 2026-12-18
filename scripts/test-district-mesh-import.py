"""Portable validation of the generated FBX evidence before Unreal import."""
import hashlib
import json
from pathlib import Path
import runpy
import sys
import tempfile
import types
import unittest
from unittest.mock import patch

ROOT=Path(__file__).resolve().parents[1]
with patch.dict(sys.modules,{"unreal":types.ModuleType("unreal")}):
    M=runpy.run_path(str(ROOT/"src/unreal/Editor/import_district_meshes.py"))

def digest(data):return hashlib.sha256(data).hexdigest()

class MeshImportTests(unittest.TestCase):
    def setUp(self):
        self.temp=tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root=Path(self.temp.name)
        self.out=self.root/"output"
        self.out.mkdir()
        sources={}
        for name in M["SOURCES"]:
            path=self.root/name
            path.parent.mkdir(parents=True,exist_ok=True)
            data=(ROOT/name).read_bytes()
            path.write_bytes(data)
            sources[name]=digest(data)
        files={}
        for name in M["NAMES"]:
            data=name.encode()
            (self.out/(name+".fbx")).write_bytes(data)
            files[name]=digest(data)
        self.manifest={"version":1,"sources":sources,"files":files}
        self.save()

    def save(self):
        (self.out/"manifest.json").write_text(json.dumps(self.manifest),encoding="utf-8")

    def test_valid_manifest(self):
        self.assertEqual(M["validate"](self.out,self.root),self.manifest)

    def test_rejects_modified_fbx_and_source(self):
        path=self.out/"ArchStone.fbx"
        old=path.read_bytes()
        path.write_bytes(b"changed")
        with self.assertRaisesRegex(RuntimeError,"file evidence"):M["validate"](self.out,self.root)
        path.write_bytes(old)
        (self.root/"scripts/district-meshes.py").write_text("changed",encoding="utf-8")
        with self.assertRaisesRegex(RuntimeError,"source evidence"):M["validate"](self.out,self.root)

    def test_rejects_unexpected_or_missing_names(self):
        self.manifest["files"]["../Other"]=digest(b"x")
        self.save()
        with self.assertRaisesRegex(RuntimeError,"incomplete"):M["validate"](self.out,self.root)

if __name__=="__main__":unittest.main()
