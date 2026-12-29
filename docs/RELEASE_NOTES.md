# 猫猫光标 · Windows 自定义猫咪版 v1.6.0-custom

> 轻量级 Windows 原生桌面宠物：支持多猫管理、本地照片取色、16 种体型、10%–100% 透明度、可选猫咪音效、开机自启与云端自动编译发布。

## v1.6.0 极致瘦身

- **体积直降 94%+（从 17.7 MiB 瘦身至 ~1 MiB）**：不再在安装包内塞入 17 MB 的预烘焙动作表，改用约 **83.5 KB** 的压缩运行时骨架 `rig.bin` + Windows 系统自带的 `chakra.dll` 按需实时算图并缓存，比 macOS 原版更小巧，同时 100% 保留 16 种体型、照片取色、猫咪音效与全部动作。
- **修复与稳定性**：包含 v1.5.1 对右键托盘快捷面板与进入设置卡死/闪退的彻底修复。

## v1.5.0 更新亮点

- **GitHub Actions 云端自动编译发布**：由 `windows-latest` 自动完成 MSVC C++ + WPF 编译、全套回归测试与 60 FPS 基准验证，并自动生成 `SHA256SUMS.txt`。
- **开机自启 & 10%–100% 透明度**：在「桌面设置」中一键开启登录自启，自由调节小猫本体透明度（红点与毛线球保持清晰）。
- **可选猫咪叫声音效**：内嵌轻量本地 WAV 音效，可在托盘快捷面板或设置页一键开关（默认关闭，带冷却时间不吵人）。
- **照片取色升级**：新增边缘背景过滤，能更好地区分黑猫/奶牛、雪白、可可棕、银灰虎斑与橘白猫。
- **界面文案更通用**：程序弹窗与快捷面板标题统一为「猫猫光标」，并完整兼容老版本存档。

## 界面与效果预览

<p align="center">
  <img src="https://github.com/zaoqidechoer/CatCursor/blob/main/Assets/screenshots/editor.png?raw=true" width="720" alt="自定义猫咪工作区">
</p>
<p align="center">
  <img src="https://github.com/zaoqidechoer/CatCursor/blob/main/Assets/screenshots/desktop.png?raw=true" width="440" alt="桌面设置：透明度、音效与开机自启">
  <img src="https://github.com/zaoqidechoer/CatCursor/blob/main/Assets/screenshots/variants.png?raw=true" width="440" alt="多种花色与体型组合">
</p>

## 下载与校验

- **发布包**：`JiuJiu-Windows-x64.zip`（含 `JiuJiu.exe`、`JiuJiu.Settings.exe`、`README.md`、`LICENSE`）
- **SHA-256 校验值**（详见附件 `SHA256SUMS.txt`）：
  ```text
  0000000000000000000000000000000000000000000000000000000000000000
  ```
- 下载后可在 PowerShell 中核对哈希：
  ```powershell
  Get-FileHash .\JiuJiu-Windows-x64.zip -Algorithm SHA256
  ```

## 使用提醒

- 解压后请将 `JiuJiu.exe` 与 `JiuJiu.Settings.exe` 放在**同一目录**运行。
- 本发布包未进行商业代码签名，若 Windows Defender 弹出提示，请核对上方 SHA-256 校验值后再运行。
- 本地存档位于 `%LOCALAPPDATA%\CatCursor.JiuJiu`（`coat.txt`、`cats.txt`、`preferences.txt`），完全兼容旧版。
- 若两个进程同时被强行结束导致系统指针未恢复，请在程序目录执行 `.\JiuJiu.exe --restore` 或在 `Win + R` 中运行 `main.cpl` 重新应用指针方案。

---

基于 [`SpaceX-Vision/CatCursor`](https://github.com/SpaceX-Vision/CatCursor)（`f493f46`）开发，沿用 **MIT License**。
