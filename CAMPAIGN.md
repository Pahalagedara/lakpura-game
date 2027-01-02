# Campaign: the story of the island

A single-player campaign that runs from Prince Vijaya's landing to the age of the great reservoirs. It follows the Mahavamsa and its continuation, the Culavamsa, and turns each episode into a mission.

Chapters 1 to 7 are built. The rest can ship as updates.

## Progress and plan

Updated 2 January 2027. `[x]` is done, `[ ]` is still to do. Mark a line here when its work is committed.

### Done

- [x] **Chapter 1, The Landing:** mission, opening, meeting with Kuveni, ending pictures
- [x] **Chapter 2, Kuveni's Bargain:** mission with the choice, opening, ending pictures
- [x] **Chapter 3, The Herdsman Prince:** mission with 4 villages and the choice about Abhaya, opening, ending scene, ending pictures
- [x] **Chapter 4, The First Wewa:** city and drought mission, opening, ending scene, ending pictures
- [x] **Chapter 5, The Hill of Mihintale:** build and escort mission, three scenes, ending pictures
- [x] **Sinhala and English:** the whole game in both, chosen in the settings
- [x] **Chapter 6.1, The Ten Warriors:** mission with ten warriors to find, two crossings to hold, opening, ending scene, ending pictures
- [x] **Chapter 6.2, Two Kings:** two missions with a choice of side, walls and siege, three cases to judge, the duel on elephants, two openings, shared ending scene, ending pictures
- [x] **Chapter 7, The King in the Caves:** flight from cave to cave, the hill camp, two choices, three raids, the return to the city, opening, ending scene, ending pictures
- [x] **Tutorial, "Learn to play":** three lessons in the main menu, in any order and as often as the player likes: Villagers, The army, The town. `lesson1.json` to `lesson3.json`; an arrow shows the next button (`point` in a step). Lessons never change the saved chapter
- [x] Mission system: steps, choices that carry over to later chapters, guides, saving
- [x] Painted story map of the island, with real places and history notes
- [x] Clouds over unexplored land, minimap, sounds, menus
- [x] Wild animals: deer and boar to hunt; leopard, crocodile and elephant as dangers
- [x] Moving people, soldiers, heroes and animals
- [x] Hospital with strong medicine, and taking down buildings for 70% of their cost
- [x] Three ages, the dagoba and monks
- [x] Full read-through of the story of chapters 1 to 5, with five text fixes

### To do next

- [x] **Next chapter** button on the victory screen
- [ ] Play all eight missions (6.1 and 6.2 are two) on a real phone, and note speed, text size and difficulty

### To do for chapter 6.2, Two Kings

Finish each step before the next.

1. [x] Walls and gates that the player can build, walls block by block. A mission has to list `Wall` and `Gate` in `allow`; `turned` on a `Spawn` stands a gate along y
2. [x] Siege: war elephants break gates, soldiers on watchtowers shoot over walls. Only the player's archers climb by themselves ; a mission puts archers on a tower with `tower` on a `Spawn`
3. [x] Hero models: Dutugemunu, Elara and the elephant Kandula. Blender file and script: `D:\Project\Graphics\Assets\lakpura`. Also both kings on elephants, the bell of justice and Elara's tomb (`kings_duel.py`)
4. [x] Side choice before the mission, remembered by the campaign as the flag `ch6_side` (1 Dutugemunu, 2 Elara). `chapter6.json` lists the two sides, and each side is its own mission file
5. [x] Dutugemunu's mission: march north, take Vijithapura, duel
6. [x] Elara's mission: three disputes to judge, hold the city, duel
7. [x] The duel on elephants: step out of the other king's charge, then charge while he is dizzy
8. [x] The shared ending at Elara's tomb
9. [x] Tests that play both sides to the end

Read the ground rules again before writing this chapter. The war is about a throne, both kings are honourable, and neither side is named after a people.

### To do for chapter 6.1, The Ten Warriors

Chapter 6 has two parts. 6.1 is under King Kavantissa, and 6.2, Two Kings, is under Dutugemunu.

