# Meshy models: source and credits

Generated on 2026-12-19/20 with Meshy (https://www.meshy.ai), Text to 3D, on Sudhi's paid plan, using his API key.
Each model was made in two steps: a preview mesh (`ai_model: latest`, triangle remesh, target polycount below; 20 credits),
then a refine that textures it (PBR, 10 credits). The GLB was converted to OBJ with the pivot at the bottom centre,
and the textures were scaled to 1024 px: albedo JPG, normal map, and metal_smooth (metallic in R, smoothness = 1 - roughness in A).
Each folder's `Name.mat` is URP Lit using those textures.

Every prompt ended with the style suffix: "stylized toy-like game prop, chunky rounded shapes, glossy plastic and painted metal,
bright saturated colours, clean simple forms, single object centered, no ground, no background".

| Model | Tris | Size (x × y × z, m) | Prompt | Texture prompt |
|---|---|---|---|---|
| PunchPiston | 8000 | 1.12 × 1.55 × 1.90 | Industrial punching piston obstacle: chunky yellow steel housing box with black-and-yellow hazard stripes, a thick horizontal red padded boxing-glove-like ram sticking out the front, bolts and a pressure gauge on the side | glossy bright yellow painted steel housing with black-and-yellow hazard stripes, red padded boxing glove ram, black bolts, toy-like saturated colours |
| WreckingCrane | 12000 | 1.55 × 1.90 × 0.81 | Small construction crane arm for a party obstacle course: yellow lattice steel mast and short boom, a heavy chain hanging from the tip with a big dark red padded wrecking ball with white stripes | glossy bright yellow painted steel lattice, dark grey chain, glossy red padded wrecking ball with white stripes |
| PaddedBlock | 3000 | 1.90 × 0.93 × 1.90 | Square foam-padded obstacle course platform block, light grey cushioned top with rounded edges, thick yellow-and-black hazard-stripe trim around the sides, big yellow arrow chevron painted on top | soft light grey padded top, glossy yellow-and-black diagonal hazard stripes around the sides, bright yellow chevron arrow on top |
| CrashBanner | 2000 | 0.73 × 1.90 × 0.45 | Vertical event banner flag on a pole, yellow fabric with a black-and-yellow crash test dummy quadrant symbol (circle split into four alternating black and yellow quarters), white rim, standing base | bright yellow fabric banner with a crisp black-and-yellow quartered circle symbol, white pole, grey base |
| Floodlight | 6000 | 0.45 × 1.90 × 0.30 | Tall stadium floodlight tower, slim yellow steel lattice pole, a rectangular bank of six bright white lamps on top, small ladder, concrete base block | yellow painted steel, glowing white lamp faces, grey concrete base |
| Buoy | 3000 | 1.31 × 1.91 × 1.31 | Floating sea buoy, round red and white striped float with a small yellow light cage on top, rope ring around the middle | glossy red and white stripes, yellow light cage, beige rope |
| Barrel | 2500 | 1.33 × 1.91 × 1.33 | Chunky oil barrel, glossy blue with two yellow-and-black hazard stripe bands and a white warning symbol, slightly dented | glossy blue paint, yellow-and-black hazard stripe bands, white warning symbol |

Not included: a "hero dummy" (lobby character) was generated twice, but neither matched the mockups
(Meshy wouldn't keep the left limbs blue and the right limbs orange), so the procedural dummy stays.
