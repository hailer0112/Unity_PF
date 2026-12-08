# Audio Credits

All audio in `Assets/Storybook/Resources/Audio` is released under **CC0 1.0 (public domain)**.
Attribution is not required; it is listed here for the portfolio credits.

## Music (`Audio/Bgm`)

| File | Track | Author | Source |
|---|---|---|---|
| Title_0.mp3 | Mystical Enigmatic Background Music | CleytonKauffman | https://opengameart.org/content/mystical-enigmatic-background-music |
| Archive_0.mp3 | Town Theme RPG | cynicmusic | https://opengameart.org/content/town-theme-rpg |
| Explore_0.ogg | Underwater Theme II | CleytonKauffman | https://opengameart.org/content/underwater-theme-ii |
| Combat_0.ogg | Battle RPG Theme (Var) | CleytonKauffman | https://opengameart.org/content/boss-battle-theme |
| Trial_0.mp3 | Battle Theme A | cynicmusic | https://opengameart.org/content/battle-theme-a |
| Boss_0.wav | Epic Boss Battle (Juhani Junkala) | SubspaceAudio | https://opengameart.org/content/boss-battle-music |

## Sound effects (`Audio/Sfx`)

| Source pack | Author | Link |
|---|---|---|
| RPG Audio, Impact Sounds, Interface Sounds, Sci-Fi Sounds, Music Jingles | Kenney | https://kenney.nl/assets/category:Audio |
| 20 Sword Sound Effects (Attacks and Clashes) | StarNinjas | https://opengameart.org/content/20-sword-sound-effects-attacks-and-clashes |
| Swishes Sound Pack | artisticdude | https://opengameart.org/content/swishes-sound-pack |
| Wind, hit, time morph | qubodup | https://opengameart.org/content/wind-hit-time-morph |
| 80 CC0 RPG SFX | rubberduck | https://opengameart.org/content/80-cc0-rpg-sfx |
| 80 CC0 creature SFX | rubberduck | https://opengameart.org/content/80-cc0-creature-sfx |
| 40 CC0 water / splash / slime SFX | rubberduck | https://opengameart.org/content/40-cc0-water-splash-slime-sfx |
| Magic Spell SFX | JaggedStone | https://opengameart.org/content/magic-spell-sfx |
| Melee sounds (basic attack swing) | remaxim | https://opengameart.org/content/melee-sounds |
| 100 CC0 SFX #2 (heavy swing, clone strike) | rubberduck | https://opengameart.org/content/100-cc0-sfx-2 |
| Air woosh move (typhoon cast) | Almitory | https://opengameart.org/content/air-woosh-move |
| Wind whoosh loop (typhoon spin) | SketchMan3 | https://opengameart.org/content/wind-whoosh-loop |
| Teleport spell (clone slash cast) | Ogrebane | https://opengameart.org/content/teleport-spell |
| Magic words / healing sound effect (fountain) | Spring Spring | https://opengameart.org/content/magic-words-healing-sound-effect |

Existing project sounds (`HuntBite.wav`, `TreasureRelicPickup.wav`, `TrialCrystalBreak.wav`) are unchanged.

## Swapping sounds

Each folder under `Audio/Sfx/<Name>` or `Audio/Bgm/<Name>` is one game event (see `Sfx` / `Bgm` in
`Assets/Storybook/Scripts/GameAudio.cs`). Put any number of clips in a folder; one is picked at random.
An empty folder is silent. No scene or prefab wiring is needed.