**6.1, under King Kavantissa.** Kavantissa rules Ruhuna in the south from Magama, while Elara rules in Anuradhapura. Kavantissa gathers the ten great warriors of the chronicle, but he won't let his son start the war. The prince is impatient. The Mahavamsa says this quarrel gave him the name Dutugemunu, "Gemunu the disobedient".

1. [x] Write the story and steps: intro, dialogue, ending, tag and date. Keep the ground rules: Elara is a just king here too, and the quarrel is about a throne
2. [x] Hero models in Blender: Kavantissa, the young prince Gemunu, and all ten warriors. Script and file `ten_warriors.py`, `ten warriors.blend` in `D:\Project\Graphics\Assets\lakpura`
3. [x] The mission: travel through Ruhuna, find the warriors one by one, each with a small task, and build up Magama
4. [x] Two parts under one chapter on the story map, unlocked in order, with old campaign saves still working. The choice of side stays in 6.2
5. [x] Texts in English and Sinhala, opening and ending scene, tests that play it to the end

### To do for chapters 8 to 11

| # | Chapter | New work it needs |
|---|---|---|
| 8 | The Tank Builder | Canals that link reservoirs, canal models, hero model for Mahasen |
| 9 | The Lion Rock | Sigiriya model, high ground, a score for time held, hero model for Kashyapa |
| 10 | The Long Return | Two cities to retake at once, hero model for Vijayabahu |
| 11 | Not One Drop | Three kingdoms on one map, a very large reservoir, hero model for Parakramabahu |

### To do before release

- [ ] A historian checks all intro, history and ending texts. Ask especially about the meaning of "Abhaya", Kuveni as queen, the Thuparama text, the yakkha chiefs, and all of chapter 6: the ten warriors and their bodies (the chronicle only says that Gothaimbara was very short, Khanjadeva limped and Labhiyavasabha was handsome; the rest is our idea), Kavantissa's quarrel with his son, both intros, the three cases, and where Vijithapura and the tomb stood. In chapter 7: the dates, the names of the kings in the city, the quarrel with Tanasiva and the death of Kapisisa (the player may choose better than the king did), and the links to Dambulla and Aluvihara, which are tradition
- [ ] Someone who knows Buddhism well reads chapter 5
- [ ] A native speaker reads all Sinhala texts (391 in `story.json`, and those in `ui.json`). They were written in simple spoken Sinhala for children, and nobody has checked them yet
- [ ] Tamil texts. All are still empty, so they would show in English, and the settings have no Tamil button yet
- [ ] App icon
- [ ] Signing key for the store, kept safe and outside git
- [ ] App bundle (AAB) for Google Play
- [ ] iOS build

### Ideas for later

- Blacksmith, market and the stone resource. The models for the two buildings are ready
- Painted pictures for the endings. A picture named after its text, such as `Resources/Story/ch2.end1`, replaces the model

## Ground rules

- **Legend and history are labelled.** Each chapter's intro screen shows one tag: *Legend*, *Chronicle* (recorded in the chronicles, details unproven) or *History* (well supported by other evidence). The Vijaya story is a legend, and some historians think it has no historical basis.
- **Dates are traditional.** Early dates come from the chronicles and can't be verified. Show them as "by tradition". Sources differ by several years on many reigns.
- **The yakkhas are people.** The chronicles call them demons. Here they are an older people of the island, with their own towns, leaders and reasons. The chronicles trace the hill people to Kuveni's children, so they are never drawn as monsters.
- **No chapter is Sinhalese against Tamil.** Armies on both sides were mixed, and wars are about thrones, cities and water. Elara is a just king, as the Mahavamsa itself says. Name factions after rulers or places, never after an ethnic group.
- **Religion is treated with respect.** Sacred places can be built and protected. They can't be attacked, and the Buddha is not shown as a character.
- **All dialogue is original.** Don't copy text from any translation of the chronicles.

## Chapters

