# Beta test notes

A local four-package sample contained 193 models with simulation references. The dependency and collision profile check passed for 189. Four lacked compatible cooked data. This is a structural check, not an animation benchmark.

End-to-end tests in a disposable module covered one skirted coat and three capes. Checks included linked simulation meshes, profile replacement, XML creation and repeated imports. Repeating the imports preserved each generated package byte for byte.

## Manual release checklist

- Start with a fresh user module. Close the editor and import a skirted coat and cape separately.
- Restart the editor, check the simulation mesh and cloth body, then test at unit scale. Watch the waist, knees, forearms and shoulders during idle, running and crouching.
- Check the log for missing cloth cook data or mapping failures. Repeat in a campaign with the intended body proportions and equipment.
- Test a complete sword separately for grip, sheath position and attacks. Weapon combat and live cloth motion have not been verified in this beta.
- Report the game version, item name, motion and relevant warning lines. Remove private paths and do not upload other authors' assets.

The release build generated XML for a coat, gloves, boots, helmet, cape, horse armor and sword. Only the first three received coverage flags. A second test removed those flags and verified that reimport restored them without duplicating entries.
