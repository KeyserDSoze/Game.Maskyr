from pathlib import Path
import xml.etree.ElementTree as ET
root = Path(__file__).resolve().parent.parent / "TestResults" / "Unity"
for mode, minimum in (("EditMode", 32), ("PlayMode", 11)):
    result = ET.parse(root / f"{mode}.xml").getroot()
    if int(result.get("passed", "0")) < minimum or int(result.get("failed", "0")) or int(result.get("skipped", "0")):
        raise SystemExit(f"Incomplete or failed {mode} tests")
    print(f"{mode}: {result.get('passed')} passed")
