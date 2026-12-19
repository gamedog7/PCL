# PCL2 · 蔚蓝档案风 fork（Windows + 安卓双平台）

基于 [Meloong-Git/PCL](https://github.com/Meloong-Git/PCL) 2.99.1.1 的第三方修改版：把官方陆续下线的功能接回来，换成学院蓝 + 看板娘的界面，并把下载和启动都提速。安卓版用 [Zalith Launcher 2](https://github.com/ZalithLauncher/ZalithLauncher2) 作启动内核，源码同样在本仓库里。

- 最新版本：**[2.99.1.1-fork.22](https://github.com/gamedog7/PCL/releases/tag/2.99.1.1-fork.22)**（正式版，修复 ColorOS 14 应用名乱码/壁纸立绘加固 + Windows 今日人品溢出崩溃）
- 上一正式版：**[2.99.1.1-fork.21](https://github.com/gamedog7/PCL/releases/tag/2.99.1.1-fork.21)**（全高版本智能融合 1.20.1 ~ 26.4.1+）、**[2.99.1.1-fork.20](https://github.com/gamedog7/PCL/releases/tag/2.99.1.1-fork.20)**（三合一模组融合）
- 上一预发布：**[2.99.1.1-fork.18-beta](https://github.com/gamedog7/PCL/releases/tag/2.99.1.1-fork.18-beta)**（安卓界面百分百还原蔚蓝档案风）
- 更早正式版：**[2.99.1.1-fork.17](https://github.com/gamedog7/PCL/releases/tag/2.99.1.1-fork.17)**（十全十美）、**[2.99.1.1-fork.16](https://github.com/gamedog7/PCL/releases/tag/2.99.1.1-fork.16)**（修复设置页崩溃）
- 历史版本：**[2.99.1.1-fork.15](https://github.com/gamedog7/PCL/releases/tag/2.99.1.1-fork.15)**（有设置页崩溃，别用）、**[2.99.1.1-fork.14-beta](https://github.com/gamedog7/PCL/releases/tag/2.99.1.1-fork.14-beta)**、**[2.99.1.1-fork.13-beta](https://github.com/gamedog7/PCL/releases/tag/2.99.1.1-fork.13-beta)**、**[2.99.1.1-fork.12](https://github.com/gamedog7/PCL/releases/tag/2.99.1.1-fork.12)**
- 平台：Windows 7 SP1 及以上，需要 .NET Framework 4.8；安卓 8.0（API 26）及以上
- 性质：第三方 fork，非官方版本，请优先支持原版 PCL
- B 站：[空间地址](https://space.bilibili.com/3546881030359644)

## 仓库结构

```
Plain Craft Launcher 2/   Windows 版源码（VB.NET + WPF）
android/                  安卓版源码（Kotlin + Compose + Zalith 启动内核）
.github/workflows/
  build.yml               Windows 版构建（Debug / Release）
  android-build.yml       安卓版构建（五 ABI 矩阵，可被复调用）
  android-push.yml        推 android/ 时跑 Debug 包
  android-release.yml     发布 Release 时自动把 APK 挂上去
```

两个平台都在本仓库里编译、同一个 Releases 页面下载，不再分仓库。

## 恢复了什么

### 1. Minecraft 下载

官方在 2.99.0.0 以合规为由关掉了 MC 下载。本 fork 移除了版本、加载器、整合包下载链路上的下线拦截，安装页恢复可用。

### 2. 联机下载

官方把联机入口强制隐藏（`UiHiddenPageLink` / `UiHiddenSetupLink`），开源版还会在获取配置时直接抛错。本 fork 把这两个开关改为强制显示，并内置了一份最小联机配置（EasyTier 2.6.4 公开 release），联机页和联机设置重新出现。

### 3. 百宝箱

官方开源仓库里百宝箱只留了一句“为便于维护，开源内容中不包含百宝箱功能”。本 fork 重新实现了四件套：

| 功能 | 说明 |
| --- | --- |
| 内存优化 | 启动前清空各进程工作集，大型整合包少卡一下 |
| 垃圾清理 | 缓存、临时文件、残留 `.tmp` 一键清 |
| 今日人品 | 每天一个固定随机数，抄作业前先测 |
| 自定义下载 | 填链接直接多线程拉取，不跳浏览器 |
| 存档备份 | 一键把当前版本 `saves` 压成 zip 存到 `PCL\SaveBackups\`，每个版本保留最近 5 份 |
| 诊断日志打包 | PCL 日志 + 游戏日志 + 系统信息打成 zip，发 issue 直接拖 |
| Windows 游戏模式 | 开关当前用户的 Game Mode 注册表项，让系统优先分配资源 |
| 最近启动 | 记录最近 10 次成功启动的版本与时间，可一键清空 |
| 快捷目录 | 直接打开当前版本的游戏 / 存档 / 截图目录 |

### 4. 下载提速

- 默认线程数 63 → **127（128 并发）**
- 读缓冲 64 KB
- GitHub 域名不再被强制单线程，Release CDN 的 Range 支持被完整利用
- 保留 BMCLAPI 镜像与官方源切换

实测同一条宽带、同一个资源：官方单线程 0.13 MB/s，本 fork 约 0.99 MB/s。

### 5. 下载镜像节点（fork.12 起）

设置 → 系统 → 下载 → 下载镜像节点，三档可选：

| 选项 | 实际节点 |
| --- | --- |
| BMCLAPI 官方节点（默认） | `https://bmclapi2.bangbang93.com` |
| BMCLAPI 备用节点 | `https://bmclapi.bangbang93.com` |
| 自定义 | 自己填，需兼容 BMCLAPI 的路径格式 |

改写发生在网络请求与下载链接的最底层，所以版本列表、Forge/NeoForge/Fabric/Quilt 版本清单、资源与库文件下载都会跟着走同一个节点，不需要逐项设置。

### 6. 蔚蓝档案风界面

- 学院蓝主色 + 天青点缀，主色调仍是蓝
- 6 张原创壁纸：学园走廊、教室夕阳、学园天台、图书馆、樱花庭院、夜色校舍
- 设置页壁纸选择器，点缩略图立即切换，带 150 ms 缩放与描边动画
- 2 位原创看板娘：主页横幅、更多页、设置侧栏、关于页、壁纸
- 卡片圆角、阴影、标题栏渐变统一调整

### 7. 启动提速

- 窗口出现动画 600 → 300 ms
- 启动图淡出 400 → 120 ms
- 支持库校验可跳过 SHA1，只比文件大小（设置 → 启动 → 启动时快速校验）
- 资源存在性检查改为并行

### 8. 帧率深度加速（fork.13 起）

设置 → 启动 → 「帧率深度加速」，一个开关，默认关闭。打开后打包四件事：

| 手段 | 作用 |
| --- | --- |
| 激进 G1 调优 | 新生代 35%~40%、停顿目标 20 ms、IHOP 15%、字符串去重，GC 停顿从几十毫秒压到十几毫秒 |
| 高进程优先级 + IO 优先级 | 抢 CPU 时间片，最低帧更稳 |
| 强制独显 + 关闭全屏优化 | 写 DirectX 高性能偏好，并给 javaw 打上 `~ DISABLEDXMAXIMIZEDWINDOWEDMODE` |
| 关闭 Game DVR 后台录制 | 画面不再被持续写进内存里的环形缓冲区 |

明确不做三件事：不提前把堆压进物理页（`AlwaysPreTouch` 已移除）、不预渲染额外帧、不改你的 `options.txt`。

低配机与核显笔记本上平均帧率常见提升 10%~30%，最低帧（卡顿感）改善更明显；高配机收益主要在帧率稳定性。启动速度不受影响，不改游戏文件。

### 9. 十全十美（fork.17 的十个新功能）

| # | 功能 | 位置 | 说明 |
| --- | --- | --- | --- |
| 1 | 壁纸自动轮播 | 设置 → 界面 → 壁纸 | 关闭 / 每 1 / 5 / 15 分钟，按六张壁纸的顺序自动换下一张并弹提示 |
| 2 | 存档保护 | 设置 → 启动 → 存档保护 | 启动前自动把当前版本的 `saves` 压成 zip，每个版本保留最近 5 份；失败只记日志不挡启动 |
| 3 | 镜像节点测速 | 设置 → 系统 → 下载镜像节点 | 一次测官方 / 备用 / 自定义三个节点的 TCP 延迟，标出最快的一个 |
| 4 | 智能内存推荐 | 设置 → 启动 → 内存分配 | 按本机物理内存分档推荐（2G→1G … 32G→12G），一键切到自定义并填好滑块 |
| 5 | 一键诊断打包 | 更多 → 百宝箱 → 诊断日志打包 | 收集 PCL 日志、LatestLaunch.bat、游戏 latest/debug 日志、最新 crash-report 与系统信息 |
| 6 | Windows 游戏模式 | 更多 → 百宝箱 → Windows 游戏模式 | 一键开关当前用户的 `HKCU\Software\Microsoft\GameBar` 各项，随时可在系统设置改回 |
| 7 | 最近启动记录 | 更多 → 百宝箱 → 最近启动 | 每次启动成功记一行版本与时间，最多 10 条，可一键清空 |
| 8 | 快捷目录入口 | 更多 → 百宝箱 → 快捷入口 | 一键打开当前版本的游戏目录 / 存档目录 / 截图目录 |
| 9 | 检查 fork 更新 | 更多 → 关于 → 检查 fork 更新 | 读取 GitHub Releases 最新 tag 并与当前版本比对，可一键打开发布页 |
| 10 | 看板娘彩蛋 | 主页横幅、百宝箱头图 | 点一下看板娘，随机蹦出一句蔚蓝档案风格的台词 |

### 10. 安卓界面百分百还原（fork.18-beta 预发布）

| 项目 | 说明 |
| --- | --- |
| 渐变标题栏 | 与 Windows 相同的 #1F55C1 → #1C90E3 → #33CCEB 渐变，左侧 PCL 标志，四页签：启动 / 联机 / 下载 / 设置 |
| 学园事务局横幅 | 主页顶部 108dp 渐变横幅「学园事务局」+ 副标题 + 右侧看板娘，点看板娘随机蹦出蔚蓝档案风台词 |
| 六张学园壁纸 | 与 Windows 相同的 Wall1~6，未设自定义背景时自动铺底，可在 设置 → 界面 → 壁纸 里选择或关闭 |
| 壁纸自动轮播 | 关闭 / 每 1 / 5 / 15 分钟自动切换下一张 |
| 蓝白配色 | 新增「蔚蓝档案」主题色并设为默认，卡片、导航栏自动适配 |
| PCL 启动面板 | 启动页改为左侧面板：账号卡 → 版本卡 → 54dp 高渐变「启动游戏」大按钮 → 「版本选择」按钮 |

### 11. 绝对顺滑 + 圆润（fork.19 正式版）

| 项目 | 修复内容 |
| --- | --- |
| 切页零等待 | 去掉页面切换前串行的旧页退场（70~140ms）＋间隔等待，`SwapClock` 进场延迟归零；新页面内部短动画 350ms → 170ms，错峰 25ms → 10ms（封顶 60ms），动画默认速度 ×1.5 |
| 首次渲染即显示 | `BaseScreen` 首次组合就按目标可见性渲染，不再首帧不可见等一帧 |
| 壁纸不再主线程解码 | 新增 `BuiltinAssets`：2047×1152 壁纸后台按 1280 降采样解码（约 1024×576）、看板娘按 720 降采样，单线程解码并常驻缓存，淡入 220ms |
| 启动预热 | `MainActivity.onCreate` 后台按「当前壁纸 → 看板娘 → 其余五张壁纸」顺序预热，进主页、切壁纸、自动轮播均不再解码 |
| 全局大圆角 | 全局 Material `Shapes`：中 20dp / 大 26dp / 超大 32dp；主页卡片与按钮 10dp → 22dp；学园横幅 8dp → 20dp；顶部渐变栏底部 20dp 圆角；设置项外 32dp / 内 12dp 且组内间距 6dp |

### 12. 全高版本智能融合（1.20.1 ~ 26.4.1+ 全覆盖，跳过低版本，fork.20 → fork.21）

下载选择栏新增「三合一融合」入口（Windows 版本选择页顶部 `三合一融合` 卡片，安卓筛选栏 `三合一融合` 芯片；低版本 `< 1.20.1` 自动隐藏）。`fork.21` 升级为三层全高版本架构：

| 层级 | 覆盖版本 | 实际行为 |
| --- | --- | --- |
| **L1 原生双端融合** | `1.20.1`（Forge）、`1.21` / `1.21.1` / `26.1.2` / `26.2`（NeoForge）及后续官方新版 | 自动配齐 `Sinytra Connector` + `Forgified Fabric API` + `Connector Extras`（+ 26.x 必选 `Launchpad`）；反向支持 `Kilt`（`1.20.1` / `1.21.1`） |
| **L2 基础桥接层** | `26.1` / `26.1.1` 等已有 FFAPI / Launchpad 的无混淆版本 | 自动配齐 `NeoForge` + `Forgified Fabric API` + `Launchpad`，并启用自动换端 |
| **L3 智能换端器** | **全部 `1.20.1 ~ 26.4.1+`（含 `1.20.2~1.20.6`、`1.21.2~1.21.11`、`26.3`、`26.4`、`26.4.1`）** | 启动前（启用 `pcl_fusion.json` 的实例）或百宝箱「一键智能换端」自动扫描 `mods/`，识别每个 jar 的加载器清单，通过 Modrinth SHA-1 批量反查，把异端模组替换为当前底座原生版并补齐必选依赖；原文件安全备份到 `mods/.fusion_backup/` |

### 13. 稳定性与 ColorOS 14 修复（fork.22 正式版）

- **安卓应用名乱码修复**：`android/ZalithLauncher/gradle.properties` 原先直接写 UTF-8 中文 `PCL 安卓版`，Gradle 按 ISO-8859-1 解析后在 APK `AndroidManifest.xml` 中变为 `PCL å®‰å “ç‰ˆ`；现改为标准 Unicode 转义 `PCL \u5B89\u5353\u7248`，彻底恢复正常中文名
- **安卓默认壁纸与看板娘立绘加固**：`BuiltinAssets` 增加 `openRawResource` / `decodeStream` 与 `RGB_565` 多级兜底及错误日志；`PclHomeBanner` 与 `BuiltinWallpaperBackground` 在异步解码失败时自动回退到 `painterResource`；新增 `res/raw/keep.xml` 防止 `shrinkResources` 误删；将内置壁纸遮罩透明度由 `0.52` 调整为 `0.38`，提升 ColorOS 14 等高对比/深色模式下的通透度
- **Windows「今日人品 / 抽一签」崩溃修复**：VB.NET 默认开启整数溢出检查，原 `GetJrrpScore` 使用 32 位 `Integer` 执行 `Hash * 31` 会触发 `System.OverflowException`；现改为 64 位 `Long` 计算（`&H7FFFFFFFL` 掩码），彻底消除溢出

## 下载

最新正式版：**[2.99.1.1-fork.22](https://github.com/gamedog7/PCL/releases/tag/2.99.1.1-fork.22)** · [整页 Releases](https://github.com/gamedog7/PCL/releases)

| 平台 | 文件 |
| --- | --- |
| Windows | `PCL-2.99.1.1-fork.22.exe`，双击即用，免安装 |
| 安卓（通用，全 ABI） | `PCL-2.99.1.1-fork.22-android.apk` |
| 安卓 arm64 | `PCL-2.99.1.1-fork.22-android-arm64-v8a.apk`，体积小一半 |
| 安卓 armeabi-v7a | `PCL-2.99.1.1-fork.22-android-armeabi-v7a.apk` |
| 安卓 x86 / x86_64 | `PCL-2.99.1.1-fork.22-android-x86.apk` / `-x86_64.apk` |

Windows 和安卓都在本仓库同一个 Releases 页面里，安卓包的编译与上传由工作流自动完成。

历史版本（fork.6 ~ fork.16）都保留着，没有覆盖：
[fork.16](https://github.com/gamedog7/PCL/releases/tag/2.99.1.1-fork.16) ·
[fork.15](https://github.com/gamedog7/PCL/releases/tag/2.99.1.1-fork.15) ·
[fork.14-beta](https://github.com/gamedog7/PCL/releases/tag/2.99.1.1-fork.14-beta) ·
[fork.13-beta](https://github.com/gamedog7/PCL/releases/tag/2.99.1.1-fork.13-beta) ·
[fork.12](https://github.com/gamedog7/PCL/releases/tag/2.99.1.1-fork.12)

## 安卓版说明

启动内核沿用 Zalith（PojavLauncher 启动核心），默认学院蓝配色、PCL 风格图标，功能与 Zalith 原版对齐，另外加了：

- 下载页四合一面板：四合一 / Forge / NeoForge / Fabric / Quilt / 衍生版一键筛选
- 衍生加载器补全：Legacy Fabric、Babric、Quilt、Cleanroom 均有入口与说明
- 资源平台下载源可选「自定义」，填自建 BMCLAPI 兼容镜像即可

- 源码：本仓库 `android/` 目录
- 要求：Android 8.0（API 26）及以上；优先装 `arm64-v8a`
- 签名：本项目自签名，和 Zalith 官方版不能互相覆盖安装

## 自己编译

### 全自动（推荐）

Fork 本仓库后：

- 改动 `Plain Craft Launcher 2/**` → `Build` 工作流自动跑，Release 产物是 `Plain Craft Launcher 2.exe`
- 改动 `android/**` → `Android Debug` 工作流自动跑
- 在网页上创建一个 Release → `Android Release` 自动编五个 ABI 的 APK 并挂到该 Release 上

注意：仓库里还有一个模板工作流 `dotnet-desktop.yml`，它缺少本项目需要的依赖，必定失败，看构建结果时请认准 `Build` 和 `Android Release`。

### 本地（Windows 版）

1. Visual Studio 2022，安装“.NET 桌面开发”
2. 打开 `Plain Craft Launcher 2.sln`
3. 配置选 `Release`，平台 `Any CPU`，生成
4. 产物在 `Plain Craft Launcher 2/bin/Release/`

### 本地（安卓版）

需要 JDK 21 + Android SDK（NDK 27）+ Rust 工具链（`cargo-ndk`）：

```bash
cd android
./gradlew ZalithLauncher:assembleRelease -Darch=arm64
```

产物在 `android/ZalithLauncher/build/outputs/apk/release/`。

## 已知限制

- 正版登录需要自备微软 OAuth Client ID（环境变量 `PCL_MS_CLIENT_ID`）
- CurseForge 搜索需要自备 API Key（`PCL_CURSEFORGE_API_KEY`）
- “PCL 特供版本”列表由官方联网下发，开源版没有这份清单，因此列表为空
- 更新通知与匿名统计在开源版中关闭

## 致谢与许可

- 原项目：[Meloong-Git/PCL](https://github.com/Meloong-Git/PCL)，作者龙腾猫跃；本项目只是第三方修改，请通过[爱发电](https://afdian.com/a/LTCat)支持原作者
- 安卓版：[ZalithLauncher/ZalithLauncher2](https://github.com/ZalithLauncher/ZalithLauncher2)，GPL-3.0；`android/` 目录沿用其许可证，与 Windows 版源码各自独立
- 联机模块：[EasyTier](https://github.com/EasyTier/EasyTier)，LGPL-3.0
- 壁纸与看板娘为本 fork 原创素材
- 仅用于学习与交流，Minecraft 请购买正版
