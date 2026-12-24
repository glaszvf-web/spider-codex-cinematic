# 红衣蜘蛛侠 · ChatGPT 电影感开屏

给 Windows 版 ChatGPT / Codex 桌面端做的开屏启动器：手腕蛛丝射出，白蛛网铺满夜景城市，红色面罩亮起，停留一拍，再把你稳稳送进工作台。

二次创作自 Iris-change 的 [spider-codex](https://github.com/Iris-change/spider-codex)。原版是迈尔斯 + 红衣蜘蛛侠双角色，这里只保留了红衣蜘蛛侠，也重新接上了我本地那套皮肤与回复卡片注入链。

> 如果它让你打开 ChatGPT 时多了半秒钟的好心情，顺手点一颗星吧，这对我真的很重要。

## 为什么会有这个版本

大概是某个凌晨一点多，我盯着 ChatGPT 原本的贾维斯开屏看了很久，突然觉得该给它换件新衣服了。翻来翻去找到 Iris-change 的 spider-codex，红蓝蛛网的质感和红衣面罩太对味；可惜它播完会直接拉起原生 Codex，不会带调试端口，皮肤和回复卡片就都被留在门外了。

于是把代码抱回来改。一开始只是想让它「能用」，改着改着就停不下来了：窗口铺满屏幕、背景压上电影调色、退场不再闪一下、字标别跳出来吓人、圆环旋转不能一顿一顿……等回过神来，天已经亮了。

它不是官方产品，也不是什么大项目，只是一个普通人想让每天打开软件的那几秒，更像一段电影片头。

## 开屏里演些什么

- 黑场淡入，全屏铺满（含任务栏），不露桌面边框
- 手腕蛛丝 → 白蛛网盖满蜘蛛侠夜景城市 → 红球浮出
- 揭晓瞬间：细环冲击波、水平镜头横芒、半调点环、`SPIDER-SENSE` 微字
- 面罩成形：贴脸呼吸光边、1px 发丝环、四段猩红短弧、72 根细刻度、四角取景弧、红/银拖尾弧、下弧频谱条、蜘蛛感应涟漪
- 左上 `SPIDER-MAN / SCARLET PROTOCOL` 字标，右上 `SPIDER-SENSE`，底部进度条与 `FRAME nnn / 359`
- 停留等后台皮肤注入完成 → 黑场遮罩 380ms → 整窗渐隐 900ms → 聚焦 ChatGPT
- 头像下方 `SPIDERMAN WORKSPACE` 磨砂暗玻璃字标，约 5.2s 起 1.15s 缓入；点击模式也会保留

## 和原版哪里不一样

1. **只有红衣蜘蛛侠**：原版的 `detail-transparent-frames`（迈尔斯）、`NEXT` 角色切换与 `next-role.txt` 都已移除。
2. **可选的后台预热链**：开播同时调用 `config.json` 里 `bootScript` 指向的脚本（例如我用的 `codex-boot.ps1 -NoBoot`），带调试端口拉起 ChatGPT 并注入皮肤/回复卡片；不配置就纯播动画，不报错。
3. **普通硬件加速全屏窗**：从 `AllowsTransparency` 分层窗改为不透明全屏窗，配电影调色背景、暗角与缓慢推近。
4. **合成线程 HUD**：圆环、刻度、短弧、拖尾弧、背景光效都预烘焙成位图，由 WPF 独立旋转/透明度动画在合成线程驱动；头像换帧走单次 `DrawImage`，不触发布局重排。
5. **预热窗口不隐藏**：把 ChatGPT 大窗压到全屏开屏后面而不是 `SW_HIDE`，避免 WebView 被节流导致皮肤注入偶发失败。
6. **路径可移植**：默认相对 exe 目录查找，`config.json` 可覆盖 `bootScript` / `bootLog` / `logFile` / `heroImage`，源码不含机器绝对路径。

## 目录

```
.
├─ src/ShortcutLauncher.cs    单文件 WPF 启动器
├─ src/build.ps1              .NET Framework 4.x csc 构建脚本
├─ config.example.json        配置样例
├─ DISCLAIMER.md              中英双语致敬/版权声明
├─ THIRD-PARTY-NOTICES.md     第三方版权速查
├─ LICENSE                    上游 MIT 许可 + 二次修改声明
├─ ASSET-MANIFEST.yaml        资产范围与来源
└─ assets/README.md           背景图放置说明
```

## 本仓库只放代码和文档

蜘蛛侠的角色形象、动画帧与图标不在 MIT 授权范围内（详见 [DISCLAIMER.md](./DISCLAIMER.md) 和 [THIRD-PARTY-NOTICES.md](./THIRD-PARTY-NOTICES.md)）。所以这个公开仓库**故意没有塞进** 360 帧 PNG、图标与开屏背景图：

1. 红衣蜘蛛侠 360 帧：从上游 [Iris-change/spider-codex](https://github.com/Iris-change/spider-codex) 获取 `scarlet-transparent-frames/`（共 360 张透明 PNG 和 `manifest.json`），放到 `Spider-Shortcut.exe` 同级目录。
2. 开屏背景图：`assets/splash-bg.jpg` 是可选的，任何深色夜景 16:9/16:10 图片都能用；不准备也行，会退回到纯深色底。
3. 图标：`Spider-Codex.ico` 同样来自上游，编译脚本检测到它就打包，没放也能正常编译。

## 构建

需要 Windows x64 与系统自带的 .NET Framework 4.x（`csc.exe`）。

```powershell
cd src
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
# 产出 src\Spider-Shortcut.exe
```

把 `Spider-Shortcut.exe` 放到与 `scarlet-transparent-frames\`、`assets\` 同级的位置，再把 `config.example.json` 复制为 `config.json` 按需修改。

```json
{
  "mode": "auto",
  "autoHoldMs": 1800,
  "fadeMs": 900,
  "effects": true,
  "bootScript": "C:\\CodexBoot\\codex-boot.ps1",
  "bootLog": "C:\\CodexBoot\\logs\\codex-boot.log",
  "logFile": "C:\\CodexBoot\\logs\\boot.log",
  "heroImage": "C:\\CodexBoot\\assets\\splash-bg.jpg"
}
```

- `mode`：`auto` 播完自动进；`click` 定格后点 `SPIDERMAN WORKSPACE` 再进
- `effects`：设为 `false` 可关掉全部矢量特效（低负载应急）
- 路径字段可省略：省略时相对 exe 目录查找，没有宿主预热脚本会自动退化为只播动画
- 自检：`Spider-Shortcut.exe --selftest`

## 版权、致敬与素材边界

- **原作者**：Iris-change，项目 [Iris-change/spider-codex](https://github.com/Iris-change/spider-codex)（MIT，commit `6122f7b`）。
- 本仓库是其 MIT 许可下的二次创作，保留原作者版权与许可声明；代码、构建脚本与文档同样按 MIT 提供。
- 这是一个**粉丝自制的非官方、非商业致敬作品**，与迪士尼（Disney）、漫威（Marvel）、索尼（Sony）、OpenAI 没有任何关联、授权、赞助或背书关系。
- 本作**只有一位角色——红衣蜘蛛侠（Spider-Man / Scarlet Spider，彼得·帕克）**，**不包含迈尔斯·莫拉莱斯（Miles Morales）**。
- 蜘蛛侠、彼得·帕克、战衣设计、名称与相关标志的著作权与商标权归**迪士尼 / 漫威及其关联权利方**所有。
- MIT 许可只覆盖本仓库的代码、脚本与文档；动画帧、角色形象、图标**不随 MIT 授权**，请勿商用；如权利方提出异议，请立即停止使用并删除相关素材。
- 完整声明见 [DISCLAIMER.md](./DISCLAIMER.md)。

## 最后一句

如果这个开屏让你每天打开 ChatGPT 时多了半秒钟的好心情，或者让你想起某个熬夜改代码的晚上——给它点一颗星吧，这对我真的很重要。