import {writeFileSync} from "node:fs";
import {archetypes,candidateArchetypes,buildCharacter} from "./generate-models.mjs";
for(const name of [...archetypes,...candidateArchetypes])writeFileSync(new URL("./"+name+".gltf",import.meta.url),JSON.stringify(buildCharacter(name))+"\n");
writeFileSync(new URL("./social-motion.gltf",import.meta.url),JSON.stringify(buildCharacter("noble",true))+"\n");
