# 结构与动效规范

`src/ChronosWidgets` 是单一 WPF 可执行程序，无 WebView、无本地数据库，也不启动 HTTP 服务。

| 模块 | 职责 |
|---|---|
| App | 生命周期、单实例管道、托盘、热键、锁屏／电源事件 |
| Desktop | Explorer 挂载、DPI 检查、显示器坐标、原生层级与穿透 |
| ManagerWindow / WidgetEditor | 连接、组件目录、布局和外观 |
| WidgetWindow / WidgetRenderer | 独立组件、移动缩放、按尺寸选择内容 |
| DetailsWindow | 日周月课程、设备和动态的普通窗口 |
| DataHub | 统一计时、内存缓存、路径去重、失败退避、详情订阅计数 |
| ApiClient | HTTPS、Cookie、CSRF、并发上限 4、限流与一次认证恢复 |
| Storage / Models | 版本化布局、原子保存、DPAPI、脱敏导出 |
| Design / Charts | 20 个明暗配色组合、SVG 路径与原生折线 |

主线程的 Dispatcher 协调 UI 和缓存更新，网络请求异步执行。每个 URL 最多一个在途请求；多个详情窗口使用引用计数，关闭一个不取消其他窗口的订阅。登录切换用 generation 和取消令牌屏蔽旧请求结果。业务缓存仅存在进程内存。

桌面挂载先寻找传统 WorkerW 层，再尝试新版 Progman 层。创建组件 HWND 时临时匹配桌面 DPI context，随后恢复线程 context；不匹配就拒绝跨 context 挂载，避免强制改变整个应用的 DPI 模式。调用 SetParent 后验证实际父窗口。Explorer 私有层级可能变化，因此始终保留普通浮窗回退和管理器状态。

布局坐标使用显示器工作区相对 DIP。临时显示位置限制在当前工作区内，不立即覆盖原显示器位置。显示器设置变化会重新读取身份和缩放。组件尺寸大于可见工作区时临时缩小原生窗口范围。

## 视觉与动画

- 十套全局配色，每个组件可覆盖主题；明暗统一控制。
- 文字不随背景透明度变化，默认内容层对比度检查至少 4.5:1。透明壁纸混色后的最终对比度取决于用户桌面，应允许调回不透明。
- 玻璃感为静态透明渐变与轻阴影，不抓屏、不运行循环装饰动画。
- 工业废土采用 4–5 DIP 圆角，石墨／米灰与锈橙强调，去掉柔软投影。
- 控件 hover 140ms、组件菜单使用系统菜单反馈、窗口进入 260–320ms，CubicEase EaseOut。数据更新不做整卡入场；拖动直接跟随指针。
- 尊重 `SystemParameters.ClientAreaAnimation`。省电模式关闭阴影并减半轮询频率。

## 开发验证

`dotnet run --project tests/ChronosWidgets.Tests -c Release -- --render` 在 `artifacts/previews` 生成虚构组件图。

`ChronosWidgets.exe --demo --validate --data-dir <独立测试目录>` 创建真实窗口进行有限烟雾检查，输出不含业务隐私的 `validation.json` 和虚构详情 PNG，随后退出。该参数必须同时指定 `--demo` 和数据目录，只应用于隔离目录，测试会更改该目录的布局。
