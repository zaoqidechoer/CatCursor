<p align="center"><img src="Assets/AppIcon.png" width="136" alt="猫猫光标图标"></p>
<h1 align="center">猫猫光标 · Windows 自定义猫咪版（CatCursor）</h1>

<p align="center">一只追着鼠标跑、还能照着你家主子照片捏花色的小猫，住在 Windows 系统托盘或 macOS 菜单栏。</p>
<p align="center"><a href="#windows-下载与使用">下载与使用</a> · <a href="#windows-自定义猫咪亮点与截图预览">功能预览</a> · <a href="#从源码构建与验证">从源码构建</a> · <a href="CHANGELOG.md">更新日志</a> · <a href="LICENSE">MIT 许可</a></p>

> **隐私声明**
>
> 猫猫光标是一款完全离线运行的本地桌面光标动画工具，不提供任何远程控制功能，也不会保存或上传鼠标轨迹。
> Windows 自定义猫咪版在导入照片取色时，仅在**本机内存**中读取像素估算颜色，**不保存照片、不记录原照片路径、也不上传任何数据**。本地仅在 `%LOCALAPPDATA%\CatCursor.JiuJiu` 中保存你的猫咪外观配色与桌面偏好。

移动鼠标，小猫会追着你的指针走，离得远了就跑起来；停一会儿，它会坐下、趴下，最后蜷起来睡着。你可以直接拖入自家猫咪的照片自动取色，或者像捏脸一样自由搭配毛色、异瞳、四爪、项圈铃铛和 16 种体型。

## Windows 自定义猫咪亮点与截图预览

<p align="center">
  <img src="Assets/screenshots/editor.png" width="760" alt="自定义猫咪工作区：照片取色、多猫切换与实时动作预览">
</p>

- **多猫管理与独立配置**：左侧「我的猫咪」支持新建、复制、重命名与切换多只猫咪，每只猫拥有独立的大小、花色和装扮。
- **本地照片取色 + 分区自由调色**：拖入 JPG / PNG / BMP 照片即可自动估算毛色、虎斑、白围脖与白鼻梁；也可以点击色块后在照片上精准取色，或右键色块自由调色。
- **细致部位搭配**：支持独立调整毛色、虎斑深浅、白围脖、白鼻梁、鼻子、耳内、左右眼异瞳、四只爪子独立开关与单独调色，以及无饰品 / 项圈 / 项圈与铃铛。
- **16 种动态体型轮廓**：可自由组合「标准 / 圆润」「短毛 / 蓬松」「尖耳 / 圆耳」「长尾 / 短尾」，一共 16 种轮廓，全部 1,588 个动作姿势均已对齐 3D 遮挡与比例。
- **保留系统箭头、透明度、音效与开机自启**：在托盘快捷面板或「桌面设置」中可一键切换「保留系统箭头 / 激光红点」、调整 **10%–100% 透明度**（红点和毛线球保持清晰）、开关**本地猫咪叫声音效**，并支持**开机自启**。

<p align="center">
  <img src="Assets/screenshots/variants.png" width="460" alt="多种花色、异瞳、项圈与体型搭配效果">
  <img src="Assets/screenshots/preview.png" width="380" alt="站立、行走、坐下、拍爪、奔跑与睡觉动作">
</p>

<p align="center">
  <img src="Assets/screenshots/shape.png" width="380" alt="16 种体型轮廓自由搭配">
  <img src="Assets/screenshots/desktop.png" width="380" alt="桌面设置：透明度、音效与开机自启">
</p>
<p align="center">
  <img src="Assets/screenshots/tray.png" width="220" alt="Win32 托盘快捷面板">
</p>

## 轻量架构与性能表现

- **原生零额外依赖**：桌面端采用 C++ / Win32（`JiuJiu.exe`），自定义编辑器采用 Windows 10/11 自带的 .NET Framework 4.8 WPF（`JiuJiu.Settings.exe`），无需安装 WebView2 或额外运行库。
- **极致瘦身（`RIG1` 运行时矢量渲染）**：不再预烘焙数万张姿势数据，而是将轻量动作骨架与 16 种体型定义压缩打包为约 **83.5 KB** 的 `rig.bin` 内嵌至主程序，借助 Windows 系统自带的 `chakra.dll` JIT 引擎按需实时生成矢量路径并缓存；双 EXE 合计不到 **1 MiB**（相比早期逐帧位图方案 **515 MB** 缩减 **99.8%**，比 macOS 版还要小一半以上）。
- **高帧率与低功耗**：移动和互动上限 **60 FPS**（可通过 `.\Windows\JiuJiu\test.ps1` 复现验证），坐卧与睡觉自动降至 **10 FPS**，暂停后完全停止绘制。

