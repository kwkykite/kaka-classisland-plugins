# 星轨课表 1.0 · 卡卡守护 1.2

<p>
  <img src="https://img.shields.io/badge/ClassIsland-2.1.x-6366F1?style=for-the-badge" alt="ClassIsland 2.1.x" />
  <img src="https://img.shields.io/badge/%E6%98%9F%E8%BD%A8%E8%AF%BE%E8%A1%A8-v1.0.0.0-22D3EE?style=for-the-badge" alt="星轨课表 v1.0.0.0" />
  <img src="https://img.shields.io/badge/%E5%8D%A1%E5%8D%A1%E5%AE%88%E6%8A%A4-v1.2.0.0-F472B6?style=for-the-badge" alt="卡卡守护 v1.2.0.0" />
</p>

卡卡为 **ClassIsland 2.1.x** 制作的两款插件：**星轨课表**（主界面课表 / 快讯 / 百宝箱组件套件）和 **卡卡守护**（独立后台加固插件）。本仓库包含两款插件的 C# 源码与可安装的 `.cipx` 包。

> 星轨课表是第三方插件，与 ClassIsland 官方无隶属关系。片尾引用官方标语「你的课表，无限可能」仅用于致敬。

## 下载

| 方式 | 星轨课表 1.0 | 卡卡守护 1.2 |
| :--- | :--- | :--- |
| GitHub Releases | [OrbitSchedule_1.0.0.cipx](https://github.com/kwkykite/kaka-classisland-plugins/releases/download/v1.0.0/OrbitSchedule_1.0.0.cipx) | [KakaGuard_1.2.0.cipx](https://github.com/kwkykite/kaka-classisland-plugins/releases/download/v1.0.0/KakaGuard_1.2.0.cipx) |
| 备用直链 | [下载 .cipx](https://aka.doubaocdn.com/s/Ifw0IlntQy) | [下载 .cipx](https://aka.doubaocdn.com/s/SFis7Alobi) |

**在线下载页（含宣传片、介绍与意见反馈）**：
https://ncnsuyavzr4j.doubao.link/app/app_17mrwe1uxbk

安装：把 `.cipx` 文件拖进 ClassIsland 的插件页安装，或解压到 `data/Plugins/<插件ID>/` 后重启 ClassIsland。

## 星轨课表 1.0

- 插件 ID：`cn.kankan.orbitschedule`　｜　适配 ClassIsland 2.1.x（API 2.0）
- 面向 ClassIsland 主界面的一套 Apple 风格大字号小组件：**星轨课表（480×46 单行）**、**星轨快讯（320×46）**、**星轨百宝箱（320×46）**。
- **透明玻璃轮廓**：背景与 ClassIsland 主界面一样透明，不叠加深色底；提供 `经典玻璃胶囊`、`极简纯文字`、`分段卡片`、`霓虹流光` 4 种课表外观。
- **外圈流光进度环**：彗星流光 / 雪花飘落 / 星芒闪烁 / 纯净光点 4 种特效，支持顺计与倒计方向、呼吸柔光、按剩余时间阈值变色。
- **一套设置中心**：15 套主题、26 色调色盘（12 个莫兰迪色 + 14 个光谱色）；课表、外圈进度环、剩余节数胶囊、快讯/冷知识小组件 4 个部位独立配色；9 处字号、9 个显示开关全部可调。
- **课间横向展开**：原地位于 480×46 胶囊内，只展开今日未上课程，不弹下方浮层、不遮挡课件、不挤占其他插件小组件；可在设置中单独关闭。
- **跨校通用**：优先读取官方科目档案的「初始字 / Initial」与时间表自定义课间名，被停用的课节自动跳过；支持单双周轮换、调课高亮与明日课表预告。
- **稳定与性能**：四档帧率（自动最高 120fps / 60 / 30 / 15），外圈进度弧与彗尾缓存绘制，静止时停止 vsync 请求；快讯后台每 5 分钟静默刷新；不修改 ClassIsland 主题与全局样式，与样式注入器兼容。

## 卡卡守护 1.2

- 插件 ID：`cn.kankan.kakaguard`　｜　面向 ClassIsland 2.0.x～2.1.x 的独立运行时加固插件。
- 不修改 ClassIsland 安装目录内文件、不添加主界面组件、不弹窗、不新建窗口；安装即生效，可在设置中单独关闭。
- **写锁重试**：保存配置遇到瞬时文件锁时按设定间隔退避重试（默认 30ms、最多 60 次）。
- **内存看门狗前置回收**：在 ClassIsland 自带内存看门狗检查前先做一次紧凑 GC，能回收时避免无谓重启。
- **后台轻量守护**：默认每 45 秒查看进程私有内存，高于阈值时才温和回收。
- **组件添加修复**：让编辑模式的组件库支持点击添加组件，主条「＋」入口保持原样。
- **设置分组去重与 AIIsland 值日生兼容**：跳过重复注册的设置分组，兼容 `OnDuty.json` 中 `DutyState` 的枚举值形式。
- 独立设置与状态中心：状态总览、总开关、各项阈值、诊断与日志（`data/KakaGuard.log`，超过 512 KB 自动轮换）。不采集课堂内容，不联网。

## 仓库结构

```text
OrbitSchedule/        星轨课表 1.0 源码（C# / Avalonia）
KakaGuard/            卡卡守护 1.2 源码（C#）
releases/             可安装的 .cipx 包
```

两款插件均针对 ClassIsland 2.1.x 与 .NET 环境开发，使用 Visual Studio / `dotnet build` 构建。详细功能说明见各目录内的 `README.md` 与 `manifest.yml`。

## 宣传片与反馈

- 宣传片（约 102 秒，1080p 60fps，无配音）与可点击下载区收录在[在线下载页](https://ncnsuyavzr4j.doubao.link/app/app_17mrwe1uxbk)。
- 使用中遇到问题或有想加的功能，欢迎在下载页提交意见反馈，或在本仓库开 Issue。

## 作者

**卡卡** · [@kwkykite](https://github.com/kwkykite)

偏爱苹果那样干净的界面和细腻的动效，希望教室大屏上的每一天都好看、顺手、不卡。
