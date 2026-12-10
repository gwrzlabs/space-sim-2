# Star system look: scoring rubric

Adapted from version 1's rubric, whose qualities the owner picked (D31). Scorers are fresh agents who have not seen earlier rounds. They look at every frame in a round and score it as a still from a space game, against the six qualities below, each from 0 to 10.

1. **Painted nebula sky.** Saturated, layered colour fills much of the sky. Bright cores, dark dust lanes and star clusters give it depth, and the home galaxy's band reads as a place. It reads as painted art and stays coherent, with no banding, tiling, seams or blur.
2. **Planets and moons.** Surfaces have convincing detail at the distance shown. Terminators are crisp, atmospheres glow at the limb, rings carry shadows, and worlds differ from each other. None looks like Earth.
3. **Sun, flare and glow.** The star is radiant, with bloom, flare and rays. It lights everything in the frame from one consistent direction.
4. **Asteroids.** Rocks are solid 3D forms with hard sunlit faces and dark shadow sides. Size, density and depth give a sense of scale.
5. **Ships and station.** Each reads as a built machine of one design, with believable parts, panels, lights and scale, never a stack of primitives.
6. **Finish.** Composition, contrast, palette harmony and cinematic grade. No artefacts such as aliasing, flicker, noise, clipping or stretched textures.

**Overall** is how beautiful and polished the frame set is as stills from a commercial space game, from 0 to 10. A 9 means you would put these frames on a store page as they are. A 10 means they are among the best-looking space game stills you know.

Scorers return JSON: `{ "overall": n, "scores": { "sky": n, "planets": n, "sun": n, "asteroids": n, "ships": n, "finish": n }, "best_frame": "...", "worst_frame": "...", "fixes": ["the three changes that would raise the overall most, most important first"] }`.

The loop stops when all three scorers give 9 or more overall, or after 6 rounds. The owner then judges.
