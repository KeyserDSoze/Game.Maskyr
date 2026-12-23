"""Regression tests for the Windows district dressing evidence check."""
import json
from pathlib import Path
import runpy
import subprocess
import sys
import tempfile
import unittest

ROOT=Path(__file__).resolve().parents[1]
LAYOUT=json.loads((ROOT/'scripts/fixtures/district-v3.json').read_text(encoding='utf-8'))
VALIDATOR=runpy.run_path(str(ROOT/'scripts/validate-district-interior-evidence.py'))

class InteriorEvidenceTests(unittest.TestCase):
    def test_current_plans_are_accepted(self):
        report=VALIDATOR['expected'](LAYOUT)
        self.assertEqual(report['storeyInstances'],504)
        self.assertEqual(report['interiorStairInstances'],1035)
        VALIDATOR['validate'](LAYOUT,report)

    def test_old_fixed_counts_are_rejected_with_field_names(self):
        report=VALIDATOR['expected'](LAYOUT)
        report['storeyInstances']=len(LAYOUT['storeys'])*36
        report['interiorStairInstances']=len(LAYOUT['lofts'])*63
        with self.assertRaisesRegex(ValueError,'storeyInstances.*interiorStairInstances'):
            VALIDATOR['validate'](LAYOUT,report)

    def test_cli_reports_the_mismatched_field(self):
        report=VALIDATOR['expected'](LAYOUT)
        report['interiorStairInstances']=len(LAYOUT['lofts'])*63
        with tempfile.TemporaryDirectory() as directory:
            path=Path(directory)/'report.json'
            path.write_text(json.dumps(report),encoding='utf-8-sig')
            result=subprocess.run([sys.executable,str(ROOT/'scripts/validate-district-interior-evidence.py'),
                str(ROOT/'scripts/fixtures/district-v3.json'),str(path)],capture_output=True,text=True)
            self.assertNotEqual(result.returncode,0)
            self.assertIn('interiorStairInstances',result.stderr)
        with tempfile.TemporaryDirectory() as directory:
            path=Path(directory)/'report.json'
            path.write_text(json.dumps(VALIDATOR['expected'](LAYOUT)),encoding='utf-8-sig')
            result=subprocess.run([sys.executable,str(ROOT/'scripts/validate-district-interior-evidence.py'),
                str(ROOT/'scripts/fixtures/district-v3.json'),str(path)],capture_output=True,text=True)
            self.assertEqual(result.returncode,0,result.stderr)

    def test_missing_or_changed_sources_are_rejected(self):
        report=VALIDATOR['expected'](LAYOUT)
        del report['classicalSourceSha256']
        with self.assertRaisesRegex(ValueError,'classicalSourceSha256'):
            VALIDATOR['validate'](LAYOUT,report)

if __name__=='__main__':unittest.main()
