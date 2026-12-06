# ZF翻译 ⚡

> **极速、零等待、免 API Key 的 Windows 原生全局双向翻译 & 离线截图 OCR 工具**  
> 源自 **Antigravity Studio** 极光液态美学 · 纯 .NET 8 Win32 原生渲染（零 WebView、96 DPI 刀锋级清晰字体）

[![License: MIT](https://img.shields.io/badge/License-MIT-7C8CFF.svg)](LICENSE)
[![Platform: Windows](https://img.shields.io/badge/Platform-Windows%2010%2F11-38BDF8.svg)]()
[![Release](https://img.shields.io/github/v/release/ZF-BJ/zf-translate?color=34D399&label=Release)](https://github.com/ZF-BJ/zf-translate/releases/latest)
[![.NET 8](https://img.shields.io/badge/.NET-8.0%20Native-6366F1.svg)]()

<p align="center">
  <img src="assets/preview-showcase.png" alt="ZF翻译 深浅主题与极光浮岛预览" width="100%" />
</p>

---

## ✨ 核心亮点

1. **👀 看别人 — 划词秒弹浮岛（默认 `Alt + Q`）**
   - 在任意软件 / 浏览器 / 聊天工具选中文字按 `Alt + Q`，鼠标旁毫秒级弹出无边框圆角浮窗（不抢焦点、点外部自动消失、支持图钉固定、一键复制 / 替换 / **一键朗读发音** / 快捷切换中英日韩）。
2. **✍️ 发自己 — 输入框原地替换（默认 `Alt + T`）**
   - 在微信、Discord、Telegram、浏览器、VS Code 等**任意输入框**打完中文，**无需手动全选，直接按 `Alt + T`**，原地秒变英文/外语直接发送！（若手动选中部分词，则只替换选中部分）
   - 替换完成后**自动无损恢复原剪贴板**。
3. **📷 看图片 — 离线截图 OCR 翻译（默认 `Alt + S`）**
   - 调用 **Windows 10/11 原生离线 OCR 引擎**（零第三方依赖），框选微信图片、游戏聊天、报错弹窗、扫描 PDF，毫秒级离线识字并直接弹出极光译文浮岛。
4. **📄 PDF / 论文智能去换行**
   - 自动合并从 PDF 或代码注释复制出来的句中硬回车与英文连字符断词，同时保留段落空行与列表格式。
5. **⚡ 免 API Key · 三引擎并发竞速**
   - 启动时后台静默预热 TLS 连接与 Token；翻译时 **Google 双节点 + 微软 Bing 国内直连**三路并发竞速，谁先返回立刻采用谁；内置内存缓存，重复查询 **0ms** 瞬出。
6. **🎨 Antigravity 极光 8 套主题 + 7 色调色**
   - 内置 **5 套深色主题**（极光浮岛 / 赛博全息 / 液态琉璃 / 摩卡慕斯 / 松林夜色）+ **3 套浅色护眼主题**（苹果瓷白 / 暖纸禅意 / 青瓷护眼），支持 **7 色强调色调色**，背景、卡片、文字、划词浮岛与状态胶囊同步实时变色。
7. **🔄 应用内自动检查更新 & 一键原地升级**
   - 启动静默检查 GitHub Releases 新版本，设置窗右上角随时可一键下载、原地热替换并自动重启新版本。

---

## 📦 下载与安装

前往 **[Releases 最新版本](https://github.com/ZF-BJ/zf-translate/releases/latest)** 按需选择：

| 版本 | 体积 | 适用人群 |
| --- | --- | --- |
| **`ZFTranslate-Standalone-win-x64.exe`** | ~75 MB | **推荐普通用户**：内置 .NET 8 运行时 + 离线 OCR，任何 Win10/11 **零依赖双击即用** |
| **`ZFTranslate-Lite-win-x64.exe`** | ~25 MB | **推荐开发者**：更小体积，需本机已装 [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) |

### 默认全局快捷键（设置内支持一键点击录制修改）

| 功能 | 默认快捷键 | 说明 |
| --- | --- | --- |
| **划词秒弹浮岛** | `Alt + Q` | 选中任意文字按一下，弹出极光译文卡片（支持朗读/复制/替换） |
| **输入框原地替换** | `Alt + T` | 输入框内直接按，自动抓整框/选中文本翻译并原地替换 |
| **截图 OCR 翻译** | `Alt + S` | 拖动框选屏幕任意区域，离线识别文字并立即翻译 |

---

## 🛠️ 本地编译

```powershell
git clone https://github.com/ZF-BJ/zf-translate.git
cd zf-translate

# 轻量单文件版 (~25 MB)
dotnet publish FlashTranslate.csproj -c Release -r win-x64 -p:SelfContained=false -p:PublishSingleFile=true -o publish

# 独立免环境绿色版 (零依赖)
dotnet publish FlashTranslate.csproj -c Release -r win-x64 -p:SelfContained=true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -o publish-standalone
```

---

## 💬 问题反馈与功能建议

欢迎通过以下方式提交反馈（也可以在软件右下角托盘菜单里一键直达）：

- 🐛 **反馈 Bug**：[提交 Bug Issue](https://github.com/ZF-BJ/zf-translate/issues/new?template=bug_report.yml)
- 💡 **功能建议**：[提交 Feature 许愿](https://github.com/ZF-BJ/zf-translate/issues/new?template=feature_request.yml)
- 💬 **交流讨论**：[GitHub Discussions](https://github.com/ZF-BJ/zf-translate/discussions)
- 🌟 如果觉得好用，欢迎点一个 **Star** 支持！

---

## ☕ 赞助作者

> “感谢各位大佬的馈赠，大佬 2027 年铁定是崛起势不可挡”

<p align="left">
  <img src="assets/sponsor-qr.jpg" width="220" alt="赞赏支持" />
</p>

---

## 📄 开源协议与免责声明

本项目基于 [MIT License](LICENSE) 开源，仅供个人学习、日常阅读与效率提升使用。  
本工具为纯本地客户端直连，不收集用户数据，也不经过作者中转服务器；免费翻译服务由各第三方平台网页公开接口提供，请勿用于高频自动化爬虫或商业滥用。
