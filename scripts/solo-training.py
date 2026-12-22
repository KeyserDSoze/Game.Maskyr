#!/usr/bin/env python3
"""Run one local Maskyr match with three autonomous opponents, without accounts or a database."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import secrets
import socket
import subprocess
import time
import urllib.request
import uuid
import webbrowser

ROOT=Path(__file__).resolve().parents[1]
CHARACTERS=("noble","alchemist","mercenary","phantom","merchant","scholar","artisan","pilgrim")
PROJECT=ROOT/"src/tools/MatchHarness/MatchHarness.csproj"
DLL=PROJECT.parent/"bin/Release/net10.0/Game.Maskyr.MatchHarness.dll"
HTTP=urllib.request.build_opener(urllib.request.ProxyHandler({}))

def clean_environment(source):
    prefixes=("maskyr_","harness__","matchserver__","rankedworker__","connectionstrings__",
              "aspnetcore_","postgres_","keycloak_","kc_")
    return {k:v for k,v in source.items() if not k.lower().startswith(prefixes)}

def browser_url(port,match,key):
    return f"http://127.0.0.1:{port}/#match={match}&key={key}"

def editor_command(editor,project,character,skinned,sound):
    args=[str(editor),str(project),"/Game/Maskyr/Maps/HollowDistrictStudy?game=/Script/Maskyr.MaskyrPracticeGameMode",
          "-game","-MaskyrLocalPractice","-MaskyrVertical","-MaskyrSocialCatalog","-MaskyrSoloTraining",
          "-MaskyrCharacter="+character,"-windowed","-ResX=1280","-ResY=800","-NoSplash"]
    if skinned:args.append("-MaskyrSkinned")
    if not sound:args.append("-nosound")
    return args

def verified_layout():
    directory=ROOT/"TestResults/Unreal/vertical"
    layout=directory/"district.json"
    evidence=json.loads((directory/"geometry.json").read_text(encoding="utf-8-sig"))
    if not valid_layout_evidence(layout,evidence,(ROOT/"src/unreal/Content/Maskyr/Maps/HollowDistrictStudy.umap")):
        raise RuntimeError("Run unreal-dev.ps1 generate-vertical first.")
    return layout

def valid_layout_evidence(layout,evidence,map_file):
    boxes=evidence.get("boxes")
    links=evidence.get("links")
    return (isinstance(boxes,int) and 1<=boxes<=8192 and
            isinstance(links,int) and 1<=links<=16384 and
            evidence.get("layoutSha256")==hashlib.sha256(layout.read_bytes()).hexdigest() and
            evidence.get("map")=="/Game/Maskyr/Maps/HollowDistrictStudy" and
            map_file.is_file())

def stop(process):
    if process and process.poll() is None:
        process.terminate()
        try:process.wait(timeout=5)
        except subprocess.TimeoutExpired:process.kill();process.wait()

def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--character",choices=CHARACTERS,default="noble")
    parser.add_argument("--palette",type=int,choices=(4,6,8),default=6)
    parser.add_argument("--seed",type=int)
    parser.add_argument("--port",type=int,default=0)
    parser.add_argument("--editor",type=Path,help="Use native Unreal rather than the default browser prototype")
    parser.add_argument("--skinned",action="store_true")
    parser.add_argument("--sound",action="store_true")
    parser.add_argument("--skip-build",action="store_true")
    args=parser.parse_args()
    if (args.skinned or args.sound) and not args.editor:parser.error("--skinned and --sound require --editor")
    if args.port and not 1024<=args.port<=65535:parser.error("Invalid port")
    if args.seed is not None and not -2147483648<=args.seed<=2147483647:parser.error("Invalid seed")
    layout=None
    if args.editor:
        args.editor=args.editor.resolve()
        if not args.editor.is_file() or args.editor.name.lower()!="unrealeditor.exe":parser.error("Win64 UnrealEditor.exe required")
        layout=verified_layout()
    env=clean_environment(os.environ)
    if not args.skip_build:subprocess.run(["dotnet","build",str(PROJECT),"-c","Release"],check=True,cwd=ROOT,env=env)
    if not DLL.is_file():raise RuntimeError("Build MatchHarness first.")
    port=args.port
    if not port:
        with socket.socket() as reserve:
            reserve.bind(("127.0.0.1",0));port=reserve.getsockname()[1]
    match=str(uuid.uuid4());key=secrets.token_hex(32)
    seed=args.seed if args.seed is not None else secrets.randbelow(2**31)
    host=None;client=None
    try:
        host=subprocess.Popen(["dotnet",str(DLL),"--solo-training",str(port),match,args.character,str(seed),str(args.palette)],
                              cwd=ROOT,env={**env,"MASKYR_TRAINING_KEY":key})
        deadline=time.monotonic()+30
        while time.monotonic()<deadline:
            if host.poll() is not None:raise RuntimeError("Training host failed.")
            try:
                with HTTP.open(f"http://127.0.0.1:{port}/health/training",timeout=1) as response:
                    if json.load(response).get("matchId")==match:break
            except (OSError,ValueError):pass
            time.sleep(.15)
        else:raise RuntimeError("Training host did not become ready.")
        if args.editor:
            client_env={**env,"MASKYR_CLIENT_TICKET":key,"MASKYR_CLIENT_MATCH":match,"MASKYR_CLIENT_MODE":"deathmatch",
                        "MASKYR_CLIENT_PORT":str(port),"MASKYR_VERTICAL_LAYOUT":str(layout)}
            client=subprocess.Popen(editor_command(args.editor,ROOT/"src/unreal/Maskyr.uproject",args.character,args.skinned,args.sound),
                                    cwd=ROOT/"src/unreal",env=client_env)
            print("Solo training: one Unreal client, three bots. Close the client to stop.")
            while client.poll() is None and host.poll() is None:time.sleep(.25)
            if host.poll() is not None:raise RuntimeError("Training host stopped.")
        else:
            if not webbrowser.open(browser_url(port,match,key),new=2):raise RuntimeError("Could not open the default browser.")
            print("Solo training is open in your browser. Ctrl+C stops the local service. Restart for another match.")
            while host.poll() is None:time.sleep(.5)
            raise RuntimeError("Training host stopped.")
    except KeyboardInterrupt:pass
    finally:
        stop(client);stop(host)

if __name__=="__main__":
    main()
