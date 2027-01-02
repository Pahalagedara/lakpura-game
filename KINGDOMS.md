# Four Kingdoms: the long game

A game mode of its own, next to the story and the single battle. One big map, four kingdoms, about 1 to 2 hours, saved at any time.

Updated 2 January 2027. `[x]` is done, `[ ]` is still to do.

## Kingdoms

| Kingdom | Place | Style as a computer king (part 2) |
|---|---|---|
| Pihiti (Rajarata) | North (top of the screen) | Builds wewas and fields, grows large |
| Ruhunu | South (bottom) | Strong soldiers, attacks early |
| Maya | East (right) | Hills, defends well, good archers |
| Mathota, the port kingdom | West (left) | Rich, likes to trade |

The player picks one and a difficulty, and the other three always have computer kings. The player is always blue; the kings are red, green and yellow.
Ask the historian: Pihiti, Ruhunu and Maya are the three old regions. Mathota (Mahatittha) was the great old port near Mannar, but it was never a kingdom: that is our idea, and so are the places on the map.

## Build order

1. [x] **Big map, four colours and saving.** 128 x 128 tiles, a river with fords, the same land around every palace, war or peace for each pair of kingdoms, a fallen kingdom goes to whoever took its palace
2. [ ] **Kings with a style each,** then a speed test on a real phone
3. [ ] **Friendship:** gifts, trade, promises, free villages, peace between two other kings
4. [ ] **Day and night, fear and ghosts,** and three healers: wedagedara (wounds, fever, snake bites), yakadura (fear, with a night ceremony), monk (calm)
5. [ ] **Seasons, events, a fourth age and the ways to win:** defeat all, a great dagoba, survive 20 years, or One Island: all four are friends and face one great danger together

## Rules

- **Fear, not illness:** ghosts frighten people, who work slowly, shake or run home. They never kill. Don't call it a mental illness.
- **Ghosts are not the yakkhas,** who are people in our story.
- Kingdoms have names of places, never of peoples. Sacred places can't be attacked.
- At most 60 people for the player and 40 for each king.

## Later: many players

Main kingdoms hold the land and fight each other. A player begins as a small leader under one of them, and can serve it, leave it or take its throne. To be tried against the computer first. Online play needs a server.

- [ ] **Small leaders:** a village of your own under a main kingdom
- [ ] **Clans:** there can be any number of clans, a player can be in only one at a time, and a clan has at most 10 members
- [ ] **A limit on the players on one map,** with more maps when there are more players

## In the code

- `Realm.cs` (kingdoms, `SetPeace`, falling), `RealmGenerator.cs` (map), `Simulation.NewRealm`, `RealmTests`.
- Owners: 0 the player, 1, 4 and 5 kings, 2 neutral, 3 wild animals. Ask `sim.Hostile(a, b)` who fights whom; never compare owners.
- Green and yellow are the blue models with `Resources/Teams/Palette_*.png`, where only the team's cell differs. If the palette changes, change these too.
- Saved in `realm.json`, apart from the story, when the game is paused and every 2 minutes.
