"""Stone window surrounds and balcony ornament for canonical residential openings."""

def plan(data):
    parts=[]
    for w in data.get("windows",[]):
        # The palazzo frames its own windows and builds its own balconies.
        if data["buildings"][w["block"]]["kind"]=="palazzo":continue
        x,z=w["x"],w["z"];nx,nz=w["normal"];floor=w["floor"]
        if abs(nx)+abs(nz)!=1 or nx*nz:raise ValueError("Cardinal window required")
        def emit(u,d,h,su,sd,sh,tone,feature):
            parts.append({"name":f"Residence_{w['id']}_{len(parts)}",
                "center":[x-nz*u+nx*d,z+nx*u+nz*d,floor+h],
                "size":[abs(nz)*su+abs(nx)*sd,abs(nx)*su+abs(nz)*sd,sh],
                "tone":tone,"feature":feature,"shape":"Cube","rotation":[0,0,0],"collision":False})
        # Both faces of the wall have a dressed stone surround.
        for depth in (.035,-.635):
            for side in (-1,1):
                emit(side*.82,depth,1.85,.14,.12,2.24,"Limestone","window-frame")
            emit(0,depth,.77,1.78,.18,.12,"Sandstone","window-frame")
            emit(0,depth,2.96,1.82,.18,.14,"Limestone","window-frame")
        # Side balustrades leave a central opening for the player's drop.
        offset=w["offset"]
        for side in (-1,1):
            u=offset+side*1.14
            for d in (.25,.60,.95,1.20):
                emit(u,d,.43,.09,.09,.86,"Limestone","balcony-rail")
                emit(u,d,.68,.14,.14,.12,"Sandstone","balcony-rail")
            emit(u,.72,.90,.15,1.10,.12,"Sandstone","balcony-rail")
        emit(offset,.63,-.13,2.56,1.30,.12,"Sandstone","balcony-cornice")
    return parts
