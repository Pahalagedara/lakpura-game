# Four Kingdoms: the long game

A game mode of its own, next to the story and the single battle. One big map, four kingdoms, about 1 to 2 hours, saved at any time.

Updated 2 January 2027. `[x]` is done, `[ ]` is still to do.

## Kingdoms

| Kingdom | Place | Style as a computer king |
|---|---|---|
| Pihiti (Rajarata) | North (top of the screen) | Builds two wewas and many fields, has the most villagers, attacks late |
| Ruhunu | South (bottom) | Swordsmen, three barracks. Attacks first and most often |
| Maya | East (right) | Hills. Up to 5 towers with archers on them, attacks last |
| Mathota, the port kingdom | West (left) | Rich: more villagers on gold, which pays for elephants. Trade comes in step 3 |

The player picks one (the difficulty comes from the settings), and the other three always have computer kings. The player is always blue; the kings are red, green and yellow.
Ask the historian: Pihiti, Ruhunu and Maya are the three old regions. Mathota (Mahatittha) was the great old port near Mannar, but it was never a kingdom: that is our idea, and so are the places on the map.

## Build order

1. [x] **Big map, four colours and saving.** 128 x 128 tiles, a river with fords, the same land around every palace, war or peace for each pair of kingdoms, a fallen kingdom goes to whoever took its palace
2. [x] **Kings with a style each.** They attack a different neighbour each time
   - [x] Speed test on a phone with a MediaTek MT6835, 4 GB and a 720 x 1600 screen: 60 fps in a large town and with 82 soldiers fighting around the palace, about 380 MB, battery from 32 to 36 °C in short tests while charging
   - [ ] The same after an hour of play, and zoomed out as far as it goes
3. [ ] **Friendship**
   - [x] The Kingdoms button: what each king thinks of you, gifts, asking for peace, trade, and breaking the peace
   - [x] Friends send soldiers when asked; a brother kingdom comes by itself when the town is attacked
   - [ ] Kings who ask the player for peace or help
   - [ ] Free villages to help or capture
   - [ ] Peace between two other kings
   - [x] **Living land:** planted trees grow up in 4 minutes, forests spread until there are as many trees as at the start (never closing a path), berry bushes fill again in 5 minutes, deer and boar have young where there is forest, and a gem pit gives a little gold for ever. Gold mines don't grow back. Kings plant trees and dig gem pits too
   - [x] **The angry villager** (a rare joke): mother animals walk with their young. When someone kills a mother, now and then an old villager comes running, scolds the hunter with a funny line, and walks away again. Nobody is hurt and nothing is lost
   - [x] **Beautiful city:** roads that people walk faster on, grass to cover roads and bare ground, stone carvings, statues of kings, lions and elephants, ponds. Beauty makes people work a little faster and the other kings trust more. No Buddha statues, unless they are sacred and can't be attacked
4. [x] **Day and night, fear and ghosts,** and three healers: wedagedara (wounds, fever, snake bites), yakadura (fear, with a night ceremony), monk (calm)
5. [ ] **Seasons, events, a fourth age and the ways to win:** defeat all, a great dagoba, survive 20 years, or One Island: all four are friends and face one great danger together

## Trust

Each king trusts the player from 0 to 100. 55 is enough for peace (about 3 gifts to a king who likes them, 4 on Hard), 60 for trade, 70 makes a friend and 90 a brother kingdom; friends pay more when they trade. Below 12 a king breaks the peace himself. Friends send half of their free soldiers, brothers three quarters; asking costs 5 trust, and they rest for 3 minutes.

- **Up:** gifts (Pihiti likes food, Ruhunu gold, Maya wood, Mathota gold most of all), trade, time at peace, a common enemy. Ruhunu also counts the player's soldiers.
- **Down:** killing their people, destroying buildings, gifts to their enemies, being the friend of their enemy, and breaking the peace with anyone.

## Night and healers

The rules are in `Night.cs`, the numbers in `Defs.cs`.

- A day lasts 5 minutes, the night a bit under 2 of them. The first night is quiet.
- **Ghosts** float to people who are out in the dark. Near the palace, a yakadura's house, a dagoba or a monk people are safe and calm down. From 30 fear people tremble and work slowly; from 70 villagers run to the nearest safe place, and go back to their work by themselves. Only the player's people are haunted.
- **Yakadura:** the ceremony (60 food, 30 gold, at night) takes 14 seconds and ends the ghosts for that night. A beautiful city sees fewer ghosts.
- **Wedagedara:** cures fever and snake bites in 10 seconds and heals wounds at half the speed of a hospital. The sick go there by themselves. Without help it passes after 160 seconds. Nobody dies of it.

## Beauty

From 0 to 100, counted around the palace: carvings, statues, ponds, the dagoba and wewas, trees (up to 15) and roads (up to 20). Only the first three of a kind count in full. At 100 people work 15% faster, and kings at peace come to trust the player sooner. All the numbers are in `Defs.cs`, the rules in `LivingLand.cs`.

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
- Each palace flies the flag of its kingdom: the cloth has the colour of the owner, the sign tells the kingdom (wewa and lotus, swords, mountain and bow, ship; all our own idea). Made by `kingdom_flags.py` in the Blender folder, with the menu pictures.
- Green and yellow are the blue models with `Resources/Teams/Palette_*.png`, where only the team's cell differs. If the palette changes, change these too.
- The styles are `KingStyle` in `Defs.Kingdoms`; `EnemyAI` finds its own by the name of the kingdom. Single battles use the plain defaults.
- `Friendship.cs` has the trust and what can be asked; the numbers are in `Defs` and in each `KingStyle`. `KingdomsUi.cs` is the page, `FriendshipTests` the tests.
- Saved in `realm.json`, apart from the story, when the game is paused and every 2 minutes.
