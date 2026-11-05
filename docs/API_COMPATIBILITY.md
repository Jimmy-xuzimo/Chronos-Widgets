# 工作台 API 兼容

兼容基线：[Chronos Monitoring v4.0.0](https://github.com/Jimmy-xuzimo/Chronos-Monitoring/tree/v4.0.0)。客户端不要求新增服务端接口。自定义后端必须遵循以下形状；不是任意监控系统的通用适配器。

| 接口 | 使用字段／行为 |
|---|---|
| GET `/api/session` | `authenticated`, `csrf`；建立 Cookie 会话 |
| POST `/api/login` | JSON `username,password`；`X-CSRF-Token`；返回新 `csrf` |
| POST `/api/logout` | Cookie 与 CSRF，结束会话 |
| GET `/api/overview` | `nodes,calendar,services,github,news,weather,alerts,entries` |
| GET `/api/nodes` | `items[]`：`id,name,kind,status,cpu,mem,disk,rx,tx,updated` |
| GET `/api/calendar` | `events[]` 与 `sources[]`；事件 `title,start,end,date,location,teacher,periods,description,warning,untimed,all_day` |
| GET `/api/stats?node=ID` | `cpu,mem,swap,system,net,disks,processes,source` |
| GET `/api/history?node=ID&range=24h` | `points[]`：Unix 秒 `ts`、`cpu,mem,rx,tx,disk,read,write`；范围 `1h,24h,7d,30d` |
| GET `/api/services` | `items[]`：`id,name,url,status,updated,data`；data `status,code,ms,cert_expires` |
| GET `/api/services/ID/history` | `checks[]` 与 `availability`，服务端当前保留的 24h 视图 |
| GET `/api/github` | 来源包裹 `data`：`repos[],prs[],releases{}` |
| GET `/api/news[?date=YYYY-MM-DD]` | 来源包裹 `data`：`date,dates[],items[]`；标题、分类、来源、URL |
| GET `/api/weather` | 来源包裹 `data`：地点、实况与 `forecast[]` |
| GET `/api/alerts` | `items[]`：`title,detail,created,resolved` |

来源包裹通常为 `{data,status,updated,attempted,error}`，`status='ok'` 表示同步正常。时间戳为 Unix 秒，课程起止为含时区的 ISO 8601。课程展示固定中国时区，保留服务端实际日期；不自行移课。

网站探测地点沿用服务端含义，不能据此宣称全球多地区可用。客户端每分钟读取网站缓存，服务器实际探测频率由工作台设置决定。

所有业务接口要求登录 Cookie。除了登录／注销，客户端不写入服务端业务配置。站点若在根路径外部署，需要另行适配；首版只接受 HTTPS 根地址。测试 harness 的 HTTP 例外仅用于显式启用的 loopback 测试，不出现在连接 UI。


## Chronos Agents 接入边界

Widgets 继续读取 Monitoring 的 `/api/nodes`、`/api/stats` 与历史等接口，不直接读取 Agents Hub。若设备已迁移至 Agents，请在工作台后端安装 [只读适配器](https://github.com/Jimmy-xuzimo/Chronos-Agents/tree/main/adapters/chronos-monitoring)，保留原节点 ID 并验证空指标、离线状态和历史切换。Widgets 的账号仍是工作台网页账号，不使用 Hub 配对码或设备凭据。详见 [系列接入指南](CHRONOS_ECOSYSTEM.md)。
