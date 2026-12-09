# 测试记录

## 测试环境

- 日期：2026-12-09
- 验收版本：1.1.2
- 系统：Windows 11 专业版，10.0.26100，64 位
- 显卡：Intel UHD Graphics 630，驱动 31.0.101.2140
- 显示：1920 x 1080，单显示器
- .NET Framework：Windows 自带 4.8
- 编译：`build.ps1`，C# 4 级警告，0 个警告，0 个错误

## 自动测试

```text
PASS: 1 display(s), gamma read/write verified without visual change.
PASS: 1 display(s), gamma read/write verified without visual change.
PASS: 12 presets, 36 gamma updates, final restore and cleanup verified.
PASS: diagnostic, full self-test, process cleanup and rescue cleanup verified.
```

覆盖内容：

- Gamma Ramp 读取、写回和读回验证。
- 11 个内置配色与 1 个自定义配色。
- 36 次连续颜色更新。
- 最终恢复、进程退出和 `rescue.dat` 清理。

## 图形界面与异常路径

- 初始界面、已启用界面和恢复界面截图检查通过。
- 从发送应用到恢复文件可见约 2 ms，主窗口状态同步更新。
- 20 次连续应用调用总耗时约 273 ms。
- 主窗口运行时执行外部 `--restore` 成功，退出代码 0。
- 无色彩效果时执行 `--restore` 返回 0，安全幂等。
- 第二实例唤醒第一实例成功，第二实例退出代码 0。
- 强制结束进程后存在恢复文件；重新启动后自动恢复并清理成功。
- 正常关闭后无残留进程，无残留恢复文件。
- 使用一个不存在的显示器标识验证恢复保护：返回失败且不会误判全屏恢复完成。
- 恢复记录清理增加短重试；删除失败时会保持待恢复状态，并阻止新色彩覆盖旧基线。
- 恢复结果现在同时要求曲线读回一致和恢复记录删除成功，外部恢复会返回真实退出码。
- 专项占用测试通过：恢复记录被独占锁定时返回失败，释放锁定后重试删除成功。
- 自定义颜色对象在界面卡片和托盘菜单间保持一致，不再出现托盘应用旧色的问题。
- 显示器数量或设备集合与恢复基线不一致时，拒绝继续应用并保留安全恢复记录。
- 全局快捷键仅能注册一部分时，会主动释放已注册项，不留下半可用状态。

## 静态安全审查

源码扫描确认不存在以下调用：

- 注册表写入 API。
- `RunOnce` 或启动项写入。
- 服务创建、服务控制或计划任务。
- 系统 Hook。
- HTTP 下载或 Web 客户端。
- 系统气泡通知。

可执行文件未请求管理员权限，未签名。SHA256 见发布目录中的 `SHA256.txt`。

## 防病毒软件说明

测试机安装了奇安信天擎，Windows Defender 实时保护处于关闭状态。调用 Windows Defender 自定义扫描返回 `0x80004005`，因此不能声称 Defender 扫描通过。程序不联网，源码完整开放，可通过 SHA256 和源码复核完整性。

