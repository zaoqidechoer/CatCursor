# 酒酒 · CatCursor Windows 照片版

这是一款基于 SpaceX-Vision/CatCursor 的独立 Windows x64 桌宠。保留原作的卡通模型和动作，默认造型是酒酒。原版 Windows、macOS 的构建入口保持不变。

## 使用

1. 解压后双击 JiuJiu.exe。首次启动会打开设置，默认已经是酒酒。需要 Windows x64 和 .NET Framework 4.8。此本地构建没有代码签名。
2. 可以直接点击「保存并放到桌面」。鼠标移动时小猫跟跑，左右键会触发拍爪。停下约 1 秒后坐下，约 2 秒后趴下，约 4 秒后睡着。保留系统指针，猫咪窗口允许鼠标穿透。
3. 想生成别的花色，可以点「选择照片」或拖入一张 JPG、PNG、BMP。选一张猫脸居中、光线明亮、背景简单的照片。软件会估算颜色、条纹和白毛。点色块再点照片能手动取色，右键色块能打开调色板。白鼻梁、白围脖、白爪可以分别调整。
4. 双击系统托盘猫咪可重新编辑，右键可暂停或退出。编辑期间桌宠会隐藏，关闭设置窗口则取消本次编辑。再次启动仍可在设置中确认上次保存的造型。

## 隐私与限制

本版不联网。只把名字、大小、配色和花纹开关存到 `%LOCALAPPDATA%\CatCursor.JiuJiu\coat.txt`。不保存原图、图片路径或鼠标轨迹。不会修改系统指针或开机启动项。

酒酒的默认花色综合了两张参考照片并做了人工调整。另选照片时，算法根据画面中部的颜色和亮度估算花色，适合橘白、纯色、虎斑等简单图案。它不会自动定位猫的身体各部位，也不能逐块重建复杂斑点。背光、杂色背景或眼睛太小时建议手动校色。各白毛开关会根据白毛总量一起初始化。只保留一份最近保存的造型。桌面模式聚焦跟随、拍爪和休息，不包含激光指针和推球。极短的点击可能被跳过。

## 构建和测试

在项目根目录用 PowerShell 执行，完整构建需要 Node.js、npm 以及 .NET Framework 4.8。构建脚本使用 Windows 自带的 64 位 C# 编译器，以及 Windows/native/package-lock.json 锁定的 Canvas 依赖。

```powershell
.\Windows\JiuJiu\build.ps1
.\Windows\JiuJiu\test.ps1
```

仅修改 C# 或 XAML 时可用 `build.ps1 -Quick` 复用动画数据。测试程序会短暂打开测试窗口和托盘图标，使用临时偏好文件，结束后自动关闭。可选传入两张橘白猫测试照片的绝对路径。测试会在 dist 生成 tests.txt、editor.png 和 preview.png。使用 `--movie` 可以导出模拟指针轨迹的逐帧画面到 dist/movie。

- bake.cjs 使用原版 Resources/cat.js 计算动作、投影和遮挡。把每帧拆成固定颜色和六个可染色区域，压缩后嵌入程序。
- Coat.cs 负责照片取色、设置和按需着色。桌宠与预览使用同一套帧数据。
- DesktopPet.cs 管理跟随和透明窗口。Studio.cs 和 Editor.xaml 管理编辑器与托盘。Checks.cs 提供测试。

原作 https://github.com/SpaceX-Vision/CatCursor ，基于 f493f46。沿用 MIT 许可证，见 LICENSE。