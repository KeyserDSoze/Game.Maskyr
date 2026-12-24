"""Local development companion: account sign-in, own profile, queue and one-shot ticket handoff."""
import argparse
from datetime import datetime, timezone
from concurrent.futures import ThreadPoolExecutor
from contextlib import contextmanager
import importlib.util
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
import os
from pathlib import Path
import re
import secrets
import subprocess
import threading
import time
import urllib.error
import urllib.request
import uuid

ROOT=Path(__file__).resolve().parent.parent
def load(name,file):
    spec=importlib.util.spec_from_file_location(name,ROOT/"scripts"/file)
    module=importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module

local=load("local","unreal-local.py")
login=local.login
results=load("results","unreal-results.py")
MODES=("deathmatch","wanted","assassinate","manhunt")
CHARACTERS=("noble","alchemist","mercenary","phantom")
SKILLS=("disguise","smoke","decoy","morph","reveal","poison","silence","blink")
# Refusals the start screen can explain; anything else is reported without details.
REFUSALS=("invalid-credentials","name-taken","weak-password","invalid-user-name","locked")

def require(condition):
    if not condition:
        raise ValueError("Invalid menu state or response")

def catalog(values,allowed):
    require(isinstance(values,list) and 0<len(values)<=len(allowed) and
            all(isinstance(v,str) and v in allowed for v in values) and len(set(values))==len(values))
    return list(values)

def valid_match(value):
    try:
        return isinstance(value,str) and str(uuid.UUID(value))==value and uuid.UUID(value).int!=0
    except (ValueError,AttributeError):
        return False

class PlayerApi:
    """Holds the session token of the signed-in player; the game never receives it."""
    def __init__(self):
        self.access=None
    def send(self,path,method,data,headers):
        request=urllib.request.Request(login.API+path,data=data,headers=headers,method=method)
        with local.smoke.http.open(request,timeout=10) as response:
            if response.status==204:
                return None
            raw=response.read(65537)
            require(len(raw)<=65536)
            return json.loads(raw)
    def enter(self,path,user,password):
        self.access=None
        reply=self.send(path,"POST",json.dumps({"userName":user,"password":password}).encode(),
            {"Content-Type":"application/json"})
        token=reply.get("accessToken")
        require(isinstance(token,str) and re.fullmatch(r"mk1_[0-9a-f]{64}",token))
        self.access=token
    def login(self,user,password):
        self.enter("/api/sessions",user,password)
    def register(self,user,password):
        self.enter("/api/accounts",user,password)
    def logout(self):
        try:
            if self.access:
                self.call("/api/sessions/current","DELETE")
        finally:
            self.access=None
    def call(self,path,method="GET",body=None):
        require(bool(self.access))
        data=b"" if method=="POST" else None
        headers={"Authorization":"Bearer "+self.access}
        if body is not None:
            data=json.dumps(body).encode()
            headers["Content-Type"]="application/json"
        return self.send(path,method,data,headers)

