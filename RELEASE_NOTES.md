# KKS Card & Preset Manager 2.0.3

> **紧急！！！请勿使用 2.0.1 的旧内置预设。** 它是作者的废案，效果很猎奇。本版仍使用 2.0.2 起的新 58 项配置。

**本版重点：应用前检查、安全回滚、历史与回收站、环境自检、资源署名。**

- **应用前检查**：点击应用前会先列出模式、目标角色、依赖、Studio 连接、材质信息和来源缺项；存在阻断项时不会写入。
- **安全回滚**：应用前自动把当前场景保存到历史；应用后可以使用「回滚本次应用」，也可以在「历史与回收站」中选择任意场景备份回滚。回滚前会再备份当前场景。
- **完整历史与回收站**：场景备份、编辑前版本和已删除的个人预设统一进入历史；支持恢复预设、回滚场景、永久删除和清空全部。
- **定时清理**：可以在「历史与回收站」中设置每 N 天自动清空全部历史，并查看上次/下次清理时间。清理不可恢复。
- **环境自检**：检查游戏目录、插件、桥接、KKMCP 端口、Az Shader、资源状态、历史设置和日志；支持导出诊断包。
- **资源署名与许可**：资源列表显示作者、许可和来源；来源或许可未登记的条目会警告。导出时自动生成 `*.credits.md` 并写入 JSON `credits`。
- **公开源图下载**：SkinEffects 两张公开源图可在资源页直接下载，程序会校验 SHA-256。
- **升级迁移**：首次启动会把旧 `Data/History` 根目录文件和 `Data/Backups` 场景备份迁入统一历史。升级前请先备份 Data。

![柔光瓷肌 · Ch1Ku](https://raw.githubusercontent.com/alvesquele967-ops/KKS-Card-Preset-Manager/v2.0.3/docs/ui-library.png)

![历史与回收站](https://raw.githubusercontent.com/alvesquele967-ops/KKS-Card-Preset-Manager/v2.0.3/docs/ui-history.png)

下载 win-x64.zip 并完整解压。Studio 桥接插件和依赖安装方式与 2.0.1 相同，无需重复安装；本版没有改动材质写入流程。第三方贴图、角色卡、Zipmod 和游戏插件由使用者按授权分别取得。

[安装与资源署名](https://github.com/alvesquele967-ops/KKS-Card-Preset-Manager/blob/v2.0.3/README.md) · [实测范围](https://github.com/alvesquele967-ops/KKS-Card-Preset-Manager/blob/v2.0.3/docs/TESTS.md)
