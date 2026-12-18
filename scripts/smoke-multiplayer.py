#!/usr/bin/env python3
"""Four real disposable OIDC users -> PostgreSQL queue -> real local WebSockets."""
import importlib.util
import json
import os
from pathlib import Path
import subprocess
import time
import urllib.request
import urllib.error

ROOT = Path(__file__).resolve().parent.parent
spec = importlib.util.spec_from_file_location("local_login", ROOT / "scripts/local-login.py")
login = importlib.util.module_from_spec(spec)
spec.loader.exec_module(login)

class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None

http = urllib.request.build_opener(urllib.request.ProxyHandler({}), NoRedirect())

def call(token, path, method="GET", body=None):
    headers = {"Authorization": "Bearer " + token}
    data = b"" if method == "POST" else None
    if body is not None:
        data = json.dumps(body).encode("utf-8")
        headers["Content-Type"] = "application/json"
    request = urllib.request.Request(login.API + path, method=method, headers=headers, data=data)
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
    default = call(tokens[1], "/api/players/me/loadout")
    login.require(default["characterId"] == "noble" and set(default["skills"]) == {"disguise", "smoke"},
                  "Starter loadout missing.")
    choice = {"characterId": "noble", "skills": ["smoke"]}
    login.require(call(tokens[0], "/api/players/me/loadout", "PUT", choice) == choice,
                  "Valid loadout not saved.")
    try:
        call(tokens[0], "/api/players/me/loadout", "PUT", {"characterId": "phantom", "skills": ["blink"]})
        raise RuntimeError("Locked loadout was accepted.")
    except urllib.error.HTTPError as error:
        login.require(error.code == 400, "Unexpected locked-loadout status.")
    login.require(call(tokens[0], "/api/players/me/loadout") == choice, "Invalid choice overwrote saved selection.")
    login.require(call(tokens[1], "/api/players/me/loadout") == default, "Loadout crossed player identity.")
    try:
        call(tokens[0], "/api/matchmaking/join?mode=ranked", "POST")
        raise RuntimeError("Public practice queue accepted ranked mode.")
    except urllib.error.HTTPError as error:
        login.require(error.code == 400, "Invalid mode was not rejected.")
    env = dict(os.environ)
    env.pop("MASKYR_MATCH_SERVER_KEY", None)
    env.pop("MatchServer__Key", None)
    dll = ROOT / "src/tools/MatchHarness/bin/Release/net10.0/Game.Maskyr.MatchHarness.dll"
    matches = set()
    for mode in ("deathmatch", "wanted", "assassinate", "manhunt"):
        if mode == "manhunt":
            created = call(tokens[0], "/api/lobbies", "POST", {"mode": mode})
            code = created["inviteCode"]
            login.require(len(code) == 32 and created["lobby"]["isOwner"], "Private lobby creation failed.")
            try:
                call(tokens[0], "/api/matchmaking/join?mode=deathmatch", "POST")
                raise RuntimeError("Lobby owner entered public queue.")
            except urllib.error.HTTPError as error:
                login.require(error.code == 409, "Public queue exclusion missing.")
            for token in tokens[1:]:
                member = call(token, "/api/lobbies/join", "POST", {"inviteCode": code})
                login.require(member["lobbyId"] == created["lobby"]["lobbyId"] and not member["isOwner"],
                              "Private lobby membership invalid.")
            try:
                call(tokens[1], "/api/lobbies/start", "POST")
                raise RuntimeError("Non-owner started lobby.")
            except urllib.error.HTTPError as error:
                login.require(error.code == 409, "Owner-only start not enforced.")
            login.require(call(tokens[0], "/api/lobbies/me")["lobby"]["memberCount"] == 4, "Lobby not full.")
            login.require(call(tokens[0], "/api/lobbies/start", "POST")["state"] == "assigned", "Lobby allocation failed.")
            login.require(all(call(token, "/api/lobbies/me")["state"] == "idle" for token in tokens),
                          "Lobby not released after allocation.")
            print("Private invite lobby verified.")
        else:
            for token in tokens:
                call(token, "/api/matchmaking/join?mode=" + mode, "POST")
        views = [call(token, "/api/matchmaking/me") for token in tokens]
        login.require(all(v["state"] == "assigned" and v["mode"] == mode for v in views),
                      "Queue did not assign all four players in selected mode.")
        login.require(len({v["matchId"] for v in views}) == 1, "Queue produced distinct matches.")
        login.require(len({v["slot"] for v in views}) == 4, "Queue assigned duplicate slots.")
        match = views[0]["matchId"]
        login.require(match not in matches, "Reused previous match.")
        matches.add(match)
        tickets = [call(token, "/api/matchmaking/ticket", "POST") for token in tokens]
        login.require(all(t["matchId"] == match for t in tickets), "Ticket scope mismatch.")
        payload = {"matchId": match, "mode": mode, "tickets": [t["token"] for t in tickets]}
        subprocess.run(["dotnet", str(dll), "--probe"], input=json.dumps(payload),
                       text=True, check=True, timeout=120, env=env)
        deadline = time.monotonic() + 15
        while time.monotonic() < deadline:
            if all(call(token, "/api/matchmaking/me")["state"] == "idle" for token in tokens):
                break
            time.sleep(0.5)
        else:
            raise RuntimeError("Aborted match did not release its roster.")
        for token in tokens:
            entries = call(token, "/api/players/me/matches?limit=20")["items"]
            row = next((entry for entry in entries if entry["matchId"] == match), None)
            login.require(row is not None and row["mode"] == mode and row["state"] == "aborted"
                          and not row["hasScore"] and row["awardedXp"] == 0,
                          "Private practice history missing or invalid.")
            login.require("playerId" not in row and "slot" not in row, "History disclosed roster identity.")
        print("Mode verified: " + mode)
    for token in tokens:
        statistics = call(token, "/api/players/me/statistics")["modes"]
        for mode in ("deathmatch", "wanted", "assassinate", "manhunt"):
            row = next((r for r in statistics if r["mode"] == mode and r["kind"] == "practice"), None)
            login.require(row is not None and row["aborted"] >= 1 and row["awardedXp"] == 0,
                          "Private mode statistics missing or invalid.")
    for token in tokens:
        season = call(token, "/api/players/me/season")
        login.require(season["state"] == "inactive" and not season["hasPosition"] and season["points"] == 0,
                      "Practice must not create competitive standings.")
    after = [call(token, "/api/players/me/progression")["totalXp"] for token in tokens]
    login.require(after == xp, "An aborted practice match must not award XP.")
    print("Full local multiplayer smoke passed: real OIDC, loadout validation, PostgreSQL queue, tickets, four modes with four WebSockets each (private Manhunt lobby), private history and statistics, ownerless smoke, no XP.")

if __name__ == "__main__":
    main()
