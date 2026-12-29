# 猫猫光标 · Windows 自定义猫咪版 v1.4.0-custom

> 可按你家猫咪的照片自动取色，支持多猫管理、分区调色、异瞳、项圈铃铛与 16 种体型轮廓的轻量级 Windows 原生桌面宠物。

## 本次发布亮点

- **多猫自定义工作区**：在 `JiuJiu.Settings.exe` 中新建、复制、重命名与管理多只猫咪，支持六种动作实时预览（坐下、奔跑、拍爪、翻滚、转圈、睡觉）。
- **本地照片取色 & 精细捏猫**：拖入 JPG / PNG / BMP 照片即可在**本机**估算毛色与花纹；支持毛色、虎斑深浅、白围脖、白鼻梁、鼻子、耳内、左右眼异瞳、四爪独立配色，以及项圈与铃铛。
- **16 种体型自由组合**：支持「标准 / 圆润」「短毛 / 蓬松」「尖耳 / 圆耳」「长尾 / 短尾」自由搭配，全部 25,408 个姿势均通过解码与视觉对齐校验。
- **圆润体型与花纹全面修复**：
  - 修复白围脖在背面/侧背面视角透到后背的穿帮；
  - 修复圆润与蓬松体型虎斑被身形遮挡的问题，避免条纹切碎白袜子；
  - 优化圆润体型行走时的肚子高度与四肢间距，改用 3D 椭球投影绘制四爪白袜子。
- **保留系统箭头 & 快捷托盘面板**：右键托盘图标即可一键切换猫咪、调整尺寸或在「激光红点」与「保留系统箭头」之间切换。
- **超轻量原生构建**：双 EXE 合计仅 **17.2 MiB**（压缩包 **16.8 MiB**），无需 WebView2 或额外运行库；合成基准实测 **58.8 FPS**，睡眠自动降至 10 FPS。

## 界面与效果预览

<p align="center">
  <img src="https://github.com/zaoqidechoer/CatCursor/blob/main/Assets/screenshots/editor.png?raw=true" width="720" alt="自定义猫咪工作区">
</p>
<p align="center">
  <img src="https://github.com/zaoqidechoer/CatCursor/blob/main/Assets/screenshots/variants.png?raw=true" width="440" alt="多种花色与体型组合">
  <img src="https://github.com/zaoqidechoer/CatCursor/blob/main/Assets/screenshots/tray.png?raw=true" width="210" alt="Win32 快捷托盘面板">
</p>

## 下载与校验

- **发布包**：`JiuJiu-Windows-x64.zip`（`17,610,402` 字节）
- **包含文件**：
  - `JiuJiu.exe`（`17,782,784` 字节）
  - `JiuJiu.Settings.exe`（`231,936` 字节）
  - `README.md`
  - `LICENSE`
- **SHA-256 校验值**：
  ```text
  80F16789B432F02A0CB0043E10564E87F90DF04837D9910EC9BC4288250F18E2
  ```
- 下载后可在 PowerShell 中运行以下命令核对哈希：
  ```powershell
  Get-FileHash .\JiuJiu-Windows-x64.zip -Algorithm SHA256
  ```

## 测试与验证结果

- `JiuJiu.Settings.exe --test`：全部检查通过（`OK`），包含背面无白围脖、圆润/蓬松体型虎斑可见性、16 种体型 25,408 姿势验证与多猫存档读写测试。
- `JiuJiu.exe --self-test`：全部动作与皮肤切换检查通过（`OK`），10 秒性能基准实测 **58.81 FPS**（`589 frames / 10.0153s`）。

## 使用提醒

- 解压后请将 `JiuJiu.exe` 与 `JiuJiu.Settings.exe` 放在**同一目录**运行。
- 本发布包未进行代码签名，若 Windows Defender 弹出提示，请核对上方 SHA-256 校验值后再运行。
- 存档位于 `%LOCALAPPDATA%\CatCursor.JiuJiu`（`coat.txt`、`cats.txt`、`preferences.txt`），从极早期版本升级前建议先备份该目录。
- 若两个进程同时被强行结束导致系统指针未恢复，请在程序目录执行 `.\JiuJiu.exe --restore` 或在 `Win + R` 中运行 `main.cpl` 重新应用指针方案。

---

基于 [`SpaceX-Vision/CatCursor`](https://github.com/SpaceX-Vision/CatCursor)（`f493f46`）开发，沿用 **MIT License**。
