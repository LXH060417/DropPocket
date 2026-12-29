# DropPocket · 文件口袋

从不同文件夹收集文件，勾选后一起复制或打包。原件留在原处。

**[下载 Windows 便携版](https://github.com/LXH060417/DropPocket/releases/download/v0.5.0/DropPocket-0.5.0-win-x64.zip)**　·　[28 秒操作图解](https://github.com/LXH060417/DropPocket/releases/download/v0.5.0/DropPocket-0.5.0-demo.mp4)　·　[版本说明和校验值](https://github.com/LXH060417/DropPocket/releases/tag/v0.5.0)　·　[English](docs/README.en.md)

![空口袋与文件清单。普通文件只占一行，两份同名的作品封面分别显示来源](docs/media/overview.png)

## 先试一次

下载 `DropPocket-0.5.0-win-x64.zip`，完整解压后运行 **DropPocket.exe**。Windows 11 x64 公开测试版，自带 .NET 运行库，未做代码签名。

1. **收集**　拖入文件或文件夹。也可以点空口袋选文件，或用右上角的 `+` 添加更多项目。
2. **勾选**　点击文件名切换勾选。`3 / 5` 表示共五项，已选三项。重名时看右侧来源，按 `Ctrl+D` 查看路径摘要和大小。
3. **交付**　按住 **拖出** 按钮拖到目标文件夹。单击同一按钮可选 **复制到…** 或 **打包 ZIP…**。

**最小化保留清单，退出会清空所有口袋。** 口袋只记路径。勾选整个文件夹时会包含隐藏项。

<details>
<summary>从 v0.4 升级后，功能在哪里？</summary>

| 位置 | 操作 |
| --- | --- |
| 左上角口袋图标 | 切换、新建或管理口袋。最多 9 个 |
| 右上角 `+` | 添加文件、文件夹，粘贴已复制的项目 |
| 右上角 `…` | 置顶、迷你模式、详情、复查、撤销、清空、设置和帮助 |
| 文件行 | 悬停看完整路径，拖左侧圆点排序，点右侧 × 移除。右键可定位或调整顺序 |
| 左下角数字 | 已选数 / 总数，点击全选或取消全选 |
| 右下角蓝色按钮 | 按住拖出，单击复制到文件夹或打包 ZIP |
| 屏幕边缘 | 拖动标题栏停靠。移开鼠标约 3 秒收起，悬停、点击或拖入可展开 |

<p>
  <img src="docs/media/actions.png" alt="单击拖出按钮选择复制位置或打包 ZIP" width="324">
  <img src="docs/media/details.png" alt="按 Ctrl+D 核对路径与大小" width="324">
</p>
<p>
  <img src="docs/media/pockets.png" alt="从左上角切换和管理口袋" width="324">
  <img src="docs/media/dark.png" alt="深色外观" width="324">
</p>

</details>

<details>
<summary>常用快捷键</summary>

| 操作 | 快捷键 |
| --- | --- |
| 添加文件 / 文件夹 / 粘贴复制的项目 | `Ctrl+O` / `Ctrl+Shift+O` / `Ctrl+V` |
| 显示或隐藏详情 / 检查来源 | `Ctrl+D` / `F5` |
| 全选或取消全选 / 移除记录 / 撤销移除 | `Ctrl+A` / `Delete` / `Ctrl+Z` |
| 复制到 / 打包 ZIP | `Ctrl+S` / `Ctrl+Shift+Z` |
| 新建口袋 / 管理当前口袋 | `Ctrl+N` / `F2` |
| 切换口袋 | `Ctrl+Tab` 或 `Ctrl+1` 至 `Ctrl+9` |
| 迷你口袋 / 唤出正在运行的程序 | `Ctrl+M` / `Ctrl+Alt+P` |
| 偏好设置 / 帮助 / 取消当前操作 | `Ctrl+,` / `F1` / `Esc` |

</details>

<details>
<summary>交付、取消与隐私</summary>

- 只支持普通本地文件和文件夹。来源不支持磁盘根目录、网络位置、符号链接、重解析点、云端占位符及虚拟附件。主要接收端为 Windows 文件资源管理器。
- 拖出只请求 Windows 复制。拖出时按 Shift 或 Alt 会取消。重名、权限、进度和最终结果由系统处理。文件可能变化，请自行备份并核对副本。
- 同一路径去重。勾选整个文件夹与其中的文件只交付一份。若清单里一个子项已取消勾选，上级文件夹仍勾选，复制和打包会暂停。只发部分内容请取消勾选上级文件夹。移除记录不改变目录内容。
- 选中的文件失效时整批暂停，可重选来源或取消勾选。按 `F5` 重新统计。文件选择窗口无响应时，切回口袋点击 **取消选择**。
- ZIP 内的重名项目自动编号，已选文件夹内部的结构和空目录保留。附加的相对来源目录可能包含私人目录名。ZIP 不能保存到正在打包的目录内，也不会覆盖已有文件。
- 清单、口袋名、撤销记录和详情模式都只在本次运行中保留。保存偏好时写入 `%LOCALAPPDATA%\LXH\DropPocket\preferences.json`。没有账号、同步或遥测。只在发起粘贴时读取文件列表，忽略文字和剪切项。Windows 可能有自己的访问记录，运行组件可能解包至临时目录。

</details>

## 开发

Windows x64、.NET 10 SDK、PowerShell 7。首次打包需要获取微软运行库。

```powershell
dotnet run --project src/DropPocket -c Release
dotnet run --project tests/DropPocket.Tests -c Release -- --render artifacts/screens
./tools/publish.ps1 -ShellTests
```

脚本生成便携目录、ZIP 和 SHA-256 校验文件。用 `-OutputRoot` 指定新目录，`-NoLaunch` 跳过启动便携程序的检查。GitHub 发布页的 **Source code** 供开发使用。

[测试和复测步骤](docs/verification.md)　·　[贡献指南](CONTRIBUTING.md)　·　[版本记录](CHANGELOG.md)　·　[快速上手](docs/快速上手.txt)

作者 **LXH**。源代码与原创图标采用 [MIT 许可](LICENSE)。便携包的 `licenses` 目录附微软运行库许可和第三方声明。本项目是独立的 Windows 实现，与其他平台的同名应用无关联。
