# The website through the year (24-Dec-2026)

The seasons, the special days and the days of Georgia are built. This file says what is there, where the dates come from and which ideas are left. Rules for all scenery: [DESIGN-SYSTEM.md](DESIGN-SYSTEM.md) section 6b.
State: `built`, `plan` (recommended), `idea` (nice, no hurry), `no` (decided against, with the reason).

## 1. How it works
- The calendar is one table in `site/theme.js` (`special`). It uses the date of the visitor's device; nothing is sent. A new day is one line there plus its drawing.
- One season is always on (owner, 24-Dec-2026), so no day is empty.
- It works by itself; there is no menu to choose a season or a day (owner, 24-Dec-2026). A tab that stayed open over midnight changes when the visitor comes back to it.
- The page gets `data-season` and `data-scene`. `style.css` turns them into variables such as `--spring: inline`: drawings with the class `s-spring` are shown then, and those with `n-winter` go away in winter. What is hidden has `display: none`, so it costs nothing. Variables are used because rules about the page do not reach into `<use>`.
- **Every section changes, not only the top** (24-Dec-2026), in three layers: the land (colours, snow on hills and spruces), the shared drawings (doors, windows, lamps, trees, people and animals dress for the season and the day), and a scene of its own in front of every section (section 2b).
- Drawings: `site/scenes/shared.svg` (houses, people, animals, trees), `props.svg` (water, stalls, fields, what the special days bring), `seasons.svg` and `georgia.svg` (the places beside the cabin). What moves: `site/decor.js`.
- **To look at any day:** add `?day=1031` to the address, or `?day=easter`, `?day=pascha` (Orthodox Easter), `?day=autumn`.
- The app itself only has a greeting on 24 to 26 December and at New Year (`SeasonalGreeting.cs`).

## 2. The four seasons (the base of everything)
Colours change; at most one large thing moves, and gently.

| Season | Dates | Trees and ground | Middle of the front page | What moves | State |
|---|---|---|---|---|---|
| Winter | 1 Dec to 31 Jan | snow on everything | cabin, snowman, tree (built) | snow, wind, smoke (built) | built |
| Late winter | 1 to 28/29 Feb | snow only on roofs, bare trees, snowdrops | the cabin, the snowman smaller every week until only hat and headphones lie there | drops from the icicles | built |
| Spring | 1 Mar to 31 May | light green, blossom on the round trees, flowers at the fences, lambs with the sheep | the cabin with open window and a record player on the sill, a kite | petals (the snow code with another shape and colour) | built |
| Summer | 1 Jun to 31 Aug | deep green, sunflowers, haystacks, washing on a line | a small open-air stage with a band and lights, people on blankets | fireflies in the dark looks, a few butterflies in Light | built |
| Autumn | 1 Sep to 30 Nov | orange, red and gold trees, pumpkins from October, mushrooms, fog between the hills | the cabin with a rake and a heap of leaves, the cat in it | leaves; the same wind that blows the snow away lifts the heap | built |

### 2b. What changes in each section
| Section | Winter | Late winter | Spring | Summer | Autumn |
|---|---|---|---|---|---|
| Search (harbour) | frozen pond, skater, seal | ice floes, a duck | ducklings, bike | parasol, sandcastle | pumpkins in the boat, leaves on the water |
| Sources (street) | market stall, sledge | paper boat in a puddle | flower stall, bike | ice-cream stall | pumpkin stall, heap of leaves |
| Editor (train) | small trees on the roofs, skaters | ice floes | flowers on the roofs | bikes and parasols, picnic | pumpkins on the roofs, apple crate |
| Lyrics (wires) | snow on the wires, few birds | few birds | stork's nest, swallows | all birds | geese leaving |
| Listening (camp) | igloo, snow cloud | rain | rain, rainbow in Light | sun in Light, picnic | rain, fire wood |
| Plugins (field) | sledging hill | brown field, crows | rows of tulips, kites | wheat, scarecrow | pumpkin field |
| Your files (meadow) | hay rack, white rabbit | patches of snow | bee hives | washing line | apple ladder, fire wood |
| Questions (bench) | chestnut stall, snowman | puddle | bike | ice-cream stall | heap of leaves, umbrella |
| Take part (walkers) | sledge, snowman | ice floes | ducklings | picnic, sun in Light | mushrooms, geese |

**Special days** have three drawings each (`dayA`, `dayB`, `dayC` in `props.svg`), used in turn, so neighbours differ. What can fall on the same date as another day (lights, chichilaki, Georgian singers and flags, a release) stands beside it (`moreA` to `moreC`). A new day needs a line in both places. The footer of the text pages uses the "Your files" scene.

More details for later, each only a drawing (state: idea; some are built, such as the hedgehog, the umbrella and the lambs):
- **People dress for the season:** coat and hat in winter, T-shirt and straw hat in summer, umbrella in autumn.
- **Animals:** birds leave the wires in October and come back in March; the bear by the camp fire sleeps from December to February; hedgehog in autumn, swallows in summer, stork on a chimney in spring.
- **Balloons** become kites in autumn. **The boat** is on the shore in winter and on a lake in summer. **The train** carries trees in December, flowers in spring, pumpkins in October.
- **The camp:** marshmallows in summer, a pot of soup in autumn.
- **Southern half of the world:** Christmas comes there in summer. The time zone of the device (`Australia/...`, `America/Sao_Paulo` and so on) says which half; it stays in the browser. Seasons are swapped, holidays are not. State: built.

