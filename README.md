# Koikatsu Card & Mod Manager / 幽夜角色卡与 Mod 管理器

[![Build and test](https://github.com/alvesquele967-ops/koikatsu-card-importer/actions/workflows/build.yml/badge.svg)](https://github.com/alvesquele967-ops/koikatsu-card-importer/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-8e6cff.svg)](LICENSE)

> A safe Windows importer, search index, dependency viewer, and mod profile manager for Koikatsu Sunshine character cards, scene cards, and Sideloader mods.

一个面向《恋活2 / Koikatsu Sunshine》的 Windows 图形化管理工具。它可以递归扫描下载目录，自动区分角色卡、场景卡、Zipmod、已解包 Mod、独立贴图和压缩备份，并按照游戏所需路径安全导入；也可以建立本地索引、查看卡片依赖和切换 Mod。

软件不依赖来源文件夹具有固定结构。即使角色卡和 Mod 分散在多层 `female`、`mods` 或任意名称的目录中，也会根据文件内容和类型识别，而不是照搬某一种目录模板。

## 主要功能

- 递归读取来源文件夹中的所有子目录。
- 通过 PNG 内部数据签名区分真正的角色卡和普通贴图。
- 支持 KK 与 KKS 角色卡标记识别。
- 自动识别并安装 `.zipmod`，也能识别根目录结构正确的 `.zip` Mod 包。
- 自动识别直属包含 `manifest.xml` 与 `abdata` 的已解包 Mod，并封装成结构正确的 `.zipmod`。
- 新导入 Mod 默认进入游戏根目录的 `Mod仓库`，不会被 Sideloader 扫描；需要时再启用。
- 使用配置档按整个分类启用/停用 Mod，切换时仅在同一磁盘移动目录，不删除文件。
- 切换前自动保存“上次切换前”，并检查所选 Zipmod 的 GUID 重复和损坏清单。
- 内置角色卡搜索，支持按名称、分类、相对路径、KK/KKS 格式和修改日期筛选。
- 搜索结果显示角色卡预览，双击即可在资源管理器中定位原文件。
- 自动识别并导入 KKS 场景卡到 `UserData\Studio\scene`，同样支持保留层级或汇总。
- 右键角色卡或场景卡可解析 UAR `ModID`，列出所需 Zipmod、启用状态与本地缺失 GUID。
- Zipmod 索引支持按名称、文件夹、路径、GUID、作者、版本与启用状态搜索。
- 可单独启用/停用 Zipmod，使用 KKManager 兼容的 `.zipmod` / `.zi_mod` 扩展名切换。
- 将眼睛、脸部、身体和其他 PNG 贴图分别归档。
- 用户可以为每次导入创建新的总分类。
- 角色卡、场景卡和 Mod 可分别选择“保留原文件夹层级”或“汇总平铺”。
- 同名角色卡自动添加 `(2)`、`(3)` 等编号，绝不覆盖。
- 保留层级时会剥离多余的 `female` / `mods` 包装目录。
- 同名总分类已经存在时，自动创建新的编号分类。
- 先复制到临时区，全部成功后才提交到正式目录；失败或取消会清理临时文件。
- 每次导入生成可追溯的 `导入记录.txt`。

## 文件如何分类

| 文件类型 | 识别方式 | 导入位置 |
| --- | --- | --- |
| 角色卡 PNG | PNG `IEND` 后存在 `KoiKatuChara` 或 `KoiKatuCharaSun` 数据 | `UserData\chara\female\<新分类>\` |
| KKS 场景卡 PNG | PNG 后存在 KKS Studio 场景版本头 | `UserData\Studio\scene\<新分类>\` |
| Zipmod | `.zipmod`，或根目录直属包含 `manifest.xml` 与 `abdata` 的 `.zip` | 默认 `Mod仓库\<新分类>\`，启用后为 `mods\<新分类>\` |
| 已解包 Mod | 同一目录直属包含 `manifest.xml` 与 `abdata` | 自动封装后默认放入 `Mod仓库\<新分类>\` |
| 眼睛贴图 | 普通 PNG，名称包含 `eye`、`iris`、`瞳`、`眼` 等 | `UserData\CardImportAssets\<新分类>\<原目录>\眼睛贴图\` |
| 脸部贴图 | 普通 PNG，名称包含 `face`、`mouth`、`brow`、`脸` 等 | `UserData\CardImportAssets\<新分类>\<原目录>\脸部贴图\` |
| 身体贴图 | 普通 PNG，名称包含 `body`、`skin`、`身体` 等 | `UserData\CardImportAssets\<新分类>\<原目录>\身体贴图\` |
| 其他贴图 | 其他有效的普通 PNG | `UserData\CardImportAssets\<新分类>\<原目录>\其他贴图\` |
| 7z / RAR / ZIP | 可选的原始下载包归档 | `UserData\CardImportAssets\<新分类>\<原目录>\原始压缩包\` |

“同时归档 7z/rar/zip”只用于保存原始下载包，游戏不会读取这些文件，并且会额外占用磁盘空间。一般保持不勾选即可。`.zipmod` 不受该选项影响，始终会正常导入。

## 使用方法

### 导入角色卡、场景卡和 Mod

1. 启动 `幽夜角色卡与Mod管理器_v1.8.exe`。
2. 选择保存下载角色文件的来源文件夹。
3. 选择《恋活2》的游戏根目录。
4. 输入一个新的分类名称，例如“原神角色”或“2026-09 导入”。
5. 点击“扫描来源”。
6. 分别选择角色卡、场景卡和 Mod 是保留原目录还是汇总；通常卡片汇总、Mod 保留层级。
7. 保持“新 Mod 默认停用”，检查识别数量；不想导入的分组可取消勾选。
8. 点击“查看导入明细”确认目标位置，再点击“开始安全导入”。

新导入的 Mod 默认放在游戏根目录的 `Mod仓库`，因此不会立刻增加 Sideloader 的启动扫描量。要使用它们时，再按下文启用分类或单个包。

### 搜索卡片并查看所需 Mod

主界面左下角的“搜索卡片”会递归索引角色卡与场景卡。可选择完全查找（全部字段）、仅名称、仅文件夹/分类、仅完整路径或仅格式/日期。输入多个以空格分隔的关键词时，每个关键词都必须匹配。首次索引会验证 PNG 内部签名并建立本地缓存，后续打开只核对路径、大小和修改时间；“重新索引”会强制刷新。索引或依赖解析过程中可随时关闭窗口，后台任务会协作取消且不会保存未完成缓存。

在卡片结果上右键选择“查看所需 Zipmod”，工具会读取 Sideloader Universal Auto Resolver 写入的 `ModID`，并与 `mods` 和 `Mod仓库` 内的 manifest GUID 对应。旧卡、硬 Mod 或没有写入 UAR 数据的资源无法仅凭卡片文件准确判断，窗口会明确提示这一限制。

### 搜索并单独开关 Zipmod

“搜索/开关 Mod”提供全部字段、名称、文件夹/分类、完整路径和 GUID/作者/版本搜索范围，以及启用、停用、清单损坏状态筛选。在 `mods` 中双击包会用标准 `.zipmod ↔ .zi_mod` 或 `.zip ↔ .zi_` 改名，不会修改压缩包内容。仓库中的包需要启用所属分类，因为拆开仓库分类会破坏配置档的一致性。

所有开关操作都只影响下一次启动：KKS 和 Studio 无法在选择角色或场景时才临时加载 Zipmod。切换后请完全退出并重新启动游戏或 Studio。

### 示例

例如来源目录：

```text
预备队\
└─ oddete\
   ├─ KK_398038.png
   ├─ 2\
   │  ├─ 奥黛塔 By_Makise.png
   │  └─ [Makise]Odette.zipmod
   └─ 2026.07Odette\
      ├─ female\Odette.png
      ├─ mods\[Lor]Yuanshen_Odette.zipmod
      ├─ l.png
      └─ r.png
```

分类名称填写“奥黛塔合集”后，角色卡会平铺为：

```text
UserData\chara\female\奥黛塔合集\
├─ KK_398038.png
├─ 奥黛塔 By_Makise.png
└─ Odette.png
```

两个 Mod 默认进入 `Mod仓库\奥黛塔合集\`。勾选“Mod 保留原文件夹”时保留有效子层级；取消后汇总到分类根部。

## Mod 配置档

Sideloader 会在启动时递归扫描 `mods`，无法在选择角色卡的一刻才热加载依赖。工具采用可恢复的分类仓库：启用分类位于 `mods`，停用分类位于 `Mod仓库`。配置档管理会自动纳入这两个位置下的所有顶层文件夹，包括原有 Modpack 目录，并记录哪些分类需要启用。直接散落在 `mods` 根部的包可使用“搜索/开关 Mod”单独管理。

建议切换 Mod 前关闭 KKS 与 CharaStudio。若工具检测到相关进程，只会显示警告，你确认后仍可继续，以免 Windows 残留的幽灵进程误报造成永久阻塞。应用时若中途失败，工具会把本次已经移动的分类按相反顺序恢复。每次成功切换后重新启动游戏即可。

操作步骤：打开“管理 Mod 配置档” → 勾选本次需要的分类 → 可选保存为配置档 → 点击应用。列表会同时管理 `mods` 与 `Mod仓库` 下所有顶层文件夹，不仅限于由本工具导入的分类。

## 游戏与插件要求

- Windows 10 或 Windows 11。
- 《恋活2 / Koikatsu Sunshine》游戏目录。
- 加载 `.zipmod` 需要游戏已安装 Sideloader；BetterRepack 和常见 HF Patch 环境通常已经包含。
- 在游戏浏览器中使用角色卡分类子目录需要 BrowserFolders。程序会检测这两个插件并给出提示，但不会自动安装插件。

独立眼睛、脸部和身体贴图只是素材文件，放入素材库后不会被游戏自动应用。请在角色编辑器相应的 Overlay 或贴图功能中手动选择。

## 安全设计

- 不覆盖现有分类或角色卡。
- 同名分类和同名角色卡均自动编号。
- 导入前检查目标是否仍然可用。
- 检查目标磁盘剩余空间。
- 所有文件先进入游戏根目录下唯一命名的临时区。
- 完整复制后才把分类目录移动到正式位置。
- 取消或异常时只清理本次创建的临时目录。
- 不修改角色卡内部数据，不解压或重打包已有 `zipmod`；仅将识别出的散装 Mod 目录新建为 `.zipmod`。

## 从源码构建

项目使用 Windows 自带的 .NET Framework C# 编译器构建，无需安装完整 Visual Studio。

```powershell
.\build.ps1
```

生成文件位于：

```text
dist\幽夜角色卡与Mod管理器_v1.8.exe
```

运行核心测试：

```powershell
.\tests\run-tests.ps1
```

如需额外验证自己电脑上的真实样例目录，可传入可选路径：

```powershell
.\tests\run-tests.ps1 -SamplePath "D:\Downloads\角色卡合集"
```

测试包含：

- 对真实样例目录的递归识别和目标路径规划。
- 任意层级中的角色卡和 Mod 识别。
- `manifest.xml + abdata` 已解包 Mod 的自动封装与包内根结构验证。
- 角色卡平铺及同名自动编号。
- 角色卡与 Mod 的保留层级 / 汇总模式。
- Mod 仓库、配置档切换、切换前快照与失败回滚。
- Zipmod GUID 冲突检查。
- 真实角色卡签名索引、组合关键词搜索与图片预览。
- KKS 场景卡识别、导入与缓存索引。
- UAR ModID 依赖解析、Zipmod 清单检索和兼容 KKManager 的单包开关。
- 贴图独立归档。
- 事务式复制和导入记录生成。
- 同名总分类自动避让。

## 项目结构

```text
src\                    程序源码
tests\CoreTests.cs      核心测试
tests\run-tests.ps1     测试构建与运行脚本
build.ps1               EXE 构建脚本
app.manifest            Windows 应用清单
dist\                   本机构建产物，不提交到源码仓库
```

## License

本项目使用 [MIT License](LICENSE)。游戏、角色卡、Mod、第三方插件及其相关商标不属于本项目，也不随本仓库分发。
