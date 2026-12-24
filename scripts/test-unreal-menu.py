"""Portable menu state-machine tests with an in-memory fake player API."""
import importlib.util
import io
import json
from pathlib import Path
import unittest
import urllib.error
import urllib.request
from datetime import datetime, timedelta, timezone

spec=importlib.util.spec_from_file_location("menu",Path(__file__).with_name("unreal-menu.py"))
menu=importlib.util.module_from_spec(spec)
spec.loader.exec_module(menu)
MATCH="e49d01b8-8ee8-48d0-bda9-61be3226300a"
TRAINED="6f1d2c94-0d6f-4a55-9e55-6a0c2a7d9b11"

def refusal(status,code):
    return urllib.error.HTTPError("http://127.0.0.1:8080",status,"refused",{},io.BytesIO(json.dumps({"code":code}).encode()))

class Api:
    def __init__(self):
        self.calls=[]
        self.assigned=False
        self.selection={"characterId":"noble","skills":["disguise","smoke"]}
        self.failure=None
        self.name=""
    def login(self,user,password):
        self.calls.append(("login",user))
        if self.failure:
            raise self.failure
        self.name=user
    def register(self,user,password):
        self.calls.append(("register",user))
        if self.failure:
            raise self.failure
        self.name=user
    def logout(self):
        self.calls.append(("logout",))
    def call(self,path,method="GET",body=None):
        self.calls.append((path,method,body))
        if self.failure:
            raise self.failure
        if path.endswith("/progression"):
            return {"level":1,"totalXp":0,"currentLevelXp":0,"nextLevelXp":250,"unlockedCharacters":["noble"],
                    "unlockedSkills":["disguise","smoke"],"characterLevels":{"noble":1,"alchemist":3,"mercenary":6,"phantom":10}}
        if path.endswith("/account"):
            return {"userName":self.name}
        if path.endswith("/training-grants"):
            return {"grant":"c"*64,"expiresAt":(datetime.now(timezone.utc)+timedelta(hours=12)).isoformat()}
        if path.endswith("/statistics"):
            return {"modes":[{"mode":"contract","kind":"training","completed":2,"aborted":0,"scored":2,"victories":1,
                "defeats":1,"draws":0,"totalScore":200,"bestScore":300,"awardedXp":0,"targets":3,"mistakes":2,"falls":4}]}
        if "/matches?limit=" in path:
            return {"items":[{"matchId":TRAINED,"mode":"contract","kind":"training","state":"completed",
                "closedAt":"2026-12-24T10:00:00+00:00","score":300,"outcome":"Victory","awardedXp":0,"totalXpAfter":None,
                "hasScore":True,"hasTotalXpAfter":False,"training":{"difficulty":"expert","character":"scholar",
                "placement":1,"targets":3,"mistakes":1,"falls":2}}]}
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
        self.state.execute({"action":"login","userName":"user1","password":"user1"})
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
        for bad in ({"userName":"","password":"x"},{"userName":"a","password":""},{"userName":1,"password":"x"},
                    {"userName":"a","password":"x"*65}):
            with self.assertRaises(ValueError):
                self.state.execute(dict(bad,action="login"))
        with self.assertRaises(ValueError):
            self.state.execute({"action":"internal"})
        self.login()
        self.assertNotIn("token",self.state.snapshot())
        self.assertNotIn("refresh_token",self.state.snapshot())

class ControllerTests(unittest.TestCase):
    def test_completed_handoff_takes_precedence_over_late_command(self):
        api=Api()
        state=menu.Menu(api)
        state.execute({"action":"login","userName":"user1","password":"user1"})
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

