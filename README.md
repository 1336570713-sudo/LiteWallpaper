# LiteWallpaper

一个面向 Windows 的**低内存、免安装、单文件便携**桌面壁纸工具：只保留「本地图片」和「本地视频」两种壁纸功能，没有插件、素材库、账户、联网或后台服务。

设计目标：像 Lively Wallpaper / Wallpaper Engine 一样把图片或视频放到桌面图标下层播放，但把**运行时内存占用**压到最低——采用 WinForms + GDI+ / DirectShow 单进程实现，静态图片常驻约 15–25 MB、视频约 25–45 MB（Wallpaper Engine 常见为 200–600 MB，Lively 视频模式约 100–300 MB）。编译产物是**一个约 50 KB 的 `LiteWallpaper.exe`**，无需安装、无需管理员权限。

## 特性

- 🖼️ **本地图片壁纸**：PNG / JPG / BMP / GIF / WebP / TIFF 等，解码后释放源文件句柄，不锁定文件
- 🎬 **本地视频壁纸**：MP4 / MKV / AVI / WMV / MOV / WebM 等，支持循环播放、暂停/继续、静音与音量调节
- 🖥️ **位于桌面图标下层**：通过 Windows `WorkerW` 层托管，桌面图标与右键菜单照常可用，鼠标事件穿透
- 🪶 **低内存单进程**：不加载 WPF/DirectX 托管渲染管线、不加载 Chromium/mpv/VLC，仅使用系统自带的 WinForms、GDI+ 与 DirectShow
- 🖱️ **拖放即用**：把单个图片/视频或整个文件夹直接拖进主界面即可设为壁纸
- 📁 **文件夹轮流播放**：选择整个文件夹后，自动按文件名顺序轮流播放其中的视频与图片；视频播完切下一个，图片按可设置的间隔（默认 6 秒，可直接输入 1–600 或用 ▲▼ 调整）切换，支持手动「下一个」
- 🔁 **分开的循环开关**：「图片循环播放」控制面板中图片轮播到末尾是否回到第一张；「视频循环播放」控制单个视频播完是否重播（以及视频轮播到末尾是否回到开头）
- 🎞️ **无黑屏视频切换（淡入过渡）**：片尾约 0.45 秒时预建下一个视频的滤镜图并冻结当前末帧，新视频首帧就绪后以约 0.35 秒 alpha 淡入覆盖，全程无黑屏空窗；可用「视频切换淡入过渡」开关关闭（关闭后仍是无黑屏硬切）。仅过渡期间短暂存在两份滤镜图
- 📐 **三种显示方式**：填充（裁剪铺满）、适应（完整显示留边）、拉伸；播放中可随时切换并立即生效，托盘右键菜单同样可切换
- ⏻ **静默启动（Wallpaper Engine 策略）**：默认启动后直接驻留系统托盘、不弹出主界面，只有从托盘图标双击或点「打开设置」才显示界面；开机自启时无条件静默
- 🎯 **开机优先播放与轮播开关**：可指定开机自启时优先播放的视频/图片；「开机时轮流播放」开启时以该视频所在文件夹为列表、从它开始按文件名轮播，关闭时只播放这一个（是否重播由「视频循环播放」控制）。开机启动不会改写平时保存的壁纸路径
- 🖼️ **快捷键切换静态壁纸（可选）**：勾选并在「快捷键切换静态壁纸」区选择一张图片后，按全局快捷键（默认 `Ctrl+Alt+D`，可在界面里「设置快捷键」按下任意 `Ctrl`/`Alt`/`Shift` 组合自定义）会把正在播放的视频**冻结在当前帧并换成该图片**；再按一次从**原播放位置**继续视频，零重载、零延迟。滤镜图不销毁，仅 `Pause()` + 隐藏渲染子窗口 + GDI+ 绘制图片，因此进度天然保留；图片按需解码并缩放到约一屏大小缓存。不使用 Win+D，与「显示桌面」无关；仅对视频壁纸生效，默认关闭
- 🧩 **随附可选解码器**：发布目录附带 LAV Filters 安装包；当视频缺少系统解码器无法播放时，会弹出「是否现在安装」的选项，托盘菜单也有「安装 LAV 解码器」。不安装不影响任何其它功能
- 🛎️ **托盘常驻**：打开设置 / 暂停播放 / 下一个壁纸 / 重新加载 / 显示方式 / 安装 LAV 解码器 / 开机自启 / 退出
- 📦 **真正便携**：配置 `LiteWallpaper.ini` 保存在 EXE 同目录（目录只读时自动回退至 `%LOCALAPPDATA%\LiteWallpaper`）；仅当用户主动勾选「开机自启」时才写入当前用户的 `HKCU\...\Run`
- 🖥️ **多显示器**：自动覆盖整个虚拟桌面；分辨率变化或资源管理器重启后自动重新挂载

