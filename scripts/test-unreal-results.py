"""Portable strict own-result projection tests."""
import importlib.util
from pathlib import Path
import unittest
spec=importlib.util.spec_from_file_location("results",Path(__file__).with_name("unreal-results.py"))
m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
MATCH="e49d01b8-8ee8-48d0-bda9-61be3226300a"
OTHER="e49d01b8-8ee8-48d0-bda9-61be3226300b"
def receipt():
    return dict(matchId=MATCH,mode="deathmatch",kind="ranked",state="completed",closedAt="2026-12-15T10:00:00Z",
                score=300,outcome="Victory",awardedXp=100,totalXpAfter=1000,hasScore=True,hasTotalXpAfter=True)
class ResultTests(unittest.TestCase):
    def test_exact_receipt_and_rating(self):
        value=m.receipt(receipt(),MATCH,True)
        self.assertEqual(value["xp"],100)
        self.assertEqual(m.rating(dict(matchId=MATCH,policyVersion="elo-v1",before=1000,after=1016,delta=16,playedAfter=4),MATCH)["delta"],16)
    def test_foreign_malformed_and_practice_xp(self):
        for changes in (dict(matchId=OTHER),dict(score=999999),dict(hasScore=False),dict(outcome="Draw"),dict(kind="practice"),dict(awardedXp=True)):
            value=receipt();value.update(changes)
            with self.assertRaises(ValueError):m.receipt(value,MATCH,True)
        value=receipt();value.update(kind="practice")
        with self.assertRaises(ValueError):m.receipt(value,MATCH,False)
    def test_abort_no_award_and_duplicate_history(self):
        value=receipt();value.update(state="aborted",score=None,outcome=None,awardedXp=0,totalXpAfter=None,hasScore=False,hasTotalXpAfter=False)
        self.assertEqual(m.receipt(value,MATCH,True)["state"],"aborted")
        with self.assertRaises(ValueError):m.history({"items":[receipt(),receipt()]})
    def test_unscored_legacy_practice_is_not_a_win(self):
        value=receipt();value.update(kind="practice",score=None,outcome=None,awardedXp=0,totalXpAfter=None,hasScore=False,hasTotalXpAfter=False)
        self.assertIsNone(m.receipt(value,MATCH,False)["score"])
    def test_unconfirmed_is_not_a_receipt(self):
        value=receipt();value["state"]="unconfirmed"
        with self.assertRaises(ValueError):m.receipt(value,MATCH,True)
if __name__=="__main__":unittest.main()
