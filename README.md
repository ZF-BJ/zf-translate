# ZF翻译 ⚡

> **极速、零等待、免 API Key 的 Windows 原生全局双向翻译工具**  
> 源自 **Antigravity Studio** 极光液态美学 · 纯 .NET 8 Win32 原生渲染（零 WebView、仅 ~400 KB 单文件绿色运行）

[![License: MIT](https://img.shields.io/badge/License-MIT-7C8CFF.svg)](LICENSE)
[![Platform: Windows](https://img.shields.io/badge/Platform-Windows%2010%2F11-38BDF8.svg)]()
[![.NET 8](https://img.shields.io/badge/.NET-8.0%20Native-34D399.svg)]()

---

## ✨ 为什么做 ZF翻译？

很多桌面翻译软件要么基于 Electron / WebView 弹窗慢、占内存，要么只能“看别人”而不能快速把“自己打的字”原地翻成外语发送。

**ZF翻译** 只聚焦把两个高频动作做到极致丝滑：

1. **👀 看别人 — 划词秒弹浮岛（默认 `Alt + Q`）**
   - 在**任意软件 / 浏览器 / 聊天工具**选中文字按 `Alt + Q`，鼠标旁毫秒级弹出无边框圆角浮窗（不抢焦点、点外部自动消失、支持图钉固定、一键复制/替换、快捷切换中/英/日/韩）。
2. **✍️ 发自己 — 输入框原地替换（默认 `Alt + T`）**
   - 在微信、Discord、Telegram、浏览器、VS Code 等**任意输入框**打完中文，**无需手动全选，直接按 `Alt + T`**，原地秒变英文/外语直接回车发送！（若手动选中部分词，则只替换选中部分）
   - 光标上方浮出不抢焦点的极光状态胶囊提示耗时，替换完成后**自动无损恢复原剪贴板**。
3. **⚡ 免 API Key · 三引擎并发竞速**
   - 启动时后台静默预热 TLS 连接与 Token；
   - 翻译时 **Google 双节点 + 微软 Bing 国内直连**三路并发竞速，谁先返回立刻采用谁；
   - 内置内存缓存，重复查询 **0ms** 瞬出。
4. **🎨 Antigravity Studio 同款 8 套主题 + 7 色调色**
   - 内置 **5 套深色主题**（极光浮岛 / 赛博全息 / 液态琉璃 / 摩卡慕斯 / 松林夜色）+ **3 套浅色护眼主题**（苹果瓷白 / 暖纸禅意 / 青瓷护眼）；
   - 支持 **7 色强调色调色**，切换时窗口星云背景、卡片、文字、划词浮岛与状态胶囊全部同步实时变色。

---

## 📦 下载与使用

1. 前往右侧 **[Releases](https://github.com/ZF-BJ/zf-translate/releases)** 下载最新版 **`ZF翻译.exe`**（单文件绿色版，无需安装）。
2. 需要系统已安装 [.NET 8 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/8.0)（大多数 Windows 11 开发机已内置）。
3. 双击运行即可在设置控制中心的**实时体验舱**试玩，关闭窗口自动最小化到右下角系统托盘。

### 默认快捷键（可在设置里一键录制修改）

| 功能 | 默认快捷键 | 说明 |
| --- | --- | --- |
| **划词秒弹浮岛** | `Alt + Q` | 选中任意文字按一下，在鼠标旁弹出译文卡片 |
| **输入框原地替换** | `Alt + T` | 输入框内直接按，自动抓整框/选中文本翻译并原地替换 |

---

## 🛠️ 本地编译

```powershell
git clone https://github.com/ZF-BJ/zf-translate.git
cd zf-translate
dotnet publish FlashTranslate.csproj -c Release -r win-x64 -o publish
```

生成的单文件程序位于 `publish\ZF翻译.exe`。

---

## 💬 问题反馈与功能建议

欢迎通过以下方式提交反馈（也可以在软件右下角托盘菜单里一键直达）：

- 🐛 **反馈 Bug**：[提交 Bug Issue](https://github.com/ZF-BJ/zf-translate/issues/new?template=bug_report.yml)
- 💡 **功能建议**：[提交 Feature 许愿](https://github.com/ZF-BJ/zf-translate/issues/new?template=feature_request.yml)
- 🌟 如果觉得好用，欢迎点一个 **Star** 支持！

---

## ☕ 赞助作者

> “感谢各位大佬的馈赠，大佬 2027 年铁定是崛起势不可挡”

<p align="left">
  <img src="assets/sponsor-qr.jpg" width="220" alt="赞赏支持" />
</p>

---

## 📄 开源协议

本项目基于 [MIT License](LICENSE) 开源。
