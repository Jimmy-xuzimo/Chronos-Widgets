# 介绍页和截图维护

[Chronos Widgets Pages](https://jimmy-xuzimo.github.io/Chronos-Widgets/) 展示浅色、深色、明日方舟与工业废土预览。网页的外观、语言切换与安装程序各自保存设置。图片采用真实 WPF 控件、虚构数据和合成桌面。

```powershell
dotnet run --project tools/PreviewCapture -c Release -- docs/images
Copy-Item docs/images/widgets-*.png website/assets
node --check website/suite.js
python scripts/check_site.py
python -m http.server 5186 --bind 127.0.0.1 --directory website
```

源码中的截图存于 `docs/images`，Pages 从这里复制；预览服务仅指向 `website`。发布由 Pages 工作流在审计和链接检查通过后执行。
