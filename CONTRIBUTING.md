# 参与贡献（Contributing）

欢迎为 **CatCursor · Windows 自定义猫咪版** 提交 Bug 修复、性能优化或新的外观搭配！

## 目录结构

- `Windows/JiuJiu/`：Windows 自定义猫咪编辑器（WPF / C#）与 16 种体型动画烘焙脚本（`bake.cjs`、`paths.cjs`、`Checks.cs`）。
- `Windows/native/`：Windows 原生 C++ / Win32 桌宠主程序（`main.cpp`、`photo.h`、`graphics.h`、`quick_panel.h`、`pack.cpp` 等）。
- `Resources/`：上游共享的猫咪骨骼动作与毛线球脚本（`cat.js`、`yarn.js`）。
- `macOS/` & `main.swift`：上游 macOS 原生版源码与音效资源。
- `Assets/`：应用图标与展示截图（`Assets/screenshots/`）。

## 开发与验证流程

1. **完整构建**（需要 Visual Studio 2022 C++ 桌面工具、Windows SDK、Node.js 与 npm）：
   ```powershell
   .\Windows\JiuJiu\build.ps1
   ```
2. **快速增量构建**（仅修改 C++ 或 C# 编辑器、未修改 `bake.cjs` / `paths.cjs` 时）：
   ```powershell
   .\Windows\JiuJiu\build.ps1 -Quick
   ```
3. **运行全套自动化测试**：
   ```powershell
   .\Windows\JiuJiu\test.ps1
   ```
   测试会校验：
   - 便携版总体积不超过 `51,511,808` 字节；
   - `JiuJiu.Settings.exe --test`（覆盖照片取色、全部位调色、16 种体型、背面无白围脖、圆润体型虎斑可见性、多猫存档读写等）；
   - `JiuJiu.exe --self-test`（覆盖全部 25,408 个姿势解码、18 种变体及模拟跟随/拖拽/拍爪/转圈状态机）与 10 秒 60 FPS 基准测试。

## 协作约定

- **保持上游骨架兼容**：尽量不要直接修改 `Resources/cat.js`，自定义猫咪的体型与花纹扩展统一放在 `Windows/JiuJiu/bake.cjs`，确保原版黑猫、橘猫与 macOS 版行为不受影响。
- **附带测试**：每次改动代码后，请同步在 `Windows/JiuJiu/Checks.cs` 或 `Windows/native/photo_tests.inl` 中补充测试，并确保 `.\Windows\JiuJiu\test.ps1` 全部通过。
- **严格保护本地隐私**：禁止添加任何网络请求、遥测上报、照片路径持久化或鼠标轨迹落盘逻辑。
