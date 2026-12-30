# Gemini 娘 · 碎镜星穹 2.0（Star Prism Suite · 方案 B）

一套面向 **Google Antigravity** 的**零宿主注入、100% 官方接口合规**视觉主题与 60fps 独立互动桌宠工程——既开箱复刻「双层动态/静态壁纸 + 毛玻璃配色 + 106 动作图鉴 + 悬停四枚快捷光环球 + AI 思考/敲码实时联动 + 上下文监控与 `/compact` 快捷压缩 + 晶簇开屏特效 + 五语切换」，又专门为你后续**无缝替换原创角色美术**留好了自动化 FFmpeg 打包管线。

---

## 一键安装与启动

1. **安装插件并启动无黑框桌宠**：双击运行 [start.bat](start.bat)（日常直接双击 [start.vbs](start.vbs) 即可静默启动桌宠）。
2. **在 Antigravity 中启用主题**：
   - 打开插件页 `customization://star-prism-theme`（或 **Settings > Appearance > Preset**）
   - 在 **Themes** 下找到 **「碎镜星穹 · Star Prism」**（或高透版 **「碎镜星穹 · 晶透」**），点击 **Apply**。
3. **快捷急救与卸载**：
   - 选中桌宠连续按 **4 次 `Esc`**（或双击右下角系统托盘图标）：瞬时恢复默认尺寸并回到屏幕右下角。
   - 干净卸载：`powershell -ExecutionPolicy Bypass -File .\tools\uninstall.ps1`（自动保留你在 `wallpapers/` 与 `actions/custom/` 下的全部原创素材）。

---

## 悬停四枚星环快捷球（Hover Orbs）

将鼠标移到桌宠身上悬停 `0.18s`，左右外弧会自动展开 4 枚发光圆球：

1. **✦ 双层壁纸与主题球**：先选主题系列，再切 **动态壁纸（WebP/SVG）** 或 **静态 2K**，原子同步到官方主题插件，并可直接点选本地 4K 视频/图片一键导入。
2. **◈ 材质·透明·语言球**：实时调节壁纸不透明度、桌宠尺寸、透明度、反重力漂浮、**窗口边缘停靠（拖到窗口顶边或输入框上方即可自动吸附跟随）**、镜像翻转、启动开屏开关，以及 **简 / 繁 / EN / 日 / 한** 五语实时切换。
3. **♪ 106 动作与彩蛋库球**：分类检索/预览全部 106 个动作槽位（内置 24 套实时骨骼+粒子特效动作，其余槽位支持一键导入透明序列帧/视频覆盖）。
4. **⚡ 上下文监控 & 开屏球**：通过官方 `hooks.json` 实时显示当前对话模型名、工具调用状态、本地会话上下文 Token 估算进度条，支持 **一键复制 `/compact`** 与 **重播「晶簇星穹」全屏开屏特效**。

---

## 如何替换为你自己的原创作品（DIY 原创指南）

### 1. 替换原创动态 / 静态壁纸（支持 4K 视频自动压制 ≤ 4 MiB）
你可以在第 1 枚光环球点 **「导入原创视频/图片」**，或直接运行命令行：

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\pack-wallpaper.ps1 `
  -InputPath "D:\你的原创壁纸\my_4k_loop.mp4" `
  -SeriesId "my-original-theme" `
  -Title "我的原创星穹"
```
脚本会自动调用 FFmpeg 阶梯调优画质与帧率，确保生成的循环 `dynamic.webp` 和 `static.webp` 严格满足 Antigravity 官方 `≤ 4 MiB` 限制，并自动注册进双层壁纸库。

### 2. 替换 / 扩充 106 套原创桌宠动作（支持透明 WebM / MOV 或 PNG 序列帧文件夹）
把你画好的透明背景 PNG 序列帧文件夹（或带 Alpha 通道的 `.webm` / `.mov`）打包进 `1..106` 任意槽位（例如覆盖 `#3` 思考动作或填入 `#61` 原创槽）：

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\pack-action.ps1 `
  -InputPath "D:\你的原创动作\my_dance_frames" `
  -SlotId 61 `
  -Name "原创星光舞" `
  -Fps 24
```
脚本会自动切帧、拼合为透明雪碧图 `actions/custom/slot-61/sheet.png` 并激活该槽位。

### 3. 替换默认分层骨骼立绘
直接按相同画布比例替换 `assets/default-rig/` 下的透明 PNG 图层即可：
- `layer_body.png`（主体）、`layer_tail.png`（尾巴）、`layer_ahoge.png`（呆毛）
- `layer_blink.png`（闭眼）、`layer_wink.png`（单眼眨眼）、`layer_mouth_closed.png`（闭嘴微笑）、`layer_blush.png`（脸红）、`gemini_catgirl.png`（托盘图标）