| # | Chapter | Leader | Traditional date | Tag | Mission type | New thing learned | Status |
|---|---|---|---|---|---|---|
| 1 | The Landing | Vijaya | 543 BCE | Legend | Explore and settle | Moving, gathering, building | Done |
| 2 | Kuveni's Bargain | Vijaya and Kuveni | 543 BCE | Legend | Night raid, then a choice | Combat, heroes | Done |
| 3 | The Herdsman Prince | Pandukabhaya | 437 BCE | Chronicle | Gather allies, win the throne | Training an army, alliances | Done |
| 4 | The First Wewa | Pandukabhaya | after 437 BCE | Chronicle | Economy, no enemy | Wewa and paddy fields | Done |
| 5 | The Hill of Mihintale | Devanampiya Tissa | 3rd century BCE | History | Build and escort | Monks, dagoba | Done |
| 6.1 | The Ten Warriors | Kavantissa and Gemunu | before 161 BCE | Chronicle | Find ten warriors, then hold the river | Small tasks, heroes with a job each | Done |
| 6.2 | Two Kings | Dutugemunu or Elara | 161 BCE | Chronicle | Siege and duel, playable from both sides | Elephants, walls, gates | Done |
| 7 | The King in the Caves | Valagamba | about 103 to 89 BCE | Chronicle | Survive, then return | Raids with few units | Done |
| 8 | The Tank Builder | Mahasen | 3rd to 4th century CE | History | Large building mission | Canals, many reservoirs | Next |
| 9 | The Lion Rock | Kashyapa I | late 5th century CE | History | Defend a fortress | Watchtowers, high ground | Planned |
| 10 | The Long Return | Vijayabahu I | 1070 CE | History | Retake two cities | Two fronts | Planned |
| 11 | Not One Drop | Parakramabahu I | 1153 to 1186 CE | History | Finale: unite and build | Everything | Planned |

## Chapter 1: The Landing

**Intro text**
> Seven hundred are sent away over the water, and no shore will keep them. At dawn the sea gives them one that might. The sand is the colour of copper. Someone is already watching from the trees.

**Map:** a west-coast beach. Ship at the water's edge, forest inland, a pond in the middle, yakkha huts hidden in the north-east.

**Start:** Vijaya, 5 villagers, 3 swordsmen, 150 food, 100 wood. No palace.

| Step | Objective | Trigger for the next step |
|---|---|---|
| 1 | Move Vijaya up the beach | Vijaya enters the marked area |
| 2 | Gather 100 food and 100 wood | Both reached |
| 3 | Build a storehouse and 2 houses | All finished |
| 4 | Followers go missing near the pond: 3 villagers vanish | Vijaya reaches the pond |
| 5 | Meet Kuveni and win their release | Dialogue ends, villagers return |
| 6 | Build the palace of Tambapanni | Palace finished: **win** |

**Lose if** Vijaya falls or no villagers are left.

**Ending:** five still pictures. Vijaya asks before drinking from the pond, and Kuveni comes to live in the palace.

**Key lines**
- *Kuveni:* "You drink from my pond and call the shore empty."
- *Vijaya:* "Give me back my people, and I will ask before I drink."
- *Kuveni:* "Nobody who came by sea has ever asked."

## Chapter 2: Kuveni's Bargain

**Intro text**
> She knows the paths, the passwords and the night of the feast at Sirisavatthu. She offers all three. She asks for one thing: that he will not forget who opened the gate.

**Map:** night forest. The yakkha town of Sirisavatthu in the centre, three outposts around it.

**Start:** Vijaya, Kuveni, 8 swordsmen, 4 archers, the small base from chapter 1.

| Step | Objective | Trigger for the next step |
|---|---|---|
| 1 | Follow Kuveni along the hidden path | Both heroes reach the clearing |
| 2 | Put out 3 signal fires without raising the alarm | All 3 out. If seen, the town gets 6 more warriors |
| 3 | Defeat the guard of Sirisavatthu | Guard leader defeated |
| 4 | **Choice:** take the town, or offer its people terms | Player chooses |
| 5a | *Take it:* destroy 5 huts | Done: **win**, +300 gold |
| 5b | *Offer terms:* hold the town for 4 minutes against those who refuse | Done: **win**, yakkha warriors can be trained in chapter 3 |

