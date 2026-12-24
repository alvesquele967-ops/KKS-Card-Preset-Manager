# KKS Card & Preset Manager

[简体中文](README.md) | **English** | [日本語](README.ja.md)

[Download the Windows x64 build](https://github.com/alvesquele967-ops/KKS-Card-Preset-Manager/releases/latest) · [Test record](docs/TESTS.md) · [Release notes](RELEASE_NOTES.md) · [MIT](LICENSE)

A Windows manager for Koikatsu Sunshine character cards, scene cards, Mods and Studio material presets. You can tune a character in Studio, read its current body and face materials, choose which values to migrate, save them as a personal preset and apply the preset to other characters. The card and Mod tools work independently of Studio.

This version adds preflight checks and safe rollback, a unified History with a recycle bin, configurable automatic cleanup, an environment self-check with diagnostic packs, resource attribution/licensing, and automatic credits lists.

> **UI language:** The application interface is currently in Simplified Chinese. UI labels are quoted in Chinese, with an English gloss where useful (for example **资源与绑定** — Resources & Bindings).
>
> **Screenshots:** The characters, Mods, paths and values shown are demo data, not user assets. The screenshots were captured from the actual 2.0.3 Windows UI.

## Features and where to find them

| Feature | Where | Main capabilities |
|---|---|---|
| Card, scene and Mod import | **卡片与 Mod** (Cards & Mods) → source, game folder, new category → **扫描来源** (Scan source) | Recursively identify character cards, scene cards, zipmods, unpacked Mods and textures; select source groups; preview the import plan; import safely through a staging area and write an import record |
| Card and scene search | **卡片与 Mod** → **搜索卡片** (Search cards) | Cached index; search by name, category, path, format, date and multiple keywords; image preview; locate in Explorer; view required zipmods |
| Zipmod search and individual switching | **卡片与 Mod** → **搜索/开关 Mod** (Search/toggle Mods) | Read manifest name, GUID, author and version; filter by field and state; enable/disable individual packages, enable a disabled category, copy GUID, locate file |
| Mod profiles | **卡片与 Mod** → **管理 Mod 配置档** (Manage Mod profiles) | Enable/disable Mods by category; load and save profiles; detect duplicate GUIDs, broken manifests and running game processes; keep the previous profile |
| Preset library | **预设库** (Preset Library) | Built-in and personal presets; search and category filters; create, copy, delete, import and export; parameter editing and quick common-parameter filters; numeric and texture previews |
| Studio capture and apply | **预设库** → **刷新角色** (Refresh characters), **读取为新预设** (Read as new preset), **预检、备份并应用** (Preflight, back up and apply) | Read the current Studio character's materials; select parameters and targets; verify by readback after applying; hair, lighting and screenshot tools |
| Safe rollback | **回滚本次应用** (Roll back this apply) on the preset panel; **历史与回收站** (History & Recycle Bin) | Automatic backup before applying; one-click restore of the pre-apply scene; any scene backup can be rolled back, with a safety backup of the current scene first |
| History and automatic cleanup | **历史与回收站** | Manage scene backups, pre-save versions and deleted personal presets in one place; restore, locate, permanently delete, clear all; automatically clear all history after a chosen number of days |
| Resource attribution and licensing | **预设库** → **资源与绑定** (Resources & Bindings) | Show author, license, source and install location; open source pages; download resources with public direct links; warn about unknown sources; generate credits lists |
| Self-check and diagnostic pack | **环境自检** (Environment self-check) | Check the game folder, plugins, Studio bridge, KKMCP port, Az Shader, built-in assets, history and logs; export a diagnostic pack |
| Data and migration | **数据目录** (Data folder), **迁入旧设置** (Import old settings) | Open the local data folder; import old settings; move Data between machines; migrate old history on first launch |

The top bar also has direct buttons for **历史与回收站** and **环境自检**. **迁入旧设置** reads a legacy `settings.ini`.

## Built-in preset "柔光瓷肌" (Porcelain Glow)

> **Urgent! Do not use the old built-in preset from 2.0.1.** It was an abandoned draft of the author with an extreme look. Since 2.0.2 the built-in preset has been replaced with the new 58-row configuration. Upgrade if you are still on 2.0.1.

**Preset author: Ch1Ku**

This is the only public built-in preset in this version. It adjusts a warm blush, a wet micro-gloss and fine skin texture on the body and face (second-layer normal strength: 0.16 on the body, 0.08 on the face), and keeps the Native body and face specular and normal settings, for 58 parameters in total. It targets Az/StandardSkin. The built-in values are read-only; copy the preset to edit it, or delete it directly. A deleted built-in preset cannot be restored inside the program; obtain it from the [repository source](https://github.com/alvesquele967-ops/KKS-Card-Preset-Manager/blob/main/engine/builtin.json) and import it again. Authors of textures, shaders and plugins are listed under "Preparing assets for the built-in preset" below.

![Porcelain Glow in the preset library, author Ch1Ku, showing 58 parameters and a numeric preview](docs/ui-library.png)

## 1. First installation

1. Use Windows 10/11 x64 and .NET Framework 4.8. Download the package whose name ends in `win-x64.zip` from Releases. GitHub's Source code archive and CI artifacts do not contain the complete Studio plugin.
2. Extract the whole package into a normal folder where you have write permission. Keep `PresetEngine` and its `_internal` folder. The release bundles the engine runtime, so a separate Python installation is not required. Do not run the program directly from the archive.
3. Start `KKS Card & Preset Manager.exe`. On **卡片与 Mod**, select the game root that contains `CharaStudio.exe`. The selection is saved when you exit. If you only need card and Mod management, you can skip to section 3.
4. Close Studio and check the dependencies in the table below. If an all-in-one game package already contains a plugin, check its version and location first; do not install a duplicate. Copy the whole **StudioPlugin/KKSCardManager** folder from the distribution into the game's **BepInEx/plugins/** folder.
5. Start CharaStudio, wait for a scene, and add a character. Switch to the manager's **预设库** and click **刷新角色** (Refresh characters). The character list is obtained through the local interface. Seeing a character only proves that KKMCP is online; reading a snapshot also requires this project's bridge plugin.
6. For the first test, use a test card and an empty scene. Save important scenes first. Characters, scenes, Mods and presets belong to your own installation and are not included with the program.

The program does not automatically download, install or replace game plugins or Mods. Apart from its own `Data` folder, imports and Mod switching write only to the selected game root. The environment self-check is read-only. Obtain missing dependencies from their authors' release pages under the applicable terms, then install them at the locations shown on the resource page or in the game folder.

### Studio plugin checklist

|Source and author|Location in the game folder and how to check it|
|---|---|
|[BepInEx 5](https://github.com/BepInEx/BepInEx/releases) · BepInEx team|Use the x64 Unity Mono build compatible with KKS and install it in the game root according to its instructions. Confirm that `BepInEx/core/BepInEx.dll` exists.|
|[IllusionModdingAPI](https://github.com/IllusionMods/IllusionModdingAPI/releases) · IllusionMods|KKS build at `BepInEx/plugins/KKSAPI.dll`.|
|[BepisPlugins](https://github.com/IllusionMods/BepisPlugins/releases) · IllusionMods|`BepInEx/plugins/KKS_BepisPlugins/KKS_ExtensibleSaveFormat.dll`. Sideloader is also needed to use zipmods.|
|[Material Editor](https://github.com/IllusionMods/KK_Plugins/releases) · DeathWeasel / IllusionMods|`BepInEx/plugins/KKS_Plugins/KKS_MaterialEditor.dll`. Install the full KKS build and its dependencies.|
|[KKS_KKMCP](https://blog.maguro-alternative.com/files/KKS_KKMCP/) · maguro alternative|`BepInEx/plugins/KKS_KKMCP.dll`. The tested file has SHA-256 `c5075058fa9ad6d6357a8024cb7fc83433c5eb6f4beb70ee860320953a09e1c1`.|
|[Json.NET version required by KKMCP](https://blog.maguro-alternative.com/files/KK_KKMCP/Newtonsoft.Json/) · James Newton-King|`BepInEx/plugins/Newtonsoft.Json.dll`. Use the version requested by the KKMCP author. If your game package already has a working dependency, do not overwrite it casually.|
|This project's StudioPlugin|`BepInEx/plugins/KKSCardManager/KKS_CardManager.dll`. Keep the folder name. The plugin creates `Requests` on first start. Hair, lighting, snapshot and material records all come from this plugin.|
|[Illusion SkinEffects](https://github.com/ManlyMarco/Illusion_SkinEffects) · ManlyMarco|Optional. Extract the KKS build into `BepInEx/plugins/`. A snapshot that uses effect levels requires `KKS_SkinEffects.dll`.|

KKMCP is configured in `BepInEx/config/KKMCP.cfg`. Keep the Server section's BindAddress at `127.0.0.1`, Port at `8765`, and Enable at `true`. This program only connects to `http://127.0.0.1:8765/mcp` and needs no cloud account. Run only one Studio at a time. Do not expose the port to the internet.

## 2. Preparing assets for the built-in preset

**The public build contains only one preset, "柔光瓷肌".** Textures, character cards, scenes, zipmods and third-party game plugins must be obtained separately. Respect the authors' authorization, attribution and access conditions. Do not redistribute original packages, extracted images, derived images or scenes containing them.

### Recommended setup

1. Obtain the **KKS** build of Az Shader Standard from [Acezen's release page](https://www.patreon.com/AcezenMod/posts/mod-az-shader-v5-102947265) and place it at `mods/[Acezen][KKS] Az.Shader.Standard v5.6.0.zipmod` in the game folder. The check searches subfolders and verifies manifest GUID `Az.Shader.Standard` and version 5.x. Version 5.6.0 was tested. Keep the original file name. Restart Studio, then look for `Az/StandardSkin` in Material Editor. [Shader property reference](https://github.com/acezen3d/AzShadersDocument/tree/main/az_standard)
2. Obtain the original package from the [AX_MMD Demo Az Standard shader pack post](https://axmmd.fanbox.cc/posts/12084381) under the author's conditions. Keep the ZIP or its `_presets/Az demo preset.bin`. The face main-normal asset is credited to 未满赤澄, the second face-normal layer to UTerli, and the body/face occlusion textures to Acezen. Credit the remaining assets according to the AX_MMD package.
3. On [ManlyMarco's Illusion_SkinEffects repository](https://github.com/ManlyMarco/Illusion_SkinEffects), choose Code → Download ZIP, or use `BlushBody_03.png` and `BlushFace_03.png` from `Core_SkinEffects/Resources/`. They are credited to the project here; the original artists of the two images have not been confirmed. You can also select these two public source images in the resource page and click **下载所选** (Download selected); the program verifies their SHA-256.
4. Use **资源与绑定 → 选择原包** (Resources & Bindings → Select original package) to select the AX and SkinEffects files, one at a time or together. The program recognizes only PNG data from a matching version, verifies digests, and places the files in **program folder/Data/Assets/**. It does not execute programs from the package, install other files, or replace existing assets. If a newer original package changes a digest, check the author's notes and version; do not rename different images to force a match.
5. Click **生成衍生图** (Generate derived assets), wait for local computation, and click **重新检测** (Re-check). Apply only after all assets are ready. Users of an older manager can also copy the files in the table below from their old `assets` folder into `Data/Assets` with the same layout. Existing files take precedence.

**资源与绑定** also shows each resource's author, license and source. Hover over Source to see the source page and any direct download address; entries with an unknown source or license are highlighted. AX, Az and plugins are still obtained from their release pages under their authors' terms; the program does not bypass login, authorization or version checks.

### Resource and path reference

All file names in the table are relative to `Data/Assets/`. In the resource list, `Assets/` refers to that folder, `Game/` to the selected game root, and `Local/` to an external file mapped on this computer.

|Item|Exact file name|
|---|---|
|AX package built-in body slots|`body_normalmap_preset.png`, `body_normalmapdetail_preset.png`, `body_detailmask_preset.png`, `body_occlusionmap_preset.png`, `body_drawnmap_preset.png`|
|AX package built-in face slots|`face_normalmap_preset.png`, `face_normalmapdetail_preset.png`, `face_normalmapdetail2_ax.png`, `face_detailmask_preset.png`, `face_occlusionmap_preset.png`|
|Two SkinEffects source images|`body_blush_03_skineffects.png`, `face_blush_03_skineffects.png`|
|Locally generated wet micro-gloss and fine texture|`body_microgloss_ax.png`, `face_microgloss_ax.png`, `body_microgloss_wet.png`, `face_microgloss_wet.png`, `skin_grain_ag.png`|
|Local textures kept for old preset compatibility|`body_tint_neck.png`, `body_smoothness_neck.png`, `face_tint.png`, `face_smoothness_neck.png` under `reflective_doll_wet_sheen_20261213/` (the current built-in preset does not use them; they are kept for compatibility)|

The generation process keeps existing subfolder names and files; the program reads existing files first and does not overwrite user assets. The current built-in preset has 58 parameters and uses the micro-gloss, blush, normal and mask files listed above. The old neck textures are kept only for compatibility.

## 3. Cards and Mods

![Import results, destination paths and the import log](docs/ui-import.png)

This page collects and switches cards, scenes, Mods and standalone textures; Studio does not have to be running. The top of the page is the import wizard. The **搜索卡片** (Search cards), **搜索/开关 Mod** (Search/toggle Mods) and **管理 Mod 配置档** (Manage Mod profiles) buttons at the bottom open three separate tool windows.

### Import: scan, preview, then write

1. On **卡片与 Mod**, choose a source folder, the game root and a new category name, then click **扫描来源** (Scan source). The program scans recursively and groups files by their top-level source folder. Unchecking a group excludes it. Inaccessible folders are reported in the log, and linked directories are skipped to avoid loops.
2. Recognition is based on PNG card signatures, zipmod `manifest.xml` files and directory structure. Character-card signatures support KK, KKS and other formats; scene cards are recognized separately. `.zipmod`, `.zi_mod` and `.zip` files with a zipmod manifest are treated as Mods. A directory that directly contains `manifest.xml` and `abdata` is automatically packed as one Mod. Ordinary PNGs whose names contain eye, face or body keywords are treated as standalone textures. 7z, RAR and ordinary ZIP archives without a zipmod manifest are copied as archive backups only when **同时归档 7z/rar/zip** (Also archive 7z/rar/zip) is checked; they are not extracted.
3. Cards, scenes and Mods have separate options for preserving the source folder hierarchy. **新 Mod 默认停用（推荐）** (New Mods disabled by default, recommended) places new Mods in `Mod仓库` so you can review them in a profile before enabling them. If BrowserFolders is not detected, the program warns that category subfolders may not appear directly in the game's browser.
4. After the scan, the summary shows character cards, scene cards, Mods/auto-packed Mods, standalone textures, archive backups and importable size. Below it are each source group's counts and state; **查看导入明细** (View import plan) opens the detailed preview. If the target category already exists, a unique name is generated automatically and shown in the plan and import messages.
5. After **开始安全导入** (Start safe import), all files are first written to a `.KksCardManager-Staging-*` folder under the game root. Name collisions for cards and Mods get automatically increasing numbers; unpacked Mods are packed inside the staging area. The files are then moved into their final folders and an import record is written to `UserData/CardImportAssets/<category>/导入记录.txt`. Cancelling or failing cleans the staging area and leaves the final categories unchanged. After success, the program asks whether to open the character-card category folder.
6. The default destinations are `UserData/chara/female/<category>`, `UserData/Studio/scene/<category>`, `mods/<category>` (or `Mod仓库/<category>` when disabled) and `UserData/CardImportAssets/<category>`. Importing never overwrites an existing file with the same name. The preserve-folder options for character cards, scene cards and Mods control their own destination paths.
7. New Mods that were placed in `Mod仓库` can be enabled later by category with **管理 Mod 配置档**, or individually with **搜索/开关 Mod**. Close the game before switching Mods.

### Card and scene search

![Searching character and scene cards by type; the right side shows the image preview and relative path](docs/ui-card-search.png)

- **搜索卡片** builds a cached index for character cards in `UserData/chara/female` and scene cards in `UserData/Studio/scene`, verifying each file by its internal PNG signature. The cache is stored in `Data/cache`. **重新索引** (Re-index) forces a rebuild.
- Search by file name, category, relative path, format (KK/KKS/EC, etc.), asset type and modification date. Multiple space-separated keywords must all match. Filter scopes include **完全查找（全部字段）** (All fields), **仅名称** (Name only), **仅文件夹/分类** (Folder/category only), **仅完整路径** (Full path only) and **仅格式/日期** (Format/date only). The type filter switches between character cards, scene cards and all types.
- Selecting an entry shows its image, relative path and a locate button on the right. Double-click an entry to locate it in Explorer, or right-click **查看所需 Zipmod** (View required zipmods) to read the Sideloader dependencies recorded in the card and compare them against the local Mod index.
- The dependency window lists matching local zipmods with enable state, GUID, category, version and file, and can toggle individual packages. Old cards, hard Mods or dependencies not written to UAR data may not be detectable; the window lists GUIDs that were recorded but not found locally. This tool only inspects dependencies and does not modify card files.

### Zipmod search and individual switching

![Searching zipmods by GUID, author and version, with enabled, category-disabled, individually disabled and broken-manifest states](docs/ui-mod-search.png)

- This window reads `manifest.xml` from zipmods under `mods` and `Mod仓库`, showing name, state, category, GUID, author, version and file path. A broken manifest is shown as **清单损坏** (Broken manifest) and the package cannot be loaded as enabled.
- Filter scopes include all fields, name only, folder/category only, full path only, and GUID/author/version only. State filters cover enabled, disabled and broken manifests.
- Double-click a package or right-click **启用/停用所选 Mod** (Enable/disable selected Mod) to toggle it. Individual switching works by changing the file extension (for example `.zipmod`/`.zi_mod`). Enabling a warehouse package whose category is disabled first shows a warning and also enables the other Mods in that category.
- Right-click to **复制 GUID** (Copy GUID) or locate the file in Explorer. If a running KKS or Studio process is detected, the program warns and asks for confirmation. All changes take effect only after restarting the game or Studio. The dialog also mentions ghost processes that Windows may leave behind.

### Mod profiles

![Managing Mod profiles: enable or disable categories and load or save profiles](docs/ui-mod-manager.png)

- **管理 Mod 配置档** treats directories under `mods` and `Mod仓库` as managed categories. Checked means enabled (in `mods`); unchecked means disabled (in `Mod仓库`). Each row shows the category's package count and size.
- Profiles are stored as `Mod仓库/.profiles/*.txt` in the game folder. You can save the current selection, or load an existing profile and then apply it. Loading a profile only changes the checkboxes; files move when you click **应用并切换** (Apply and switch).
- Before applying, the program checks for running KKS/Studio processes, duplicate GUIDs among the selected packages, and archives whose manifests cannot be read. Conflicts display examples and ask for confirmation. If a directory move fails after confirmation, the program tries to roll back the categories already moved.
- The program automatically saves a **上次切换前** (Before last switch) profile before applying, so you can restore the previous state. After a successful switch it asks you to restart KKS/Studio. If the same category exists in both `mods` and `Mod仓库`, the operation is refused and you must merge the folders manually.
- Only category locations are changed; no files are deleted. If you move categories manually in Explorer, refresh the window to rediscover them.

### Card dependencies and missing zipmods

- Right-click a card search result and choose **查看所需 Zipmod**. The program resolves the card's Sideloader dependencies using the indexes for `mods` and `Mod仓库`.
- The result lists each dependency's enable state and file location. GUIDs that are not found are shown separately. You can toggle matching packages in the window or continue in Mod search.
- Dependencies not written to UAR (`ExtensibleSaveFormat`) data on old cards, hard Mods and resources attached by other means cannot be determined from the card alone; rely on the author's notes and Studio errors in those cases.

## 4. Creating and applying custom presets

### Preset library and parameter editor

- The left pane shows built-in and personal presets, a search box, a category filter and counts. Search matches names, descriptions, parameters or notes; the count shows the filtered and total numbers.
- Below the list are **新建** (New), **复制** (Copy), **删除** (Delete), **导入** (Import), **导出** (Export) and **刷新** (Refresh). Built-in presets are read-only; copy one before editing. They can also be deleted, and a deleted built-in preset cannot be restored inside the program. Deleting a personal preset adds it to History.
- **新建** creates an Az base preset. **导入** accepts a single preset, a legacy schema 1 library, or JSON exported by this version. Importing creates a new personal preset; importing duplicates creates copies. Generated `credits` data in imported JSON is stripped and regenerated on the next export. Import old settings via **迁入旧设置** in the top bar.
- The middle workspace has **参数编辑** (Edit parameters) and **资源与绑定** (Resources & Bindings), plus a **常用参数** (Common parameters) shortcut filter. **常用参数** filters rows to commonly used fields such as glossiness, detail normal, specular, skin gloss, wetness, ambient, base color and shadow. Clicking it again clears the shortcut filter.
- The parameter table columns are Use / Area / Type / Parameter name / Value / Note. Double-click a cell or press F2 to edit. **添加参数** (Add parameter) creates a row, **移除行** (Remove row) removes only the current row, and **选择文件** (Select file) picks a file for texture rows. Parameter names should be unique within the same area and type. Use a decimal point for numbers and English commas for arrays.
- On the right, **参数预览** (Parameter preview) draws comparison bars for numeric values; selecting a texture row shows an image. A personal preset can use **选择预览** (Select preview) to choose a PNG. Saving a preset records the previous version in History. Save before closing the window or exiting.

|Area|Type|Example|
|---|---|---|
|`Az/body`, `Az/face` or `Native/body`, `Native/face`|`floats`, `colors`, `textures`, `transforms`|`Glossiness` = `0.42`; color `[0.1,0.07,0.07,1]`; UV `{"scale":[24,24],"offset":[0,0]}`. Use **选择文件** for texture rows.|
|Original snapshot areas such as `body` and `face`|`floats`, `colors`, `vectors`, `textures`, `scale`, `offset`, `queue`|Use the shader's own property names. UV's two values go on separate rows, for example `12,13`. Vectors can be written live, but Material Editor does not guarantee scene persistence.|
|`Studio`|`skin`|`skinGloss` and `wetRate` range from 0 to 1.|
|`SkinEffects`|`level`|Use the effect name read from Studio and the integer level supported by the plugin; this program accepts 0 to 3.|
|Any area|`memo`|Stores a note only. Unknown types can be unchecked before saving and never become automatic plugin commands.|

- **转换为 Az** (Convert to Az) is on by default and offers automatic compatibility, full AX, or keep-original-image modes. When unchecked, the native apply path is used. Automatic mode tries to keep existing normals where appropriate; parts already using Az still go through the Az path. See "Self-check and troubleshooting" for compatibility limits with custom heads, separate necks and skin textures.
- **增强发丝** (Enhance hair) can enable extra hair processing on a copied preset. **还原发丝** (Restore hair) depends on original values recorded in the current Studio session. Before loading, restoring or applying, the program creates a scene backup. **回滚本次应用** is only available after a successful apply in the same session. **角色灯光** (Character lighting) changes the scene's main light and creates or reuses a fill light; enable it as needed.

### Reading from Studio

1. First settle the outfit and styling in Studio, then use Material Editor to adjust the body/face shaders, colors, textures and UVs. Wait until material updates finish; do not read while loading is still in progress.
2. Click **刷新角色** (Refresh characters), check exactly one source by its number, then click **读取为新预设** (Read as new preset). The program enumerates the current shader's properties and records skin gloss, wetness, available SkinEffects levels, shader and material names, keywords and render queue.
3. Name and categorize the preset. The left pane searches by name, note and parameters; the middle filter searches by row. **常用参数** switches the shortcut filter. Checkboxes in the table decide which rows are written. Sensitive slots on the target card, such as base textures and makeup, are kept by default, while the read values are still stored. Keep empty texture rows, read errors and info rows unchecked.
4. The right side shows a numeric preview of key parameters by default; select a texture row to view its image. You can assign a PNG as a personal preset preview. If KKReshade.addon with `KKReshade_Screenshot_SHM` is installed, **ReShade 截图** (ReShade screenshot) saves the current frame to `Data/Shots` without capturing the desktop. Otherwise choose an existing PNG.
5. Click **保存预设** (Save preset). In Studio, load another character, refresh and check the target; multiple targets can be selected. Check **资源与绑定** first, then apply as described in the next section.
6. A snapshot requires the material name and shader to match. To apply an Az snapshot, first convert the target with a compatible Az base configuration and refresh again. Different skin color, original textures, lighting or models can still change the result. When satisfied, save the Studio scene yourself. Backups do not change Studio's original save target.

### Resources and bindings

![Resources & Bindings: author, license, source and install location; selecting a SkinEffects source image makes it downloadable](docs/ui-resources.png)

- **资源与绑定** lists the resources required by the current preset: state, resource, author, license, source and install location. State distinguishes ready, missing and abnormal files; rows with an unknown source or license are highlighted.
- After selecting a dependency:
  - **重新检测** (Re-check) checks its location, GUID, version and readability against the current game folder and `Data/Assets`.
  - **修复路径** (Repair path) rebinds a moved or relocated resource to its current path and writes it back to the preset.
  - **来源页** (Source page) opens the author's page. **下载所选** (Download selected) is available only for resources with a public direct address (currently the two SkinEffects Blush images) and verifies SHA-256 before writing.
  - **选择原包** (Select original package) copies supported PNGs from a local original package into `Data/Assets`; **生成衍生图** (Generate derived assets) computes local derived textures; **资源指南** (Resource guide) opens the documentation.
- A preset can bind character cards, zipmods and other dependencies. Binding reads the zipmod manifest, records GUID and version, and checks enable location; disabled, missing, malformed or version-changed packages are reported by the preflight. Absolute paths in the preset are stored on this computer in `Data/paths.json`; rebind after moving to another computer.
- With a character-card row selected, **载入角色卡** (Load character card) backs up the current scene first, asks for the gender, and then loads the card. Applying a preset writes only the Studio objects that have been explicitly checked and never rewrites the card file.
- Source, license and state in the resource table are included in exported JSON and the credits list. See the next sections.

### Preflight checks and safe rollback

Clicking **预检、备份并应用** (Preflight, back up and apply) first runs a read-only preflight and shows a summary: preset mode and enabled row count, target characters, dependency readiness, Studio connection, target material information (Az mode) or writable count (Live mode), and the number of resources with unknown source/license. If any blocking issue exists, the program does not enter the apply step.

After the preflight passes, a second confirmation is required. The current scene is backed up to History before anything is written. After a successful apply, **回滚本次应用** (Roll back this apply) becomes available: it first creates another safety backup of the current scene, then loads the pre-apply scene. Any scene backup can also be selected and rolled back from **历史与回收站**. Rollback changes the current scene; save ongoing work first.

After writing, the program reads back the applied items. Numeric differences are compared with a 0.00001 threshold and textures by output PNG digest. The check feedback and results are written to `Data/LastApply.txt`; the runtime log is `Data/LastRun.log`. If an apply is interrupted, stop switching scenes or changing outfits and roll back the applicable scene from History. In a multi-target batch, writes that already happened are not automatically rolled back.

### Attribution, licensing, downloads and credits

- The resource table includes author, license, source and install location. Known sources include project dependencies, AX_MMD package assets, SkinEffects, Az Shader Standard and locally generated assets. Unregistered entries are clearly marked "unregistered/unknown".
- Public source images with a direct download (currently the two SkinEffects Blush images) can be downloaded by selecting a row and clicking **下载所选**, or by double-clicking the Source cell. The program verifies SHA-256 and refuses to overwrite an existing file with different content.
- Other resources can be reached through **来源页** and obtained from the author under their terms. Resources with an unknown source or license cannot produce a reliable automatic download link; the UI and exported list mark them. The environment self-check does not download or install plugins or accept license terms on your behalf.
- Exporting a preset writes a sibling `*.credits.md` and embeds a `credits` list in the exported JSON. The list records each resource's author, license, source, state, missing items and links. Share both files together. Importing strips the generated `credits` field and regenerates it on the next export.

### History and recycle bin

All scene backups (before apply, load card, hair restore and rollback) and preset history (pre-save versions and deleted personal presets) are stored in `Data/History` and listed under **历史与回收站** in the top bar. Each entry shows time, type, operation, content, linked preset and size. Scene backups can be rolled back; preset entries can be restored as a new library copy or an original-location file, or permanently deleted individually or all at once. On first run of a new version, files previously at the root of `Data/History` and scene backups in `Data/Backups` are migrated into the unified history. Back up Data before upgrading.

![History & Recycle Bin: scene backups, pre-save versions, deleted presets and automatic cleanup settings](docs/ui-history.png)

- Deleting a built-in preset still does not enter History and is irreversible. Deleting a personal preset enters history; restoring it puts it back at the original location when free, otherwise as a copy.
- Enabling **自动清空全部历史** (Automatically clear all history) and choosing a number of days starts the timer when settings are saved. Once the interval has elapsed, the program checks periodically while running and clears on startup or any engine/history operation, deleting all history (scene backups, pre-save versions and deleted presets). The settings area shows the last and next cleanup times. This cleanup cannot be undone.
- Settings are stored in `Data/history.json`. When disabled, history is kept until you delete or clear it manually.
- **定位文件** (Locate file) selects the file in Explorer; **永久删除** (Permanently delete) removes the selected entry; **清空全部** (Clear all) removes every history file and record after another confirmation.

### Deleting and restoring the built-in preset

- With a built-in preset selected, **删除** is available; parameters, name and **保存预设** remain read-only. The confirmation clearly states that the preset will be gone and cannot be undone.
- Built-in preset deletion does not keep a copy in `Data/History`. Deleting a personal preset does, and it can be restored from History.
- To recover a built-in preset, open [engine/builtin.json in the repository](https://github.com/alvesquele967-ops/KKS-Card-Preset-Manager/blob/main/engine/builtin.json), download the file and use **导入** in the preset library. It is then imported as an editable personal preset authored by Ch1Ku; it does not become a read-only built-in preset again.

### Binding, moving and versioning

- In a personal preset, use **绑定角色卡** (Bind character card), **ZIPMOD** and **其他依赖** (Other dependency) to choose files. With a character-card row selected in **资源与绑定**, click **载入角色卡** and choose the gender. The current scene is backed up first. Applying a preset only writes checked Studio objects and never edits the card file.
- When you choose an installed zipmod, the program reads its root `manifest.xml` GUID and version and checks the enabled location. Disabled, missing, malformed, version-changed and card-content-changed cases are reported. If a file moves, select its row on the resource page and use **修复路径** to choose the new file and save. Install shared base dependencies in their required locations.
- **导出** writes the preset JSON and a sibling `*.credits.md`; it also embeds credits in the JSON. Names, notes and dependency file names are exported as well; review before sharing. When moving between machines, keep the JSON, credits file and any `Data/Assets` you are allowed to copy at the same relative level, select the target game folder, install missing dependencies, then import the JSON.
- Legacy single presets and version 1 full-library JSON files can be imported directly and become new schema 2 personal entries. Folder structure after `assets` is preserved from old paths; paths without matching resources need repair. Importing a duplicate creates another copy. Import old importer settings with **迁入旧设置** and an old `settings.ini`.

## 5. Self-check and troubleshooting

![Environment self-check: plugins, port, Az Shader, built-in assets, history and logs, with re-check, export diagnostic pack, copy summary and open data folder buttons](docs/ui-diagnostics.png)

- **Start with the self-check.** The **环境自检** button in the top bar checks the game root, CharaStudio.exe, UserData/BepInEx/mods, KKSAPI, ExtensibleSaveFormat, KKMCP, Newtonsoft.Json, Material Editor, the Studio bridge, SkinEffects, Az Shader Standard, the KKMCP configuration and local port, built-in preset assets, history settings and recent logs. It can export a diagnostic pack, which may contain local paths and user names; review it before sharing.
- The window is read-only and does not install, download or modify files. Results are grouped as error/warning/pass/info with advice; **重新检查** reconnects the local port and rereads resources. Obtain missing third-party components from their authors' release pages under the applicable terms.
- **Cannot connect.** Make sure Studio has finished loading, then check the game's `BepInEx/LogOutput.log` for the startup lines of KKMCP and this project's plugin. A directory's existence only proves that files were installed, not that a version, port or process is usable. The self-check's KKMCP service check tries to connect to the configured local port.
- **Missing textures or material mismatch.** Check the resource page and the author package version. Custom heads, separate necks, same-named materials or special UVs may support only some parameters. Check `Data/KKS_Az_运行日志.txt`, `LastRun.log` and the apply result first. Unsupported shaders, empty slots and plugin extensions cannot always be restored.
- **The scene looks different.** A snapshot covers only the enumerable properties of the body and face renderers and the controllers supported by this project. Shader keywords are stored as information. What is captured is the current GPU frame as a PNG, not animation, original compression, cubemaps, all shader-keyword behavior or the private state of arbitrary plugins. High-precision textures, animated textures and textures over 16777216 pixels need separate checks. Materials may be rebuilt after changing outfits. Marked snapshot normals rely on this project's bridge plugin when reloading.
- **Apply was interrupted.** Stop switching scenes and roll back the pre-apply scene from **历史与回收站**, or load the matching scene PNG in `Data/History` from Studio. In a multi-target batch, writes already applied are not rolled back automatically. Do not switch scenes or change outfits while reading or applying.
- **Low disk space.** Scene backups, preset versions, previews and textures are kept locally; history is cleared according to your automatic cleanup settings. The game plugin's `KKSCardManager/Requests/Assets` is a transfer cache and can be cleaned after closing Studio and this manager. Do not delete valid Captured, Custom or other assets in your personal library; copy long-term scene backups elsewhere.
- **Small windows.** Use scrollbars when the tables do not fit and drag column borders. The program scales with the system DPI. Restart after changing system scaling.

## 6. Data, upgrades and portability

Most data is under the program folder's `Data` directory:

|Path|Contents|
|---|---|
|`Data/settings.ini`|Game folder, source folder, category and import options|
|`Data/Presets`|Personal preset JSON files; built-in presets still come from `engine/builtin.json`|
|`Data/DeletedBuiltins`|Markers for deleted built-in presets; they do not use History|
|`Data/Assets`|Installed built-in and locally generated assets|
|`Data/History`|Unified history: scene backups, pre-save versions, deleted presets and records|
|`Data/Local`, `Data/paths.json`|External file mapping and local path mapping|
|`Data/history.json`|Automatic-cleanup switch, interval and last cleanup time|
|`Data/Shots`|Preset previews and ReShade screenshots|
|`Data/cache`|Card and scene search index cache|
|`Data/Diagnostics`|Exported diagnostic packs|
|`Data/Temp`, `Data/LastRun.log`, `Data/LastApply.txt`|Engine temporary files, runtime log and apply result|

- Public release packages do not include `Data`, character cards, scenes, Mods or third-party original packages.
- To upgrade, close the program, back up `Data` (or at least `Data/Presets`, `Data/Assets` and `Data/History`), extract the new version to a new folder and copy the old `Data` into the new program folder. Do not mix old and new `PresetEngine` folders, and do not put user data inside `PresetEngine`.
- On first launch, history files from the old `Data/History` root and scene backups from `Data/Backups` are migrated into the unified history. Keep a copy of the old Data before migrating.
- The top bar's **数据目录** opens the current data folder. **迁入旧设置** reads an old `settings.ini` and restores the game folder, source folder, category and import options; it does not copy presets or Mods.
- To move to another computer, keep JSON files, credits lists and any `Data/Assets` you may copy at the same relative level, select the game folder on the new machine and rebind external paths in `Data/paths.json`. Old personal presets can be converted with **导入**.

## 7. Building from source

Use Windows x64, .NET Framework 4.8, PowerShell 7 and Python 3.10 x64. Create an isolated Python environment and use its python for the commands below. Building the bridge DLL requires a legitimate local game and the plugins above as compile references; do not commit those references or the game folder.

```powershell
python -m pip install -r requirements.txt
./build.ps1
./build-engine.ps1
./bridge/build.ps1 -GameRoot $env:KKS_GAME
./tests/run-tests.ps1
python tests/test_presets.py
python package.py
```

Set `KKS_GAME` to your local game root. The bridge build script uses the standard plugin subfolders from the table above by default. Desktop output is in `dist/Manager`. The packager adds the desktop app, engine, self-built bridge DLL, documentation and runtime licenses according to its manifest, audits tracked files, and verifies the ZIP. CI has no game assemblies and verifies only the desktop app, engine and offline tests. Run the [real Studio regression procedure](docs/TESTS.md) before a release.

The project source is under the MIT license. The game, referenced assets and runtimes are governed by their respective rights holders' terms.
