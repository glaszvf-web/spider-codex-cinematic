# 蛛丝开场 · 红衣蜘蛛侠版 ChatGPT 电影感开屏

给 Windows 版 ChatGPT / Codex 桌面端做的一段开屏：手腕一抬，蛛丝射出去，白网铺满整座夜景城市，红色面罩在屏幕中央亮起来；停一拍，再把你稳稳送进工作台。

二次创作自 Iris-change 的 [spider-codex](https://github.com/Iris-change/spider-codex)。原版是迈尔斯 + 红衣蜘蛛侠双角色，这里只留下红衣蜘蛛侠，并重新接上了我本地的皮肤与回复卡片注入链。

> **开源范围先说清楚：这个仓库只开源代码。**
> 仓库里只有启动器源码、构建脚本和文档；**动画帧、角色形象、图标、背景图、演示截图/GIF 一律没有放进仓库**，也不在 MIT 授权范围内。
> 红衣蜘蛛侠（Spider-Man）、彼得·帕克、战衣设计、名称及相关标志的版权与商标权，归 **迪士尼（Disney）、索尼（Sony）/ 漫威（Marvel）及其关联权利方** 所有。本项目是非官方、非商业的粉丝致敬作品，和迪士尼、索尼、漫威、OpenAI 都没有关系。

> 如果它让你打开 ChatGPT 时多了半秒钟的好心情，顺手点一颗星吧，这对我真的很重要。

## 动画演示

原项目 [Iris-change/spider-codex](https://github.com/Iris-change/spider-codex) 把演示动图放在仓库 `docs/` 里，README 用「GIF 预览 + 点开看 MP4」的表格展示。本仓库只开源代码、不搬运角色素材，所以这里直接引用上游仓库托管的红衣蜘蛛侠演示动图与短片（未复制进本仓库）：

| 红衣蜘蛛侠开屏 | 手腕蛛丝开场 |
| :---: | :---: |
| [![红衣蜘蛛侠开屏演示（上游托管）](https://raw.githubusercontent.com/Iris-change/spider-codex/main/docs/scarlet-launch.gif)](https://github.com/Iris-change/spider-codex/blob/main/docs/scarlet-launch.mp4) | [![手腕蛛丝演示（上游托管）](https://raw.githubusercontent.com/Iris-change/spider-codex/main/docs/wrist-demo.gif)](https://github.com/Iris-change/spider-codex/blob/main/docs/wrist-demo.mp4) |
| [观看红衣蜘蛛侠短片](https://github.com/Iris-change/spider-codex/blob/main/docs/scarlet-launch.mp4) | [观看腕部蛛丝短片](https://github.com/Iris-change/spider-codex/blob/main/docs/wrist-demo.mp4) |

> 说明：动图展示的是上游原版（透明窗、迈尔斯 + 红衣蜘蛛侠双角色）里的红衣蜘蛛侠部分；本仓库的版本在它的 360 帧动画基础上，把窗口做成了全屏电影调色版，重做了 HUD、字标缓入、退场与防闪交接。本仓库本身不存放这些动图或任何角色截图。

按时间顺序，打开本仓库版本后会依次看到：

1. **黑场淡入** —— 全屏铺满，不留桌面边框；暗调夜景城市在后面缓缓推近。
2. **手腕蛛丝** —— 从屏幕边缘射出一道细蛛丝，白网在夜景上迅速铺开。
3. **红球浮出** —— 屏幕中央浮起一颗红球，细环冲击波、水平镜头横芒、半调点环和一行极小的 `SPIDER-SENSE` 跟着亮起。
4. **面罩成形** —— 红衣面罩在环心现身：贴脸呼吸光边、1px 发丝环、四段猩红短弧、72 根细刻度、四角取景弧、红/银拖尾弧、下弧频谱条，还有一圈一圈荡开的蜘蛛感应涟漪。
5. **字标与停留** —— 左上 `SPIDER-MAN / SCARLET PROTOCOL`，右上 `SPIDER-SENSE`，底部进度条和 `FRAME nnn / 359`；约 5.2 秒头像下方缓缓浮起磨砂暗玻璃的 `SPIDERMAN WORKSPACE` 字标。
6. **收黑交接** —— 等后台皮肤注入完成后，黑场遮罩 380ms、整窗渐隐 900ms，露出已经准备好的 ChatGPT，再把焦点交到主窗口。

## 为什么会有这个版本

大概是某个凌晨一点多，我盯着 ChatGPT 原本的贾维斯开屏看了很久，突然觉得该给它换件新衣服了。翻来翻去找到 Iris-change 的 spider-codex，红蓝蛛网的质感和红衣面罩太对味；可惜它播完会直接拉起原生 Codex，不会带调试端口，皮肤和回复卡片就都被留在门外了。

于是把代码抱回来改。一开始只是想让它「能用」，改着改着就停不下来了：窗口铺满屏幕、背景压上电影调色、退场不再闪一下、字标别跳出来吓人、圆环旋转不能一顿一顿……等回过神来，天已经亮了。

它不是官方产品，也不是什么大项目，只是一个普通人想让每天打开软件的那几秒，更像一段电影片头。

## 和原版哪里不一样

1. **只有红衣蜘蛛侠**：原版的 `detail-transparent-frames`（迈尔斯）、`NEXT` 角色切换与 `next-role.txt` 都已移除。
2. **可选的后台预热链**：开播同时调用 `config.json` 里 `bootScript` 指向的脚本（例如我用的 `codex-boot.ps1 -NoBoot`），带调试端口拉起 ChatGPT 并注入皮肤/回复卡片；不配置就纯播动画，不报错。
3. **普通硬件加速全屏窗**：从 `AllowsTransparency` 分层窗改为不透明全屏窗，配电影调色背景、暗角与缓慢推近。
4. **合成线程 HUD**：圆环、刻度、短弧、拖尾弧、背景光效都预烘焙成位图，由 WPF 独立旋转/透明度动画在合成线程驱动；头像换帧走单次 `DrawImage`，不触发布局重排。
5. **预热窗口不隐藏**：把 ChatGPT 大窗压到全屏开屏后面而不是 `SW_HIDE`，避免 WebView 被节流导致皮肤注入偶发失败。
6. **路径可移植**：默认相对 exe 目录查找，`config.json` 可覆盖 `bootScript` / `bootLog` / `logFile` / `heroImage`，源码不含机器绝对路径。

## 仓库目录

```
.
├─ src/ShortcutLauncher.cs    单文件 WPF 启动器（全部逻辑都在这里）
├─ src/build.ps1              .NET Framework 4.x csc 构建脚本
├─ config.example.json        配置样例
├─ DISCLAIMER.md              中英双语致敬 / 版权 / 许可声明
├─ THIRD-PARTY-NOTICES.md     第三方版权速查
├─ LICENSE                    上游 MIT 许可（仅代码/脚本/文档）+ 修改声明
├─ PUBLIC-RELEASE-CHECKLIST.md 公开发布前的自查清单
├─ ASSET-MANIFEST.yaml        资产范围与来源说明
└─ assets/README.md           可选背景图放置说明
```

## 三分钟上手（教程）

### 1. 准备文件和目录

在 Windows 上找一块空目录，最终长这样：

```
SpiderBoot\
├─ Spider-Shortcut.exe          ← 自己编译，或取 Releases
├─ config.json                  ← 从 config.example.json 复制改名
├─ scarlet-transparent-frames\  ← 从上游 Iris-change/spider-codex 获取（360 帧 PNG + manifest.json）
└─ assets\
   └─ splash-bg.jpg             ← 可选：任何深色夜景 16:9 / 16:10 背景图
```

- **红衣蜘蛛侠 360 帧**：到上游 [Iris-change/spider-codex](https://github.com/Iris-change/spider-codex) 获取 `scarlet-transparent-frames/`，整文件夹放到 `Spider-Shortcut.exe` 旁边。没有它动画跑不起来（`--selftest` 会报 Missing frames）。
- **背景图**：不放也行，会退回纯深色底；放一张自己喜欢的夜景图氛围更好。
- **图标**：把上游的 `Spider-Codex.ico` 放在 `src\` 里编译时会自动带上；不放也能编译，只是 exe 是默认图标。

### 2. 编译

需要 Windows x64 和系统自带的 .NET Framework 4.x（`csc.exe`），不用装 Visual Studio。

```powershell
cd src
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

编译成功会在 `src\` 里生成 `Spider-Shortcut.exe`，把它移到上面说的 `SpiderBoot\` 根目录。

### 3. 写配置

把仓库里的 `config.example.json` 复制到 `SpiderBoot\config.json`，按需改：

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

| 字段 | 说明 |
|---|---|
| `mode` | `auto`：播完自动进 ChatGPT；`click`：定格后点 `SPIDERMAN WORKSPACE` 再进 |
| `autoHoldMs` | auto 模式下播完后停留多久再交接（毫秒） |
| `fadeMs` | 退场整窗渐隐时长（毫秒） |
| `effects` | 设为 `false` 关掉全部矢量/HUD 特效，只留帧动画（低负载应急） |
| `bootScript` | 可选。播片时后台调用的宿主启动脚本，通常用来带调试端口拉起 ChatGPT 并注入皮肤；不配就纯播动画 |
| `bootLog` / `logFile` / `heroImage` | 可选。预热日志、本程序日志、开屏背景图路径；省略时都在 exe 同级目录找 |

### 4. 自检与运行

```powershell
.\Spider-Shortcut.exe --selftest
```

看到 `PASS: coordinate mapping; scarlet has 360 animation frames; ...`，且目录里生成 `shortcut-check.txt`，就说明坐标、360 帧和宿主脚本（如果配了）都没问题。之后直接双击 `Spider-Shortcut.exe` 即可；想换图标/入口，把这个 exe 做成桌面或开始菜单快捷方式就行。

> 小提醒：如果你也想像我一样在开屏结束后继续保留 ChatGPT 的皮肤与回复卡片，需要自己准备一个带 `--remote-debugging-port=9341` 启动并注入样式的宿主脚本（本仓库不含它，也不含任何皮肤文件）。没有这套东西也完全不影响开屏本身。

## 版权、致敬与素材边界（请认真看）

- **开源范围**：本仓库只开源**代码、构建脚本与文档**。仓库内不包含，也不会以任何形式分发动画帧、角色形象、图标、背景图、演示截图或 GIF。
- **原作者**：Iris-change，项目 [Iris-change/spider-codex](https://github.com/Iris-change/spider-codex)（MIT，commit `6122f7b`）。本仓库是其 MIT 许可下的二次创作，保留原作者版权与许可声明；代码、构建脚本与文档同样按 MIT 提供。
- **角色版权**：蜘蛛侠（Spider-Man）、彼得·帕克、猩红蜘蛛战衣、相关视觉元素、名称与标志的著作权和商标权，归 **迪士尼（Disney）、索尼（Sony）/ 漫威（Marvel）及其关联权利方** 所有。本仓库不主张对上述角色与形象的任何权利。
- **角色范围**：本作**只有一位角色——红衣蜘蛛侠（Spider-Man / Scarlet Spider，彼得·帕克）**，**不包含迈尔斯·莫拉莱斯（Miles Morales）**。
- **非官方、非商业**：这是一个粉丝自制的非官方、非商业致敬作品；与迪士尼、索尼、漫威、OpenAI 没有任何关联、授权、赞助或背书关系。请勿商用或冒充官方。
- **许可范围**：MIT License 只覆盖代码、构建脚本与文档。动画帧、角色形象、图标、背景图等素材不随 MIT 授权；如权利方提出异议，请立即停止使用并删除相关素材。
- 完整中英双语声明见 [DISCLAIMER.md](./DISCLAIMER.md)，速查版见 [THIRD-PARTY-NOTICES.md](./THIRD-PARTY-NOTICES.md)。

## 最后一句

如果这个开屏让你每天打开 ChatGPT 时多了半秒钟的好心情，或者让你想起某个熬夜改代码的晚上——给它点一颗星吧，这对我真的很重要。