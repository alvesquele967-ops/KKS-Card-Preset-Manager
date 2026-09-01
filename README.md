# Koikatsu Card Importer / 幽夜角色卡导入器

[![Build and test](https://github.com/alvesquele967-ops/koikatsu-card-importer/actions/workflows/build.yml/badge.svg)](https://github.com/alvesquele967-ops/koikatsu-card-importer/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-8e6cff.svg)](LICENSE)

> A safe Windows importer for Koikatsu Sunshine character cards, zipmods, and standalone textures. It recursively recognizes mixed download folders, flattens character cards into a user-defined category, preserves mod and texture package structure, avoids overwrites, and commits imports transactionally.

一个面向《恋活2 / Koikatsu Sunshine》的 Windows 图形化导入工具。它可以递归扫描下载目录，自动区分角色卡、`zipmod`、独立贴图和压缩备份，并按照游戏所需路径安全导入。

软件不依赖来源文件夹具有固定结构。即使角色卡和 Mod 分散在多层 `female`、`mods` 或任意名称的目录中，也会根据文件内容和类型识别，而不是照搬某一种目录模板。

## 主要功能

- 递归读取来源文件夹中的所有子目录。
- 通过 PNG 内部数据签名区分真正的角色卡和普通贴图。
- 支持 KK 与 KKS 角色卡标记识别。
- 自动识别并安装 `.zipmod`。
- 将眼睛、脸部、身体和其他 PNG 贴图分别归档。
- 用户可以为每次导入创建新的总分类。
- 角色卡直接平铺在分类目录中，不再建立来源子目录。
- 同名角色卡自动添加 `(2)`、`(3)` 等编号，绝不覆盖。
- Mod 与贴图保留原始相对目录，避免套件被拆散。
- 同名总分类已经存在时，自动创建新的编号分类。
- 先复制到临时区，全部成功后才提交到正式目录；失败或取消会清理临时文件。
- 每次导入生成可追溯的 `导入记录.txt`。

## 文件如何分类

| 文件类型 | 识别方式 | 导入位置 |
| --- | --- | --- |
| 角色卡 PNG | PNG `IEND` 后存在 `KoiKatuChara` 或 `KoiKatuCharaSun` 数据 | `UserData\chara\female\<新分类>\` |
| Zipmod | 扩展名为 `.zipmod` | `mods\<新分类>\<原始相对路径>` |
| 眼睛贴图 | 普通 PNG，名称包含 `eye`、`iris`、`瞳`、`眼` 等 | `UserData\CardImportAssets\<新分类>\<原目录>\眼睛贴图\` |
| 脸部贴图 | 普通 PNG，名称包含 `face`、`mouth`、`brow`、`脸` 等 | `UserData\CardImportAssets\<新分类>\<原目录>\脸部贴图\` |
| 身体贴图 | 普通 PNG，名称包含 `body`、`skin`、`身体` 等 | `UserData\CardImportAssets\<新分类>\<原目录>\身体贴图\` |
| 其他贴图 | 其他有效的普通 PNG | `UserData\CardImportAssets\<新分类>\<原目录>\其他贴图\` |
| 7z / RAR / ZIP | 可选的原始下载包归档 | `UserData\CardImportAssets\<新分类>\<原目录>\原始压缩包\` |

“同时归档 7z/rar/zip”只用于保存原始下载包，游戏不会读取这些文件，并且会额外占用磁盘空间。一般保持不勾选即可。`.zipmod` 不受该选项影响，始终会正常导入。

## 使用方法

1. 启动 `幽夜角色卡导入器_v1.1.exe`。
2. 选择保存下载角色文件的来源文件夹。
3. 选择《恋活2》的游戏根目录。
4. 输入一个新的分类名称，例如“原神角色”或“2026-09 导入”。
5. 点击“扫描来源”。
6. 检查识别数量；不想导入的原始分组可以取消勾选。
7. 点击“查看导入明细”确认每个文件的目标位置。
8. 点击“开始安全导入”。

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

两个 Mod 则分别保留其来源相对目录，并统一位于 `mods\奥黛塔合集\` 下。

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
- 不修改角色卡内部数据，不解压或重打包 `zipmod`。

## 从源码构建

项目使用 Windows 自带的 .NET Framework C# 编译器构建，无需安装完整 Visual Studio。

```powershell
.\build.ps1
```

生成文件位于：

```text
dist\幽夜角色卡导入器_v1.1.exe
```

运行核心测试：

```powershell
.\tests\run-tests.ps1
```

测试包含：

- 对真实样例目录的递归识别和目标路径规划。
- 任意层级中的角色卡和 Mod 识别。
- 角色卡平铺及同名自动编号。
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

## 发布建议

源码仓库不提交 `dist/`、测试 EXE、游戏文件、角色卡和 Mod。需要提供可执行程序时，建议在 GitHub 的 Releases 页面上传 `幽夜角色卡导入器_v1.1.exe`，并附上版本说明和文件校验值。

仓库包含 GitHub Actions 工作流。推送或发起 Pull Request 时会在 Windows 环境自动构建、运行合成测试，并生成名为 `YuyeCardImporter-v1.1` 的可下载构建产物。私有的真实角色卡样例不会上传；云端找不到样例目录时会自动跳过该项测试。

请仅管理自己有权使用的角色卡和 Mod，并遵守游戏、角色卡作者及 Mod 作者的发布和使用约定。

## License

本项目使用 [MIT License](LICENSE)。游戏、角色卡、Mod、第三方插件及其相关商标不属于本项目，也不随本仓库分发。
