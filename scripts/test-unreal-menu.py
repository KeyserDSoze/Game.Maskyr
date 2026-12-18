"""Portable menu state-machine tests with an in-memory fake player API."""
import importlib.util
from pathlib import Path
import unittest
from datetime import datetime, timedelta, timezone

spec=importlib.util.spec_from_file_location("menu",Path(__file__).with_name("unreal-menu.py"))
menu=importlib.util.module_from_spec(spec)
spec.loader.exec_module(menu)
MATCH="e49d01b8-8ee8-48d0-bda9-61be3226300a"

class Api:
    def __init__(self):
        self.calls=[]
        self.assigned=False
        self.selection={"characterId":"noble","skills":["disguise","smoke"]}
    def login(self):
        self.calls.append(("login",))
    def call(self,path,method="GET",body=None):
        self.calls.append((path,method,body))
        if path.endswith("/progression"):
            return {"level":1,"totalXp":0,"unlockedCharacters":["noble"],"unlockedSkills":["disguise","smoke"]}
        if path.endswith("/loadout"):
            if method=="PUT":
                self.selection=body
            return self.selection
        if path.endswith("/ticket") or path.endswith("/resume") or path.endswith("/ranked-ticket") or path.endswith("/ranked-resume"):
            return {"matchId":MATCH,"token":"a"*64,"expiresAt":(datetime.now(timezone.utc)+timedelta(seconds=10)).isoformat()}
        if path.endswith("/ranked-queue"):
            return {"state":"reserved" if self.assigned else "queued"}
        if path.endswith("/me") or "/join?" in path:
            return {"state":"assigned","mode":"wanted","matchId":MATCH,"admitted":False} if self.assigned else {"state":"queued","mode":"wanted"}
        raise AssertionError(path)

class MenuTests(unittest.TestCase):
    def setUp(self):
        self.api=Api()
        self.state=menu.Menu(self.api,ranked=True,resume=True)
    def login(self):
        self.state.execute({"action":"login"})
        self.assertEqual(self.state.snapshot()["state"],"ready")
    def test_profile_and_locked_selection(self):
        self.login()
        self.assertEqual(self.state.snapshot()["characters"],["noble"])
        with self.assertRaises(ValueError):
            self.state.execute({"action":"save","character":"phantom","skills":["blink"]})
        self.assertEqual(self.api.selection["characterId"],"noble")
        self.state.execute({"action":"save","character":"noble","skills":["smoke"]})
        self.assertEqual(self.state.snapshot()["equipped"],["smoke"])
    def test_practice_assignment_one_shot_and_same_match_resume(self):
        self.login()
        self.state.execute({"action":"join","mode":"wanted"})
        self.api.assigned=True
        self.state.execute({"action":"poll"})
        status=self.state.snapshot()
        self.assertEqual(status["state"],"match")
        self.assertEqual(status["handoff"]["matchId"],MATCH)
        self.assertNotIn("handoff",self.state.snapshot())
        self.state.execute({"action":"resume"})
        self.assertEqual(self.state.snapshot()["handoff"]["matchId"],MATCH)
        self.assertIn(("/api/matchmaking/resume","POST",{"matchId":MATCH}),self.api.calls)
        with self.assertRaises(ValueError):
            self.state.execute({"action":"resume"})
    def test_ranked_explicit_and_no_machine_endpoint(self):
        self.login()
        self.state.execute({"action":"ranked"})
        self.api.assigned=True
        self.state.execute({"action":"poll"})
        self.assertTrue(self.state.snapshot()["handoff"]["ranked"])
        self.assertFalse(any("internal" in c[0] for c in self.api.calls))
    def test_expired_ticket_never_handed_off(self):
        self.login()
        with self.assertRaises(ValueError):
            self.state.ticket({"matchId":MATCH,"token":"a"*64,"expiresAt":"2000-01-01T00:00:00Z"})
        self.assertNotIn("handoff",self.state.snapshot())

    def test_unknown_command_and_no_secret_projection(self):
        with self.assertRaises(ValueError):
            self.state.execute({"action":"login","token":"secret"})
        with self.assertRaises(ValueError):
            self.state.execute({"action":"internal"})
        self.login()
        self.assertNotIn("token",self.state.snapshot())
        self.assertNotIn("refresh_token",self.state.snapshot())

class ControllerTests(unittest.TestCase):
    def test_completed_handoff_takes_precedence_over_late_command(self):
        api=Api()
        state=menu.Menu(api)
        state.execute({"action":"login"})
        state.execute({"action":"join","mode":"wanted"})
        api.assigned=True
        control=menu.Controller(state)
        try:
            control.request({"action":"poll"})
            control.future.result(timeout=3)
            reply=control.request({"action":"leave"})
            self.assertEqual(reply["handoff"]["matchId"],MATCH)
            self.assertFalse(reply["busy"])
            self.assertIsNone(control.future)
            self.assertNotIn("handoff",control.request({"action":"poll"}))
        finally:
            control.close()

if __name__=="__main__":
    unittest.main()