**Ending, the same for both choices:** Vijaya sends across the sea for a royal bride. Kuveni is told to leave. She goes back to the people she betrayed, and they don't forgive her. Her two children escape to the hills. Show this as still pictures with text, with no violence on screen.

**Key lines**
- *Kuveni:* "I gave you a kingdom. You gave me a reason to regret it."
- *Her son:* "Which way, mother?" *Kuveni:* "Up. Always up. They don't follow where it's steep."

## Chapter 3: The Herdsman Prince

**Intro text**
> They said the boy would kill his uncles for the throne, so the uncles came for him first. They searched the palace, the villages and the river. Nobody looked twice at the herdsman's son.

**Map:** river valley with 4 villages, a mountain camp in the south, the uncles' fortified town in the north.

**Start:** Pandukabhaya, 4 villagers, 4 spearmen, a storehouse.

| Step | Objective | Trigger for the next step |
|---|---|---|
| 1 | Reach the mountain camp while 2 patrols search for you | Pandukabhaya reaches the camp |
| 2 | Build a base and a barracks | Barracks finished |
| 3 | Win over 3 of the 4 villages: clear raiders, bring 200 food, or build a wewa | 3 villages joined, each sends 4 soldiers |
| 4 | Meet the yakkha chiefs Chittaraja and Kalavela | 6 yakkha warriors join, or 12 if you offered terms in chapter 2 |
| 5 | Break the uncles' army and take the town | Enemy palace falls: **win** |

**Optional:** spare the uncle Abhaya, who protected him. Reward: he governs the town in chapter 4 and gives +10% gathering.

**Ending:** the new king founds Anuradhapura and gives the yakkha chiefs seats of honour beside him.

**Key lines**
- *Pandukabhaya:* "I learned to lead from cattle. They won't follow a man who shouts."
- *Chittaraja:* "Your grandfathers' grandfathers broke their word to us." *Pandukabhaya:* "Then let me be the one who keeps it."

## Chapter 6.1: The Ten Warriors

King Kavantissa rules Ruhuna from Magama and keeps the peace at the river. Elara, a just king, rules on the other side. Mission file `chapter6_ruhuna.json`. The map is new, with a village for each warrior.

| Step | Objective | Trigger for the next step |
|---|---|---|
| 1 | Build a barracks | It is finished |
| 2 | Find Suranimila, send him to the lotus pond and back | He reaches the king |
| 3 | Find three warriors in the west | Three tasks done |
| 4 | Find four warriors in the east | Four tasks done |
| 5 | Find the last two by the river | Both tasks done |
| 6 | Bring Gemunu to the king, who refuses the war | Dialogue ends |
| 7 | Hold both crossings | All attackers beaten |
| 8 | Ask a third time, then take Gemunu to the hills | He gets there: ending scene, **win** |

| Warrior | How he is found | Body |
|---|---|---|
| Suranimila | Runs to the lotus pond and back | Long thin legs |
| Gothaimbara | Build a paddy field in his village | Very short and strong (chronicle) |
| Theraputtabhaya | Bring Gemunu and 150 wood | Heavy, with a huge club |
| Mahasona | Bring Gemunu and 150 food | A giant who carries a palm |
| Labhiyavasabha | Build a wewa in his village | Broad shoulders, narrow waist (chronicle: handsome) |
| Bharana | Only Suranimila can catch him | Lean hunter |
| Khanjadeva | Drive off 3 boars | Limps (chronicle) |
| Phussadeva | Bring Gemunu, and have 3 archers | Archer with a conch |
| Nandhimitta | Send back the soldiers who follow him | Built like an ox, with a millstone |
| Velusumana | Bring Gemunu and 150 gold | Rider on a white horse |

**Lose if** the palace of Magama falls. Gemunu, Kavantissa and the warriors come back after they fall.

**Ending:** the ten stand before the king. He won't have his son brought back, and asks them to go with him when he returns.

## Chapter 6.2: Two Kings

The player chooses a side. Both missions are on their own map and end in the same duel and the same scene.

