# 开发与版本管理

## 本地构建

在 Windows 10 或 11 上安装 .NET Framework 4.8，使用 Windows PowerShell 5.1 或 PowerShell 7。编译器来自系统的 `Microsoft.NET\Framework\v4.0.30319` 目录。生成的 x86 程序可以在 64 位 Windows 上运行。

```powershell
git clone https://github.com/ruiruiCN/TASOLLER-PLUS-key-studio.git
Set-Location TASOLLER-PLUS-key-studio
.\build.ps1 -Test -Screenshots
.\package.ps1
```

- `build\standalone\TslpStudio.exe` 是本地编译的主程序。发布包还包含帮助文件和许可证。
- `-Test` 使用模拟输入，覆盖分区、颜色、边界、长按、重复触摸、方案保存及断开松键。
- `-Screenshots` 在离线环境逐一渲染 1K 到 16K，生成 5K、8K 和 16K 截图到 `build\screenshots`。检查后再更新 `docs\images`。
- `.\build.ps1 -HardwareTest` 需要 x64 Windows 和处于 WinUSB 模式的手台。它会改变灯光、打开接收窗口并模拟按键，测试期间请保持测试窗口在前台，不操作键盘或手台。测试配置单独写在 build 下。

## 代码结构

| 位置 | 职责 |
| --- | --- |
| `src/Main.xaml`、`App.cs` 和对话框 | WPF 界面、分区编辑、配色和自检 |
| `src/Library.cs`、`Schemes.cs` | 方案库、迁移、备份和导入导出 |
| `src/Panel.cs` | 16 列触点、分区、边界防蹭、去抖和灯光排列 |
| `src/Device.cs`、`DirectUsb.cs` | 独立进程中的 WinUSB 通信 |
| `src/Engine.cs`、`Keyboard.cs` | 帧处理、前台检查、键盘输出和异常释放 |

## 提交改动

从 `main` 创建分支，每次提交专注一项改动。修复输入问题时请加入最短的触摸序列和预期按键事件。提交前运行离线测试和 `git diff --check`。合并请求中请区分模拟、自检、实机和具体游戏的测试结果。

请勿提交构建目录、游戏文件、第三方 DLL、个人配置或含本机路径的日志。公开的截图仅保留程序窗口，并检查方案名和目标路径。

## 发布新版本

1. 更新根目录的 `VERSION` 与 `CHANGELOG.md`。预发布依次使用 `2.0.0-beta.1`、`2.0.0-beta.2` 或 `2.0.0-rc.1` 等版本号，稳定版使用 `2.0.0`。版本文件不带 v，Git 标签带 v。
2. 确认要发布的改动都已提交，工作区干净。检查标签名称、程序文件属性以及内嵌说明中的版本一致。

```powershell
$tag = 'v' + (Get-Content -LiteralPath VERSION -Raw).Trim()
git status --short
.\package.ps1 -Tag $tag
Get-Content -LiteralPath dist\SHA256SUMS.txt
```

3. 在干净目录复核 ZIP，确认只有程序、快速上手、图文说明、反馈模板和许可证。解压程序后再测试。
4. 为通过验证的提交创建带注释的标签，推送 `main` 和该标签。在 GitHub Releases 中选择这个标签，上传对应的 Windows ZIP 和 `SHA256SUMS.txt`。测试版勾选 **Pre-release**。GitHub 会附上标签对应的源码。
5. 下载发布页的 ZIP，与发布时保存的 SHA-256 比对。新修复递增版本号并创建新标签，保留已发布版本的文件和历史。

编译器与压缩包会写入时间信息，重新构建后校验值可能不同。比对时使用同一发布页提供的校验文件。
