# KKS Card & Preset Manager

[下载 Windows x64 发布包](https://github.com/alvesquele967-ops/KKS-Card-Preset-Manager/releases/latest) · [实测记录](docs/TESTS.md) · [版本说明](RELEASE_NOTES.md) · [MIT](LICENSE)

在 Windows 上管理《恋活 Sunshine》的角色卡、场景卡、Mod 和 Studio 材质预设。支持在 Studio 中调好角色后读取当前身体、面部材质，选择需要迁移的参数，保存为个人预设并套用到其他角色。卡片与 Mod 工具可以独立使用。

本版提供应用前检查与安全回滚、统一历史与回收站、可配置自动清理、环境自检与诊断包，以及资源署名/许可和自动 credits 清单。

## 内置预设「柔光瓷肌」

> **紧急！！！2.0.1 版本的旧内置预设是作者的废案，效果很猎奇，请勿使用。** 2.0.2 起已更换为新的 58 项配置；仍在使用 2.0.1 的请升级。

**预设作者：Ch1Ku（本人）**

这是本版本唯一公开的内置预设。它为身体和面部调整了暖色红晕、湿润微光泽与细皮纹（第二层法线强度：身体 0.16、脸部 0.08），并保留 Native 身体和脸部的高光与法线设置，共 58 项参数。适配 Az/StandardSkin。内置预设参数只读，可复制后编辑，也可直接删除；删除后无法在程序内直接找回，需从[仓库源代码](https://github.com/alvesquele967-ops/KKS-Card-Preset-Manager/blob/main/engine/builtin.json)取得后重新导入。贴图、着色器与插件的作者见下方[资源清单](#二为内置预设准备资源)。

![柔光瓷肌预设库，预设作者 Ch1Ku，展示 58 项参数与数值预览](docs/ui-library.png)

## 一、首次安装

1. 使用 Windows 10/11 x64、.NET Framework 4.8。到 Releases 下载文件名以 `win-x64.zip` 结尾的程序包。GitHub 的 Source code 和 Actions 中的 CI 文件不含完整的 Studio 插件。
2. 完整解压到有写权限的普通目录。保留 `PresetEngine` 及其 `_internal` 子目录。发布版已经附带引擎运行环境，无需单独安装 Python。勿在压缩软件中直接运行。
3. 双击 `KKS Card & Preset Manager.exe`。在「卡片与 Mod」选择包含 `CharaStudio.exe` 的游戏根目录。退出时会保存。仅需卡片与 Mod 管理可直接跳到第三节。
4. 关闭 Studio，按下表确认依赖。若整合包已有相同插件，先核对版本和位置，勿重复安装。把发行包的 **StudioPlugin/KKSCardManager** 整个文件夹复制到游戏的 **BepInEx/plugins/** 下。
5. 启动 CharaStudio，等待进入场景，添加一名角色。切到管理器的「预设库」并点击「刷新角色」。角色列表通过本机接口获取。能看到角色只说明 KKMCP 在线，读取快照还需要本项目的桥接插件。
6. 初次使用建议选择一张测试卡和空场景。先保存重要场景。角色、场景、Mod 及预设来自用户自己的安装，不随程序提供。

### Studio 插件清单

|来源与作者|游戏目录内的位置及检查方法|
|---|---|
|[BepInEx 5](https://github.com/BepInEx/BepInEx/releases) · BepInEx 团队|使用与 KKS 兼容的 x64 Unity Mono 版，按项目说明安装至游戏根目录。确认有 `BepInEx/core/BepInEx.dll`。|
|[IllusionModdingAPI](https://github.com/IllusionMods/IllusionModdingAPI/releases) · IllusionMods|KKS 版 `BepInEx/plugins/KKSAPI.dll`。|
|[BepisPlugins](https://github.com/IllusionMods/BepisPlugins/releases) · IllusionMods|`BepInEx/plugins/KKS_BepisPlugins/KKS_ExtensibleSaveFormat.dll`。使用 Zipmod 时也需 Sideloader。|
|[Material Editor](https://github.com/IllusionMods/KK_Plugins/releases) · DeathWeasel / IllusionMods|`BepInEx/plugins/KKS_Plugins/KKS_MaterialEditor.dll`，请安装完整 KKS 版及其依赖。|
|[KKS_KKMCP](https://blog.maguro-alternative.com/files/KKS_KKMCP/) · maguro alternative|`BepInEx/plugins/KKS_KKMCP.dll`。实测文件 SHA-256 为 `c5075058fa9ad6d6357a8024cb7fc83433c5eb6f4beb70ee860320953a09e1c1`。|
|[KKMCP 指定 Json.NET](https://blog.maguro-alternative.com/files/KK_KKMCP/Newtonsoft.Json/) · James Newton-King|`BepInEx/plugins/Newtonsoft.Json.dll`。按 KKMCP 作者要求使用对应版本。若整合包已有该依赖且接口正常，不要盲目覆盖。|
|本项目的 StudioPlugin|`BepInEx/plugins/KKSCardManager/KKS_CardManager.dll`。保持目录名。插件首次启动创建 `Requests`。发丝、灯光、快照和材质记录均由这一份插件提供。|
|[Illusion SkinEffects](https://github.com/ManlyMarco/Illusion_SkinEffects) · ManlyMarco|可选。KKS 版本随插件包解压到 `BepInEx/plugins/`。启用效果等级的快照需要 `KKS_SkinEffects.dll`。|

KKMCP 配置在 `BepInEx/config/KKMCP.cfg`。保持 Server 的 BindAddress 为 `127.0.0.1`、Port 为 `8765`、Enable 为 `true`。本程序只连接 `http://127.0.0.1:8765/mcp`，不需要云端账户。一次只开一个 Studio。不要向外网开放该端口。

## 二、为内置预设准备资源

**公开版本只内置「柔光瓷肌」一套预设。** 贴图、角色卡、场景、Zipmod、第三方游戏插件均需自行取得。请遵守作者的授权、署名和访问限制，不要转发原包、提取图、衍生图或含这些内容的场景。

![柔光瓷肌的依赖检查与文件位置，预设作者 Ch1Ku](docs/ui-resources.png)

### 推荐安装流程

1. 从 [Acezen 的 Az Shader Standard 发布页](https://www.patreon.com/AcezenMod/posts/mod-az-shader-v5-102947265) 取得 **KKS** 版，放到游戏 `mods/[Acezen][KKS] Az.Shader.Standard v5.6.0.zipmod`。检测会搜索子目录，核对清单 GUID `Az.Shader.Standard` 和 5.x 版本。实测 5.6.0。请保留原文件名。重启 Studio 后在 Material Editor 查找 `Az/StandardSkin`。[Shader 属性文档](https://github.com/acezen3d/AzShadersDocument/tree/main/az_standard)
2. 从 [AX_MMD 的 Demo Az Standard shader pack 原帖](https://axmmd.fanbox.cc/posts/12084381) 按作者条件取得原包。保留 ZIP 或包内的 `_presets/Az demo preset.bin`。脸部主法线素材署名未满赤澄，脸部第二层法线署名 UTerli，身体和脸部遮蔽贴图署名 Acezen。其余素材按 AX_MMD 原包说明署名。
3. 在 [ManlyMarco 的 Illusion_SkinEffects 源码仓库](https://github.com/ManlyMarco/Illusion_SkinEffects) 选择 Code → Download ZIP，或使用源码 `Core_SkinEffects/Resources/` 内的 `BlushBody_03.png` 和 `BlushFace_03.png`。这里按项目署名，两张图的独立原画作者未确认。这两张公开源图也可以在资源页选中后点击「下载所选」直接取得，程序会核对 SHA-256。
4. 在「资源与绑定 → 选择原包」依次或同时选取上述 AX 和 SkinEffects 文件。程序只识别当前版本匹配的 PNG 数据，核对摘要后放入 **程序目录/Data/Assets/**。不会运行原包内的程序、安装其他文件或替换已有资源。新版原包若摘要改变，请核对作者说明与版本，勿把不同图片强行改名。
5. 点击「生成衍生图」，等待本地计算，点击「重新检测」。全部资源就绪后再应用。已有旧管理器的用户也可以将原 `assets` 中下表列出的文件按相同层级复制到 `Data/Assets`。已有文件优先保留。

「资源与绑定」会同时显示每个资源的作者、许可和来源。悬停来源可查看来源页和可直接下载的地址；来源或许可未登记的条目会用警告色标出。AX、Az 和插件仍按其发布页和作者条款取得，程序不会绕过登录、授权或版本校验。

### 资源与路径对照

表中的文件名均相对于 `Data/Assets/`。检查表中 `Assets/` 对应此处，`Game/` 对应所选游戏根目录，`Local/` 对应当前电脑的外部路径映射。

|内容|准确文件名|
|---|---|
|AX 原包内置 bin 的身体槽位|`body_normalmap_preset.png`、`body_normalmapdetail_preset.png`、`body_detailmask_preset.png`、`body_occlusionmap_preset.png`、`body_drawnmap_preset.png`|
|AX 原包内置 bin 的面部槽位|`face_normalmap_preset.png`、`face_normalmapdetail_preset.png`、`face_normalmapdetail2_ax.png`、`face_detailmask_preset.png`、`face_occlusionmap_preset.png`|
|SkinEffects 两张源图|`body_blush_03_skineffects.png`、`face_blush_03_skineffects.png`|
|本地生成的微光泽与细纹|`body_microgloss_ax.png`、`face_microgloss_ax.png`、`body_microgloss_wet.png`、`face_microgloss_wet.png`、`skin_grain_ag.png`|
|兼容旧预设的本地贴图|子目录 `reflective_doll_wet_sheen_20261213/` 中的 `body_tint_neck.png`、`body_smoothness_neck.png`、`face_tint.png`、`face_smoothness_neck.png`（当前内置预设不依赖，保留用于旧预设兼容）|

生成流程会保留原有素材子目录名和既有文件，程序优先读取已有文件，不覆盖用户资源。当前内置预设为 58 项参数，使用上表的微光泽、红晕、法线和遮罩等文件；旧版专用颈部贴图仅作兼容保留。

## 三、卡片与 Mod

![导入页面](docs/ui-import.png)

1. 选择来源文件夹、游戏根目录和新的分类名。点击「扫描来源」。递归扫描会检查 PNG 附加数据、Zipmod 和解包 Mod 目录结构。7z、RAR 和普通 ZIP 的归档选项只复制压缩包。
2. 角色卡、场景卡、Mod 可分别保留层级。取消勾选可排除分组。先看「查看导入明细」，确认后点击「开始安全导入」。文件先复制到临时区，冲突名称递增编号，结束后检查导入记录。
3. 角色卡默认进入 `UserData/chara/female/<分类>`，场景卡进入 `UserData/Studio/scene/<分类>`。独立贴图及归档进入 `UserData/CardImportAssets/<分类>/`。包含直属 manifest.xml 和 abdata 的散装 Mod 可自动封装。
4. 新 Mod 默认存入 `Mod仓库/<分类>/`，在「管理 Mod 配置档」切换分类后移至 `mods/<分类>/`。配置档存于游戏 `Mod仓库/.profiles/`，切换前检查 GUID 冲突并保留上次状态。建议先关闭游戏再操作。
5. 「搜索卡片」支持名称、目录、格式、日期和多关键词。右键查看所需 Zipmod，依据 UAR 的 ModID 和本地清单判断。旧卡、硬 Mod 和未写入 UAR 的依赖可能无法识别。「搜索/开关 Mod」可查 GUID、作者、版本和状态。单包开关使用 `.zipmod` 与 `.zi_mod` 等扩展名切换，重启游戏后生效。

## 四、制作与应用自定义预设

### 从 Studio 读取

1. 在 Studio 中先确定服装和造型，使用 Material Editor 调整身体、脸部的着色器、颜色、贴图和 UV。等待材质更新完成，避免在加载过程中读取。
2. 点击「刷新角色」，按编号只勾选一个来源，点击「读取为新预设」。程序按当前 Shader 枚举属性，同时记录皮肤光泽、湿润度、可用的 SkinEffects 等级、着色器与材质名、关键词和渲染队列。
3. 为预设命名和分类。左侧可按名称、备注和参数搜索。中间筛选框按行查找。「常用参数」切换快捷筛选。表格勾选决定写入范围。默认保留目标卡的底图、妆容等敏感槽位，仍会保存读取到的数据。空贴图、读取异常与 info 行请保持关闭。
4. 右侧默认显示关键参数的数值预览，选中贴图行查看图片。可以给个人预设选一张 PNG 作为预览。安装了支持 `KKReshade_Screenshot_SHM` 的 KKReshade.addon 后，「ReShade 截图」把当前帧保存到 `Data/Shots`，不捕获桌面。没有该插件可直接选已有 PNG。
5. 点击「保存预设」。在 Studio 加载另一名角色，重新刷新角色并勾选目标，可多选。先核对「资源与绑定」，再点击「预检、备份并应用」。前置检查通过后还会请求确认，然后才写入。检查反馈和 `Data/LastApply.txt`。实时快照会回读启用项，数值误差阈值 0.00001，贴图按输出 PNG 摘要比较。
6. 快照要求材质名与 Shader 匹配。需要套用 Az 快照时，先单独用兼容的 Az 基础配置转换目标再刷新。角色肤色、原贴图、灯光或模型不同仍会影响观感。确认满意后自行另存 Studio 场景。备份不会改变 Studio 原保存目标。

### 应用前检查与安全回滚

点击「预检、备份并应用」后，程序会先做不写入的检查并显示摘要：预设模式与启用行数、目标角色、依赖是否就绪、Studio 连接、目标材质信息（Az 模式）或可写入数量（Live 模式）、来源/许可未登记数量。存在阻断项时不会进入应用。

确认后会先把当前场景备份到历史，再开始写入。应用完成后，右侧的「回滚本次应用」可用：它会先为当前场景再创建一份安全备份，然后载入应用前的场景。任意历史场景备份也可以在「历史与回收站」中选择并回滚。回滚会改变当前场景，请先保存正在进行的工作。

### 从内置预设编辑

内置配置参数只读，先「复制」再修改；选中内置预设后仍可直接删除，删除确认会提示恢复来源。原版 JSON 使用 author 字段标注 Ch1Ku，副本使用 sourceAuthor 字段保留原预设作者。新建和 Studio 读取的个人预设不会自动使用这份署名。「新建」创建 Az 基础配置。Az 模式可选自动兼容、完整 AX 或保留原图。自动模式对专用材质尽量保留原法线。取消「转换为 Az」时使用原生兼容逻辑，已是 Az 的部位仍按 Az 流程处理。发丝增强可以在副本上开关。「还原发丝」依赖当前 Studio 会话中记录的原始值。角色灯光会改变场景主光并创建或复用补光，按需开启。

双击单元格或按 F2 编辑。「添加参数」创建一行，填写区域、类型、属性名、值和备注。「移除行」只移除该参数。相同区域及类型的参数名应唯一。数值使用小数点，数组使用英文逗号。

|区域|类型|填写示例|
|---|---|---|
|`Az/body`、`Az/face` 或 `Native/body`、`Native/face`|`floats`、`colors`、`textures`、`transforms`|`Glossiness` 填 `0.42`，颜色填 `[0.1,0.07,0.07,1]`，UV 填 `{"scale":[24,24],"offset":[0,0]}`。贴图行点「选择文件」。|
|快照的 `body`、`face` 等原有区域|`floats`、`colors`、`vectors`、`textures`、`scale`、`offset`、`queue`|沿用该 Shader 的属性名，UV 两项分行填写，例如 `12,13`。Vector 支持实时写入，ME 不保证场景持久化。|
|`Studio`|`skin`|`skinGloss` 和 `wetRate` 范围为 0 到 1。|
|`SkinEffects`|`level`|使用读取得到的效果名和插件支持的整数等级，程序接受 0 到 3。|
|任意区域|`memo`|只保存说明。未知类型可以取消勾选后存档，不能自动成为插件指令。|

### 删除与恢复内置预设

- 选中内置预设后「删除」可用；参数、名称和「保存预设」仍为只读。确认框会明确提示：删除后无法直接找回，也不能撤销。
- 内置预设的删除不会在 `Data/History` 保留副本。个人预设的删除会进入统一历史，可在「历史与回收站」恢复。
- 如需恢复，打开[仓库中的 engine/builtin.json](https://github.com/alvesquele967-ops/KKS-Card-Preset-Manager/blob/main/engine/builtin.json)，下载该文件后在「预设库」点「导入」。导入后会作为可编辑的自定义预设出现，作者仍显示 Ch1Ku，不会恢复内置只读状态。

### 历史与回收站

所有场景备份（应用前、载入角色卡前、还原发丝前、回滚前）和预设历史（编辑前版本、已删除的个人预设）统一保存在 `Data/History`，并在顶栏的「历史与回收站」中列出。每项显示时间、类型、操作、内容、关联预设和大小；场景备份可以回滚，预设历史可以恢复为预设库中的新副本或原位置，也可以永久删除单条或清空全部。首次运行本版时，会把旧 `Data/History` 根目录中的历史文件和 `Data/Backups` 中的场景备份迁入统一历史；升级前请先备份 Data。

![历史与回收站的场景备份、编辑前版本、已删除预设和自动清理设置](docs/ui-history.png)

- 内置预设的删除仍不进入 History，仍是不可恢复操作。
- 勾选「自动清空全部历史」并设置天数后，从保存设置时开始计时；达到周期后，程序会定时检查，并在下次历史操作或启动时执行，删除全部历史（包括场景备份、编辑前版本和已删除预设）。设置区显示上次和下次清理时间。此清理不可恢复。
- 设置保存在 `Data/history.json`。设为未启用时，历史会一直保留，直到手动删除或清空。

### 资源署名与许可

资源列表包含作者、许可、来源和放置位置。已知来源包含项目依赖、AX_MMD 原包素材、SkinEffects、Az Shader Standard 和本机生成素材；没有登记的条目会明确标记「未登记/未知」。

- 公开且可直接下载的源图（目前是 SkinEffects 的两张 Blush 原图）可以选中后点击「下载所选」，或双击「来源」单元格下载；下载前会校验 SHA-256 摘要并拒绝覆盖不同内容的已有文件。
- 其余资源可以通过「来源页」打开作者发布页，按原条款取得。来源或许可未知的资源无法生成可靠的自动下载链接，界面和导出的清单都会标出。
- 导出预设时，会在 JSON 旁自动生成 `*.credits.md`，并在导出的 JSON 中写入 `credits` 清单；清单列出每个资源的作者、许可、来源、状态、缺项和链接。分享时一起发送这两个文件。导入时会移除 JSON 中旧的生成 credits 字段，再次导出时按当前资源重新生成。

### 绑定、移动和版本管理

- 在个人预设中点「绑定角色卡」「ZIPMOD」「其他依赖」选择文件。在「资源与绑定」选中角色卡行，点「载入角色卡」并选择性别。加载前自动备份。应用预设时只写入明确勾选的 Studio 对象，不会改写卡片文件。
- 选择一个已安装的 ZIPMOD，程序读取根目录 manifest.xml 的 GUID、版本并核对启用位置。未启用、缺失、清单异常、版本改变和卡片内容改变会提示。移动后在资源页选中该条，点击「修复路径」，选新文件并保存。公共基础依赖按指定位置安装。
- 「导出」会写出预设 JSON，并在同目录生成 `*.credits.md`；JSON 内同时写入 credits。备注、名称和依赖文件名也会随之导出，分享前请自行检查。跨机时把 JSON、credits 清单和自己有权复制的 `Data/Assets` 保持相同层级，重新选择目标机器游戏目录，安装缺失依赖，再导入 JSON。外部文件绝对路径只存本机 `Data/paths.json`，迁移到其他电脑时重新绑定。
- 旧版单预设或版本 1 的整库 JSON 可直接「导入」，生成新的 schema 2 用户条目。旧路径中 assets 之后的层级会被保留；没有对应资源的路径需修复。重复导入会另建副本。旧导入器设置可通过顶栏「迁入旧设置」选择旧 settings.ini。
- 程序目录的 `Data/Presets` 保存个人预设，`Data/History` 统一保存场景备份、编辑前版本和已删除的个人预设，`Data/History/records` 保存对应的索引信息。内置预设的删除不写入 History，无法在程序内直接恢复；恢复方式见「删除与恢复内置预设」。升级时先备份 Data，再完整解压新版到新目录并迁入 Data；首次启动会把旧 History/Backups 迁入统一历史。不要把新旧引擎混用，不要将用户数据放入 PresetEngine。公开发行包不含 Data。

## 五、环境自检与排障

- **先看环境自检**。顶栏的「环境自检」会检查游戏根目录、CharaStudio.exe、UserData/BepInEx/mods、KKSAPI、ExtensibleSaveFormat、KKMCP、Newtonsoft.Json、Material Editor、Studio 桥接、SkinEffects、Az Shader Standard、KKMCP 配置与本机端口、内置预设资源、历史设置和近期日志。可以一键导出诊断包（包含日志、配置、插件与 Mod 清单，可能带有本机路径和用户名）；分享前请先检查。
- **无法连接**。确认 Studio 已完成加载，检查游戏 `BepInEx/LogOutput.log` 中 KKMCP 和本项目插件的启动行。目录存在只证明安装文件存在，不能证明版本、端口或进程可用。环境自检中的「KKMCP 服务」会尝试连接配置的本地端口。
- **贴图缺失或材质不匹配**。核对资源页及作者原包版本。自定义头模、独立颈部、同名材质或特殊 UV 可能只支持部分参数。先查看 `Data/KKS_Az_运行日志.txt`、`LastRun.log` 和应用结果。不支持的 Shader、空槽和插件扩展不能一概保证还原。
- **场景效果改变**。快照只覆盖身体与脸部 Renderer 的可枚举属性和已适配的控制器。Shader 关键词作为信息保存。抓取的是 GPU 当前二维图像的 PNG 表示，不包含动画、原压缩编码、Cubemap、材质全部关键字行为或任意第三方插件私有状态。高精度、动态贴图和超过 16777216 像素的纹理需单独检查。换装后材质可能重建。已标记的快照法线重载时依赖本项目桥接插件。
- **应用中断**。停止切换场景，在「历史与回收站」选择应用前的场景备份回滚，或使用 Studio 加载 `Data/History` 中对应的场景 PNG。多人批量中已执行的写入不会自动回滚。不要在读取或应用时切场景或更改服装。
- **空间不足**。场景备份、预设版本、预览和贴图都保存在本机，历史会在启用自动清理时按设置清空。游戏插件的 `KKSCardManager/Requests/Assets` 是中转缓存，退出 Studio 和管理器后可清理。不要误删个人库中的 Captured、Custom 或其他有效素材；需要长期保留的场景备份请复制到其他位置。
- **小窗口**。窗口不足以显示完整表格时使用滚动条，可拖动列边界。程序按系统 DPI 缩放。切换系统缩放后请重启。

## 六、从源码构建

使用 Windows x64、.NET Framework 4.8、PowerShell 7 和 Python 3.10 x64。创建独立 Python 环境，并将环境中的 python 用于以下命令。桥接 DLL 需要本机正版游戏与上表插件作为编译引用，不能提交这些引用或打包游戏目录。

```powershell
python -m pip install -r requirements.txt
./build.ps1
./build-engine.ps1
./bridge/build.ps1 -GameRoot $env:KKS_GAME
./tests/run-tests.ps1
python tests/test_presets.py
python package.py
```

`KKS_GAME` 设为本机游戏根目录。桥接构建脚本默认采用上表的标准插件子目录。桌面输出在 `dist/Manager`。打包器按清单加入桌面程序、引擎、自编桥接 DLL、说明和运行库许可，检查 Git 跟踪文件并复查 ZIP。CI 不持有游戏程序集，只验证桌面端、引擎和离线测试。发布前请执行 [真实 Studio 回归流程](docs/TESTS.md)。

项目源码采用 MIT 许可。游戏、引用的资源和运行库分别适用其权利人条款。
