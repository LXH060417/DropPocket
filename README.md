# DropPocket · 文件口袋

封面在桌面，正文在文档里，附件还在下载目录？把它们分次拖进一个小窗，勾选后一起复制，或直接打成 ZIP。原件留在原处。

**[下载 Windows 便携版](https://github.com/LXH060417/DropPocket/releases/download/v0.3.0/DropPocket-0.3.0-win-x64.zip)**　·　[操作图解视频](https://github.com/LXH060417/DropPocket/releases/download/v0.3.0/DropPocket-0.3.0-demo.mp4)　·　[版本说明和校验值](https://github.com/LXH060417/DropPocket/releases/tag/v0.3.0)　·　[English](docs/README.en.md)

<p>
  <img src="docs/media/selected.png" alt="三个独立口袋，五份来自不同文件夹的文件，其中三份已勾选" width="342">
  <img src="docs/media/zip.png" alt="深色模式下把选中的三项保存为 ZIP，可选保留相对来源目录" width="342">
</p>

## 先用样例试一次

1. 下载 `DropPocket-0.3.0-win-x64.zip`，完整解压到本地目录，双击 **DropPocket.exe**。适用 Windows 11 x64，自带 .NET 运行库。当前为未签名预发布版。GitHub 下方的 **Source code** 供开发使用。
2. 打开包内的“试用样例”。从 **01-设计** 拖入 `作品封面.png`，再从 **02-文档** 拖入 `交付清单.csv`。也可以按 `Ctrl+O` 选文件，或在资源管理器中复制后回到口袋按 `Ctrl+V`。
3. 点击文件行切换勾选。按住蓝色区域或已勾选的行，拖到 **03-接收位置**。也可以点 **复制到…**，直接选择这个文件夹。到目标位置核对两个副本。
4. 清单还在。点击 **打包 ZIP**，选一个新文件名。把两份 `交付说明.txt` 也收进来试试，重名的那一份会在包内自动加上编号。

> 口袋只在本次运行期间记住路径。要继续收集，请最小化或收为迷你口袋。**退出会清空所有口袋**，磁盘上的原件和已输出的副本都会保留。

## 整理与交付

| 想做的事 | 操作 |
| --- | --- |
| 区分不同交付 | 点 `+` 新建口袋，最多同时使用 9 个。点 `…` 可改名、换色或转移勾选记录。标签放不下时用向下箭头查看全部 |
| 核对文件来源 | 同一路径自动去重，同名文件分别标记。悬停查看路径，右键定位原件，拖行首六个圆点排序 |
| 暂时让出桌面 | 拖标题栏贴近屏幕左右边缘，移开鼠标后约 3 秒收起。悬停、单击或拖入即可展开。图钉控制置顶 |
| 保留整套资料 | 选择本地文件夹，等待大小统计完成。压缩包保留所选目录的内部结构和空文件夹。可额外保留相对来源目录 |
| 处理失效项 | 选中的文件消失时暂停本批。点“重选”找回原件，或取消勾选、移除该项。`F5` 重新检查并统计 |
| 取消选择 | 在系统窗口点“取消”、点 × 或按 `Esc`。如果窗口无响应，切回文件口袋，点击 **取消选择**，清单和勾选状态都会保留 |

<p>
  <img src="docs/media/manage.png" alt="管理口袋的名称、颜色与跨口袋转移" width="342">
  <img src="docs/media/picker.png" alt="文件选择窗口无响应时，切回文件口袋使用取消选择按钮" width="342">
</p>

## 快捷键

| 操作 | 快捷键 |
| --- | --- |
| 选择文件 / 文件夹 | `Ctrl+O` / `Ctrl+Shift+O` |
| 粘贴资源管理器中复制的项目 | `Ctrl+V` |
| 全选或取消全选 | `Ctrl+A` |
| 复制到文件夹 / 打包 ZIP | `Ctrl+S` / `Ctrl+Shift+Z` |
| 移除勾选记录 / 撤销最近一次移除 | `Delete` / `Ctrl+Z` |
| 新建 / 切换口袋 | `Ctrl+N` / `Ctrl+Tab` 或 `Ctrl+1` 至 `Ctrl+9` |
| 切换迷你模式 / 运行中全局唤出 | `Ctrl+M` / `Ctrl+Alt+P` |
| 偏好设置 / 帮助 / 复查来源 | `Ctrl+,` / `F1` / `F5` |
| 取消拖动、选择、排序或打包 | `Esc` |

全局快捷键被占用时可从托盘打开。偏好设置支持浅色、深色、跟随系统，也能关闭吸附、自动收起、托盘或全局快捷键。

<details>
<summary>查看更多界面</summary>

<p>
  <img src="docs/media/empty.png" alt="等待拖入的空口袋" width="320">
  <img src="docs/media/dark.png" alt="深色模式" width="320">
</p>
<p>
  <img src="docs/media/undo.png" alt="撤销误移除的记录" width="320">
  <img src="docs/media/missing.png" alt="选中的路径失效后暂停交付" width="320">
</p>
<p>
  <img src="docs/media/settings.png" alt="外观和桌面偏好设置" width="320">
  <img src="docs/media/mini.png" alt="只显示图标和数量的迷你口袋" width="76">
</p>
</details>

## 交付前请留意

- **文件夹按整体处理，包括隐藏项目。** 同时勾选文件夹与子项只交付一份。若清单里某个子项已取消勾选，上级文件夹仍勾选，复制和打包都会暂停。只发部分内容时请先取消勾选上级文件夹。移除清单记录不会改变目录内容。
- **来源可能变化。** 口袋指向路径上的当前内容，不能用作备份。文件夹有变动时先按 `F5`。保留相对来源目录可能暴露私人目录名，分享 ZIP 前请检查内容。
- **复制交给 Windows。** 仅请求复制。拖出时按 Shift 或 Alt 会取消本次拖出。重名、权限、进度和最终结果由系统处理，请在目标文件夹确认。ZIP 另走本地打包流程，不覆盖已有文件，不能保存到正在打包的目录内。
- **支持普通本地文件与文件夹。** 来源不支持磁盘根目录、网络位置、符号链接、重解析点、云端占位符和虚拟附件。主要接收端为 Windows 文件资源管理器。
- **本地使用。** 应用不需要账号，不上传清单，不采集遥测。仅按下粘贴快捷键时读取文件列表，忽略普通文字与剪切项。保存偏好时仅将显示和操作选项写到 `%LOCALAPPDATA%\LXH\DropPocket\preferences.json`。系统可能有自己的最近访问记录，运行组件可能解包至临时目录。

## 从源码运行

Windows x64 上使用 .NET 10 SDK。构建便携包另需 PowerShell 7，首次构建需要获取微软运行库。

```powershell
dotnet run --project src/DropPocket -c Release
dotnet run --project tests/DropPocket.Tests -c Release -- --shell
./tools/publish.ps1 -ShellTests
```

打包脚本在 `artifacts` 下生成便携目录、ZIP 和 SHA-256 校验文件，并从解压件检查启动。重复打包可用 `-OutputRoot` 指定新目录。

[测试范围与复测步骤](docs/verification.md)　·　[贡献指南](CONTRIBUTING.md)　·　[版本记录](CHANGELOG.md)　·　[快速上手](docs/快速上手.txt)

作者 **LXH**。代码与原创图标采用 [MIT 许可](LICENSE)。便携包的 `licenses` 目录另附微软运行库许可和第三方声明。本项目为独立的 Windows 实现，与其他平台的同名应用无关联。
