"""Deterministic plan for the CC0 Renaissance character pack (Quaternius Universal Base Characters,
Modular Outfits - Fantasy [Standard] and Universal Animation Libraries 1/2, plus Mesh2Motion clips).

Pure data and validation; Blender and Unreal scripts consume it, so every layer agrees on names.
"""
from pathlib import Path

VERSION=1
PACK="GeneratedRenaissanceV1"
# The client clips, each backed by one Quaternius action or Mesh2Motion file (scripts/mesh2motion.py).
CLIPS={
    "idle":("UAL1","Idle_Loop"),
    "walk":("UAL1","Walk_Loop"),
    "run":("UAL1","Jog_Fwd_Loop"),
    # A thrust with the dagger in the fist; peaks at 35 % of the clip.
    "strike":("M2M","dagger-stab"),
    "hit":("UAL1","Hit_Chest"),
    "down":("UAL1","Death01"),
    "respawn":("UAL2","LayToIdle"),
    "parry":("UAL2","Sword_Block"),
    # A vault: over a sill, up through a hatch.
    "climb":("UAL2","ClimbUp_1m"),
    # A leap: push off, legs gathered in the air, down into a deep crouch.
    "jump":("UAL2","NinjaJump_Idle_Loop"),
    "jump_start":("UAL2","NinjaJump_Start"),
    "land":("UAL2","NinjaJump_Land"),
    "stun":("UAL2","Hit_Knockback"),
    "talk_idle":("UAL1","Idle_Talking_Loop"),
    "talk_walk":("UAL1","Walk_Formal_Loop"),
    # Using the furniture a figure stands at.
    "work":("UAL1","PickUp_Table"),
    "browse":("UAL1","Interact"),
    "kneel":("UAL1","Fixing_Kneeling"),
    "drink":("UAL2","Consume"),
    # Takes the speed out of a high drop.
    "roll":("UAL1","Roll"),
    # On a settle or a bench, listening and having one's say.
    "sit":("UAL1","Sitting_Idle_Loop"),
    "sit_talk":("UAL1","Sitting_Talking_Loop"),
    # A blow taken on the feet: a parried attacker, or the moment before a knockdown.
    "stagger":("UAL2","Idle_Shield_Break"),
    # Down onto a seat and up again.
    "sit_down":("UAL1","Sitting_Enter"),
    "stand_up":("UAL1","Sitting_Exit"),
    # Hanging by the hands, and pulling up over an edge (#358).
    "hang":("M2M","ledge-hang"),
    "mantle":("M2M","ledge-climb-up"),
    # A leap from a run, a long drop and the landing on one knee that ends it.
    "leap":("M2M","jump-running"),
    "fall":("M2M","freefall"),
    "land_deep":("M2M","land-three-point"),
    # Struck from behind: to the knees and onto the face.
    "down_forward":("M2M","death-a"),
    # Hand over hand up a wall; the client steps it with the height climbed.
    "wall_climb":("M2M","climb-wall"),
}
# Where a clip is cut, in seconds of its source (None: to the end), and how much faster it plays.
CUTS={"land":(2/24,None,1.),"land_deep":(11/24,26/24,1.),"down_forward":(34/24,96/24,1.6)}
# The client steps the mantle with its clamber phase (MaskyrBodyMotion.h, LedgePhase): which
# source second shows which phase, and how long the baked clip is.
MANTLE=((0.,17/24),(.25,26/24),(.5,38/24),(1.,62/24))
MANTLE_FRAMES=36
# The edge the source clip hangs from and climbs: its height, and how far in front of the clip's
# origin its face is. The client's own figures for the clamber follow.
EDGE_Z,EDGE_Y=2.1,-.08
CLAMBER_BELOW,HANG_OUT,HANG_DRAWN,CLAMBER_IN=1.1,.5,.3,1.2


def smooth(low,high,value):
    t=min(1.,max(0.,(value-low)/(high-low)))
    return t*t*(3-2*t)


def mantle_time(phase):
    """The source second shown at a clamber phase."""
    for (first,start),(last,end) in zip(MANTLE,MANTLE[1:]):
        if phase<=last:return start+(end-start)*(phase-first)/(last-first)
    return MANTLE[-1][1]


def mantle_shift(phase,hips_y):
    """What to add to the hips, forward and up, so the clip can be drawn where the server has the feet.

    Blender axes: +y back from the wall, +z up. While the body hangs below the edge the clip keeps
    its own place against the stone; as it comes over, it settles onto the feet.
    """
    below=max(0.,CLAMBER_BELOW*(1-2*phase))
    out=HANG_OUT if phase<.5 else HANG_OUT-CLAMBER_IN*2*(phase-.5)
    drawn=out-max(0.,out-HANG_DRAWN)*smooth(.2,.9,below)
    settle=smooth(.6,1.,phase)
    wanted=(1-settle)*(hips_y-EDGE_Y-drawn)+settle*.05
    return wanted-hips_y,below-EDGE_Z
