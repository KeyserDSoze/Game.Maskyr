"""Portable acceptance tests for the CC0 Renaissance character plan."""
import runpy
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
        self.assertEqual(list(S["CLIPS"]),["idle","walk","run","strike","hit","down","respawn","parry","climb","jump","jump_start","land","stun","talk_idle","talk_walk","work","browse","kneel","drink","roll","sit","sit_talk","stagger","sit_down","stand_up"])

    def test_the_jump_is_a_persons_jump(self):
        self.assertEqual([S["CLIPS"][c] for c in ("jump_start","jump","land")],
            [("UAL1","Jump_Start"),("UAL1","Jump_Loop"),("UAL1","Jump_Land")])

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
