<!-- DOUBAO-ORIGIN · PUBLIC-RELEASE-CHECKLIST · Maintainer (DOUBAO-ORIGIN) 2026-12-22 / 更新 2026-12-25 -->
# 公开发布检查清单（状态：已开源 · 仅代码）

> 本仓库已在 GitHub 公开：**只开源代码、构建脚本与文档**。
> 角色素材（动画帧、角色形象、图标、背景图、演示截图/GIF）不随仓库分发，也不在 MIT 授权范围内。

## 已完成

- [x] 署名完整：原作者 Iris-change、上游仓库 URL、commit `6122f7b`、MIT 原文 LICENSE 与修改声明。
- [x] 明确二次创作：README / DISCLAIMER / THIRD-PARTY-NOTICES / ASSET-MANIFEST 均写明基于 `Iris-change/spider-codex` 二次开发。
- [x] **开源范围醒目**：README 顶部、DISCLAIMER、THIRD-PARTY-NOTICES、LICENSE、ASSET-MANIFEST 均写明本仓库只开源代码；`docs/preview.gif`/`preview.mp4` 只是实机预览录像，不构成素材分发、不在 MIT 范围。
- [x] 角色范围明确：**只有红衣蜘蛛侠一位角色**；明确**不包含迈尔斯·莫拉莱斯**。
- [x] 防御性版权声明：粉丝自制非官方非商业致敬作品；**角色/形象/名称版权归迪士尼（Disney）、索尼（Sony）/ 漫威（Marvel）及其关联权利方**；与 Disney、Sony、Marvel、OpenAI 无关联、无授权、无背书；MIT 仅覆盖代码/脚本/文档；禁止商用；权利方要求即删除（take-down）。
- [x] 转述并扩写上游 Iris-change 原始素材声明。
- [x] 代码可移植：源码无机器专属绝对路径，默认路径相对 exe 目录，可由 `config.json` 覆盖；`--selftest` 在无宿主脚本时也 PASS。
- [x] 仓库文件清单确认：仅源码、构建脚本、配置样例、文档，以及一段本仓库实机运行的演示录像 `docs/preview.gif` / `docs/preview.mp4`；无 `.exe`、无动画帧源图、无图标、无背景图。
- [x] `src/build.ps1` 在无 `Spider-Codex.ico` 时实测可编译通过（产出 `Spider-Shortcut.exe`）。

## 后续维护时再核对

- [ ] 每次改动后确认仓库里仍未误加角色素材、截图、本机绝对路径或无关文件。
- [ ] 发 Release 时再次写明「仓库仅开源代码；红衣蜘蛛侠角色版权归迪士尼、索尼/漫威；需自行从上游获取动画帧」。
- [ ] 不配置 `bootScript` 时仍能正常播放并交接到 ChatGPT（standalone 模式）；配置宿主脚本时预热/皮肤链正常。
