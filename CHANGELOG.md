# 0.9.5 beta

- Export one or more models as binary FBX files without installing Blender.
- Save the highest detail mesh, UVs, normals, available DDS textures and material details in a separate folder per model.
- FBX export creates static meshes. Direct mod import remains available for skinned equipment.

# 0.9.4 beta

- Look up missing texture IDs in Native packages, nearby folders, installed modules and Steam Workshop libraries.
- Prefer a complete texture over an empty record with the same ID and copy it from the correct package.
- Show the material, slot and texture ID if lookup fails.
# 0.9.3 beta

- Download one Windows x64 executable. DrapeForge now ships with its own TPAC reader and the .NET 11 desktop runtime.
- Tick individual rows, select visible results or clear the list. The counter updates as you go.
- Manage imported gear under Equipment. Remove supported items with a backup and restore them later.
- Fixed the DirectWriteForwarder startup failure in the standalone build.

[Testing and limitations](docs/TESTING.md)
# 0.9.0 beta

First public build. Includes a bilingual TPAC browser, 3D preview, target module selection, automatic campaign item registration, body coverage flags and cloth dependency checks.

See [test notes](docs/TESTING.md) for limitations.