**Dutugemunu:** the new king, Kandula, the ten warriors, 4 spearmen and 8 villagers in a camp south of the river. About 13 minutes.

| Step | Objective | Trigger for the next step |
|---|---|---|
| 1 | Cross the river and take 2 forts | Both guards defeated. Each fort sends 4 soldiers |
| 2 | Bring Dutugemunu to the walls of Vijithapura | He gets there |
| 3 | Break a gate with Kandula and take the palace | The palace falls, and the town joins |
| 4 | Take Dutugemunu to the field before the great city | He gets there |
| 5 | Win the duel against Elara | Elara is beaten: **win** |

**Elara:** the walled city with 10 villagers, 10 foot soldiers and 8 archers. About 9 minutes.

| Step | Objective | Trigger for the next step |
|---|---|---|
| 1 | Three times: go to the bell and judge a case (the calf, the rice, the broken stones) | Player chooses |
| 2 | After each case: get ready, then hold the city against an attack | The attackers are beaten |
| 3 | Take Elara to the field | He gets there |
| 4 | Fight with honour | Dutugemunu is down to half his strength: **win** |

Fair judgments bring volunteers before the last attack: 12 soldiers for three, 6 for two, none for one. With none, 4 villagers leave. Elara wins his mission but not the war: he rides once more and falls, as the chronicle tells it.

**Lose if** the duel is lost, or the camp (Dutugemunu) or the palace (Elara) is lost. The game offers to try again from the last step.

**Ending, the same for both:** Dutugemunu stops the drums at Elara's tomb, and orders that everyone who passes must honour him.

## Chapter 7: The King in the Caves

Source: Mahavamsa, chapter 33. Mission `chapter7`, tests `Chapter7Tests` and `CaveTests`.

**Opening:** the lost battle. Somadevi steps down from the chariot to make it lighter, and the king gives her the crown jewel. A man called Giri laughs at him.

| Step | Objective | Trigger |
|---|---|---|
| 1 | Reach the cave in the forest unseen | The king gets there. If a sentry sees him, horsemen come |
| 2 | Stay hidden while the soldiers pass | 30 seconds in the cave |
| 3 | Move on to the second and third caves | The king gets there |
| 4 | Follow Tanasiva to the hills, then work with his people | Food and wood brought in |
| 5 | **Choice:** Tanasiva comes with his bow. Talk, or shoot first | Player chooses |
| 6 | Tell his name and build a barracks | It is finished |
| 7 | Destroy 3 stores | Three tasks done. Each brings news of the next king in the city |
| 8 | **Choice:** Kapisisa didn't bow. Let it pass, or punish him | Player chooses. If punished, the men leave and must be saved from robbers |
| 9 | Defend the camp | All attackers beaten |
| 10 | Defeat King Dathika in the city | He is beaten: ending scene, **win** |

**Lose if** the king has no soldiers left during the flight, or later if no villager is left. A raid that fails doesn't end the mission.

**Caves:** up to 8 units that stand still in a cave can't be seen and get well slowly. Whoever is being hit isn't hidden. A cave of the player's own is a home and a storehouse.

**What is ours:** the chronicle says that the king killed both Tanasiva and Kapisisa. The player may do better, and the ending tells what the chronicle says. The raids are our idea, and so are all faces and bodies.

## Later chapters in short

- **4. The First Wewa:** bring water to the new city before the dry season. Dig the reservoir, feed 40 people and survive one failed monsoon.
- **5. The Hill of Mihintale:** the king meets the monk Mahinda. Escort the visitors, then build the first great dagoba and protect the sapling of the sacred Bo tree on its journey. No enemy army.
- **8. The Tank Builder:** build Minneriya. Link 4 reservoirs by canal and reach a food target.
- **9. The Lion Rock:** Kashyapa took the throne from his father and knows his brother is coming. Build Sigiriya, then hold it. The last battle is lost, as in the chronicle, and the score counts how long you held.
- **10. The Long Return:** from Ruhuna, retake Polonnaruwa and Anuradhapura from the Chola empire.
- **11. Not One Drop:** unite three kingdoms, then build the Parakrama Samudra. The last objective is water, not war.

