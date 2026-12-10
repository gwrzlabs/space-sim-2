# HUD and menus: scoring rubric

The HUD is scored on its own, on the measures a senior game UI/UX designer would use (D32). Scorers are fresh agents who have not seen earlier rounds. They judge every frame in a round as a senior game UI/UX designer reviewing a space game's HUD and menus for a commercial release, with the best-known space games' structure as the reference: what lives where, and how few steps a task takes. Each quality is scored from 0 to 10.

1. **Hierarchy and glanceability.** The most important facts for the moment (speed, target and its distance, cargo while mining, credits while trading) are read in under a second without hunting. Size, weight, colour and position rank information by importance. Peripheral data stays peripheral.
2. **Legibility.** Type size, weight and contrast hold against bright nebulae, stars and planets, at 1440 by 900 and at 1280 by 720. Numbers line up and use tabular figures. Nothing relies on thin type over busy art.
3. **Layout and screen use.** Elements sit in consistent zones with safe margins, align to a grid and leave the centre of play clear. Spacing is even. Nothing crowds, overlaps or floats without an anchor.
4. **Feedback and state.** The player can always tell what the ship is doing (flying, cruising, mining, docking, charging a jump), what the target is and what can be done to it now, and why an action is refused. Bars, meters and markers show change, not just numbers.
5. **Task flow.** Docking, selling, buying a ship, picking a jump and taking off each take few steps, with the next action obvious and its key shown. Menus show what matters for the decision (price, trade-in, what changes) and hide the rest.
6. **Visual design, restraint and genre fit.** The HUD feels like part of the game, the ship's own instruments, not a layer pasted over it. It takes as little of the screen as the moment needs, with light frames or none rather than boxed panels, and the target marker stays quiet until it matters, never the most vivid thing in the frame. One coherent style (type, colour, line weight, corners, icons) with taste, colour used sparingly and with meaning. It looks designed, not like engine default widgets or a web page. Weigh this line against legibility: text that is readable at a normal sitting distance is enough, and larger is not better.
7. **Accessibility.** Information is not carried by colour alone, contrast meets readable levels, text is large enough at a normal sitting distance, and controls are discoverable without a manual.

**Overall** is how close the HUD and menus are to shipping in a commercial space game, from 0 to 10. A 9 means a senior game designer would sign them off for release as they are. A 10 means they are among the best HUDs in the genre.

Scorers return JSON: `{ "overall": n, "scores": { "hierarchy": n, "legibility": n, "layout": n, "feedback": n, "flow": n, "visual": n, "accessibility": n }, "best_frame": "...", "worst_frame": "...", "missing_states": ["states a reviewer would need to see that the set does not show"], "fixes": ["the three changes that would raise the overall most, most important first"] }`.

The loop stops when all three scorers give 9 or more overall, or after 6 rounds. The owner then judges.
