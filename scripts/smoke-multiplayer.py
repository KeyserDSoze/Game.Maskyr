#!/usr/bin/env python3
"""Four real disposable OIDC users -> PostgreSQL queue -> real local WebSockets."""
import importlib.util
import json
import os
from pathlib import Path
import subprocess
import time
import urllib.request

ROOT = Path(__file__).resolve().parent.parent
spec = importlib.util.spec_from_file_location("local_login", ROOT / "scripts/local-login.py")
login = importlib.util.module_from_spec(spec)
spec.loader.exec_module(login)

class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None

http = urllib.request.build_opener(urllib.request.ProxyHandler({}), NoRedirect())

def call(token, path, method="GET"):
    request = urllib.request.Request(login.API + path, method=method,
        headers={"Authorization": "Bearer " + token},
        data=b"" if method == "POST" else None)
    with http.open(request, timeout=15) as response:
        return json.load(response)

def main():
    login.wait_provider()
    tokens = []
    for name in ("One", "Two", "Three", "Four"):
        token = login.exchange(*login.authorize(("player-" + name.lower(), "Maskyr-Local-" + name + "-Only!")))["access_token"]
        tokens.append(token)
    before = [login.player(token)["id"] for token in tokens]
    login.require(len(set(before)) == 4, "Expected four distinct real OIDC identities.")
    xp = [call(token, "/api/players/me/progression")["totalXp"] for token in tokens]
    for token in tokens:
        call(token, "/api/matchmaking/join", "POST")
    views = [call(token, "/api/matchmaking/me") for token in tokens]
    login.require(all(v["state"] == "assigned" for v in views), "Queue did not assign all four players.")
    login.require(len({v["matchId"] for v in views}) == 1, "Queue produced distinct matches.")
    login.require(len({v["slot"] for v in views}) == 4, "Queue assigned duplicate slots.")
    tickets = [call(token, "/api/matchmaking/ticket", "POST") for token in tokens]
    login.require(all(t["matchId"] == views[0]["matchId"] for t in tickets), "Ticket scope mismatch.")
    payload = {"matchId": views[0]["matchId"], "tickets": [t["token"] for t in tickets]}
    env = dict(os.environ)
    env.pop("MASKYR_MATCH_SERVER_KEY", None)
    env.pop("MatchServer__Key", None)
    dll = ROOT / "src/tools/MatchHarness/bin/Release/net10.0/Game.Maskyr.MatchHarness.dll"
    subprocess.run(["dotnet", str(dll), "--probe"], input=json.dumps(payload),
        text=True, check=True, timeout=60, env=env)
    deadline = time.monotonic() + 15
    while time.monotonic() < deadline:
        if all(call(token, "/api/matchmaking/me")["state"] == "idle" for token in tokens):
            break
        time.sleep(0.5)
    else:
        raise RuntimeError("Aborted match did not release its roster.")
    after = [call(token, "/api/players/me/progression")["totalXp"] for token in tokens]
    login.require(after == xp, "An aborted practice match must not award XP.")
    print("Full local multiplayer smoke passed: real OIDC, PostgreSQL queue, tickets, four WebSockets, no XP.")

if __name__ == "__main__":
    main()
