# DrapeForge

**Bring equipment from a TPAC into your Bannerlord mod.**  
By [GoldbergLeon-design](https://github.com/GoldbergLeon-design) · Windows x64 · English / Türkçe

[**Download DrapeForge.exe**](https://github.com/GoldbergLeon-design/DrapeForge/releases/download/v0.9.5-beta/DrapeForge.exe) · [Beta notes](https://github.com/GoldbergLeon-design/DrapeForge/releases/tag/v0.9.5-beta) · [Türkçe rehber](docs/TR.md)

If you have a coat in a TPAC and want to try it in a campaign, open the package, pick the coat and click **Add**. DrapeForge brings over the linked assets and writes the item XML for equipment it recognizes. You can skip the FBX round trip and leave Blender closed.

## Export FBX

Open a TPAC, tick one or more models and click **Export FBX**. The output folder opens automatically. Each model gets its own folder with a binary FBX, available DDS textures and material details. Keep the texture folder beside the FBX when moving it.

This exports the highest detail mesh for editing, without a skeleton or skin weights. You can export without Blender or a target mod. To keep the original rig when importing equipment into Bannerlord, use **Add** directly.

## Automatic texture lookup

If a model previews correctly but reports a missing texture on import, try **Add** again with this build. DrapeForge now checks nearby packages, Native game files, installed modules and Steam Workshop folders in detected Steam libraries. It matches textures by ID and skips empty records when a complete copy is available.

The search runs locally. If a texture is still missing, the result shows the material, slot and texture ID. Use **Add package** if you have the source TPAC elsewhere. Only use assets you have permission to use.

## Pick a whole set

<img src="docs/select-en.png" align="right" width="215" alt="Three checked items in the equipment list">

Tick the boxes beside a coat, gloves and boots, then click **Add** once. The counter shows how many items will be imported. **Select all** marks the visible results. **Clear** resets the selection.

### Changed your mind?

Open **Equipment** for your target mod. Search by name or type, tick the items and choose **Remove from mod**. Review the list before confirming. Keep the game and editor closed while changing equipment.

To put items back, go to **Equipment → Removed → Restore**. Backups stay in the mod’s DemirhaneYedek folder. Entries that DrapeForge cannot verify are read only. Removing gear can affect existing saves.

<br clear="right"/>

## First run

1. Download **DrapeForge.exe** and open it on Windows x64. The runtime and TPAC reader are built in. First launch may take a few seconds.
2. Back up your mod and close the game and editor. Choose **Target mod**. If your mod is missing, use the three dots to select the folder containing SubModule.xml.
3. Drop a TPAC onto the preview. Keep related packages in the same folder or use **Add package** to locate them. Select a model and check its type. Press **Enter** to import it.
4. Check the result panel for the item ID and inventory search name. Enable your mod and test in a campaign. The tool does not put items in your inventory.

## What happens on import?

| Equipment | What to check |
| --- | --- |
| Body armor, gloves and boots | The item XML hides the covered body region. Open sandals, bracers and sleeveless pieces can leave gaps. Helmets and capes keep their own settings. |
| Capes and skirted coats | DrapeForge checks the simulation mesh and looks for a compatible collision profile. Test the waist and shoulders while running and crouching. |
| Weapons and shields | Check grip, sheath position and combat stats. A single blade or handle may import as a model only. |
| Horse gear | Check the fit on your intended mount. |

If cloth data is missing, DrapeForge looks for an authored variant with matching top-level geometry, UVs, materials and LOD counts. The result panel names any substitution. Weights, normals and lower detail meshes can differ. Without a match, the tool skips that item.

**Equipment → Scan mod** checks previous imports and can repair missing entries, coverage flags and supported cloth links. Imports write to Assets, AssetSources and ModuleData and may update SubModule.xml. Look in DemirhaneYedek for backups of changed files.

## Beta feedback

The preview is static. Live cloth motion and sword combat still need in-game testing. [Read the test notes](docs/TESTING.md) or [report a problem](https://github.com/GoldbergLeon-design/DrapeForge/issues/new/choose) with the model name, game version and steps to reproduce it.

## Build locally

Use the .NET 11 SDK on Windows x64 to build from the repository root.

~~~powershell
dotnet publish src/Gear.csproj -c Release -o dist
~~~

Run dist/DrapeForge.exe. The published application includes the desktop runtime.

## Credits and permissions

Created by **GoldbergLeon-design**. DrapeForge includes its own TPAC reader. This is an unofficial utility. No game assets are bundled. Only import assets you have permission to use.

© 2026 GoldbergLeon-design. All rights reserved. [Usage terms](COPYRIGHT.md)