class AccountTests(unittest.TestCase):
    def setUp(self):
        self.api=Api()
        self.state=menu.Menu(self.api)
        self.control=menu.Controller(self.state)
    def tearDown(self):
        self.control.close()
    def run_command(self,command):
        self.control.request(command)
        try:
            self.control.future.result(timeout=3)
        except Exception:
            pass
        return self.control.request({"action":"poll"})
    def test_sign_in_shows_the_account_and_never_the_password(self):
        view=self.run_command({"action":"login","userName":"user1","password":"secret-password"})
        self.assertEqual((view["state"],view["user"],view["level"],view["xp"],view["levelXp"],view["nextXp"]),
                         ("ready","user1",1,0,0,250))
        self.assertEqual(view["unlockLevels"],{"noble":1,"alchemist":3,"mercenary":6,"phantom":10})
        self.assertEqual(view["grant"],"c"*64)
        self.assertEqual(view["statistics"],[{"mode":"contract","kind":"training","completed":2,"victories":1,"defeats":1,
            "draws":0,"totalScore":200,"bestScore":300,"targets":3,"mistakes":2,"falls":4}])
        self.assertEqual((view["history"][0]["kind"],view["history"][0]["placement"],view["history"][0]["character"]),
                         ("training",1,"scholar"))
        self.assertNotIn("secret-password",json.dumps(view))
        self.assertIn(("/api/players/me/matches?limit=8","GET",None),self.api.calls)
    def test_a_new_account_is_signed_in_and_signing_out_forgets_everything(self):
        view=self.run_command({"action":"register","userName":"nuovo","password":"una parola lunga"})
        self.assertEqual((view["state"],view["user"]),("ready","nuovo"))
        self.assertIn(("register","nuovo"),self.api.calls)
        view=self.run_command({"action":"logout"})
        self.assertEqual((view["state"],view["user"],view["level"],view["characters"]),("signed-out","",0,[]))
        for key in ("grant","statistics","history","unlockLevels"):
            self.assertNotIn(key,view)
        self.assertIn(("logout",),self.api.calls)
    def test_refusals_are_named_and_keep_the_start_screen(self):
        for failure,code in ((refusal(401,"invalid-credentials"),"invalid-credentials"),(refusal(409,"name-taken"),"name-taken"),
                             (refusal(400,"weak-password"),"weak-password"),(refusal(429,"locked"),"locked"),
                             (refusal(500,"<script>"),"failed"),(urllib.error.URLError("down"),"offline"),(ValueError("x"),"failed")):
            self.api.failure=failure
            view=self.run_command({"action":"login","userName":"user1","password":"user1"})
            self.assertEqual((view["state"],view["error"],view["errorCode"]),("signed-out",True,code))
            # The start screen polls all the time: the reason stays until the next request.
            later=self.control.request({"action":"poll"})
            self.assertEqual((later["busy"],later["error"],later["errorCode"]),(False,True,code))
        self.api.failure=None
        view=self.run_command({"action":"login","userName":"user1","password":"user1"})
        self.assertEqual((view["error"],view["errorCode"]),(False,""))
    def test_a_half_loaded_account_is_not_shown(self):
        call=self.api.call
        def broken(path,method="GET",body=None):
            if path.endswith("/statistics"):
                raise urllib.error.URLError("down")
            return call(path,method,body)
        self.api.call=broken
        view=self.run_command({"action":"login","userName":"user1","password":"user1"})
        self.assertEqual((view["state"],view["errorCode"],view["user"],view["level"],view["xp"],view["characters"],view["character"]),
                         ("signed-out","offline","",0,0,[],""))
        for key in ("grant","statistics","history","unlockLevels","levelXp"):
            self.assertNotIn(key,view)
        # The session that was opened is revoked, not left behind until it expires.
        self.assertEqual(self.api.calls[-1],("logout",))
    def test_an_expired_session_returns_to_the_start_screen(self):
        self.run_command({"action":"login","userName":"user1","password":"user1"})
        self.api.failure=refusal(401,"invalid-credentials")
        view=self.run_command({"action":"refresh"})
        self.assertEqual((view["state"],view["errorCode"],view["user"]),("signed-out","expired",""))

class PlayerApiTests(unittest.TestCase):
    def test_the_token_stays_in_the_companion(self):
        seen=[]
        class Reply(io.BytesIO):
            def __init__(self,status,body):
                super().__init__(body)
                self.status=status
        class Http:
            def open(self,request,timeout):
                seen.append((request.get_method(),request.full_url,request.get_header("Authorization"),request.data))
                if request.get_method()=="DELETE":
                    return Reply(204,b"")
                return Reply(200,json.dumps({"userName":"user1","accessToken":"mk1_"+"a"*64,"expiresAt":"2027-01-01T00:00:00Z"}).encode())
        original=menu.local.smoke.http
        menu.local.smoke.http=Http()
        try:
            api=menu.PlayerApi()
            api.login("user1","user1")
            api.call("/api/players/me/statistics")
            api.logout()
            with self.assertRaises(ValueError):
                api.call("/api/players/me/statistics")
        finally:
            menu.local.smoke.http=original
        self.assertEqual([(m,u[len(menu.login.API):],a) for m,u,a,_ in seen],[("POST","/api/sessions",None),
            ("GET","/api/players/me/statistics","Bearer mk1_"+"a"*64),("DELETE","/api/sessions/current","Bearer mk1_"+"a"*64)])
        self.assertEqual(json.loads(seen[0][3]),{"userName":"user1","password":"user1"})

class ServerTests(unittest.TestCase):
    def test_the_game_signs_in_over_the_loopback_capability(self):
        control=menu.Controller(menu.Menu(Api()))
        try:
            with menu.serve(control,"k"*64) as port:
                def post(body,key="k"*64):
                    request=urllib.request.Request("http://127.0.0.1:%d/menu"%port,data=json.dumps(body).encode(),
                        headers={"Authorization":"Bearer "+key},method="POST")
                    with urllib.request.build_opener(urllib.request.ProxyHandler({})).open(request,timeout=5) as response:
                        return json.load(response)
                self.assertTrue(post({"action":"login","userName":"user1","password":"user1"})["busy"])
                control.future.result(timeout=3)
                self.assertEqual(post({"action":"poll"})["user"],"user1")
                with self.assertRaises(urllib.error.HTTPError):
                    post({"action":"poll"},"x"*64)
        finally:
            control.close()

if __name__=="__main__":
    unittest.main()
