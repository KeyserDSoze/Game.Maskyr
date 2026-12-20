#!/usr/bin/env python3
"""Explicit local-only launcher: real synthetic OIDC identities, private practice lobby, four native clients."""
import argparse
import hashlib
import json
import importlib.util
import os
from pathlib import Path
import re
import subprocess
import time
import urllib.error
import urllib.request
import uuid

ROOT = Path(__file__).resolve().parent.parent
MODES = ("deathmatch", "wanted", "assassinate", "manhunt")
SOCIAL_CHARACTERS=("noble","alchemist","mercenary","phantom","merchant","scholar","artisan","pilgrim")
spec = importlib.util.spec_from_file_location("smoke_multiplayer", ROOT / "scripts/smoke-multiplayer.py")
smoke = importlib.util.module_from_spec(spec)
spec.loader.exec_module(smoke)
login = smoke.login
spec = importlib.util.spec_from_file_location('unreal_rendezvous', ROOT / 'scripts/unreal-rendezvous.py')
rendezvous = importlib.util.module_from_spec(spec)
spec.loader.exec_module(rendezvous)

def social_client_args(vertical,expanded,choices,index):
    if (expanded and not vertical) or (choices is not None and
        (not expanded or len(choices)!=4 or any(c not in SOCIAL_CHARACTERS for c in choices))) or not 0<=index<4:
        raise ValueError("Invalid expanded social catalog selection")
    return (["-MaskyrSocialCatalog"]+([] if choices is None else ["-MaskyrCharacter="+choices[index]])) if expanded else []

def verify_social_catalog(value,expanded):
    if not isinstance(value,dict) or value.get("catalog")!=("social-v2" if expanded else "alpha-v1") or \
        value.get("catalogSize")!=(8 if expanded else 4) or value.get("appearanceLimit") not in (4,6,8):
        raise RuntimeError("Client and server vertical catalog differ")

def assignment(views, mode):
    if mode not in MODES or len(views) != 4:
        raise RuntimeError("Expected four practice assignments")
    match = views[0].get("matchId")
    try:
        valid = isinstance(match, str) and str(uuid.UUID(match)) == match and uuid.UUID(match).int != 0
    except (ValueError, AttributeError):
        valid = False
    if not valid or any(v.get("state") != "assigned" or v.get("mode") != mode or
        v.get("matchId") != match or type(v.get("slot")) is not int or v.get("admitted") is True
        for v in views) or {v.get("slot") for v in views} != {1, 2, 3, 4}:
        raise RuntimeError("Invalid local assignment")
    return match

def sanitized_environment(source):
    prefixes = ("maskyr_", "harness__", "matchserver__", "rankedworker__", "connectionstrings__",
                "aspnetcore_", "postgres_", "keycloak_", "kc_")
    return {k:v for k,v in source.items() if not k.lower().startswith(prefixes)}

def client_environment(source, ticket, match, mode, port):
    value = ticket.get("token")
    if (ticket.get("matchId") != match or not isinstance(value, str) or
        not re.fullmatch(r"[0-9a-fA-F]{64}", value) or mode not in MODES or not 1 <= port <= 65535):
        raise RuntimeError("Invalid local admission ticket")
    env=sanitized_environment(source)
    env.update(MASKYR_CLIENT_TICKET=value, MASKYR_CLIENT_MATCH=match, MASKYR_CLIENT_MODE=mode,
               MASKYR_CLIENT_PORT=str(port))
    return env

def readiness_environment(source, key, broker_port, mode, port):
    if not re.fullmatch(r"[0-9a-f]{64}",key) or mode not in MODES or not 1<=broker_port<=65535 or not 1<=port<=65535:
        raise RuntimeError("Invalid local readiness configuration")
    env=sanitized_environment(source)
    env.update(MASKYR_CLIENT_READY_KEY=key,MASKYR_CLIENT_BROKER_PORT=str(broker_port),
               MASKYR_CLIENT_MODE=mode,MASKYR_CLIENT_PORT=str(port))
    return env

def leave_lobby(token):
    request = urllib.request.Request(login.API + "/api/lobbies/me", method="DELETE",
                                     headers={"Authorization":"Bearer " + token})
    try:
        with smoke.http.open(request,timeout=5):
            pass
    except (urllib.error.URLError,OSError):
        pass

def stop_children(children):
    for child in children:
        if child.poll() is None:
            child.terminate()
    for child in children:
        try:
            child.wait(timeout=5)
        except subprocess.TimeoutExpired:
            child.kill()
            child.wait(timeout=5)

