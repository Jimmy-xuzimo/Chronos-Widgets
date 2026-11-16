<p align="center"><img src="src/ChronosWidgets/Assets/logo.png" width="96" alt="Chronos Widgets" /></p>

<h1 align="center">Chronos Widgets</h1>
<p align="center">让课表、设备与日常信息，成为桌面的一部分。</p>
<p align="center"><a href="https://jimmy-xuzimo.github.io/Chronos-Widgets/">产品网站</a> · <a href="https://github.com/Jimmy-xuzimo/Chronos-Widgets/releases/latest">下载安装包</a> · <a href="docs/GETTING_STARTED.md">使用说明</a> · <a href="docs/API_COMPATIBILITY.md">接口兼容</a> · <a href="docs/VALIDATION.md">验证记录</a></p>

<p align="center"><a href="https://github.com/Jimmy-xuzimo/Chronos-Widgets/releases/latest"><img alt="最新发行" src="https://img.shields.io/github/v/release/Jimmy-xuzimo/Chronos-Widgets?color=687bb5&amp;label=release" /></a> <a href="https://github.com/Jimmy-xuzimo/Chronos-Widgets/actions/workflows/pages.yml"><img alt="Pages 部署" src="https://github.com/Jimmy-xuzimo/Chronos-Widgets/actions/workflows/pages.yml/badge.svg" /></a> <img alt="Windows 11 x64" src="https://img.shields.io/badge/Windows_11-x64-7184af" /> <img alt="Apache 2.0" src="https://img.shields.io/badge/license-Apache_2.0-829b88" /></p>

