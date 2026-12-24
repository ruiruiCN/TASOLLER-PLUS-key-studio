# TASOLLER PLUS key studio

把 TASOLLER PLUS 的 16 格滑条分成 **1K 到 16K**，每个区绑定一个键，并分别设置常亮色和按下色。为不同游戏保存独立方案，切回来就能继续用。

**[下载 Windows 玩家版](https://github.com/ruiruiCN/TASOLLER-PLUS-key-studio/releases)**　·　[图文上手](docs/使用指南.md)　·　[更新记录](CHANGELOG.md)　·　[反馈问题](https://github.com/ruiruiCN/TASOLLER-PLUS-key-studio/issues/new/choose)

![5K 方案把滑条从左到右分为蓝、绿、橙、紫、粉五个区，分别映射 D、F、空格、J、K。](docs/images/window.png)

## 第一次使用

1. 在 [Releases](https://github.com/ruiruiCN/TASOLLER-PLUS-key-studio/releases) 展开 **Assets**，下载文件名以 `-windows-x86.zip` 结尾的玩家包。完整解压后运行 `TslpStudio.exe`。64 位 Windows 也可运行。
2. 将手台设为 **WinUSB 模式**，退出 TASOLLER Options 和其他占用手台的程序。看到「已连接 · WinUSB」后，轻点各区，确认灯光按下变色、松开恢复。
3. 点左上角「我的方案」改名，点旁边的「5K」选键数，点「自定义分区」调整每个区占几格。键名和两排色块都可以点。
4. 在「按键自检」里试一下。默认 5K 同时按第 1、2 格，D 只增加一次。按第 4、5 格，F 也只增加一次。
5. 把游戏轨道绑定到相同键位，点击「启动映射」。可以先启动映射，再打开游戏。按 **F8** 或点「停止映射」结束。

> **全局模式会把输入发给当前前台窗口。** 切到聊天窗口前请停止映射。也可以在「输入设置」中选定一个游戏的 EXE，限制输出范围。

## 常用初始方案

| 键数 | 16 格从左到右的分配 | 按键顺序 |
| --- | --- | --- |
| 3K | 5 / 6 / 5 | F · 空格 · J |
| 4K | 4 / 4 / 4 / 4 | D · F · J · K |
| 5K | 3 / 3 / 4 / 3 / 3 | D · F · 空格 · J · K |
| 6K | 3 / 2 / 3 / 3 / 2 / 3 | S · D · F · J · K · L |
| 7K | 2 / 3 / 2 / 2 / 2 / 3 / 2 | S · D · F · 空格 · J · K · L |
| 8K | 每区 2 格 | A · S · D · F · J · K · L · 分号 |

同一区内多指同时触摸、按住或滑动只按下一个键。不同区域支持同时按下。可调整触发阈值、防连触时间和边界防蹭，也可以单独翻转触摸或灯光方向。

<details>
<summary>查看 8K 与 16K 布局</summary>

![8K 的八个分区各占两格](docs/images/eight.png)

![16K 的每一格都有独立键位和灯色](docs/images/layout16.png)

</details>

## 兼容性与数据

- 建议使用 Windows 10 或 11、.NET Framework 4.8 和支持 WinUSB 的 TASOLLER PLUS。程序使用系统 WinUSB 接口，无需游戏 DLL，也不会安装驱动或改写固件。
- 支持滑条触摸与滑条灯光。空中感应和侧灯自定义尚未支持。游戏对模拟键盘输入的支持各不相同，请遵守游戏规则。
- 配置保存在 `%LOCALAPPDATA%\TslpStudio\profiles.xml`。沿用旧版目录，首次运行也会尝试迁移旧 5K 设置。通过「方案库 → 导出当前」分享单套方案，可移除本机的游戏路径。
- 程序启动时不会发送按键。测试版未做代码签名，请从本仓库获取并核对 `SHA256SUMS.txt`。反馈需由玩家主动提交。

## 从源码构建

在 Windows PowerShell 5.1 或 PowerShell 7 中进入项目根目录，使用系统 .NET Framework 的 C# 编译器构建。无需安装额外 NuGet 包。

```powershell
.\build.ps1 -Test -Screenshots
.\package.ps1
```

第一条命令运行离线测试并在 `build\screenshots` 生成界面预览。第二条命令重新编译，运行测试，生成并解压校验 `dist` 中的玩家包。详见[开发与版本管理](CONTRIBUTING.md)。

## 许可

[MIT License](LICENSE) © 2026 ruiruiCN。非官方玩家工具，与设备厂商及游戏发行商无隶属关系。
