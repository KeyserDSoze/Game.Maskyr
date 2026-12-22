"""Iron cages and tapered flames for the district's authored lanterns."""

def dress(parts):
    result=[]
    for part in parts:
        if part['tone']!='LanternGlass':
            result.append(part)
            continue
        x,z,h=part['center']
        sx,sz,sh=part['size']
        # Keep the source centre and feature for the lighting and evidence planners.
        result.append(dict(part,shape='Cone',size=[sx*.48,sz*.48,sh*.8]))
        def piece(suffix,center,size,tone):
            result.append(dict(part,name=part['name']+suffix,center=center,size=size,
                               tone=tone,shape='Cube',rotation=[0,0,0],
                               feature='lantern-ironwork'))
        for i,(dx,dz) in enumerate(((-1,-1),(-1,1),(1,-1),(1,1))):
            piece('_cage'+str(i),[x+dx*sx*.36,z+dz*sz*.36,h],
                  [sx*.09,sz*.09,sh*1.05],'Iron')
        for side in (-1,1):
            piece('_rim'+str(side),[x,z,h+side*sh*.53],
                  [sx*.86,sz*.86,sh*.12],'Iron')
    return result
