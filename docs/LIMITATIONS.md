# Declared limitations

The auditor reads text files only and does not guess. What it cannot read is listed here.

## Settings formats that are not read

- **Flow-style `platformSettings`** (for example `platformSettings: [{buildTarget: Standalone, ...}]` on one line) is not parsed. It gives no finding.
- **Binary-serialized assets** (`.unity`, `.prefab`, `.asset`, `.mat` saved as binary) are not audited; they give a `SKIPPED_BINARY` finding with severity `info`.
- **Texture settings outside `platformSettings`** are read only when no block names a `buildTarget`; such a meta file is read line by line, without a platform in the message.
- Only `maxTextureSize`, `textureCompression` and `overridden` are read in a block. `textureCompression: 0` means uncompressed; other compression options (crunch, format) are not read.
- A `.meta` or asset file larger than the size limit is skipped with `SKIPPED_TOO_LARGE` (severity `warning`). While a `.meta` file is skipped, `BROKEN_REFERENCE` is not checked.

## Platform blocks

The `DefaultTexturePlatform` block always applies. Any other block produces findings only when it has `overridden: 1`.

## Package GUIDs

A GUID counts as resolved when a `.meta` file under `Packages` or `Library/PackageCache` declares it. If the project was never opened in Unity, `Library/PackageCache` does not exist and references to official packages are reported as `BROKEN_REFERENCE`. Package `.meta` files are not listed in the report `inputs`. They count against the file limit.

## Report

- Report paths and messages are cut to 300 characters (paths keep their first 300 characters), as the schema requires.
- The limits file knows one key, `max_texture_size`.
