# 贡献指南

开发环境为 x64 Windows、.NET Framework 4.8 和 PowerShell。使用干净的源码目录，先执行测试，最后构建。测试脚本会重建 bin 中的主程序。

```powershell
pwsh -NoProfile -File ./test.ps1
pwsh -NoProfile -File ./build.ps1
```

- C# 代码保持系统编译器支持的 C# 5 语法。项目文件采用 UTF-8，PowerShell 脚本保留 BOM。
- 布局计算见 Engine.cs，Shell 交互见 Shell.cs，连续运动与试播见 Flight.cs，桌面绘制与显示保护见 DesktopMotion.cs 和 MotionGuard.cs，应用图标及标题栏见 Visuals.cs，状态持久化见 State.cs，主要界面见 MainWindow.cs 与 LayoutView.cs。
- 命令参数解析和同会话通信见 RestoreCommand.cs，命令注册与升级见 CommandAlias.cs，控制台入口见 CommandLauncher.cs。图标预览见 PreviewIcons.cs。测试使用临时命令目录、模拟布局与模拟 PATH。公开截图只使用演示数据。
- 每次修改附带可复现的模拟用例。默认测试不读取实际桌面图标，不安装程序。请勿在 CI 中启用 -ReadDesktop 或运行安装器进行实际安装。
- 涉及屏幕变化时至少覆盖双屏上下排列、负坐标、单屏回退和空间不足。移动图标的逻辑需保留原布局校验、异常中止与撤销路径。
- 变更数据结构时验证旧数据兼容性。不要提交用户布局、真实截图、安装目录、构建产物、私钥或本地工具配置。

请先阅读 [隐私说明](PRIVACY.md)。项目采用 [MIT 许可证](LICENSE)。请确认你有权提交所有贡献内容。