## 快速开始

### 方式一：直接运行便携版

从 GitHub Releases 下载 `LiteWallpaper.exe`（或自行执行 `build.bat` 生成到 `release/` 目录），放到任意位置双击运行。

1. 主界面点击「选择图片」「选择视频」或「选择文件夹」，也可以把单个文件/整个文件夹拖到虚线框内
2. 调整显示方式、图片轮播间隔（可直接输入数字或用 ▲▼ 调整）、图片/视频循环开关、静音/音量、视频切换淡入过渡
3. 点击「隐藏到托盘」让主界面退出视野，壁纸继续在后台播放
4. 从托盘图标可随时重新打开设置、暂停/继续、切换到下一个壁纸或退出

默认静默启动到托盘，从托盘图标双击（或右键「打开设置」）打开主界面；开机自启同样静默。勾选「开机自动启动」后可再用「选择优先视频」指定开机时优先播放的文件，并用「开机时轮流播放」决定是否接着轮播其所在文件夹。取消勾选「启动后静默驻留托盘」可恢复启动时直接显示主界面。

「快捷键切换静态壁纸」区可勾选开关、「选择图片」，并用「设置快捷键」按下自定义组合键（默认 `Ctrl+Alt+D`，「恢复默认」可还原）：按快捷键切换为静态图片，再按一次恢复视频并接着原先的进度播放。快捷键全局生效，不需要按 Win+D 或显示桌面；若组合键被其它软件占用，托盘会提示注册失败。窗口较高时可用滚轮滚动到下方选项。

### 方式二：自行编译

**双击 `build.bat`**（只需 Windows 自带的 .NET Framework 4.x，Windows 7/8/10/11 均已预装）：

```bat
build.bat
```

输出单文件：`release\LiteWallpaper.exe`。也可以用 Visual Studio 2010 及以上打开 `LiteWallpaper.sln`，选择 `Release | Any CPU` 生成。

> `build.bat` 不依赖 Visual Studio、.NET SDK 或「.NET Framework 开发者包」：它直接调用系统自带的 C# 编译器，由编译器同目录的 `csc.rsp` 自动引用标准 .NET Framework 程序集，无需 NuGet 还原、无需联网。若编译出错，窗口会停留显示完整错误信息。

## 运行时要求

- Windows 7 SP1 及以上（依赖 `Progman` / `WorkerW` 桌面结构）
- **.NET Framework 4.0+**：Windows 8/10/11 系统已内置，无需额外安装
- 视频解码使用系统自带 DirectShow 过滤器

## 支持的格式

| 类型 | 常见扩展名 | 说明 |
| --- | --- | --- |
| 图片 | `.png` `.jpg` `.jpeg` `.bmp` `.gif` `.tif` `.webp` `.ico` | 由 Windows GDI+ 解码；读取后不锁定源文件 |
| 视频 | `.mp4` `.m4v` `.wmv` `.avi` `.mkv` `.mov` `.webm` `.mpg` | 由 DirectShow 渲染；具体能否播放取决于系统已注册的 DirectShow 滤镜（见下文） |

**默认支持哪些视频格式？** 仅靠 Windows 自带 DirectShow 滤镜（未安装 LAV 等第三方解码器时）：