# Bones whose base-body skin is hidden under each outfit part to avoid skin poking through cloth.
COVERED={
    "Body":("spine_01","spine_02","spine_03","pelvis","clavicle_l","clavicle_r"),
    "Arms":("upperarm_l","upperarm_r","lowerarm_l","lowerarm_r"),
    "Legs":("thigh_l","thigh_r","calf_l","calf_r"),
    "Feet":("foot_l","foot_r","ball_l","ball_r"),
}
# Body slots are the only material slot names the Unreal importer accepts.
# Per-texture lift: the black Ranger variant needs more help than the brown and green ones.
OUTFIT_LIFT={("Peasant",1):(2.7,2.7,2.7),("Peasant",2):(3.1,3.1,3.1),("Peasant",3):(2.7,2.7,2.7),
             ("Ranger",1):(2.9,2.9,2.9),("Ranger",2):(3.9,3.9,3.9),("Ranger",3):(2.9,2.9,2.9)}
SLOTS=("Skin","Eyes","Hair1","Hair2","Outfit")

def _identity(name,sex,skin_tint,outfit,variant,parts,hair,hair_tint,cloth_tint=None):
    # The packs' "Light"/"Dark" skins differ only in underwear colour, so skin tone is a material tint.
    return {"name":name,"sex":sex,"skin":"Light","skinTint":tuple(skin_tint),"outfit":outfit,"variant":variant,
            "parts":tuple(parts),"hair":hair,"hairTint":tuple(hair_tint),
            "clothTint":tuple(cloth_tint) if cloth_tint else OUTFIT_LIFT[(outfit,variant)]}

# The looks a player can choose; most townsfolk in the street wear them too.
PLAYER_IDENTITIES=(
    _identity("noble","Male",(1.0,.9,.84),"Ranger",3,("Body","Legs","Feet_Boots","Arms"),"Hair_SimpleParted",(.12,.07,.04)),
    _identity("alchemist","Female",(.95,.82,.72),"Peasant",3,("Body","Legs","Feet","Arms"),"Hair_Buns",(.45,.16,.06)),
    _identity("mercenary","Male",(.62,.45,.35),"Ranger",1,("Body","Body_Belts","Legs","Feet_Boots","Feet_KneePads","Arms_Bracer","Acc_Pauldron"),"Hair_Buzzed",(.03,.025,.02)),
    _identity("phantom","Male",(.88,.86,.9),"Ranger",2,("Body","Legs","Feet_Boots","Arms","Head_Hood"),None,(.05,.05,.06)),
    _identity("merchant","Male",(.8,.62,.48),"Peasant",1,("Body","Legs","Feet","Arms"),"Hair_SimpleParted",(.22,.12,.06)),
    _identity("scholar","Female",(.55,.4,.31),"Peasant",2,("Body","Legs","Feet","Arms"),"Hair_Long",(.04,.03,.025)),
    _identity("artisan","Male",(.72,.55,.42),"Peasant",3,("Body","Legs","Feet","Arms"),"Hair_Buzzed",(.05,.04,.03)),
    _identity("pilgrim","Female",(1.0,.88,.8),"Ranger",3,("Body","Legs","Feet_Boots","Arms","Head_Hood"),None,(.3,.2,.1)),
)
# Townsfolk with a fixed role, in the order of appearance indexes 8 to 12. No player can wear these.
ROLE_IDENTITIES=(
    # Cream linen behind the counter, grey-haired.
    _identity("keeper","Male",(.85,.68,.56),"Peasant",1,("Body","Legs","Feet","Arms"),"Hair_Buzzed",(.3,.29,.27),(4.4,4.0,3.0)),
    # Madder red.
    _identity("shopwoman","Female",(.9,.74,.64),"Peasant",2,("Body","Legs","Feet","Arms"),"Hair_Buns",(.14,.07,.03),(4.4,1.5,1.2)),
    # Crimson and purple, the dearest dyes.
    _identity("lord","Male",(.98,.86,.8),"Ranger",3,("Body","Legs","Feet_Boots","Arms","Acc_Pauldron"),"Hair_SimpleParted",(.55,.52,.48),(4.4,1.0,2.6)),
    # A household livery in blue, with belt, pauldron and bracer.
    _identity("guard","Male",(.78,.6,.48),"Ranger",1,("Body","Body_Belts","Legs","Feet_Boots","Arms_Bracer","Acc_Pauldron"),"Hair_Buzzed",(.06,.04,.03),(1.2,2.0,4.4)),
    # A brown friar's habit with the hood.
    _identity("preacher","Male",(.82,.66,.55),"Ranger",2,("Body","Legs","Feet_Boots","Arms","Head_Hood"),None,(.2,.16,.12),(4.4,2.8,1.6)),
)
IDENTITIES=PLAYER_IDENTITIES+ROLE_IDENTITIES
NAMES=tuple(i["name"] for i in IDENTITIES)