class Menu:
    """Only one serialized command at a time; snapshots contain no password or session token."""
    def __init__(self,api,ranked=False,resume=False):
        self.api=api
        self.ranked_enabled=ranked
        self.resume_enabled=resume
        self.error=False
        self.code=""
        self.forget()

    def forget(self):
        # Nothing of the previous player survives signing out.
        self.state="signed-out"
        self.user=""
        self.level=0
        self.xp=0
        self.level_xp=0
        self.next_xp=None
        self.unlock_levels={}
        self.statistics=None
        self.grant=None
        self.characters=[]
        self.skills=[]
        self.character=""
        self.equipped=[]
        self.mode="deathmatch"
        self.ranked=False
        self.match=None
        self.resumed=False
        self.heartbeat=0
        self.handoff=None
        self.lobby=None
        self.last_match=None
        self.last_ranked=False
        self.receipt=None
        self.rating=None
        self.history=None

    def fail(self,error):
        self.error=True
        if isinstance(error,urllib.error.HTTPError) and error.code==401 and self.state!="signed-out":
            self.forget()
            self.code="expired"
            return
        # A sign-in that stopped half way leaves nothing of the account behind.
        if self.state=="signed-out":
            self.forget()
        self.code="failed"
        if isinstance(error,urllib.error.HTTPError):
            try:
                code=json.loads(error.read(1024)).get("code")
            except Exception:
                return
            if code in REFUSALS:
                self.code=code
        elif isinstance(error,OSError):
            self.code="offline"

    def snapshot(self):
        view={"state":self.state,"busy":False,"error":self.error,"errorCode":self.code,"user":self.user,
              "level":self.level,"xp":self.xp,
              "characters":self.characters[:],"skills":self.skills[:],"character":self.character,
              "equipped":self.equipped[:],"rankedEnabled":self.ranked_enabled,"resumeEnabled":self.resume_enabled}
        if self.state!="signed-out":
            view["levelXp"],view["nextXp"]=self.level_xp,self.next_xp
            view["unlockLevels"]=dict(self.unlock_levels)
        if self.statistics is not None:
            view["statistics"]=[dict(v) for v in self.statistics]
        if self.grant is not None:
            view["grant"]=self.grant
        if self.lobby is not None:
            view["lobby"]=dict(self.lobby)
        if self.last_match is not None:
            view["resultPending"]=self.receipt is None
        if self.receipt is not None:
            view["receipt"]=dict(self.receipt)
        if self.rating is not None:
            view["rating"]=dict(self.rating)
        if self.history is not None:
            view["history"]=[dict(v) for v in self.history]
        if self.handoff:
            view["handoff"]=self.handoff
            self.handoff=None
        return view

    def profile(self):
        p=self.api.call("/api/players/me/progression")
        selection=self.api.call("/api/players/me/loadout")
        characters=catalog(p["unlockedCharacters"],CHARACTERS)
        skills=catalog(p["unlockedSkills"],SKILLS)
        equipped=catalog(selection["skills"],skills)
        require(type(p["level"]) is int and 1<=p["level"]<=10000 and
                type(p["totalXp"]) is int and 0<=p["totalXp"]<=9007199254740991 and
                selection["characterId"] in characters and len(equipped)<=2)
        start,following,levels=p["currentLevelXp"],p["nextLevelXp"],p["characterLevels"]
        require(type(start) is int and 0<=start<=p["totalXp"] and
                (following is None or type(following) is int and p["totalXp"]<following<=9007199254740991))
        require(isinstance(levels,dict) and all(k in CHARACTERS and type(v) is int and 1<=v<=10000 for k,v in levels.items()))
        self.level,self.xp=p["level"],p["totalXp"]
        self.level_xp,self.next_xp,self.unlock_levels=start,following,dict(levels)
        self.characters,self.skills=characters,skills
        self.character,self.equipped=selection["characterId"],equipped

    def past_matches(self):
        return results.history(self.api.call("/api/players/me/matches?limit=8"))

    def reload(self):
        # Everything the home screen shows, read again from the server.
        self.profile()
        user=self.api.call("/api/players/me/account").get("userName")
        require(isinstance(user,str) and re.fullmatch(r"[A-Za-z0-9_.-]{1,20}",user))
        statistics=results.statistics(self.api.call("/api/players/me/statistics"))
        history=self.past_matches()
        # Lets the training server save this player's matches against the computer.
        grant=self.api.call("/api/players/me/training-grants","POST").get("grant")
        require(isinstance(grant,str) and re.fullmatch(r"[0-9a-f]{64}",grant))
        self.user,self.statistics,self.history,self.grant=user,statistics,history,grant

    def ticket(self,value,expected=None):
        match=value.get("matchId")
        token=value.get("token")
        require(valid_match(match) and (expected is None or match==expected) and
                isinstance(token,str) and re.fullmatch(r"[a-fA-F0-9]{64}",token))
        expiry=value.get("expiresAt")
        require(isinstance(expiry,str))
        expires=datetime.fromisoformat(expiry.replace("Z","+00:00"))
        require(expires.tzinfo is not None and 0<(expires-datetime.now(timezone.utc)).total_seconds()<=50)
        self.match=match
        self.handoff={"matchId":match,"token":token,"mode":self.mode,"ranked":self.ranked}
        self.state="match"

    def own_lobby(self,value,invite=None):
        require(isinstance(value,dict) and valid_match(value.get("lobbyId")) and value.get("mode") in MODES and
                type(value.get("memberCount")) is int and 1<=value["memberCount"]<=4 and type(value.get("isOwner")) is bool)
        results.instant(value.get("expiresAt"))
        if self.lobby is not None:
            require(value["lobbyId"]==self.lobby["lobbyId"] and value["mode"]==self.lobby["mode"] and
                    value["isOwner"]==self.lobby["isOwner"])
            invite=self.lobby.get("invite")
        projected={k:value[k] for k in ("lobbyId","mode","memberCount","isOwner")}
        if invite is not None:
            require(value["isOwner"] and isinstance(invite,str) and re.fullmatch(r"[a-fA-F0-9]{32}",invite))
            projected["invite"]=invite
        self.lobby=projected
        self.mode=value["mode"]
        self.ranked=False
        self.state="lobby"

    def assigned(self,status):
        require(status.get("state")=="assigned" and status.get("mode")==self.mode and
                status.get("admitted") is False and valid_match(status.get("matchId")))
        self.ticket(self.api.call("/api/matchmaking/ticket","POST"),status["matchId"])
        self.lobby=None

    def refresh_result(self):
        if self.last_match is None:return
        base="/api/players/me/matches/"+self.last_match
        try:
            self.receipt=results.receipt(self.api.call(base),self.last_match,self.last_ranked)
        except urllib.error.HTTPError as error:
            if error.code!=404:raise
            return
        if self.last_ranked and self.receipt["state"]=="completed":
            try:
                self.rating=results.rating(self.api.call(base+"/rating"),self.last_match)
            except urllib.error.HTTPError as error:
                if error.code!=404:raise

    def poll(self):
        if self.state=="lobby":
            response=self.api.call("/api/lobbies/me")
            if response.get("state")=="lobby":
                self.own_lobby(response["lobby"])
            elif response.get("state")=="idle":
                status=self.api.call("/api/matchmaking/me")
                if status.get("state")=="assigned":
                    self.assigned(status)
                else:
                    require(status.get("state")=="idle")
                    self.lobby=None;self.state="ready"
            else:raise ValueError("Unexpected lobby state")
            return
        if self.state!="queued":
            return
        if self.ranked:
            status=self.api.call("/api/players/me/ranked-queue")
            require(status.get("state") in ("queued","reserved","idle","busy","limited","full"))
            if status["state"] in ("queued","reserved","busy","idle"):
                try:
                    self.ticket(self.api.call("/api/players/me/ranked-ticket","POST"))
                    return
                except urllib.error.HTTPError as error:
                    if error.code!=409:
                        raise
            if status["state"] in ("idle","limited","full"):
                self.state="ready"
            elif status["state"]=="queued" and time.monotonic()-self.heartbeat>=30:
                self.api.call("/api/players/me/ranked-queue","POST");self.heartbeat=time.monotonic()
        else:
            status=self.api.call("/api/matchmaking/me")
            if status.get("state")=="assigned":
                self.assigned(status)
            elif status.get("state")=="idle":
                self.state="ready"
            else:
                require(status.get("state")=="queued" and status.get("mode")==self.mode)
                if time.monotonic()-self.heartbeat>=30:
                    self.api.call("/api/matchmaking/join?mode="+self.mode,"POST");self.heartbeat=time.monotonic()

    def execute(self,command):
        require(isinstance(command,dict))
        action=command.get("action")
        shapes={"login":{"action","userName","password"},"register":{"action","userName","password"},
                "logout":{"action"},"refresh":{"action"},"poll":{"action"},"save":{"action","character","skills"},
                "join":{"action","mode"},"ranked":{"action"},"leave":{"action"},
                "resume":{"action"},"return":{"action"},"history":{"action"},"result":{"action"},
                "create-lobby":{"action","mode"},"join-lobby":{"action","invite"},"start-lobby":{"action"}}
        require(isinstance(action,str) and action in shapes and set(command)==shapes[action])
        self.error=False
        self.code=""
        if action in ("login","register"):
            require(self.state=="signed-out")
            user,password=command["userName"],command["password"]
            require(isinstance(user,str) and 0<len(user)<=20 and isinstance(password,str) and 0<len(password)<=64)
            (self.api.login if action=="login" else self.api.register)(user,password)
            try:
                self.reload()
            except Exception:
                # The game never saw this session, so it must not stay open.
                try:
                    self.api.logout()
                except Exception:
                    pass
                raise
            self.state="ready"
        elif action=="logout":
            require(self.state=="ready")
            try:
                self.api.logout()
            finally:
                self.forget()
        elif action=="refresh":
            require(self.state=="ready")
            self.reload()
        elif action=="save":
            require(self.state=="ready" and command["character"] in self.characters)
            equipped=catalog(command["skills"],self.skills)
            require(len(equipped)<=2)
            value={"characterId":command["character"],"skills":equipped}
            require(self.api.call("/api/players/me/loadout","PUT",value)==value)
            self.character,self.equipped=value["characterId"],equipped
        elif action in ("create-lobby","join-lobby"):
            require(self.state=="ready")
            if action=="create-lobby":
                require(command["mode"] in MODES)
                value=self.api.call("/api/lobbies","POST",{"mode":command["mode"]})
                require(value["lobby"]["mode"]==command["mode"] and value["lobby"]["isOwner"] is True)
                self.own_lobby(value["lobby"],value["inviteCode"])
            else:
                invite=command["invite"]
                require(isinstance(invite,str) and re.fullmatch(r"[a-fA-F0-9]{32}",invite))
                self.own_lobby(self.api.call("/api/lobbies/join","POST",{"inviteCode":invite}))
            self.match,self.resumed=None,False
        elif action=="start-lobby":
            require(self.state=="lobby" and self.lobby["isOwner"] and self.lobby["memberCount"]==4)
            self.assigned(self.api.call("/api/lobbies/start","POST"))
        elif action=="history":
            require(self.state=="ready")
            self.history=self.past_matches()
        elif action=="result":
            require(self.state=="ready")
            self.refresh_result()
            self.reload()
        elif action in ("join","ranked"):
            require(self.state=="ready")
            ranked=action=="ranked"
            require(not ranked or self.ranked_enabled)
            mode="deathmatch" if ranked else command["mode"]
            require(mode in MODES)
            if ranked:
                view=self.api.call("/api/players/me/ranked-queue","POST")
                require(view.get("state") in ("queued","reserved"))
            else:
                view=self.api.call("/api/matchmaking/join?mode="+mode,"POST")
                require(view.get("state") in ("queued","assigned") and view.get("mode")==mode)
            self.mode,self.ranked=mode,ranked
            self.match,self.resumed=None,False
            self.state="queued"
            self.heartbeat=time.monotonic()
        elif action=="poll":
            self.poll()
        elif action=="leave":
            require(self.state in ("queued","lobby"))
            path="/api/lobbies/me" if self.state=="lobby" else "/api/players/me/ranked-queue" if self.ranked else "/api/matchmaking/me"
            self.api.call(path,"DELETE")
            self.lobby=None
            self.state="ready"
        elif action=="resume":
            require(self.resume_enabled and self.state=="match" and not self.resumed and valid_match(self.match))
            self.resumed=True
            path="/api/players/me/ranked-resume" if self.ranked else "/api/matchmaking/resume"
            deadline=time.monotonic()+3
            while True:
                try:
                    self.ticket(self.api.call(path,"POST",{"matchId":self.match}),self.match)
                    break
                except urllib.error.HTTPError as error:
                    # Only explicit conflict may mean detach has not yet been observed.
                    # Never retry ambiguous transport failures or a successfully issued ticket.
                    if error.code!=409 or time.monotonic()>=deadline:
                        raise
                    time.sleep(.2)
        elif action=="return":
            require(self.state=="match")
            self.last_match,self.last_ranked=self.match,self.ranked
            self.receipt=self.rating=self.history=None
            self.match=self.handoff=None
            self.state="ready"
            self.refresh_result()
            self.reload()