- 容器：**AVI、ASF/WMV/WMA**，以及 MPEG-1/MPEG-2 的 `.mpg`/`.mpeg`/`.ts`
- 编码：**MPEG-1/2、MPEG-4 Part 2（DivX/XviD）、MJPEG、WMV、DV、AAC/MP3**
- **不在默认范围内**：WebM(VP8/VP9/AV1 + Opus/Vorbis)、MKV、MP4/MOV、HEVC(H.265)、AV1、FLV 等。系统虽带 H.264 解码器，但没有 MP4/MOV 容器拆分器，因此 `.mp4` 通常也需要安装 LAV 才能播放

**视频无法播放怎么办？** 程序会自动弹出「是否现在安装」的选项，确认后以管理员权限启动随附的 `LAVFilters-0.83-Installer.exe`；安装完成后点托盘「重新加载」即可。也可以随时从托盘菜单手动安装。

安装包位于 `release/`，与 `LiteWallpaper.exe` 同目录即可被程序找到（同时兼容 `tools/` 子目录）；源码仓库不含此第三方安装包，请见「从源码构建与发布」。LAV Filters 是 [Nevcairiel/LAVFilters](https://github.com/Nevcairiel/LAVFilters) 的开源项目（基于 FFmpeg，GPL-2.0+），此处仅原样附带其官方安装程序、未做修改，可自由删除；PotPlayer 等播放器内置的解码器不会共享给系统 DirectShow，因此不能替代。主程序本体不捆绑解码器，以保持体积与内存最小。

**启动异常怎么办？** 若上次配置的壁纸导致启动失败，可**按住 Shift 双击 `LiteWallpaper.exe`** 跳过加载上次壁纸，进入主界面后重新选择文件或点击「清除」。运行错误会记录到 EXE 同目录的 `LiteWallpaper-error.log`，便于排查。

## 工作原理

```
┌─────────────────────────────────────────┐
│ 桌面图标 (SHELLDLL_DefView)             │  ← 可正常点击、右键
├─────────────────────────────────────────┤
│ LiteWallpaper 窗口 (WorkerW)            │  ← WS_EX_TRANSPARENT 鼠标穿透
│   ├─ 图片：GDI+ Bitmap + Graphics.DrawImage │
│   └─ 视频：DirectShow IGraphBuilder → IVideoWindow │
├─────────────────────────────────────────┤
│ Windows 桌面背景                         │
└─────────────────────────────────────────┘
```

- 启动时向 `Progman` 发送 `0x052C`，获取专用于壁纸的 `WorkerW` 层，将全屏窗口 `SetParent` 到该层并置于 `SHELLDLL_DefView` 之下；同时处理 Win11 分层桌面与 Win7 兼容
- 每 8 秒检查父窗口是否失效（如 Explorer 重启），必要时自动重新挂载；监听 `DisplaySettingsChanged` 适配分辨率变化。媒体轮播与视频结束检测为 250ms 一次（便于片尾预启动过渡）
- 单实例由命名 Mutex 保证；再次运行会唤起已有实例的设置窗口
- 配置以简单 INI 形式存放于 EXE 同目录，便于备份与迁移。启动相关键：`StartMinimizedToTray`（默认 True，静默驻留托盘）、`StartupPath`（开机优先播放的文件/文件夹）、`StartupRotate`（是否接着轮播）、`VideoFade`（视频切换淡入）、`DesktopImageOnShowDesktop`（快捷键切换静态图总开关，默认 False，历史键名保留）、`DesktopImagePath`（该静态图路径）、`DesktopImageHotkey`（默认 `Ctrl+Alt+D`）；`ShowWindowOnStart` 仅作为兼容键同步写出
- 全局快捷键使用 `RegisterHotKey` + 一个 message-only `NativeWindow` 接收 `WM_HOTKEY`；带 `MOD_NOREPEAT`，长按不会重复触发。不依赖前台窗口事件、不改 Z 序，因此不会干扰下拉框或托盘菜单，也不会与 Win+D 冲突
- 开机自启写入 `HKCU\...\Run` 时附带 `/autostart` 参数，用于区分自启启动：无条件静默，并应用「开机优先播放」。旧的自启项会在下次启动时自动补上该参数

## 目录结构

```
.
├── LiteWallpaper.sln              # Visual Studio 解决方案
├── build.bat                      # 一键编译便携版 EXE
├── LICENSE                        # GPL-3.0 许可证
├── README.md
├── .gitignore
├── .gitattributes
├── release/                       # build.bat 输出的便携版成品目录（不入库）
│   ├── LiteWallpaper.exe          # 构建后生成的单文件可执行程序
│   └── LAVFilters-0.83-Installer.exe  # 可选解码器安装包（需自行放入，见下文）
├── src/LiteWallpaper/
│   ├── LiteWallpaper.csproj
│   ├── Program.cs                 # 入口、单实例
│   ├── AppState.cs                # 全局状态、托盘、开机自启
│   ├── MainForm.cs                # 设置面板（选文件/文件夹、拖放、选项）
│   ├── WallpaperForm.cs           # 壁纸窗口（GDI+ 图片 / DirectShow 视频 / 文件夹轮播）
│   ├── DirectShow.cs              # 最小 DirectShow COM 互操作
│   ├── DesktopHost.cs             # WorkerW / Win32 互操作
│   ├── DesktopSwitch.cs           # 全局快捷键（RegisterHotKey / WM_HOTKEY）
│   ├── LavInstaller.cs            # 随附解码器安装包的探测与安装提示
│   ├── Settings.cs                # 便携 INI 配置
│   ├── TrayController.cs          # 托盘图标与菜单
│   ├── Properties/AssemblyInfo.cs
│   └── Assets/app.ico             # 内嵌图标
└── tools/
    ├── make_icon.py               # 图标生成脚本（仅开发用，标准库实现）
    ├── diagnose.bat / diagnose.ps1  # 环境诊断脚本
    └── LAVFilters-0.83-Installer.exe  # 第三方安装包（.gitignore 忽略，需自备）
```

## 从源码构建与发布

本目录即仓库根目录；源码仓库不包含编译产物与第三方解码器安装包，以减小体积并避免再分发二进制。

```bash
git clone https://github.com/<你的用户名>/LiteWallpaper.git
cd LiteWallpaper
build.bat
```

如需随包附带 LAV Filters，先从 [LAV Filters Releases](https://github.com/Nevcairiel/LAVFilters/releases) 下载 `LAVFilters-0.83-Installer.exe`，放到 `tools/` 后再次运行 `build.bat`，它会自动复制到 `release/`。

发布下载包时，在 GitHub 页面创建 Release，把 `release/` 下的 `LiteWallpaper.exe` 与 `LAVFilters-0.83-Installer.exe` 一起打包为 `LiteWallpaper-v1.0.0-portable.zip` 上传（也可只上传主程序，用户在提示时自行下载解码器）。

## 版权

Copyright (c) 2026 LiteWallpaper contributors. 本项目源码以 GPL-3.0 开源，详见 [LICENSE](LICENSE)。

## 已知限制

- 仅支持 Windows
- 视频解码依赖系统已安装的 DirectShow 过滤器，冷门编码需安装随附的 LAV Filters（会请求管理员权限）
- 文件夹轮播按文件名顺序播放，不支持自定义播放列表排序、网页/插件壁纸、多壁纸分屏等高级功能（刻意保持精简）

## 致谢与许可

桌面 `WorkerW` 层探测、Win11 分层桌面兼容以及窗口样式处理参考/改编自 [Lively Wallpaper](https://github.com/lively-community/lively)（GPL-3.0）的 `DesktopUtil.cs`、`WindowUtil.cs` 与 `WinDesktopCore.cs`；视频循环方式与自动暂停的设计思路亦参考其 `Lively.Player.Wmf` 与 `Playback`。因此本项目的**源码**遵循 **GPL-3.0** 开源许可，详见 [LICENSE](LICENSE)。

发布包中的 `LAVFilters-0.83-Installer.exe` 为独立第三方组件（[LAV Filters](https://github.com/Nevcairiel/LAVFilters)，GPL-2.0+），原样附带、可自由删除，其许可与源码以该项目为准；它不属于 LiteWallpaper 源码的一部分。
