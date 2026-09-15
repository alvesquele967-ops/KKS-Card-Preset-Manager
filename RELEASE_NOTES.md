# v1.8.0

## 中文

- 识别和导入 KKS 场景卡，支持独立的保留层级/汇总选项。
- 卡片索引扩展到角色卡与场景卡，并加入增量本地缓存。
- 所有搜索均可切换全部字段、名称、文件夹/分类、完整路径和类型专属字段。
- 右键卡片按照 UAR `ModID` 精确列出所需 Zipmod、本地状态与缺失 GUID。
- 新增 Zipmod manifest 索引，可按名称、GUID、作者、版本、路径和启用状态筛选。
- 支持以 `.zipmod ↔ .zi_mod` / `.zip ↔ .zi_` 单独启停 Mod；仓库包可启用所属分类。
- 配置档管理自动纳入 `mods` 与 `Mod仓库` 下的所有顶层文件夹，包括既有 Modpack 目录。
- 角色/场景索引、Zipmod 索引和依赖解析均支持关闭窗口时立即请求中断，不再强制等待任务完成。

## English

- Adds KKS scene-card detection, importing, searching, previews, and cached indexing.
- Resolves card and scene UAR ModID dependencies against local zipmod manifests.
- Adds scoped zipmod search and KKManager-compatible per-archive enable/disable toggles.

# v1.4.0

## 中文

- 新增角色卡搜索窗口，按文件名、分类、相对路径、KK/KKS 格式和修改日期搜索。
- 支持空格分隔的多个关键词组合过滤。
- 搜索前验证 PNG 内部角色卡签名，排除普通贴图。
- 选中结果可直接预览，双击可在资源管理器中定位文件。

## English

- Adds a character-card search window with multi-term filtering.
- Searches names, categories, paths, card formats, and modification dates.
- Validates embedded card signatures, previews cards, and locates selected files in Explorer.

# v1.3.0

## 中文

- 新导入的 Mod 默认进入 `Mod仓库` 停用区，避免下一次启动一次性扫描全部新包。
- 新增 Mod 配置档管理，可按导入分类启用或停用；切换使用同盘目录移动并支持失败回滚。
- 切换前自动保存“上次切换前”，并预检重复 GUID 与无法读取清单的压缩包。
- 角色卡与 Mod 分别提供“保留原文件夹层级 / 汇总平铺”选项，并记住选择。
- 保留目录模式会剥离多余的 `female` / `mods` 包装层。
- KKS / Studio 进程检测改为可继续的安全警告，避免 Windows 幽灵进程误报阻止切换。

## English

- Imports new mods into a disabled warehouse by default.
- Adds category-based mod profiles with reversible directory moves and rollback.
- Saves the previous state and warns about duplicate GUIDs or unreadable selected archives.
- Adds independent preserve-folder / flatten options for cards and mods.

# v1.2.0

## 中文

- 自动识别直属包含 `manifest.xml` 与 `abdata` 的已解包 Sideloader Mod。
- 扫描时将整个已解包 Mod 视作一个项目，避免其中缩略图被误判为独立贴图。
- 导入时流式封装为 `.zipmod`，保证包根部直接包含 `manifest.xml` 与 `abdata`。
- 自动打包沿用临时区、取消清理与事务式提交机制。

## English

- Detects unpacked Sideloader mods containing a direct `manifest.xml` and `abdata` directory.
- Treats each unpacked mod as one scan item so embedded thumbnails are not imported as textures.
- Streams each loose mod into a correctly rooted `.zipmod` during transactional import.

# v1.1.0

首次公开版本。

## 中文

- 图形化选择角色卡来源目录与 Koikatsu Sunshine 游戏根目录。
- 递归识别任意层级中的 KK/KKS 角色卡、`.zipmod` 和独立贴图。
- 角色卡平铺进用户创建的新分类，同名时自动编号且不覆盖。
- Mod 和贴图保留来源相对路径，避免同一套资源被拆散。
- 眼睛、脸部、身体和其他贴图独立归档。
- 可选保存原始 7z/RAR/ZIP 下载包。
- 事务式导入、磁盘空间检查、取消清理与导入记录。
- 检测 BrowserFolders 和 Sideloader 环境并提示。

## English

- Visual source-folder and Koikatsu Sunshine game-root selection.
- Recursive recognition of KK/KKS character cards, `.zipmod` files, and standalone textures at arbitrary directory depths.
- Character cards are flattened into a new user-defined category with collision-safe automatic numbering.
- Mod and texture package paths are preserved to keep related assets together.
- Eye, face, body, and miscellaneous textures are archived separately.
- Optional backup of original 7z/RAR/ZIP downloads.
- Transactional import, free-space checks, cancellation cleanup, and import manifests.
- BrowserFolders and Sideloader environment detection.

> The executable does not include the game, character cards, mods, or third-party plugins.
