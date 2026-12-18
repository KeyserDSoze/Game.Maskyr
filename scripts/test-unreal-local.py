#!/usr/bin/env python3
"""Portable launcher contract tests; no editor, tokens or local services needed."""
import importlib.util
import os
from pathlib import Path
import unittest

spec = importlib.util.spec_from_file_location("unreal_local", Path(__file__).with_name("unreal-local.py"))
local = importlib.util.module_from_spec(spec)
spec.loader.exec_module(local)
MATCH = "e49d01b8-8ee8-48d0-bda9-61be3226300a"

class LauncherTests(unittest.TestCase):
    def views(self):
        return [{"state":"assigned","matchId":MATCH,"mode":"deathmatch","slot":slot} for slot in range(1,5)]

    def test_expanded_selection_requires_explicit_four_known_choices(self):
        self.assertEqual([],local.social_client_args(False,False,None,0))
        choices=["merchant","merchant","artisan","pilgrim"]
        self.assertEqual(["-MaskyrSocialCatalog","-MaskyrCharacter=merchant"],local.social_client_args(True,True,choices,1))
        self.assertEqual(["-MaskyrSocialCatalog"],local.social_client_args(True,True,None,0))
        for vertical,expanded,selection in ((False,True,None),(True,False,choices),(True,True,["unknown"]*4),(True,True,["noble"])):
            with self.assertRaises(ValueError):local.social_client_args(vertical,expanded,selection,0)
    def test_catalog_health_preflight(self):
        local.verify_social_catalog({"catalog":"social-v2","catalogSize":8,"appearanceLimit":6},True)
        local.verify_social_catalog({"catalog":"alpha-v1","catalogSize":4,"appearanceLimit":6},False)
        for value in ({"catalog":"alpha-v1","catalogSize":4,"appearanceLimit":6},
                      {"catalog":"social-v2","catalogSize":8,"appearanceLimit":5},
                      {"catalog":"social-v2","catalogSize":4,"appearanceLimit":8}):
            with self.assertRaises(RuntimeError):local.verify_social_catalog(value,True)
    def test_requires_four_distinct_slots_of_same_match(self):
        self.assertEqual(MATCH, local.assignment(self.views(), "deathmatch"))
        for changes in ({"slot":1}, {"matchId":"00000000-0000-0000-0000-000000000001"}, {"mode":"wanted"}, {"state":"idle"}):
            views=self.views()
            views[1].update(changes)
            with self.assertRaises(RuntimeError):
                local.assignment(views,"deathmatch")
        with self.assertRaises(RuntimeError):
            local.assignment(self.views()[:3],"deathmatch")

    def test_readiness_child_has_no_ticket_or_server_credentials(self):
        env=local.readiness_environment({"PATH":"test","MASKYR_CLIENT_TICKET":"old","MatchServer__Key":"secret"},
                                       "a"*64,8764,"manhunt",8090)
        self.assertEqual("a"*64,env["MASKYR_CLIENT_READY_KEY"])
        self.assertEqual("8764",env["MASKYR_CLIENT_BROKER_PORT"])
        self.assertNotIn("MASKYR_CLIENT_TICKET",env)
        self.assertNotIn("MatchServer__Key",env)

    def test_private_child_environment_and_ticket_scope(self):
        source={"PATH":"test","MASKYR_MATCH_SERVER_KEY":"secret","MatchServer__Key":"secret",
                "Harness__UnrealLibrary":"native","MASKYR_CLIENT_TICKET":"old","RankedWorker__Key":"secret"}
        ticket={"matchId":MATCH,"token":"a"*64}
        env=local.client_environment(source,ticket,MATCH,"deathmatch",8090)
        self.assertEqual("a"*64,env["MASKYR_CLIENT_TICKET"])
        self.assertEqual(MATCH,env["MASKYR_CLIENT_MATCH"])
        self.assertEqual("8090",env["MASKYR_CLIENT_PORT"])
        self.assertEqual("test",env["PATH"])
        self.assertNotIn("MatchServer__Key",env)
        self.assertNotIn("MASKYR_MATCH_SERVER_KEY",env)
        self.assertNotIn("Harness__UnrealLibrary",env)
        self.assertNotIn("RankedWorker__Key",env)
        self.assertEqual("old",source["MASKYR_CLIENT_TICKET"])
        for bad in ({"matchId":"other","token":"a"*64},{"matchId":MATCH,"token":"x"*64},{"matchId":MATCH,"token":"a"*63}):
            with self.assertRaises(RuntimeError):
                local.client_environment(source,bad,MATCH,"deathmatch",8090)

    def test_vertical_layout_requires_matching_geometry_evidence(self):
        import hashlib
        import json
        import tempfile
        with tempfile.TemporaryDirectory() as directory:
            root=Path(directory)
            layout=root/"district.json";report=root/"geometry.json"
            layout.write_bytes(b'{"version":2}')
            report.write_text(json.dumps({"layoutSha256":hashlib.sha256(layout.read_bytes()).hexdigest(),
                "boxes":33,"links":16,"map":"/Game/Maskyr/Maps/HollowDistrictStudy","navigationBuilt":False}))
            self.assertEqual(layout.resolve(),local.vertical_layout(layout,report))
            layout.write_bytes(b'{"version":1}')
            with self.assertRaises(RuntimeError):local.vertical_layout(layout,report)

if __name__=="__main__":
    unittest.main()
