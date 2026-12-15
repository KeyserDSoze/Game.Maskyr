"""Fail-closed contract for CPU submission benchmark evidence."""
import importlib.util
from pathlib import Path
import unittest

spec=importlib.util.spec_from_file_location("gate",Path(__file__).with_name("check-unreal-benchmark.py"))
gate=importlib.util.module_from_spec(spec);spec.loader.exec_module(gate)

class BenchmarkTests(unittest.TestCase):
    def rows(self):
        return [{"crowd":n,"frames":180,"instances":n*10,"batches":20,"p50Ms":1.0,
                 "p95Ms":2.0,"maxMs":3.0,"overBudget":0} for n in (100,200,300)]
    def test_valid(self):
        gate.validate({"metric":"cpu-submission","samples":self.rows()})
    def test_missing_invalid_or_fabricated_shape(self):
        for changes in ({"frames":0},{"p95Ms":-1},{"maxMs":.5},{"instances":0},{"overBudget":181},{"crowd":1000}):
            rows=self.rows();rows[1].update(changes)
            with self.assertRaises(ValueError):
                gate.validate({"metric":"cpu-submission","samples":rows})
        with self.assertRaises(ValueError):
            gate.validate({"metric":"gpu","samples":self.rows()})
        with self.assertRaises(ValueError):
            gate.validate({"metric":"cpu-submission","samples":self.rows()[:2]})

if __name__=="__main__":
    unittest.main()
