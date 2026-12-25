# DrapeForge

**Bring equipment from a TPAC into your Bannerlord mod.**  
By [GoldbergLeon-design](https://github.com/GoldbergLeon-design) · Windows x64 · English / Türkçe

[**Download DrapeForge.exe**](https://github.com/GoldbergLeon-design/DrapeForge/releases/download/v0.9.0-beta/DrapeForge.exe) · [Beta notes](https://github.com/GoldbergLeon-design/DrapeForge/releases/tag/v0.9.0-beta) · [Türkçe rehber](docs/TR.md)

If you have a coat in a TPAC and want to try it in a campaign, open the package, pick the coat and click **Add**. DrapeForge brings over the linked assets and writes the item XML for equipment it recognizes. You can skip the FBX round trip and leave Blender closed.

![DrapeForge with the model list, 3D preview and target module selector](docs/en.png)

## First run

1. Install the [.NET 11 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/download/dotnet/11.0). Download [TpacTool 0.42](https://github.com/szszss/TpacTool/releases) and put TpacTool_0.42.zip beside DrapeForge.exe. You can also select the archive on startup.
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

**Scan mod** checks previous imports and can repair missing entries, coverage flags and supported cloth links. Imports write to Assets, AssetSources and ModuleData and may update SubModule.xml. Look in DemirhaneYedek for backups of changed files.

## Beta feedback

The preview is static. Live cloth motion and sword combat still need in-game testing. [Read the test notes](docs/TESTING.md) or [report a problem](https://github.com/GoldbergLeon-design/DrapeForge/issues/new/choose) with the model name, game version and steps to reproduce it.

## Build locally

Use Windows x64 and the .NET 11 SDK. Extract TpacTool 0.42 with TpacTool.Lib.dll, TpacTool.IO.dll and LZ4.dll in %USERPROFILE%\Downloads\TpacTool_0.42\bin. Run the following command from the repository root.

~~~powershell
dotnet publish src/Gear.csproj -c Release -o dist
~~~

Run dist/DrapeForge.exe. The app checks the supported dependency hashes on startup.

## Credits and permissions

Created by **GoldbergLeon-design**. Package support relies on [TpacTool](https://github.com/szszss/TpacTool). This is an unofficial utility. No game assets or third-party libraries are bundled. Only import assets you have permission to use.

© 2026 GoldbergLeon-design. All rights reserved. [Usage terms](COPYRIGHT.md)
