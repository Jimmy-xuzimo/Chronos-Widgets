# 产品网站与演示资源

地址：<https://jimmy-xuzimo.github.io/Chronos-Widgets/>

## 设计与交互

- 独立静态产品页：产品介绍、实际组件预览、排布与外观演示、九种组件、数据边界、安装步骤及常见问题。
- 柔和马卡龙渐变与悬浮玻璃导航；深色使用稳定的深底与浅字。正文不持续模糊。
- 初次访问采用设备明暗偏好；手动切换仅保存网站外观偏好，不修改已安装程序。
- 网站提供彩色、薄荷绿、天空蓝、薰衣紫、工业废土五种外观演示；应用提供完整十套。截图展示彩色浅色、彩色深色、工业废土深色，其他配色仅改变网页演示。
- 自动排布演示按右上开始向下，满列后向左；不是对本机组件的实际操作。
- 入场淡入、悬停反馈、排布归位使用减速曲线；可被后续操作打断。尊重 `prefers-reduced-motion`，关闭位移和背景漂移动画。
- 无第三方运行时依赖、远程字体、分析脚本或个人 API 请求。下载和文档链接跳转 GitHub。

## 本地与发布

静态入口为 `website/index.html`，样式与交互分别在 `style.css`、`app.js`。

```powershell
dotnet run --project tools/PreviewCapture -c Release -- docs/images
Copy-Item docs/images/widgets-*.png website/assets
node --check website/app.js
python scripts/check_site.py
python -m http.server 5186 --bind 127.0.0.1 --directory website
```

打开 `http://127.0.0.1:5186`。预览截图只维护在 `docs/images`，网站下的复制件被 Git 忽略。推送相关文件后，Pages 工作流会检查公开文件与站内链接、复制图片，再用官方 Pages Actions 发布。首次需在仓库 Pages 设置中选择 GitHub Actions。

## 图片来源与隐私

2026-11-16 的三个预览由 v1.2.0 控件与自适应布局算法生成。`tools/PreviewCapture` 引用当前 WPF 项目，仅创建离屏视觉树和内存演示数据，不读取默认配置、凭据或生产接口，不操作桌面。

图片包含真实组件控件和安全区域内的单页网格，采用算法计算的位置与混合网格示意；背景及图标为装饰演示，不是私人桌面的截屏。日期与时间随生成时刻变化，业务内容均来自 `DemoData`。

截图工具可在 Windows 本地运行；Pages 的 Linux 构建只使用提交后的 PNG，不尝试运行 WPF。程序发布版本与二进制不会因更新网站而自动升版或替换。

## 验证边界

站内资源、锚点与静态 JavaScript 由脚本检查；响应式与交互的本轮结果见 [网站验证记录](validation/website.md)。桌面浏览器模拟视口不等于 iOS、Android 或平板实机验收。Windows 桌面应用本身的验证继续以 [VALIDATION.md](VALIDATION.md) 为准。


## 三项目统一更新

系列切换、职责关系、跨仓库链接与共享视觉层见 [Chronos Pages 维护说明](CHRONOS_WEBSITES.md)。
