import {writeFileSync} from "node:fs";
import {archetypes,buildCharacter} from "./generate-models.mjs";
for(const name of archetypes)writeFileSync(new URL("./"+name+".gltf",import.meta.url),JSON.stringify(buildCharacter(name))+"\n");
