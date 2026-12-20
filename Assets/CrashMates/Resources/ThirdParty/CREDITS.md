# Third-party assets

Everything here is either CC0 (public domain, no attribution required, credited anyway) or used under the
Unity Asset Store EULA (may ship inside the game, may not be redistributed as source).

## CC0

| Folder | Pack | Author | Source | Licence |
|---|---|---|---|---|
| KenneyRacing | Racing Kit | Kenney | https://kenney.nl/assets/racing-kit | CC0 1.0 |
| KenneyRoads | City Kit (Roads) | Kenney | https://kenney.nl/assets/city-kit-roads | CC0 1.0 |
| KenneyWatercraft | Watercraft Kit | Kenney | https://kenney.nl/assets/watercraft-kit | CC0 1.0 |
| KenneyPirate | Pirate Kit | Kenney | https://kenney.nl/assets/pirate-kit | CC0 1.0 |
| KenneyPlatformer | Platformer Kit | Kenney | https://kenney.nl/assets/platformer-kit | CC0 1.0 |
| QuaterniusNature | Stylized Nature MegaKit (glTF converted to OBJ, pivot at bottom centre) | Quaternius | https://quaternius.itch.io/stylized-nature-megakit | CC0 1.0 |
| PolyHaven | Kloofendal 48d Partly Cloudy HDRI (downscaled 4K to 2K) | Greg Zaal / Poly Haven | https://polyhaven.com/a/kloofendal_48d_partly_cloudy | CC0 1.0 |

Only the models the game uses were copied in; each kit's colormap/texture files sit in its Textures folder.

## Generated for this game

- Resources/Meshy: props generated with Meshy (text-to-3D) for this project; see Resources/Meshy/SOURCE.md.
- Resources/Audio: music, announcer lines and splash generated with ElevenLabs for this project (original
  compositions and voice lines, not imitating any existing game's theme). Voice: ElevenLabs premade "Charlie".

## Unity Asset Store (Asset Store EULA)

These are NOT in the git repo (it is public; the EULA forbids redistributing them). They are imported on the build laptop
into their own folders (gitignored) and the chosen pieces copied to Resources/ThirdParty/AssetStore/ by
Editor/AssetStoreSetup.cs. Builds made elsewhere fall back to the game's own primitives.

| Pack | Publisher | Asset Store id | Used for |
|---|---|---|---|
| Simple Stylized Water | Houidisoft technology | 393128 | Water/SeaWater.mat |
| Free Pack - Water Shader URP | PolyOne Studio | 352382 | Water/SeaWaterRealistic.mat |
| Free Pack - Rocks Stylized | PolyOne Studio | 316250 | Rocks/Rock01-10 |
| Stylized Skyboxes FREE | Staggart Creations | 302248 | Sky/SunnySky, CloudySky, SunsetSky, SunriseSky |
| Cartoon FX Remaster Free | Jean Moreno (JMO) | 109565 | FX/Hit, Splash, Stars, Confetti, Pow, Boing, Ripples |
| Human Character Dummy | Kevin Iglesias | (free) | HumanDummy/HumanDummy.prefab (dummy skin) |