class Controller:
    """Serialize potentially slow API operations away from the polling handler."""
    def __init__(self,menu):
        self.menu=menu
        self.pool=ThreadPoolExecutor(max_workers=1)
        self.future=None
        self.lock=threading.Lock()
        self.last=menu.snapshot()
    def request(self,command):
        with self.lock:
            completed=self.future is not None and self.future.done()
            if completed:
                try:
                    self.future.result()
                except Exception as error:
                    self.menu.fail(error)
                self.future=None
                self.last=self.menu.snapshot()
            if self.future is not None:
                # A non-poll operation cannot be silently discarded.
                if command!={"action":"poll"}:
                    raise RuntimeError("Menu busy")
                return dict(self.last,busy=True)
            result=dict(self.last)
            self.last.pop("handoff",None)
            # Admission has already been issued. A stale UI action must not race it.
            if "handoff" in result:
                return result
            if command!={"action":"poll"} or (self.menu.state in ("queued","lobby") and not completed):
                self.future=self.pool.submit(self.menu.execute,command)
                result["busy"]=True
            return result
    def close(self):
        self.pool.shutdown(wait=True,cancel_futures=True)
        if self.menu.state in ("queued","lobby"):
            try:
                self.menu.execute({"action":"leave"})
            except Exception:
                pass
        # Closing the game signs out; the token is never stored.
        if self.menu.state!="signed-out":
            try:
                self.menu.api.logout()
            except Exception:
                pass

