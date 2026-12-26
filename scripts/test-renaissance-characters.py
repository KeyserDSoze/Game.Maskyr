"""Portable acceptance tests for the CC0 Renaissance character plan."""
import runpy
import tempfile
from pathlib import Path
import unittest

ROOT=Path(__file__).resolve().parents[1]
S=runpy.run_path(str(Path(__file__).with_name("renaissance-characters.py")))
TEXTURES=S["textures"](ROOT/"art/local/characters")

class RenaissanceCharacterTests(unittest.TestCase):
    def test_plan_is_valid_and_keeps_the_client_contract(self):
        self.assertTrue(S["validate"]())
        self.assertEqual(S["NAMES"][:8],("noble","alchemist","mercenary","phantom","merchant","scholar","artisan","pilgrim"))
        self.assertEqual(S["NAMES"][8:],("keeper","shopwoman","lord","guard","preacher"))
        self.assertEqual(list(S["CLIPS"]),["idle","walk","run","strike","hit","down","respawn","parry","climb","jump","jump_start","land","stun","talk_idle","talk_walk","work","browse","kneel","drink","roll","sit","sit_talk","stagger","sit_down","stand_up",
            "hang","mantle","leap","fall","land_deep","down_forward","wall_climb"])

    def test_a_leap_is_gathered_and_landed(self):
        self.assertEqual([S["CLIPS"][c] for c in ("jump_start","jump","land")],
            [("UAL2","NinjaJump_Start"),("UAL2","NinjaJump_Idle_Loop"),("UAL2","NinjaJump_Land")])
        # The airborne first frames of the source are cut: the clip starts as the feet touch.
        self.assertGreater(S["CUTS"]["land"][0],0)

    def test_climbing_and_killing_have_clips_made_for_them(self):
        self.assertEqual([S["CLIPS"][c] for c in ("wall_climb","hang","mantle","strike","down_forward")],
            [("M2M","climb-wall"),("M2M","ledge-hang"),("M2M","ledge-climb-up"),("M2M","dagger-stab"),("M2M","death-a")])
        fetched=runpy.run_path(str(ROOT/"scripts/mesh2motion.py"))
        for library,name in S["CLIPS"].values():
            if library=="M2M":self.assertIn(name,fetched["CLIPS"])
        self.assertEqual({name for library,name in S["CLIPS"].values() if library=="M2M"},set(fetched["CLIPS"]))

    def test_the_mantle_follows_the_clamber_the_client_measures(self):
        header=(ROOT/"src/unreal/Source/Maskyr/Public/MaskyrBodyMotion.h").read_text(encoding="utf-8")
        figure=lambda name:float(header.split(name+"=",1)[1].split(",",1)[0].split(";",1)[0])
        self.assertEqual([figure(n) for n in ("ClamberBelow","HangOut","HangDrawn")],
                         [S["CLAMBER_BELOW"],S["HANG_OUT"],S["HANG_DRAWN"]])
        self.assertIn("(HangOut-S.Out)/%s"%S["CLAMBER_IN"],header)
        times=[S["mantle_time"](k/S["MANTLE_FRAMES"]) for k in range(S["MANTLE_FRAMES"]+1)]
        self.assertEqual(times,sorted(times))
        # Standing at the end: the hips are over the feet, a hip height above them.
        forward,up=S["mantle_shift"](1.,-.3)
        self.assertAlmostEqual(-.3+forward,.05,3)
        self.assertAlmostEqual(3.0+up,.9,2)
        # Hanging low under the edge, they are drawn as far from the wall as the hands are placed for.
        forward,up=S["mantle_shift"](0.,.09)
        self.assertAlmostEqual(.09+forward,.09-S["EDGE_Y"]-S["HANG_DRAWN"],3)
        self.assertAlmostEqual(up,S["CLAMBER_BELOW"]-S["EDGE_Z"],3)

    def test_fetched_clips_are_pinned(self):
        fetched=runpy.run_path(str(ROOT/"scripts/mesh2motion.py"))
        asked=[]
        with tempfile.TemporaryDirectory() as folder:
            def wrong(url):
                asked.append(url);return b"not the file"
            with self.assertRaises(RuntimeError):fetched["ensure"](folder,wrong)
            self.assertEqual(list(Path(folder).iterdir()),[])
        self.assertIn(fetched["COMMIT"],asked[0])

    def test_client_and_packaging_expect_every_clip(self):
        stage=(ROOT/"src/unreal/Source/Maskyr/Private/MaskyrStudyStage.cpp").read_text(encoding="utf-8")
        clips=stage.split("const TCHAR* Clips[]={",1)[1].split("};",1)[0]
        self.assertEqual(sorted(part[6:-2] for part in clips.split(",")),sorted(S["CLIPS"]))
        self.assertIn(f'bRenaissance?{len(S["CLIPS"])}:',stage)
        package=(ROOT/"scripts/package-maskyr.ps1").read_text(encoding="utf-8")
        listed=package.split("foreach($name in @('idle',",1)[1].split("))",1)[0]
        self.assertEqual(sorted(["idle"]+[part.strip("'") for part in listed.split(",")]),sorted(S["CLIPS"]))

    def test_a_high_drop_can_end_in_a_roll(self):
        self.assertEqual(S["CLIPS"]["roll"],("UAL1","Roll"))

    def test_furniture_is_used_with_matching_motions(self):
        self.assertEqual([S["CLIPS"][c] for c in ("work","browse","kneel","drink")],
            [("UAL1","PickUp_Table"),("UAL1","Interact"),("UAL1","Fixing_Kneeling"),("UAL2","Consume")])

    def test_every_identity_looks_different_without_a_role_marker(self):
        looks={(i["sex"],i["outfit"],i["variant"],i["skinTint"],i["hair"],i["parts"]) for i in S["IDENTITIES"][:8]}
        self.assertEqual(len(looks),8)
        for i in S["IDENTITIES"]:self.assertNotIn(i["name"],("npc","player"))

    def test_townsfolk_with_a_fixed_role_are_dressed_apart_from_players(self):
        def cloth(identity):
            return (identity["sex"],S["slot_textures"](identity)["Outfit"]["base"],tuple(S["slot_textures"](identity)["Outfit"]["tint"]))
        worn=[cloth(i) for i in S["IDENTITIES"]]
        self.assertEqual(len(set(worn)),13)
        # The order is the appearance index the server sends, 8 to 12.
        catalog=(ROOT/"src/unity/Assets/Maskyr/Runtime/Rules/AvatarCatalog.cs").read_text(encoding="utf-8")
        self.assertIn("KeeperLook=8,ShopwomanLook=9,LordLook=10,GuardLook=11,PreacherLook=12",catalog)

    def test_client_and_packaging_expect_every_townsfolk_look(self):
        stage=(ROOT/"src/unreal/Source/Maskyr/Private/MaskyrStudyStage.cpp").read_text(encoding="utf-8")
        roles=stage.split("const TCHAR* RoleNames[]={",1)[1].split("};",1)[0]
        self.assertEqual(tuple(part[6:-2] for part in roles.split(",")),S["NAMES"][8:])
        package=(ROOT/"scripts/package-maskyr.ps1").read_text(encoding="utf-8")
        self.assertIn("'pilgrim','keeper','shopwoman','lord','guard','preacher'",package)
        self.assertIn(f'.characters.PSObject.Properties).Count -ne {len(S["NAMES"])} ',
            (ROOT/"scripts/unreal-dev.ps1").read_text(encoding="utf-8"))

    def test_outfit_parts_follow_the_pack_naming(self):
        self.assertEqual(S["part_stem"]({"sex":"Female","outfit":"Ranger"},"Acc_Pauldron"),"Female_Ranger_Acc_Pauldrons")
        self.assertEqual(S["part_stem"]({"sex":"Female","outfit":"Ranger"},"Feet_KneePads"),"Female_Ranger_Feet_Kneepads")
        self.assertEqual(S["part_stem"]({"sex":"Male","outfit":"Ranger"},"Feet_KneePads"),"Male_Ranger_Feet_KneePads")

    def test_every_slot_texture_is_a_prepared_source(self):
        for identity in S["IDENTITIES"]:
            for slot,spec in S["slot_textures"](identity).items():
                self.assertIn(slot,S["SLOTS"])
                for key in ("base","normal","orm","rough"):
                    if key in spec:self.assertIn(spec[key],TEXTURES)
                if "tint" in spec:
                    self.assertEqual(len(spec["tint"]),3)
                    self.assertTrue(all(0<=v<=4.5 for v in spec["tint"]))

    def test_short_peasant_sleeves_keep_the_forearm_skin(self):
        peasant=next(i for i in S["IDENTITIES"] if i["outfit"]=="Peasant")
        ranger=next(i for i in S["IDENTITIES"] if i["outfit"]=="Ranger" and "Arms" in i["parts"])
        self.assertNotIn("lowerarm_l",S["covered_bones"](peasant))
        self.assertIn("lowerarm_l",S["covered_bones"](ranger))
        self.assertIn("upperarm_l",S["covered_bones"](peasant))

if __name__=="__main__":
    unittest.main()
