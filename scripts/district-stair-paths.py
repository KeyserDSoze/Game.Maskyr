"""Read the flight segment from the authoritative stair link."""
def flight(data,surface):
    links=[l for l in data["links"] if l["to"]==surface and l["kind"]=="climb"]
    if len(links)!=1 or len(links[0]["path"])!=4:
        raise ValueError("Expected one stair link with foot, rim and exit")
    return links[0]["path"][1:3]
