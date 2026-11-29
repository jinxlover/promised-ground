# Credits and licences

## Textures (Poly Haven, CC0, downloaded 2026-11-28, 2K JPG)
snow_02, snow_field_aerial, brown_mud_leaves_01, brown_mud_03, weathered_brown_planks
https://polyhaven.com

## Base human mesh (CC0, downloaded 2026-11-28 with the user's OK)
Blender Studio "Human Base Meshes" bundle v1.4.1 (https://studio.blender.org). Used: only the object
"GEO-body_male_realistic" (asset "Body Male - Realistic"), author **Dan Ulrich**, asset licence **CC0** (the bundle
README: "All provided assets are public domain under the CC0 license"). Its base level is the starting surface of the
soldiers (soldier_*.glb): clothes, boots, kit, rifle, rig and poses are built by tools/blender/build_soldier.py. The
bundle stays on E: (E:\WinterLine-data\downloads\human-base), never in the project.

## Made for this project (no third-party content)
- Textures paint, cloth, skin, leather: generated from seeded noise by tools/blender/build_textures.py.
- tank.glb: an invented vehicle built from primitives by tools/blender/build_tank.py (invented faction marks).
- Textures bark, burlap, metal: generated from seeded noise by tools/blender/build_textures.py.
- Texture twig_card: rendered in Blender from procedural twig geometry by tools/blender/build_trees.py.
- Every model in assets/models: built in Blender by tools/blender/build_*.py. Models reuse the Poly Haven
  textures above (planks, snow, earth) through the game's material library.

## BRUTAL (BRUTAL License v1.0, Copyright (c) 2024 Ahwoo Limited)
This slice is for local use. If it is ever distributed to players, the licence requires: the copyright notice in
the credits, the BRUTAL logo (ahwoo.com/brutal-branding) before gameplay, and NOTICE.txt shipped alongside.
