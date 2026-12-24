<!-- DOUBAO-ORIGIN · PUBLIC-RELEASE-CHECKLIST · Maintainer (DOUBAO-ORIGIN) 2026-12-22 -->
# 公开发布前检查清单（当前状态：已打包就绪，**尚未发布**）

> 本包已按公开发布标准整理，但**现在不发布**。将来要上传 GitHub / 其他仓库时，按此清单过一遍。

## 已完成（2026-12-22）

- [x] 署名完整：原作者 Iris-change、上游仓库 URL、commit `6122f7b`、MIT 原文 LICENSE 与修改声明。
- [x] 明确二次创作：README / DISCLAIMER / THIRD-PARTY-NOTICES / ASSET-MANIFEST 四处均写明基于 `Iris-change/spider-codex` 二次开发。
- [x] 角色范围明确：**只有红衣蜘蛛侠一位角色**；多处醒目标注**不包含迈尔斯·莫拉莱斯**（无帧、无图标、无切换入口），包内只有 `scarlet-transparent-frames/`。
- [x] 防御性版权声明：粉丝自制非官方非商业致敬作品；角色/形象/名称版权归迪士尼（Disney）/漫威（Marvel）及关联权利方；与 Disney/Marvel/Sony/OpenAI 无关联、无授权、无背书；MIT 仅覆盖代码/脚本/文档，帧与图标不在 MIT 范围；禁止商用；权利方要求即删除（take-down）。
- [x] 转述并扩写上游 Iris-change 原始素材声明。
- [x] 代码可移植：源码无机器专属绝对路径，默认路径相对 exe 目录，可由 `config.json` 覆盖；`--selftest` 在无宿主脚本时也 PASS。
- [x] 隐私/许可闸门 `check_publish.py` 零命中。
- [x] 资产清单 `ASSET-MANIFEST.yaml` 与目录、zip、SHA256 一致。

## 发布当天再核对

- [ ] 解压 zip 到全新目录，确认 `scarlet-transparent-frames`（360 帧 + manifest）与 `assets/splash-bg.jpg`、`src/`、LICENSE、DISCLAIMER 齐全。
- [ ] 在干净 Windows 11 机器上 `build.ps1` 编译通过，`Spider-Shortcut.exe --selftest` 通过。
- [ ] 不配置 `bootScript` 时能正常播放并交接到 ChatGPT（standalone 模式）；配置宿主脚本时预热/皮肤链正常。
- [ ] 全仓搜索确认无本机绝对路径、内部称谓、个人截图与无关文件（如复查 `check_publish.py`）。
- [ ] 在仓库首页固定展示 DISCLAIMER（或 `SECURITY`/`NOTICE` 同样醒目位置），release 说明再次写明「仅红衣蜘蛛侠、不含迈尔斯、非官方致敬、角色版权归 Disney/Marvel」。
- [ ] 上传前确认账号/仓库权限与许可证（代码 MIT；素材边界在 README、DISCLAIMER、LICENSE 同步声明）。
- [ ] 如未来希望更保守：可考虑只发布代码 + 脚本 + 文档，将 `scarlet-transparent-frames/` 与图标改为用户自行从上游获取（当前按上游同口径随包附带）。