## Windows 下载与使用

1. 前往本仓库 [Releases](https://github.com/zaoqidechoer/CatCursor/releases/latest) 页面下载 `JiuJiu-Windows-x64.zip`（适用于 Windows 10 2004 及以上或 Windows 11 x64）。
2. 解压后确保 `JiuJiu.exe` 与 `JiuJiu.Settings.exe` 位于**同一文件夹**，双击 `JiuJiu.exe` 启动。
3. 右键任务栏通知区域的猫咪图标即可打开快捷面板：切换自定义猫咪 / 内置黑猫 / 内置橘猫、调整小/中/大三档尺寸、开关「保留系统箭头」、打开「自定义与设置…」，或双击托盘图标暂停/继续。
4. 详细操作、快捷键与旧存档备份说明见 [Windows/JiuJiu/README.md](Windows/JiuJiu/README.md)。

> **校验与安全提示**
>
> 本地/开源构建未进行商业代码签名。若 Windows 显示安全提示，可在下载目录用 PowerShell 核对发布页提供的 SHA-256：
> ```powershell
> Get-FileHash .\JiuJiu-Windows-x64.zip -Algorithm SHA256
> ```
> **恢复系统指针**：在红点模式下，程序会临时替换当前会话的常用系统指针并在暂停或退出时自动恢复。如果两个进程同时被强行终止，可打开 `Win + R` 输入 `main.cpl` 重新应用原指针方案，或在程序目录运行：
> ```powershell
> .\JiuJiu.exe --restore
> ```

## 和小猫互动

| 操作 | 效果 |
| --- | --- |
| 移动鼠标 | 小猫追着指针走，距离远时奔跑；停下约 1.1 秒坐下，2.3 秒趴下，4.4 秒睡着 |
| 单击左键 / 右键 / 中键 | 小猫分别拍出左爪、右爪或双爪 |
| 按住左键拖动 | 小猫推起毛线球，松手后毛线球按惯性滚动淡出 |
| 滚动滚轮 / 快速左右晃动 | 触发原地翻滚或晕头转圈 |
| 双击托盘图标 | 暂停或恢复桌宠陪伴（暂停期间恢复系统指针） |

## macOS 原版说明

本仓库同时完整保留了上游 macOS v1.3.0 原生源码（支持猫、狗、金丝熊、灰兔等八种动物、系统音量互动、120/60 帧切换与 UU 远程兼容）。macOS 用户可直接使用上游构建脚本 `zsh build.sh` 构建 `dist/猫猫光标.app`。

## 从源码构建与验证

### Windows 自定义猫咪版（含 GitHub Actions 自动编译）

本仓库已配置 [GitHub Actions 工作流](.github/workflows/windows-release.yml)，推送代码到 `main` 或打 `v*` 标签时会自动在云端 `windows-latest` 上编译、跑完 `test.ps1` 并打包发布。本地构建需要安装带有 C++ 桌面开发工具与 Windows SDK 的 Visual Studio 2022、Node.js 与 npm：

```powershell
# 完整构建（烘焙 16 种体型矢量动画、打包 JiuJiu.exe 与 JiuJiu.Settings.exe）
.\Windows\JiuJiu\build.ps1

# 仅修改 C++ 或 WPF 编辑器时快速复用已烘焙素材
.\Windows\JiuJiu\build.ps1 -Quick

# 运行全套自动化验证（体积检查、编辑器测试、25,408 姿势解码与 60 FPS 基准）
.\Windows\JiuJiu\test.ps1
```

### Windows 原版（黑猫 / 橘猫）

```powershell
.\Windows\build.ps1
```

### macOS 版

```sh
zsh build.sh
open "dist/猫猫光标.app"
```

## 开源许可与致谢

- 本项目基于 [`SpaceX-Vision/CatCursor`](https://github.com/SpaceX-Vision/CatCursor)（提交 `f493f46`）进行二次开发与功能扩展。
- 沿用 **MIT License** 开源，完整条款见 [LICENSE](LICENSE)。
