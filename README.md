# Metadata Mixer · 资料数据组合器

**在 Playnite 里为同一款游戏的不同字段选择不同的资料来源。**

想保留 PlayniteVndb 的简介和标签，却更喜欢用 VNDB Nexus 选图？在游戏编辑窗口选择「资料数据组合器」，确认一次作品，再挑选背景图。两个插件的结果会一起出现在编辑窗口里，保存前还可以逐项检查。

*Metadata Mixer lets you choose a different Playnite metadata provider for each field. The default preset pairs PlayniteVndb with VNDB Nexus using the same VNDB ID. The interface is in Simplified Chinese.*

[安装](#mixer-install) · [快速开始](#mixer-quick-start) · [字段配置](#mixer-fields) · [使用示例](#mixer-examples) · [兼容性](#mixer-compatibility) · [常见问题](#mixer-faq) · [构建与测试](#mixer-build)

## 功能概览

- **19 个字段分别配置**：名称、描述、标签、评分、封面、背景图等都能独立选择来源。已经手工整理好的字段可以跳过。
- **一次性调整**：为某次下载临时换源，或只补几张图片。下次下载仍使用原来的默认配置。
- **复用已安装的插件**：下拉框列出 Playnite 已加载且支持相应字段的资料数据插件，不限于 VNDB。来源插件中的语言偏好、标签和图片过滤设置仍然生效。
- **按 VNDB 编号匹配**：同时使用 PlayniteVndb 和 VNDB Nexus 时，只有作品编号完全一致才会采用联动结果，避免把同名游戏的图片配错。

![资料数据组合器设置预览：封面与背景图使用 VNDB Nexus，图标跳过，基本资料使用 PlayniteVndb](./Settings.png)

*图为独立测试窗口中的设置界面，实际配色随 Playnite 主题变化。*

<a name="mixer-install"></a>

## 安装

### 1. 准备资料来源

组合器负责分配字段，不自带游戏数据库，也不捆绑其他插件。使用默认配置时，请先在 [Playnite 附加组件目录](https://playnite.link/addons.html) 或客户端的「附加组件 → 浏览 → 资料数据来源」中安装并启用以下两个插件：

| 插件 | 作者 | 默认用途 |
| --- | --- | --- |
| [PlayniteVndb](https://github.com/Mithnar/PlayniteVndb) | Mithnar | 搜索作品，获取名称、简介、标签等基本资料。在 Playnite 中也可能显示为 `VNDB`。 |
| [VNDB Nexus](https://github.com/darklinkpower/PlayniteExtensionsCollection) | darklinkpower | 获取封面，并提供可供选择的背景图。 |

如果只使用 IGDB 等其他来源，不必安装这两个插件。安装组合器后，先把默认字段改为已有的来源，或选择跳过。

### 2. 安装组合器

1. 从本仓库 **Releases → Assets** 下载扩展名为 `.pext` 的安装包。若只有源码，可以[自行构建](#mixer-build)。
2. 将 `.pext` 文件拖入 Playnite 桌面模式的主窗口，确认安装并按提示重启。无需解压安装包，也不要把 GitHub 的 `Source code (zip)` 当作安装包。
3. 右键一款游戏，打开「编辑 → 下载资料数据」。列表里出现 **资料数据组合器** 即表示插件已加载。

安装不会替换其他插件，也不会修改 Playnite 的全局自动下载来源。要卸载，请在「附加组件」的已安装列表中移除「资料数据组合器」并重启。

<a name="mixer-quick-start"></a>

## 快速开始

以 `Ever17` 为例，使用默认配置在桌面模式下下载单款游戏的资料：

1. 添加或编辑游戏，在名称栏输入 `Ever17`。
2. 点击 **下载资料数据 → 资料数据组合器**。这里要选组合器，而不是直接选 `VNDB` 或 `VNDB Nexus`。
3. 在 PlayniteVndb 的候选列表中确认目标作品。组合器从所选结果提取 VNDB 编号，例如 `v17`，再交给 VNDB Nexus 查询同一条目。
4. 如果有符合筛选条件的截图，在 VNDB Nexus 的选图窗口中选择背景图。回到编辑窗口，检查各字段和封面，确认后保存。

已经知道作品编号时，默认组合也支持在游戏名称栏输入 `v17` 或 `id:v17`。如果跳过了「游戏名称」字段，保存前请把输入的编号改回想显示的标题。

<a name="mixer-fields"></a>

## 字段配置

打开 **主菜单 → 附加组件 → 扩展设置 → 资料数据来源 → 资料数据组合器**。

每个字段可以指定一个来源，或选择 **跳过（保留原值）**。默认启用 11 个字段，跳过 8 个：

| 分组 | 字段 | 默认来源 |
| --- | --- | --- |
| 图像 | 封面图像、背景图像 | VNDB Nexus |
| 图像 | 图标 | 跳过 |
| 基本资料 | 游戏名称、描述、类型 | PlayniteVndb |
| 基本资料 | 开发商、发行商、发售日期 | PlayniteVndb |
| 基本资料 | 标签、社区评分、相关链接 | PlayniteVndb |
| 其他资料 | 平台、系列、媒体评分、功能、年龄分级、地区、安装大小 | 跳过 |

- **恢复 VNDB 默认**：恢复上表的字段分配，不改变临时调整开关。
- **全部跳过**：清空当前分配，方便只开启少数字段。若要保存一个全跳过的默认配置，请先启用下载前临时调整。
- **每次手动下载前，允许临时调整来源**：下次会先打开「本次下载的字段来源」。点击「开始下载」只应用本次选择；点击「取消」则不发起本次下载。临时选择不会保存为这款游戏的专属配置。

> 组合器不会把多个来源的标签合并，也不会在一个来源缺少数据时自动改用另一个来源。跳过某字段，或来源没有返回有效内容时，组合器不提供该字段的新值。

<a name="mixer-examples"></a>

## 使用示例

### 只换封面和背景，保留手工整理的资料

先在设置中启用临时调整。编辑目标游戏并选择组合器，在本次下载窗口点击「全部跳过」，只把「封面图像」和「背景图像」指定为 **VNDB Nexus**，再点「开始下载」。这次只有 VNDB Nexus 参与，所以直接在它的窗口中选择游戏即可。

### 保留中文标题，同时补充平台

在默认配置上把「游戏名称」改为「跳过」，把「平台」改为 **VNDB Nexus**。其余字段保持不变。这样会保留原来的中文标题，同时使用同一个 VNDB 编号查询平台和图片。

### 为非视觉小说选择其他来源

在临时调整窗口点击「全部跳过」，再从「描述」「封面图像」等字段的下拉框选择 **IGDB** 或其他可用插件。不同数据库之间没有通用的作品编号，混用时可能需要分别确认游戏。

<a name="mixer-compatibility"></a>

## 兼容性

以下是 1.0.0 的验证环境，不代表最低版本要求，也不保证所有新版本均可联动。

| 组件 | 验证版本 | 说明 |
| --- | --- | --- |
| Playnite | 10.67，SDK 6.20 | Windows 桌面模式，简体中文界面 |
| PlayniteVndb | 2.2.2 | 手动选择作品并提供基本资料 |
| VNDB Nexus | 1.14 | 按编号查询、封面与背景选图 |
| IGDB | 2.15 | 验证了来源识别和支持字段的读取，不参与 VNDB 编号联动 |

### 更新来源插件后会用哪个版本？

组合器通过 Playnite SDK 的 `IAddons.Plugins` 获取当前加载的插件实例，按插件 ID 保存选择，不内置旧版 DLL。更新来源插件并重启 Playnite 后，组合器调用的是新加载的版本。只要插件 ID 和接口保持兼容，通常不需要重新配置或编译。

**只选一次作品的功能依赖 VNDB Nexus 的内部接口。** 组合器通过反射调用 VNDB Nexus 的内部查询方法，在本次请求中校验并设置匹配结果。如果新版改变内部接口，或查询没有返回相同编号，组合器会跳过这次联动，不会按相似名称猜测。此时可先按上面的「只换封面和背景」方法单独使用 VNDB Nexus。

### 手动下载和后台下载有什么区别？

| 使用方式 | 行为 |
| --- | --- |
| 在单个游戏的「编辑」窗口中手动下载 | 支持临时调整、VNDB 编号联动和手动选择背景图。 |
| 批量下载或导入后自动下载 | 仅在 Playnite 将相应字段交给组合器时生效。不弹出临时调整窗口；跳过不支持后台查询的 PlayniteVndb，其他来源按各自的后台规则匹配。 |

<a name="mixer-faq"></a>

## 常见问题

### 下拉框为什么找不到某个来源？

先确认该插件属于「资料数据来源」、已启用且重启后加载成功。不同插件支持的字段不同，例如能提供封面不代表也能提供图标。原先选中的插件如果被移除或不再支持该字段，会显示「不可用」。

### 为什么取到了简介，却没有图片？

1. 确认「封面图像」和「背景图像」已指定为 VNDB Nexus，并且 VNDB Nexus 自己的设置也允许下载这两个字段。
2. 确认条目有相应图片，且图片符合来源插件的筛选条件。可单独选择 VNDB Nexus 下载同一款游戏进行对比。
3. 如果单独使用能取图，而组合器提示按编号联动失败，请记录两个来源插件的版本并查看日志。

### 跳过「相关链接」后还能共用 VNDB 编号吗？

可以。两个 VNDB 来源同时参与时，组合器会在本次请求内读取所选作品的链接来识别编号。跳过「相关链接」只表示不把这些链接填入游戏资料。

### 设置与日志保存在哪里？

以下路径适用于 Playnite 安装版：

| 用途 | 路径 |
| --- | --- |
| 组合器设置，首次保存后生成 | `%APPDATA%\Playnite\ExtensionsData\9ca7c288-7378-4d89-ac66-c6c8aa38a9c9\config.json` |
| Playnite 扩展日志 | `%APPDATA%\Playnite\extensions.log` |

在扩展日志中搜索 `[MetadataMixer]`，可定位配置读取、来源初始化、字段获取或资源释放异常。组合器不单独创建日志文件。向外部服务查询游戏的工作由所选来源插件完成，具体请求内容和日志行为取决于各插件。

<a name="mixer-build"></a>

## 构建与测试

开发环境需要 Windows、PowerShell、Roslyn `csc.exe`、.NET Framework 4.6.2 引用程序集，以及包含 `Playnite.SDK.dll` 和 `Toolbox.exe` 的 Playnite 10 程序目录。运行测试还需要同目录中的 `Playnite.dll`。

在仓库根目录打开 PowerShell，将示例路径改为实际的 **Playnite 程序目录**：

```powershell
$playnite = 'D:\Apps\Playnite'
.\build.ps1 -PlayniteDir $playnite -Test
```

- `-Test`：运行 24 项隔离测试，包括字段分配、设置保存与撤销、错误编号拒绝、取消、临时调整和后台行为。测试使用模拟来源，不联网、不写入实际游戏库。只构建时可省略此参数。
- `-Compiler`：手动指定 Roslyn `csc.exe` 路径。默认尝试查找 Visual Studio 2022 或 2019 Community 自带的编译器。
- `-OutputDir`：指定构建目录，默认为 `bin`。建议使用空目录，避免将无关文件打包。

构建成功后，`bin` 下会生成 `.pext` 安装包。脚本不会自动安装插件。提交代码时请排除构建产物和测试数据。

### 项目结构

| 文件 | 职责 |
| --- | --- |
| `MetadataMixer.cs` | 插件入口、发现已加载来源、默认字段和设置保存 |
| `RouteEditor.cs` | WPF 设置界面和临时调整窗口 |
| `MixedProvider.cs` | 分发字段请求、复用本次查询结果、处理取消和异常 |
| `NexusSelection.cs` | 提取并核验 VNDB 编号，适配 VNDB Nexus 内部接口 |
| `Tests/MixerTests.cs` | 隔离测试和模拟来源 |
| `extension.yaml`、`icon.png`、`build.ps1` | 插件清单、图标与构建打包脚本 |

## 反馈与贡献

欢迎提交 Issue 或 Pull Request。反馈问题时，请提供 Playnite、组合器和相关来源插件的版本，说明使用的是手动还是批量下载，并附上字段分配、复现步骤和预期结果。涉及 VNDB 匹配时，提供一个可公开复现的作品编号会更有帮助。

只需贴出相关日志片段，提交前请移除用户名、本地路径、令牌等个人信息。修改编号联动或字段分配时，请附上对应测试或复现用例。

## 致谢

感谢 [Playnite](https://playnite.link/) 提供[资料数据插件接口](https://api.playnite.link/docs/tutorials/extensions/metadataPlugins.html)，感谢 Mithnar 的 [PlayniteVndb](https://github.com/Mithnar/PlayniteVndb) 和 darklinkpower 的 [VNDB Nexus](https://github.com/darklinkpower/PlayniteExtensionsCollection)。本项目为独立开发的第三方插件，不是上述项目的官方组件。