def part_stem(identity,part):
    sex,family=identity["sex"],identity["outfit"]
    # The female pack names two parts differently from the male one.
    if sex=="Female":
        part={"Acc_Pauldron":"Acc_Pauldrons","Feet_KneePads":"Feet_Kneepads"}.get(part,part)
    return f"{sex}_{family}_{part}"

def covered_bones(identity):
    bones=set()
    for part in identity["parts"]:
        kind=part.split("_")[0]
        if kind in COVERED and part in ("Body","Arms","Legs","Feet","Feet_Boots"):bones.update(COVERED[kind])
    # Peasant sleeves stop at the elbow, so the forearm skin must stay.
    if identity["outfit"]=="Peasant":bones-={"lowerarm_l","lowerarm_r"}
    return tuple(sorted(bones))

def textures(source_root):
    """Source texture files, keyed by the short name the Unreal importer expects."""
    root=Path(source_root)
    base=root/"UniversalBaseCharacters-Standard/Universal Base Characters[Standard]/Base Characters"
    outfit=root/"ModularOutfitsFantasy-Standard/Modular Character Outfits - Fantasy[Standard]/Textures"
    ue=base/"Godot - UE"
    table={
        "Skin_Male_Light":(base/"Textures/T_Superhero_Male_Ligh.png",2048),
        "Skin_Male_Dark":(ue/"T_Superhero_Male_Dark.png",2048),
        "Skin_Male_Normal":(ue/"T_Superhero_Male_Normal.png",2048),
        "Skin_Male_Rough":(ue/"T_Superhero_Male_Roughness.png",2048),
        "Skin_Female_Light":(base/"Textures/T_Superhero_Female_Light_BaseColor.png",2048),
        "Skin_Female_Dark":(ue/"T_Superhero_Female_Dark_BaseColor.png",2048),
        "Skin_Female_Normal":(ue/"T_Superhero_Female_Normal.png",2048),
        "Skin_Female_Rough":(ue/"T_Superhero_Female_Roughness.png",2048),
        "Hair1_Base":(ue/"T_Hair_1_BaseColor.png",1024),"Hair1_Normal":(ue/"T_Hair_1_Normal.png",1024),
        "Hair2_Base":(ue/"T_Hair_2_BaseColor.png",1024),"Hair2_Normal":(ue/"T_Hair_2_Normal.png",1024),
        "Eyes_Base":(ue/"T_Eye_Brown.png",512),"Eyes_Normal":(ue/"T_Eye_Normal.png",512),
    }
    for family in ("Peasant","Ranger"):
        folder=outfit/family
        table[f"{family}_Base1"]=(folder/f"T_{family}_BaseColor.png",2048)
        table[f"{family}_Base2"]=(folder/f"T_{family}_2_BaseColor.png",2048)
        table[f"{family}_Base3"]=(folder/f"T_{family}_3_BaseColor.png",2048)
        table[f"{family}_Normal"]=(folder/"Normals-UnrealEngine"/f"T_{family}_Normal.png",2048)
        table[f"{family}_ORM"]=(folder/f"T_{family}_ORM.png",2048)
    return table

def slot_textures(identity):
    """Texture names bound to each material slot of one identity."""
    sex,family=identity["sex"],identity["outfit"]
    return {
        "Skin":{"base":f"Skin_{sex}_{identity['skin']}","normal":f"Skin_{sex}_Normal","rough":f"Skin_{sex}_Rough","tint":identity["skinTint"]},
        "Eyes":{"base":"Eyes_Base","normal":"Eyes_Normal"},
        "Hair1":{"base":"Hair1_Base","normal":"Hair1_Normal","tint":identity["hairTint"]},
        "Hair2":{"base":"Hair2_Base","normal":"Hair2_Normal","tint":identity["hairTint"]},
        # The pack's albedo averages about 70/255 and expects a bright grade, so outfits are lifted by a tint.
        "Outfit":{"base":f"{family}_Base{identity['variant']}","normal":f"{family}_Normal","orm":f"{family}_ORM",
                  "tint":identity["clothTint"]},
    }

def validate():
    if len(PLAYER_IDENTITIES)!=8 or len(ROLE_IDENTITIES)!=5 or len(set(NAMES))!=13:
        raise ValueError("Eight player and five townsfolk identities required")
    for i in IDENTITIES:
        if i["sex"] not in ("Male","Female") or i["skin"]!="Light" or i["variant"] not in (1,2,3):
            raise ValueError("Invalid identity: "+i["name"])
        if i["outfit"] not in ("Peasant","Ranger") or "Body" not in i["parts"] or "Legs" not in i["parts"]:
            raise ValueError("Incomplete outfit: "+i["name"])
    if len(CLIPS)!=32:raise ValueError("Thirty-two clips required")
    return True