def vertical_layout(layout, report):
    try:
        evidence=json.loads(report.read_text(encoding="utf-8-sig"))
        digest=hashlib.sha256(layout.read_bytes()).hexdigest()
        if evidence.get("layoutSha256")!=digest or evidence.get("boxes")<1 or evidence.get("links")<1 or evidence.get("map")!="/Game/Maskyr/Maps/HollowDistrictStudy":
            raise ValueError("Mismatched geometry")
        return layout.resolve()
    except (OSError,ValueError,TypeError) as error:
        raise RuntimeError("Generate and verify vertical geometry first") from error

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--editor",required=True,type=Path)
    parser.add_argument("--mode",choices=MODES,default="deathmatch")
    parser.add_argument("--vertical",action="store_true")
    parser.add_argument("--skinned",action="store_true")
    parser.add_argument("--social-catalog",action="store_true")
    parser.add_argument("--characters",nargs=4,choices=SOCIAL_CHARACTERS,help="Four temporary vertical practice choices; no progression changes")
    parser.add_argument("--sound",action="store_true",help="Enable sound in the primary window only")
    args=parser.parse_args()
    try:
        social_client_args(args.vertical,args.social_catalog,args.characters,0)
    except ValueError as exc:
        parser.error(str(exc))
    if args.skinned and not args.vertical:parser.error("--skinned requires --vertical")
    editor=args.editor.resolve()
    project=ROOT / "src/unreal/Maskyr.uproject"
    port=int(os.environ.get("MASKYR_HARNESS_PORT","8090"))
    if not editor.is_file() or editor.name.lower()!="unrealeditor.exe" or not 1<=port<=65535:
        raise RuntimeError("Local Win64 Unreal editor or port unavailable")
    with smoke.http.open(f"http://127.0.0.1:{port}/health/live", timeout=5) as response:
        if response.status!=200:
            raise RuntimeError("Start local multiplayer services first")
    layout=None
    if args.vertical:
        directory=ROOT/"TestResults/Unreal/vertical"
        layout=vertical_layout(directory/"district.json",directory/"geometry.json")
        if not (ROOT/"src/unreal/Content/Maskyr/Maps/HollowDistrictStudy.umap").is_file():
            raise RuntimeError("Generate vertical map first")
        with smoke.http.open(f"http://127.0.0.1:{port}/health/vertical",timeout=5) as response:
            if response.status!=200:raise RuntimeError("Explicit vertical provider required")
        with smoke.http.open(f"http://127.0.0.1:{port}/health/vertical/catalog",timeout=5) as response:
            verify_social_catalog(json.loads(response.read(4096)),args.social_catalog)
    children=[]
    joined=[]
    started=False
    state=rendezvous.Rendezvous()
    try:
        with rendezvous.serve(state) as broker_port:
            for i,key in enumerate(state.keys):
                env=readiness_environment(os.environ,key,broker_port,args.mode,port)
                cmd=[str(editor),str(project),"/Engine/Maps/Entry?game=/Script/Maskyr.MaskyrPracticeGameMode",
                     "-game","-MaskyrLocalPractice","-windowed","-ResX=640","-ResY=360",
                     f"-WinX={(i%2)*650}",f"-WinY={(i//2)*410}","-NoSplash","-NoVSync"]
                if args.vertical:
                    env["MASKYR_VERTICAL_LAYOUT"]=str(layout)
                    cmd[2]="/Game/Maskyr/Maps/HollowDistrictStudy?game=/Script/Maskyr.MaskyrPracticeGameMode"
                    cmd.append("-MaskyrVertical")
                    cmd.extend(social_client_args(args.vertical,args.social_catalog,args.characters,i))
                    if args.skinned:cmd.append("-MaskyrSkinned")
                if i!=0 or not args.sound:
                    cmd.append("-nosound")
                children.append(subprocess.Popen(cmd,env=env,cwd=project.parent))
            print("Waiting for four local clients to finish initialization.",flush=True)
            deadline=time.monotonic()+600
            last_ready=-1
            last_report=time.monotonic()
            while not state.ready():
                if time.monotonic()>=deadline or any(c.poll() is not None for c in children):
                    raise RuntimeError("A local client failed readiness")
                ready_count=state.ready_count()
                now=time.monotonic()
                if ready_count!=last_ready or now-last_report>=10:
                    print(f"Unreal readiness: {ready_count}/4 clients.",flush=True)
                    last_ready=ready_count
                    last_report=now
                time.sleep(.25)
            # Authenticate and allocate only after all four clients reached BeginPlay.
            login.wait_provider()
            tokens=[]
            for name in ("One","Two","Three","Four"):
                token=login.exchange(*login.authorize(("player-"+name.lower(),"Maskyr-Local-"+name+"-Only!")))["access_token"]
                tokens.append(token)
            ids=[login.player(t)["id"] for t in tokens]
            login.require(len(set(ids))==4,"Expected four distinct synthetic users")
            for t in tokens:
                login.require(smoke.call(t,"/api/lobbies/me")["state"]=="idle" and
                              smoke.call(t,"/api/matchmaking/me")["state"]=="idle",
                              "Synthetic user already assigned; do not overwrite")
            if any(c.poll() is not None for c in children):
                raise RuntimeError("Client stopped before allocation")
            created=smoke.call(tokens[0],"/api/lobbies","POST",{"mode":args.mode})
            joined.append(tokens[0])
            for t in tokens[1:]:
                member=smoke.call(t,"/api/lobbies/join","POST",{"inviteCode":created["inviteCode"]})
                joined.append(t)
                login.require(member["lobbyId"]==created["lobby"]["lobbyId"],"Wrong private lobby")
            login.require(smoke.call(tokens[0],"/api/lobbies/start","POST")["state"]=="assigned","Lobby start failed")
            started=True
            match=assignment([smoke.call(t,"/api/matchmaking/me") for t in tokens],args.mode)
            payloads=[]
            for t in tokens:
                ticket=smoke.call(t,"/api/matchmaking/ticket","POST")
                client_environment({},ticket,match,args.mode,port)
                payloads.append({"matchId":match,"token":ticket["token"]})
            state.publish(payloads)
            print("Four clients ready; scoped tickets issued. Close a window or Ctrl+C to stop the group.",flush=True)
            deadline=time.monotonic()+660
            while time.monotonic()<deadline:
                exits=[c.poll() for c in children]
                if any(code is not None for code in exits):
                    if any(code not in (None,0) for code in exits):
                        raise RuntimeError("A local Unreal client exited with an error")
                    break
                time.sleep(.5)
    finally:
        stop_children(children)
        if not started:
            for t in reversed(joined):
                leave_lobby(t)
        # Once assigned, room closure/lease is authoritative.


if __name__=="__main__":
    try:
        main()
    except KeyboardInterrupt:
        pass
    except Exception:
        # Keep tickets, account tokens and HTTP response contents out of logs.
        raise SystemExit("Local Unreal launch failed; check the local stack and editor readiness.")