Chronos Widgets 是连接自托管 [Chronos Monitoring](https://github.com/Jimmy-xuzimo/Chronos-Monitoring) 的 Windows 桌面应用。每个组件独立移动、缩放和固定；业务数据从自己的服务器读取，不把课程、设备历史或资讯存成本地数据库。

**首版：Windows 11 x64、简体中文、单服务器、只读详情、Apache 2.0。** 这不是 Windows 系统“小组件”面板的扩展，而是独立托盘应用。无需修改现有采集器，也无需预先安装 .NET 运行时。

### 当前版本预览 · v1.2.0

以下图片于 **2026-11-16** 从 v1.2.0 的真实 WPF 控件与自适应布局算法离屏生成，使用虚构演示数据与装饰桌面。右侧是实际安全排布结果的单页网格，全部演示组件同时展示。没有读取生产账户、课程或私人桌面。

**浅色 · 彩色**

![v1.2.0 浅色组件：时钟天气、下一节课、网站证书、云服务器、NAS 与资讯，全部为虚构演示](docs/images/widgets-light.png)

<details>
<summary>查看深色与工业废土外观</summary>

**深色 · 彩色**

![v1.2.0 深色组件，全部为虚构数据](docs/images/widgets-dark.png)

**深色 · 工业废土**

![v1.2.0 工业废土组件，小圆角与锈橙强调，全部为虚构数据](docs/images/widgets-industrial.png)

</details>

**v1.2.0：每屏右侧 30%、自动适配 DPI、桌面图标避让、混合网格与缩放。** 屏幕变化不反复修改用户原尺寸；安全空间不足时紧凑缩放或收起，支持布局预览和自定义禁放区域。锁定位置仍会参与屏幕安全适配。详见 [屏幕适配与验证](docs/ADAPTIVE_DESKTOP.md)。

## Chronos 系列

连接 Monitoring，把课程、设备和动态变成可以自由排布的 Windows 小组件。 三个项目可以分别使用，也可按需连接。

| 项目 | 作用 | 链接 |
| --- | --- | --- |
| **Chronos Monitoring** | 工作台 | [产品网页](https://jimmy-xuzimo.github.io/Chronos-Monitoring/) · [源码](https://github.com/Jimmy-xuzimo/Chronos-Monitoring) · [文档](https://github.com/Jimmy-xuzimo/Chronos-Monitoring/blob/main/docs/deployment.md) |
| **Chronos Widgets** | 桌面组件 | [产品网页](https://jimmy-xuzimo.github.io/Chronos-Widgets/) · [源码](https://github.com/Jimmy-xuzimo/Chronos-Widgets) · [文档](https://github.com/Jimmy-xuzimo/Chronos-Widgets/blob/main/docs/GETTING_STARTED.md) |
| **Chronos Agents** | 设备采集 | [产品网页](https://jimmy-xuzimo.github.io/Chronos-Agents/) · [源码](https://github.com/Jimmy-xuzimo/Chronos-Agents) · [文档](https://github.com/Jimmy-xuzimo/Chronos-Agents/blob/main/docs/DEPLOYMENT.md) |

设备 → Agents Hub → Monitoring 后端适配 → Widgets。Agents 可独立运行；Widgets 使用工作台账号，不能直接用 Hub 密码或配对码登录。详情见 [三项目接入与迁移](docs/CHRONOS_ECOSYSTEM.md)。


## 可以放在桌面上的内容

| 组件 | 桌面内容 | 详情 |
|---|---|---|
| 当前／下一节课 | 课程、倒计时、教室；无课时查找最近课程 | 日、周、月课表，教师、节次和备注 |
| 今日课表 | 今日课程与进行状态 | 当日完整安排 |
| 单设备监控 | CPU、内存、磁盘、网络，较大尺寸显示 24h 趋势 | 1h／24h／7d／30d、每核 CPU、存储、网卡、进程 |
| 网站与证书 | 单站或汇总，状态、响应时间、证书剩余天数 | HTTP、证书到期时间、24h 故障记录和可用率 |
| 项目进展 | 公开 PR／仓库摘要，指定仓库、进行中和待关注筛选 | 仓库、CI、审阅、PR 状态与版本 |
| AI 资讯 | 最新一期，按分类选择 | 按日期、分类和标题浏览，打开原文 |
| 常用入口 | 收藏优先或指定分类，矢量图标 | 搜索完整入口 |
| 时间与天气 | UTC+8 秒级时钟、日期、服务器配置地点的天气 | 接口提供的实况与预报 |
| 提醒 | 尚未恢复的异常 | 提醒及恢复记录 |

设备使用 `/api/nodes` 的稳定 ID，数量与名称均不写死；同一设备可添加多个组件。绑定对象删除后会提示失去绑定，不会悄悄切换到其他设备。日历中的全天和时间待定事件可查看，但不参与倒计时。

## 桌面操作

- 标题栏拖动，右下角缩放；小、中、大预设为 240×144、320×224、400×320 DIP。
- 位置锁定、始终置顶和鼠标穿透分别控制。右键或管理器均可设置。
- 现代 Explorer 使用独立透明窗口的桌面伴随模式，避免透明子窗口挂载成功却不可见；传统桌面层保留挂载和普通浮窗回退，管理器显示实际模式。
- 拖动时吸附屏幕边缘、相邻组件和间距，松手后吸附 12 DIP 网格；按住 Shift 可临时关闭。
- “组件 → 一键排布”从屏幕右上角开始，向下排满一列，再向左排下一列，按显示器工作区整理，支持撤销，锁定的组件保持原位；必要时缩小未锁定组件，空间不足时保留原布局并提示。
- 支持单组件删除、十秒撤销、全局隐藏、锁定和恢复操作。
- 不小心开启穿透后，通过系统托盘“解锁并恢复鼠标操作”，或 **Ctrl+Alt+Shift+W** 打开管理器。快捷键冲突时仍可用托盘。
- 十套配色均提供浅色、深色和跟随 Windows，每个组件可单独覆盖明暗。工业废土使用独立的小圆角和锈橙强调。
- 明亮、深暗与复杂壁纸预设调整文字明暗和背景透明度，高透明度增加文字阴影。预设由用户选择，不扫描或替换壁纸。透明度 0–100%，默认 25%，文字保持不透明。
- 不持续抓取桌面。玻璃感来自透明渐变、高光和阴影，不承诺实时折射桌面图像。

## 安装与连接

1. 从 [Releases](https://github.com/Jimmy-xuzimo/Chronos-Widgets/releases) 下载 `ChronosWidgets-1.2.0-win-x64-setup.exe`，可用同页 SHA256 校验。
2. 当前用户安装，无需管理员权限。安装后打开“连接”，填写自己的 **HTTPS 工作台根地址**、网页账号和密码。
3. 可选择 Windows DPAPI 加密保存登录信息，下次启动自动恢复。也可先使用离线虚构演示。
4. 添加组件并选择设备／网站／分类。课程订阅、采集器、天气地点、GitHub 凭据和资讯源在工作台网页维护。

安装包未进行商业代码签名。请核对仓库、发行页与文件哈希；程序不要求关闭 Windows 安全功能。

升级直接安装新版本，保留布局。安装器会请求退出并等待实际进程结束；若旧实例仍占用文件，将在开始复制前停止并提示。卸载始终清除默认数据目录中的加密登录信息，可选择保留布局；静默卸载默认保留布局。自定义 `--data-dir` 是开发用途，需自行清除该目录的凭据。

## 数据与隐私

统一数据中心去重轮询，同设备多个组件共享请求。设备简报 10 秒，历史 60 秒，课表／网站／提醒 60 秒，GitHub／资讯／天气 5 分钟；读取的是服务器缓存，不触发服务端采集。详情打开后才读取详细设备指标。

锁屏／休眠时暂停，恢复后刷新；全部视图隐藏时暂停轮询。网络异常保留内存旧内容并标记同步状态；更换账户或退出登录立即清空内容。会话失效只进行一次自动重登，限流后暂停重试。

本地 `%LOCALAPPDATA%\ChronosWidgets` 仅保存布局／外观、DPAPI 加密登录信息和不含业务正文的错误类型记录。布局导出额外移除设备／网站绑定、筛选、名称和显示器标识，导入后重新绑定。没有遥测、云同步或第三方账号服务；手动检查更新会请求 GitHub，打开原文／入口会调用默认浏览器。

更多信息见 [安全说明](SECURITY.md)、[架构](docs/ARCHITECTURE.md) 和 [第三方声明](THIRD_PARTY_NOTICES.md)。

## 本地构建

需要 Windows、[.NET SDK 10.0.403](https://dotnet.microsoft.com/download/dotnet/10.0) 以及官方 [Inno Setup 6 或更高](https://jrsoftware.org/isinfo.php)。不依赖第三方 WPF UI 包。

```powershell
git clone https://github.com/Jimmy-xuzimo/Chronos-Widgets.git
cd Chronos-Widgets
./scripts/build.ps1
# 自定义工具位置：
./scripts/build.ps1 -Dotnet C:/toolchain/dotnet.exe -Iscc 'C:/toolchain/Inno Setup 6/ISCC.exe'
```

输出在 `artifacts/`，包含自带运行时的安装包和 `SHA256SUMS.txt`。也可用 `-SkipInstaller` 仅生成运行目录。CI 执行相同测试、构建和公开文件检查，Actions 产物不等于正式 Release；以发行页为准。

```powershell
dotnet run --project tests/ChronosWidgets.Tests -c Release
dotnet run --project src/ChronosWidgets -- --demo --data-dir .runtime/demo
```

测试和演示中的账号、域名、课程与设备全部虚构。公开源码与构建产物均检查，不包含生产配置、会话、订阅、采集器上报 Token 或私人数据。

## 范围与验证边界

首版不包含 ARM64、Windows 10 专门适配、多服务器、第三方插件、日历写回、服务器控制、自动安装更新或各虚拟桌面独立布局。不同 Windows 外壳、壁纸程序和混合 DPI 环境可能影响桌面挂载。已测与未测场景逐项记录在 [VALIDATION.md](docs/VALIDATION.md)，不会把模拟测试当作多屏硬件实测。

## 产品网站与截图维护

[GitHub Pages 产品页](https://jimmy-xuzimo.github.io/Chronos-Widgets/) 是独立的静态介绍页，支持深浅模式、配色／透明度预览、纵向排布动画与减少动态效果偏好。它不会连接个人工作台，也不是后端面板；无需登录，不使用第三方字体、前端库或统计脚本。

源码位于 [`website/`](website/)，推送后由 [Pages 工作流](.github/workflows/pages.yml) 校验并发布。更新应用预览时，在 Windows 上执行：

```powershell
dotnet run --project tools/PreviewCapture -c Release -- docs/images
Copy-Item docs/images/widgets-*.png website/assets
python scripts/check_site.py
python -m http.server 5186 --bind 127.0.0.1 --directory website
```

截图工具仅渲染当前组件与内置演示内容，不捕获屏幕，不读取登录文件，不挂载桌面窗口。部署时自动复制 `docs/images/` 的预览，避免维护两份图片。详情见 [网站维护说明](docs/WEBSITE.md)。

## 许可

本项目按 [Apache License 2.0](LICENSE) 发布，版权信息见 [NOTICE](NOTICE)。.NET 运行时及安装器分别遵循其自身许可；不包含上游工作台后端或采集器源码。