@contextmanager
def serve(controller,key):
    class Handler(BaseHTTPRequestHandler):
        def setup(self):
            super().setup()
            self.connection.settimeout(4)
        def log_message(self,*args):
            pass
        def reply(self,status,data=None):
            raw=json.dumps(data,separators=(",",":")).encode() if data is not None else b""
            self.send_response(status)
            self.send_header("Content-Type","application/json")
            self.send_header("Content-Length",str(len(raw)))
            self.send_header("Cache-Control","no-store")
            self.send_header("Connection","close")
            self.end_headers()
            if raw:
                self.wfile.write(raw)
        def do_GET(self):
            self.reply(405)
        def do_POST(self):
            auth=self.headers.get_all("Authorization",[])
            if self.path!="/menu" or self.headers.get("Origin") or len(auth)!=1 or not secrets.compare_digest(auth[0],"Bearer "+key):
                self.reply(403)
                return
            try:
                lengths=self.headers.get_all("Content-Length",[])
                require(len(lengths)==1 and not self.headers.get("Transfer-Encoding"))
                length=int(lengths[0])
                require(0<length<=2048)
                raw=self.rfile.read(length)
                require(len(raw)==length)
                command=json.loads(raw)
                require(isinstance(command,dict))
                self.reply(200,controller.request(command))
            except RuntimeError:
                self.reply(409)
            except (ValueError,TypeError):
                self.reply(400)
    class Server(ThreadingHTTPServer):
        daemon_threads=True
        request_queue_size=8
        def handle_error(self,request,address):
            pass
    with Server(("127.0.0.1",0),Handler) as server:
        thread=threading.Thread(target=server.serve_forever,daemon=True)
        thread.start()
        try:
            yield server.server_port
        finally:
            server.shutdown()
            thread.join(timeout=5)

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    target=parser.add_mutually_exclusive_group(required=True)
    target.add_argument("--editor",type=Path)
    target.add_argument("--game-exe",type=Path)
    parser.add_argument("--ranked",action="store_true")
    parser.add_argument("--resume",action="store_true")
    parser.add_argument("--capture-home",type=Path)
    parser.add_argument("--overview",type=int,default=-1,choices=tuple(range(-1,14)))
    parser.add_argument("--exec-cmds",default="")
    args=parser.parse_args()
    target=None
    cwd=None
    if args.editor is not None:
        require(args.capture_home is None)
        editor=args.editor.resolve()
        require(editor.is_file() and editor.name.lower()=="unrealeditor.exe")
        project=ROOT/"src/unreal/Maskyr.uproject"
        target=[str(editor),str(project),
            "/Engine/Maps/Entry?game=/Script/Maskyr.MaskyrPracticeGameMode",
            "-game","-MaskyrLocalPractice","-MaskyrMenu","-windowed","-ResX=1280","-ResY=720","-NoSplash"]
        cwd=project.parent
    else:
        game=args.game_exe.resolve()
        require(game.is_file() and game.name.lower()=="maskyr.exe")
        target=[str(game),"-MaskyrMenu","-windowed","-ResX=1440","-ResY=900","-NoSplash"]
        cwd=game.parent
        if args.capture_home is not None:
            capture=args.capture_home.resolve()
            require(capture.suffix.lower()==".png" and not capture.exists())
            capture.parent.mkdir(parents=True,exist_ok=True)
            target+=["-MaskyrCaptureHome","-MaskyrCaptureFile="+str(capture),"-unattended"]
            if args.overview>=0:target.append("-MaskyrOverview=%d"%args.overview)
            # Review-only console variables for lighting experiments; never combined with a live match.
            if args.exec_cmds:target.append("-ExecCmds="+args.exec_cmds)
    port=int(os.environ.get("MASKYR_HARNESS_PORT","8090"))
    require(1<=port<=65535)
    key=secrets.token_hex(32)
    controller=Controller(Menu(PlayerApi(),args.ranked,args.resume))
    children=[]
    try:
        with serve(controller,key) as broker:
            env=local.sanitized_environment(os.environ)
            env.update(MASKYR_MENU_KEY=key,MASKYR_MENU_PORT=str(broker),MASKYR_CLIENT_PORT=str(port))
            children.append(subprocess.Popen(target,env=env,cwd=cwd))
            while children[0].poll() is None:
                time.sleep(.5)
    finally:
        local.stop_children(children)
        controller.close()

if __name__=="__main__":
    try:
        main()
    except KeyboardInterrupt:
        pass
    except Exception:
        raise SystemExit("Local menu launcher failed; verify local stack and client.")
