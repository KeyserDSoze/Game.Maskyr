"""Bounded own-result projections for the local Unreal menu. No scoring or XP calculation."""
from datetime import datetime
import uuid

MODES=("deathmatch","wanted","assassinate","manhunt")
TRAINING_MODES=("deathmatch","contract")
DIFFICULTIES=("beginner","standard","expert")
CHARACTERS=("noble","alchemist","mercenary","phantom","merchant","scholar","artisan","pilgrim")
MAXIMUM=9007199254740991

def require(ok):
    if not ok:raise ValueError("Invalid own result")

def integer(value,lo,hi):
    require(type(value) is int and lo<=value<=hi)
    return value

def guid(value):
    try:
        require(isinstance(value,str) and str(uuid.UUID(value))==value and uuid.UUID(value).int!=0)
    except (ValueError,AttributeError):
        raise ValueError("Invalid match identity")
    return value

def instant(value):
    require(isinstance(value,str) and len(value)<=40)
    require(datetime.fromisoformat(value.replace("Z","+00:00")).tzinfo is not None)
    return value

def training(value):
    # A match against the computer: always scored, never any XP.
    identity=guid(value.get("matchId"))
    mode,outcome,detail=value.get("mode"),value.get("outcome"),value.get("training")
    require(value.get("state")=="completed" and mode in TRAINING_MODES and outcome in ("Victory","Defeat","Draw") and
            integer(value.get("awardedXp"),0,0)==0 and value.get("totalXpAfter") is None and
            value.get("hasScore") is True and value.get("hasTotalXpAfter") is False and isinstance(detail,dict) and
            detail.get("difficulty") in DIFFICULTIES and detail.get("character") in CHARACTERS)
    view={"matchId":identity,"mode":mode,"kind":"training","state":"completed","closedAt":instant(value.get("closedAt")),
          "score":integer(value.get("score"),-48000,72000),"outcome":outcome,"xp":0,"totalXpAfter":None,
          "difficulty":detail["difficulty"],"character":detail["character"],
          "placement":integer(detail.get("placement"),1,4)}
    for key in ("targets","mistakes","falls"):
        view[key]=integer(detail.get(key),0,2**31-1)
    return view

def receipt(value,match=None,ranked=None):
    require(isinstance(value,dict))
    if value.get("kind")=="training":
        # Only online matches are waited for by identity.
        require(match is None)
        return training(value)
    identity=guid(value.get("matchId"))
    kind,mode,state=value.get("kind"),value.get("mode"),value.get("state")
    require((match is None or identity==match) and kind in ("practice","ranked") and mode in MODES and
            (kind!="ranked" or mode=="deathmatch") and (ranked is None or ranked==(kind=="ranked")) and
            state in ("completed","aborted"))
    closed=instant(value.get("closedAt"))
    score,outcome,total=value.get("score"),value.get("outcome"),value.get("totalXpAfter")
    xp=integer(value.get("awardedXp"),0,2**31-1)
    require(value.get("hasScore") is (score is not None) and value.get("hasTotalXpAfter") is (total is not None))
    if state=="aborted" or score is None:
        require(score is None and outcome is None and xp==0 and total is None and (state=="aborted" or kind=="practice"))
    else:
        integer(score,-48000,72000)
        require(outcome in ("Victory","Defeat","Draw"))
        if kind=="practice" or outcome=="Draw":
            require(xp==0 and total is None)
        else:
            require(xp>0)
            integer(total,xp,9007199254740991)
    return {"matchId":identity,"mode":mode,"kind":kind,"state":state,"closedAt":closed,
            "score":score,"outcome":outcome,"xp":xp,"totalXpAfter":total}

def rating(value,match):
    require(isinstance(value,dict) and guid(value.get("matchId"))==match and value.get("policyVersion")=="elo-v1")
    before=integer(value.get("before"),100,3000)
    after=integer(value.get("after"),100,3000)
    delta=integer(value.get("delta"),-32,32)
    require(after-before==delta)
    integer(value.get("playedAfter"),1,9007199254740991)
    return {"before":before,"after":after,"delta":delta}

def statistics(value):
    require(isinstance(value,dict) and isinstance(value.get("modes"),list) and len(value["modes"])<=8)
    rows=[]
    for row in value["modes"]:
        require(isinstance(row,dict))
        mode,kind=row.get("mode"),row.get("kind")
        require(kind in ("practice","ranked","training") and mode in (TRAINING_MODES if kind=="training" else MODES))
        view={"mode":mode,"kind":kind,"totalScore":integer(row.get("totalScore"),-MAXIMUM,MAXIMUM),
              "bestScore":None if row.get("bestScore") is None else integer(row["bestScore"],-48000,72000)}
        for key in ("completed","victories","defeats","draws","targets","mistakes","falls"):
            view[key]=integer(row.get(key),0,MAXIMUM)
        rows.append(view)
    require(len({(v["kind"],v["mode"]) for v in rows})==len(rows))
    return rows

def history(value):
    require(isinstance(value,dict) and isinstance(value.get("items"),list) and len(value["items"])<=8)
    items=[receipt(v) for v in value["items"]]
    require(len({v["matchId"] for v in items})==len(items))
    return items
