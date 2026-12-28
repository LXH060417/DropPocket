# DropPocket · 文件口袋

把分散在几个文件夹里的文件收进一个置顶小窗，选好后一起复制出去。为 Windows 11 x64 设计。

**[下载便携版 ZIP](https://github.com/LXH060417/DropPocket/releases/download/v0.1.0/DropPocket-0.1.0-win-x64.zip)**　·　[操作图解视频](https://github.com/LXH060417/DropPocket/releases/download/v0.1.0/DropPocket-0.1.0-demo.mp4)　·　[版本说明与校验值](https://github.com/LXH060417/DropPocket/releases/tag/v0.1.0)　·　[English](docs/README.en.md)

<p>
  <img src="docs/media/empty.png" alt="把文件拖入空口袋" width="345">
  <img src="docs/media/selected.png" alt="不同来源的五份文件。三份已勾选，同名文件单独标记" width="345">
</p>

## 先试一次

1. 下载上面的 ZIP，完整解压到本地目录。双击 **DropPocket.exe**。运行库已经随包提供，无需安装 SDK 或额外的 .NET。当前预发布版没有代码签名。
2. 打开压缩包自带的“试用样例”。从“01-设计”拖入 `作品封面.png`，再从“02-文档”拖入 `交付清单.csv`。也可以按 `Ctrl+O` 选择。
3. 确认两个文件都已勾选，按住底部蓝色区域拖到“03-接收位置”。不方便拖动时，点 **复制到…** 或按 `Ctrl+S`，选择该文件夹。
4. 在目标文件夹核对两个副本。原件和清单都保留，可以继续分批复制。清空口袋或关闭应用不会删除你的文件。

GitHub 自动提供的 **Source code** 压缩包是开发源码。直接试用时请下载名称中带 **win-x64** 的便携包。

## 用起来有什么区别？

- **不必再建中转目录。** 口袋只在内存保存路径。相同路径重复拖入会去重，不同文件夹的同名文件分开列出。悬停查看完整路径。
- **想拖就拖，也可以纯键盘操作。** 按住已勾选的文件行或蓝色区域拖出，或直接选择接收目录。两种方式都只请求 Windows 复制。
- **误移除可以撤销。** 点提示里的“撤销”或按 `Ctrl+Z`，恢复最近一次移除的记录、顺序和勾选状态。主动清空或退出会丢弃这个撤销机会。
- **少一份就先停下。** 复制前会复查所有已选路径。有失效项时，整批暂缓，点“重选”指定新文件，也可以取消勾选或移除失效项。

<p>
  <img src="docs/media/undo.png" alt="从提示栏恢复被移除的文件记录" width="345">
  <img src="docs/media/missing.png" alt="文件失效时先标记并暂停，防止部分交付" width="345">
</p>

## 快捷键

| 操作 | 快捷键 |
| --- | --- |
| 添加本地文件 | Ctrl+O |
| 全选或取消全选 | Ctrl+A |
| 选择接收文件夹 | Ctrl+S |
| 移除勾选项的记录 | Delete |
| 撤销最近一次移除 | Ctrl+Z |
| 复查路径 | F5 |
| 显示帮助 | F1 |
| 取消拖动、关闭弹层 | Esc |

拖动标题栏移动窗口，拖动边缘改变大小。图钉切换置顶状态。最小化会保留清单，关闭即清空。

## 边界与隐私

- 支持本地普通文件，主要接收程序是 Windows 文件资源管理器。目录、网络位置、符号链接、被标记为重解析点的路径、离线云占位符及虚拟附件可能被拒绝。请先将文件另存到普通本地目录。
- 拖动时按 Shift 或 Alt 会取消拖出。重名冲突、磁盘空间、权限或中途取消等情况由 Windows 处理。程序不会根据拖放返回值声称“复制成功”。第三方接收端未纳入本版兼容范围。
- 口袋里的路径指向原件的当前内容。如果原件被改写，再次复制会得到新的内容。DropPocket 不提供备份。系统开始复制后，外部文件仍可能变化。
- 没有账号、联网同步、遥测或路径历史文件。仅在本次会话内保存清单和最近一次移除的记录。Windows 的文件对话框和系统本身可能另有记录。自包含运行库可能按需解压到系统临时目录。

## 从源码运行

在 Windows x64 安装 .NET 10 SDK，进入源码目录。

```powershell
dotnet run --project src/DropPocket -c Release
```

运行常规测试或追加 Windows Shell 文件夹接收测试。测试只创建临时样例，不需要个人文件。

```powershell
dotnet run --project tests/DropPocket.Tests -c Release
dotnet run --project tests/DropPocket.Tests -c Release -- --shell
```

使用 PowerShell 7 构建便携包，并从解压件做启动检查。首次构建需要获取微软运行库。默认输出在 `artifacts`，重复打包可另给 `-OutputRoot` 指定空目录。

```powershell
./tools/publish.ps1 -ShellTests
```

详细内容见[测试范围与复测步骤](docs/verification.md)、[贡献指南](CONTRIBUTING.md)和[版本记录](CHANGELOG.md)。

作者 **LXH**。项目代码与原创图标采用 [MIT 许可](LICENSE)。运行包内的 `licenses` 目录另附微软运行库许可及第三方声明。本项目是独立的 Windows 实现，与同名的其他平台软件没有关联。
