# Beta test notes

## 0.9.5 beta

Blender 5.3.1 opened four exported FBX files from two local TPAC packages. The two coats retained their original counts of 7,523 and 13,310 triangles. The second coat imported as three parts. Both UV sets and diffuse textures loaded. The packaged Windows application passed its startup check. These checks covered static meshes, not skeletal animation.

## 0.9.4 beta

A test package with an incomplete texture record first produced a missing-ID report. The importer then found the full record in a Textures subfolder and, in a separate test, in another installed module. Both imports produced four DDS files. A separate lookup matched a Native texture outside core_game.tpac.

Geometry checks passed for 839 models. Import and restore checks passed for a coat, three capes and a shield. The standalone window and list loaded. The original dark_knight_armor package and a second computer were unavailable for verification.

## 0.9.3 beta

The standalone reader passed geometry checks on 839 models in five local TPAC packages. One coat, three capes and one shield were imported, removed, restored and imported again in a temporary module. The selection test used 134 visible models and checked individual toggles, select all and clear. The packaged EXE passed its window and list startup check.

These checks do not cover every TPAC version or texture format. Test on a copy of the mod and back up campaign saves. External references from other mods may still depend on removed equipment.

## Earlier import tests

A local four-package sample contained 193 models with simulation references. The dependency and collision profile check passed for 189. Four lacked compatible cooked data. This is a structural check, not an animation benchmark.

End-to-end tests in a disposable module covered one skirted coat and three capes. Checks included linked simulation meshes, profile replacement, XML creation and repeated imports. Repeating the imports preserved each generated package byte for byte.

## Manual release checklist

- Start with a fresh user module. Close the editor and import a skirted coat and cape separately.
- Restart the editor, check the simulation mesh and cloth body, then test at unit scale. Watch the waist, knees, forearms and shoulders during idle, running and crouching.
- Check the log for missing cloth cook data or mapping failures. Repeat in a campaign with the intended body proportions and equipment.
- Test a complete sword separately for grip, sheath position and attacks. Weapon combat and live cloth motion have not been verified in this beta.
- Report the game version, item name, motion and relevant warning lines. Remove private paths and do not upload other authors' assets.

The release build generated XML for a coat, gloves, boots, helmet, cape, horse armor and sword. Only the first three received coverage flags. A second test removed those flags and verified that reimport restored them without duplicating entries.


