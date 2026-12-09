# 清润护眼

清润护眼是一款轻量、可逆的 Windows 全局护眼配色工具。它通过 Windows Gamma Ramp 调整整个桌面的显示色彩，菜单、窗口、浏览器和其他桌面应用会同步呈现更柔和的色调。

当前稳定版本：`1.1.2`

项目主页：[github.com/laruila/qingrun-eyecare](https://github.com/laruila/qingrun-eyecare)  
发布下载：[GitHub Releases](https://github.com/laruila/qingrun-eyecare/releases)

![清润护眼界面](docs/screenshot.jpg)

## 项目来源

**本项目是独立开发的，不是 OpenCareEyes 源码的修改版。** 开发时参考了用户提出的护眼需求和 OpenCareEyes 的产品方向，但没有复制或修改 OpenCareEyes 的源代码、资源或二进制文件。实现使用 C# WinForms 与 Windows Gamma Ramp API 从零编写。

## 主要特性

- 11 种舒适内置配色，另有自定义取色，界面共 12 个配色入口。
- 豆沙绿、鼠尾草、森林晨雾、薄荷青、橄榄纸、青瓷、暖沙、杏仁、淡玫瑰、雾蓝、竹影。
- 20% 到 90% 柔和强度，支持快速连续切换。
- 应用状态立即显示在程序窗口内，不使用会排队延迟的系统气泡通知。
- 支持多显示器，应用前先读取所有可用显示器的原始曲线。
- 支持托盘操作和全局快捷键。
- 异常退出后的下一次启动自动恢复原始显示色彩。
- 不写注册表，不修改 Windows 主题、壁纸、服务、启动项或计划任务。
- 不请求管理员权限，不联网，不收集个人数据。

## 快速使用

仓库内已提供预编译版本 `release\清润护眼.exe`。下载发布包后：

1. 双击 `清润护眼.exe`。
2. 选择配色并调整柔和强度。
3. 点击“应用此配色”。
4. 需要恢复时点击“恢复原色”。

快捷键：

- `Ctrl + Alt + Shift + G`：应用当前选择。
- `Ctrl + Alt + Shift + R`：恢复原始显示色彩。

关闭主窗口时，如果色彩仍在生效，程序会留在系统托盘。请使用托盘菜单中的“退出并恢复”彻底退出。

## 安全与恢复

程序只调用 `GetDeviceGammaRamp` 和 `SetDeviceGammaRamp` 临时调整显示输出。第一次修改显示色彩前，程序会把原始曲线写入：

```text
%LOCALAPPDATA%\QingRunEyeCare\rescue.dat
```

恢复成功并读回验证后，程序还会确认恢复记录已被删除。只有曲线恢复和记录清理都成功，才视为完整恢复；删除失败时会继续保持“待恢复”并允许重试。如果程序崩溃、断电或被强制结束，下次启动会优先读取该文件并恢复原始曲线。

也可以在命令行执行：

```powershell
.\QingRunEyeCare.exe --restore --silent
```

如果没有需要恢复的色彩，该命令会安全返回成功。

> 部分 HDR 显示器、远程桌面会话、虚拟显示器或显卡驱动可能拒绝 Gamma Ramp 修改。程序会检测失败并自动回滚，不会为了成功而强改系统设置。

## 诊断与自检

诊断只读取并写回当前曲线，不改变视觉颜色：

```powershell
.\QingRunEyeCare.exe --diagnose --silent --output diagnostic.txt
```

完整自检会短暂切换全部预设，并验证最终恢复：

```powershell
.\QingRunEyeCare.exe --self-test --silent --output self-test.txt
```

退出代码 `0` 表示成功，`2` 表示检测或功能失败，`3` 表示结果文件写入失败。

## 从源码构建

系统要求：

- Windows 10 或 Windows 11。
- Windows 自带的 .NET Framework 4.8。
- PowerShell 5.1。

在项目目录运行：

```powershell
.\build.ps1
```

输出文件：

```text
dist\QingRunEyeCare.exe
```

验证脚本：

```powershell
.\tests\verify.ps1
```

最近一次完整测试环境与结果见 `TESTING.md`。

## SHA256

`SHA256.txt` 保存发布 EXE 的 SHA256 指纹。SHA256 不是密码或加密，它用于确认文件内容没有在下载或传输过程中被改变。PowerShell 校验方法：

```powershell
Get-FileHash .\清润护眼.exe -Algorithm SHA256
```

计算结果应与 `SHA256.txt` 中的值完全一致。

## 已知限制

- 本程序改变的是整屏输出色彩，不修改 Windows 个性化中的强调色或菜单主题值。
- 是否生效取决于显卡驱动和显示器是否接受 Gamma Ramp。
- 某些独占全屏游戏、受保护视频内容或 HDR 模式可能不受影响。
- 本程序没有代码签名证书，首次运行可能出现 Windows SmartScreen 提示；请先核对 SHA256。

## 许可证

MIT License，详见 `LICENSE`。

