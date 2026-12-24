"""Portable private lobby workflow: no server or Unreal needed."""
import importlib.util
from pathlib import Path
import unittest
spec=importlib.util.spec_from_file_location("menu",Path(__file__).with_name("unreal-menu.py"))
m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
from datetime import datetime,timezone,timedelta
MATCH="e49d01b8-8ee8-48d0-bda9-61be3226300a"
LOBBY="e49d01b8-8ee8-48d0-bda9-61be3226300b"
class Api:
    def __init__(self):self.owner=True;self.count=1;self.started=False;self.calls=[]
    def login(self,user,password):pass
    def call(self,path,method="GET",body=None):
        self.calls.append((path,method,body))
        lobby=dict(lobbyId=LOBBY,mode="wanted",memberCount=self.count,isOwner=self.owner,expiresAt=(datetime.now(timezone.utc)+timedelta(minutes=5)).isoformat())
        if path.endswith("/progression"):return dict(level=1,totalXp=0,currentLevelXp=0,nextLevelXp=250,characterLevels={"noble":1},
                                                     unlockedCharacters=["noble"],unlockedSkills=["smoke"])
        if path.endswith("/account"):return dict(userName="user1")
        if path.endswith("/statistics"):return dict(modes=[])
        if "/matches?limit=" in path:return dict(items=[])
        if path.endswith("/training-grants"):return dict(grant="c"*64)
        if path.endswith("/loadout"):return dict(characterId="noble",skills=["smoke"])
        if path=="/api/lobbies":return dict(lobby=lobby,inviteCode="a"*32)
        if path=="/api/lobbies/join":return lobby
        if path=="/api/lobbies/start":self.started=True;return dict(state="assigned",mode="wanted",matchId=MATCH,admitted=False)
        if path=="/api/lobbies/me":return dict(state="idle") if self.started or method=="DELETE" else dict(state="lobby",lobby=lobby)
        if path=="/api/matchmaking/me":return dict(state="assigned",mode="wanted",matchId=MATCH,admitted=False)
        if path=="/api/matchmaking/ticket":return dict(matchId=MATCH,token="b"*64,expiresAt=(datetime.now(timezone.utc)+timedelta(seconds=30)).isoformat())
        raise AssertionError(path)
class LobbyTests(unittest.TestCase):
    def setUp(self):
        self.api=Api();self.menu=m.Menu(self.api);self.menu.execute({"action":"login","userName":"user1","password":"user1"})
    def test_owner_full_start(self):
        self.menu.execute({"action":"create-lobby","mode":"wanted"})
        self.assertEqual(self.menu.snapshot()["lobby"]["invite"],"a"*32)
        with self.assertRaises(ValueError):self.menu.execute({"action":"start-lobby"})
        self.api.count=4;self.menu.execute({"action":"poll"});self.menu.execute({"action":"start-lobby"})
        self.assertEqual(self.menu.snapshot()["handoff"]["matchId"],MATCH)
        self.assertNotIn("lobby",self.menu.snapshot())
    def test_member_observes_assignment_and_cannot_start(self):
        self.api.owner=False;self.api.count=4
        self.menu.execute({"action":"join-lobby","invite":"a"*32})
        self.assertNotIn("invite",self.menu.snapshot()["lobby"])
        with self.assertRaises(ValueError):self.menu.execute({"action":"start-lobby"})
        self.api.started=True;self.menu.execute({"action":"poll"})
        self.assertEqual(self.menu.snapshot()["handoff"]["matchId"],MATCH)
    def test_invalid_invite_and_leave(self):
        with self.assertRaises(ValueError):self.menu.execute({"action":"join-lobby","invite":"invalid"})
        self.menu.execute({"action":"create-lobby","mode":"wanted"})
        self.menu.execute({"action":"leave"})
        self.assertEqual(self.menu.snapshot()["state"],"ready")
if __name__=="__main__":unittest.main()
