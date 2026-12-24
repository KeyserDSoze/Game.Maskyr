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
    def test_training_matches_are_listed_without_xp_and_never_awaited(self):
        value=receipt();value.update(kind="training",mode="contract",awardedXp=0,totalXpAfter=None,hasTotalXpAfter=False,
            training=dict(difficulty="expert",character="pilgrim",placement=2,targets=3,mistakes=0,falls=1))
        view=m.receipt(value)
        self.assertEqual((view["kind"],view["placement"],view["character"],view["xp"]),("training",2,"pilgrim",0))
        with self.assertRaises(ValueError):m.receipt(value,MATCH,False)
        for changes in (dict(awardedXp=1),dict(mode="manhunt"),dict(training=None),
                        dict(training=dict(value["training"],placement=5)),dict(training=dict(value["training"],character="x"))):
            with self.assertRaises(ValueError):m.receipt(dict(value,**changes))
    def test_statistics_rows_are_exact(self):
        row=dict(mode="contract",kind="training",completed=2,aborted=0,scored=2,victories=1,defeats=1,draws=0,
                 totalScore=-100,bestScore=None,awardedXp=0,targets=3,mistakes=2,falls=4)
        self.assertEqual(m.statistics({"modes":[row]})[0]["totalScore"],-100)
        for bad in ([row,row],[dict(row,kind="practice")],[dict(row,completed=-1)],[dict(row,bestScore="1")]):
            with self.assertRaises(ValueError):m.statistics({"modes":bad})
if __name__=="__main__":unittest.main()