## 3. Special days
A special day adds one thing to the season, it never replaces it. Dates marked * move every year.

| Date | Day | What the visitor sees | State |
|---|---|---|---|
| 1 Dec to 7 Jan | Lights and tree | built; 7 January is also Orthodox Christmas | built |
| 24 to 26 Dec | Christmas | Santa with a sack of records | built |
| 31 Dec to 2 Jan | New Year | fireworks from the waveform; the lyrics sample is already "Auld Lang Syne" | built |
| 25 Jan | Burns Night | the lyrics section says who wrote "Auld Lang Syne"; a piper on the hill | idea |
| **13 Feb** | **World Radio Day** | the radio tower sends rings over the whole sky, every house has its radio on | built |
| 14 Feb | Valentine's Day | two birds on the wire with one pair of headphones, smoke makes a heart | built |
| 29 Feb | Leap day | one frog that jumps over the waveform. Only 2028, 2032 and so on | idea |
| 1 Mar | Chopin's birthday | his music is in our screenshots; a piano in front of the cabin | idea |
| 1 Apr | April Fools | the train runs backwards, the owl is upside down. Texts and buttons stay honest | built |
| * March or April | Easter | painted eggs hidden in the scenes; the date comes from a known formula (Western date; the Orthodox one is in the next section) | built |
| 23 Apr | World Book Day | the person on the bench listens to an audiobook, the owl wears glasses | idea |
| 30 Apr | International Jazz Day | a trio under the street lamp | idea |
| **26 May** | **NullWave's birthday** (first commit 26-May-2026) | a cake with one candle per year at the cabin, a garland, the flag at the top; the text "NullWave is 1 year old today" | built |
| **21 Jun** | **World Music Day and midsummer** | everybody in every scene plays an instrument; the sun does not set until late | built |
| 12 and 13 Aug | Perseids | shooting stars in the dark looks | built |
| 25 Aug | Birthday of Linux | a penguin (own drawing, not Tux) | built |
| 13 Sep (12 Sep in leap years) | Day of the Programmer | the windows of the houses spell NULLWAVE in ones and zeros | idea |
| 1 Oct | International Music Day | birds on the wires stand on the notes of a real tune; press one and nothing happens (no sound) | idea |
| **25 to 31 Oct** | **Halloween** | pumpkins with light, bats around the lighthouse, a friendly ghost with headphones, the owl's eyes glow | built |
| 6 Dec | St Nicholas | boots with sweets in front of the cabin | idea |
| 1 to 24 Dec | Advent calendar | 24 doors, one tip each (written down in DESIGN-SYSTEM 6b) | plan for 2027 |
| Every release | Release day | the flag in "Take part" shows the version, for one week; the build knows the date | built |

**Holidays of other cultures** (Lunar New Year, Holi, Eid, Diwali, Hanukkah and more): lanterns or lamps would look good, but the dates need a table every year and a wrong symbol hurts. Only with somebody who celebrates it. State: idea, owner decides.
**Left out:** elections, remembrance days of other countries, brand days such as Record Store Day (a registered name).

## 3b. Days in Georgia
Asked for by the owner on 24-Dec-2026 (the country). Built, with the dates looked up the same day.

| Date | Day | What the visitor sees |
|---|---|---|
| 31 Dec to 2 Jan | New Year | the fireworks of everybody |
| 31 Dec to 19 Jan | Chichilaki | the tree of shaved hazel wood beside the usual one, until Epiphany (19 January) |
| 2 Jan | Bedoba, the Day of Fate | fireworks |
| 7 Jan | Orthodox Christmas | Alilo: people walk with lanterns |
| 13 and 14 Jan | Old New Year | fireworks |
| 19 Jan | Natlisgeba (Epiphany) | the church, and the chichilaki for the last day |
| 3 Mar | Mother's Day | a stall with violets |
| 8 Mar | Women's Day | the same stall |
| 9 Apr | National Unity Day | a candle for 9 April 1989; nothing flies, no party |
| 14 Apr | Georgian Language Day | Georgian letters in the wind |
| * Friday to Monday | Orthodox Easter (2 May 2027) | plain red eggs on young wheat (jejili) |
| 9 May | Victory Day | the candle; nothing flies |
| 12 May | St Andrew | the church |
| 18 May | National Dress Day | three singers in chokha |
| 26 May | Independence Day (1918) | the flag, the singers, and NullWave's cake: it is the same day |
| 12 Aug | Didgoroba (Battle of Didgori, 1121; celebrated every year) | the flag, and the shooting stars of that night |
| 28 Aug | Mariamoba | a church in Georgian style |
| 15 Sep to 15 Oct | Rtveli, the grape harvest | vines, baskets, a clay jar |
| * first weekend of October | Tbilisoba | a Tbilisi house with a carved balcony, the singers |
| 14 Oct | Mtskhetoba (Svetitskhovloba) | the church |
| 23 Nov | Giorgoba | the church |