## Heroes

| Hero | Health | Attack | Ability | Cooldown |
|---|---|---|---|---|
| Vijaya | 260 | 14 | *Lion's Call:* nearby soldiers hit 25% harder for 10 s | 60 s |
| Kuveni | 180 | 8 | *Forest Veil:* hides herself and 6 units near trees for 12 s | 75 s |
| Pandukabhaya | 280 | 13 | *Common Cause:* heals nearby allies by 30% | 70 s |
| Tissa | 250 | 12 | *Helping Hands:* nearby villagers work 50% faster for 15 s | 60 s |
| Dutugemunu | 290 | 15 | *Ten Champions:* the 10 nearest soldiers take half the damage for 12 s | 60 s |
| Kavantissa | | | *King's Care:* heals nearby allies by 30% | 70 s |
| Gemunu | | | *Call of Ruhuna:* nearby soldiers hit 25% harder | 60 s |
| Elara | 290 | 13 | *Bell of Justice:* nearby enemies stop and listen for 5 s | 60 s |
| Kandula | 420 | 18 | *Gate Breaker:* hits gates and buildings twice as hard for 10 s | 50 s |
| Valagamba | 270 | 13 | *Gone Like Smoke:* hides himself and up to 8 units for 8 s | 50 s |
| Both kings in the duel | 700 | 16 | *Charge:* runs at the other king, and hurts twice as much while he is dizzy | 12 s |

A hero who falls in battle ends the mission only where the chapter says so. Otherwise they return at the palace after 45 seconds.

**Yakkha warrior:** 70 health, 9 attack, quick in forest (+20% speed near trees), 45 food and 25 wood. Strong against spearmen, weak to archers.

## Models

| Needed for | In the pack | Still to make |
|---|---|---|
| Chapter 1 | `Hero_Vijaya`, `Hero_Kuveni`, `VijayaShip`, `YakkhaHut` | Pond tile (use `Ground_Water`) |
| Chapter 2 | `YakkhaWarrior`, `Campfire` as signal fire | Story pictures for the ending |
| Chapter 3 | `Villager`, `Spearman`, `Horseman` | None: `Hero_Pandukabhaya` is made |
| Chapter 5 | `Dagoba`, `Monk`, `Hero_Tissa`, `BoSapling`, `SaplingBearers`, `Boulder` as the rocks of the hill | None |
| Chapter 6 | `Gate`, `Wall`, `WallCorner`, `Hero_Dutugemunu`, `Hero_Elara`, `Hero_Kandula`, both kings mounted, `BellOfJustice`, `ElaraTomb` | None |
| Chapter 7 | `Hero_Valagamba`, `Hero_Anula`, `Hero_Somadevi`, `Hero_Mahaculika`, `Hero_Tanasiva`, `Hero_Dathika`, `RoyalChariot`, `Cave` | None |
| Chapters 8 to 11 | The same | Canal pieces, Sigiriya rock, the heroes of each chapter |

## How to build it

1. Describe missions as data (ScriptableObject or JSON): map, starting units, a list of steps, and win and lose conditions.
2. Each step has an objective text, a trigger and a list of actions. Triggers needed for chapters 1 to 3: `EnterArea`, `HaveResources`, `BuildingFinished`, `UnitDefeated`, `BuildingDestroyed`, `HoldTime`, `DialogueEnded`, `Choice`.
3. Actions needed: `Spawn`, `Remove`, `ChangeOwner`, `ShowDialogue`, `SetFlag`, `GiveResources`, `MoveCamera`, `SetObjective`, `Win`, `Lose`.
4. Save choices as flags between missions: `sirisavatthu_terms`, `abhaya_spared`, `ch6_side`, `ch6_fair`, `ch7_tanasiva`, `ch7_kapisisa`.
5. Put all text in a localisation table from the start, in Sinhala, Tamil and English.
6. Each mission should take 10 to 15 minutes and save automatically at every step.

Before release, ask a historian to check the intro texts and tags, and have native speakers check the Sinhala and Tamil.
