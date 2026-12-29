# DropPocket · 文件口袋

从不同文件夹收集文件，勾选后一起复制或打包。原件留在原处。

**[下载 Windows 便携版](https://github.com/LXH060417/DropPocket/releases/download/v0.4.0/DropPocket-0.4.0-win-x64.zip)**　·　[40 秒操作图解](https://github.com/LXH060417/DropPocket/releases/download/v0.4.0/DropPocket-0.4.0-demo.mp4)　·　[版本说明和校验值](https://github.com/LXH060417/DropPocket/releases/tag/v0.4.0)　·　[English](docs/README.en.md)

![空口袋与文件清单。普通文件只占一行，两份同名的作品封面分别显示来源](docs/media/overview.png)

## 第一次使用

下载 `DropPocket-0.4.0-win-x64.zip`，完整解压，双击 **DropPocket.exe**。适用 Windows 11 x64，自带 .NET 运行库。当前为未签名的公开测试版。

1. **收集**　从“试用样例”中的“01-设计”和“02-文档”各拖入一份文件，也可以用 `Ctrl+O` 选择，或复制后回到口袋按 `Ctrl+V`。
2. **核对**　点文件名切换勾选。重名时看右侧的来源。悬停可看完整路径，按 `Ctrl+D` 展开或收起所有路径摘要和大小统计。
3. **交付**　按住右下角的蓝色按钮拖到“03-接收位置”，也可以点 **复制到**，完成后到目标文件夹核对。需要附件时点 **打包** 保存为 ZIP。

**最小化保留清单，退出清空所有口袋。** 口袋只记路径，取用的是文件的当前内容。勾选整个文件夹会包含隐藏项。

## 功能在哪里

| 位置 | 可以做什么 |
| --- | --- |
| 左上角的名称 | 切换、新建或管理口袋。最多 9 个，各自保留勾选与撤销记录 |
| 选择文件旁的箭头 / 右上角 `+` | 添加文件夹、粘贴。已有文件时，`+` 也可以继续添加文件 |
| 右上角 `…` | 置顶、迷你模式、显示详情、复查、清空、偏好设置和帮助 |
| 文件行 | 悬停后拖左侧圆点排序，点右侧 × 移除。右键可定位或调整顺序 |
| 窗口边缘 | 拖动标题栏靠近屏幕左右边缘可停靠，鼠标移开约 3 秒后收起。悬停、点击或拖入可展开 |

<details>
<summary>查看详情模式、深色外观和口袋管理</summary>

<p>
  <img src="docs/media/details.png" alt="详情模式显示来源、大小和已选统计" width="325">
  <img src="docs/media/dark.png" alt="深色模式" width="325">
</p>
<p>
  <img src="docs/media/pockets.png" alt="名称下拉列表中的切换、新建和管理入口" width="325">
  <img src="docs/media/manage.png" alt="改名、换色和转移所选记录" width="325">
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