**Not exact by nature:** Rtveli has no fixed date (mid September to mid October in Kakheti). The city names the days of Tbilisoba each year; the first weekend of October is only the usual one (in 2025 it was 20 and 21 September). Check it every autumn. Orthodox Christmas and Easter are right until 2099.
**Tbilisoba in recent years:** 1 and 2 Oct 2022, 30 Sep and 1 Oct 2023, 5 and 6 Oct 2024, 20 and 21 Sep 2025, 3 and 4 Oct 2026. Older texts say late October.
**9 May** is shown as a day of remembrance only, because the day is argued about in Georgia.
**Left out on purpose:** 17 May (Family Purity Day, new and disputed), and history without a yearly celebration: the wars and annexations (1801, 1921, 2008), the Rose Revolution (2003).
**For the owner to look at:** the drawings are our own and simple. Somebody from Georgia should say whether the chokha, the church and the letters are right.
Sources: [public holidays](https://en.wikipedia.org/wiki/Public_holidays_in_Georgia), [the law](https://matsne.gov.ge/en/document/view/1155567), [date tables](https://github.com/vacanza/holidays), [Georgia's tourism office on the two New Years](https://georgia.travel/two-new-years-eves-and-more), [language day](https://en.wikipedia.org/wiki/1978_Georgian_demonstrations), [festivals](https://wander-lush.org/festivals-in-georgia-country-calendar/), [Rtveli](https://wander-lush.org/rtveli-georgia-wine-harvest-events/), [Tbilisoba](https://wander-lush.org/tbilisoba-festival/), [Didgoroba](https://en.wikipedia.org/wiki/Battle_of_Didgori), [Bedoba](https://www.advantour.com/georgia/holidays/bedoba.htm), [9 May](https://www.officeholidays.com/holidays/georgia/victory-day), [Easter](https://wander-lush.org/easter-in-georgia-country/), [chokha](https://maspindzeli.ge/guides/georgian-chokha/), [flag](https://en.wikipedia.org/wiki/Flag_of_Georgia_(country)).

## 4. By the hour and the weather
- **Sky by time of day** (from the older list): morning rose, evening gold, night with stars, in every look only as a light tint. The look chosen in the menu never changes. State: plan, after the seasons.
- **Windows and lamps go on in the evening**, in Light too. State: plan, small.
- **Moon in its real phase:** one formula, no network. State: idea.
- **Northern lights that follow the waveform:** on clear winter nights in the dark looks. State: idea.
- **Real weather of the visitor:** needs their place and an outside service. State: no, the site promises to load nothing from other sites.

## 5. Small discoveries (always there, never needed)
- The fox and the rabbit stand somewhere else every week. State: idea.
- A press on the lighthouse turns the beam once; on a window, the light goes off. They would need to be reachable by keyboard or stay pure decoration. State: idea.

## 6. Rules
1. One season plus one special day. If two fall together, the first line of the table wins; days with the same dates are shown together (26 May).
2. At most one large thing moves. Small loops stop in hidden tabs and when out of view. "Reduce motion" gets a still picture, "Turn decorations off" turns off what moves and the special day, not the colours of the season.
3. Phones show less: the topic of the section, the season on it and one thing of the special day. No release party beside the Christmas lights, no ice over the clip.
4. Nothing over text, no sound, no pop-up, nothing to buy, no countdown.
5. Contrast stays: seasons change only the scenery, never text, buttons or links.
6. Own drawings only. No brand figures, no faces of real people.
7. Weight: a season is colours and shapes in `shared.svg` and `props.svg`; a page gets only the drawings it uses (measured 24-Dec-2026, compressed: front page 62 KB, plugins page 19 KB, `decor.js` 14 KB, `style.css` 13 KB); moving things are in `decor.js`, loaded unless decorations are off.
8. Every new day gets a picture check in Light, Dark, True black, on a phone and with "reduce motion", with `?day=`.

## 7. What is left
1. Sky by the hour and lights in the evening (section 4).
2. Advent calendar, to be seen first on 1 December 2027.
3. The rows marked "idea", when the owner picks some.

Checked on 24-Dec-2026 in Firefox: all seasons and days on the front page, every section in all five seasons and on 18 special days (Dark), Light and True black in samples, 360 to 3440 px, "decorations off", "reduce motion", 160 pictures a second. Easter dates against known ones from 2024 to 2038.
**Not checked:** Chrome, Safari, a real phone, every day in every look.

## 8. The app
The app stays calm: no particles and no moving scenery (old PCs, hours of use). What fits: the greeting on 26 May and on World Music Day, one still wallpaper scene per season next to "Frost" and "Snowy night", and a hidden badge for listening on NullWave's birthday. State: idea, not before 0.7.2.

## 9. Questions for the owner
1. Which rows marked "idea" should be built? Which should go?
2. Holidays of other cultures besides Georgia: leave them out, or only with help from somebody who celebrates them (recommended)?
