#!/usr/bin/env python3
r"""
「硅基Si」开号第 1 期 ·《ZF翻译》一体化内容生产引擎
一键产出：
  1) 16:9 横屏成片 (1920x1080 @ 30fps NVENC) -> B站 / 横屏平台
  2) 9:16 竖屏成片 (1080x1920 @ 30fps NVENC) -> 抖音 / 快手 / 微信视频号
  3) 4 张小红书 3:4 超清图文卡片 (1242x1660)   -> 小红书图文笔记
  4) 横版 + 竖版封面 & 5 平台完全差异化文案与发布配置 JSON

运行方式：
  python E:\FlashTranslate\video\render_zf_translate.py
"""

import asyncio
import json
import math
import subprocess
import wave
from pathlib import Path

import edge_tts
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

# ---------------- Paths & Constants ----------------
SCRIPT_DIR = Path(__file__).resolve().parent
WORK_DIR = SCRIPT_DIR / "_build"
WORK_DIR.mkdir(parents=True, exist_ok=True)

AVATAR_PATH = Path(r"e:\反重力开源项目\assets\avatars\avatar-guijiSi-final.jpg")
OUT_VIDEO_DIR = Path(r"c:\Users\Administrator\Videos")
OUT_PUBLISH_DIR = OUT_VIDEO_DIR / "publish_configs"
OUT_XHS_DIR = OUT_PUBLISH_DIR / "ZF翻译_小红书图文"
OUT_VIDEO_DIR.mkdir(parents=True, exist_ok=True)
OUT_PUBLISH_DIR.mkdir(parents=True, exist_ok=True)
OUT_XHS_DIR.mkdir(parents=True, exist_ok=True)

BASE_NAME = "ZF翻译_开源神器"
MP4_LANDSCAPE = OUT_VIDEO_DIR / f"{BASE_NAME}_横屏成片.mp4"
MP4_VERTICAL = OUT_VIDEO_DIR / f"{BASE_NAME}_竖屏成片.mp4"
COVER_LANDSCAPE = OUT_PUBLISH_DIR / f"{BASE_NAME}_封面_横版.jpg"
COVER_PORTRAIT = OUT_PUBLISH_DIR / f"{BASE_NAME}_封面_竖版.jpg"
PUBLISH_JSON = OUT_PUBLISH_DIR / f"{BASE_NAME}_发布配置.json"
COPY_MD = OUT_PUBLISH_DIR / f"{BASE_NAME}_五平台差异化文案.md"

FPS = 30
COVER_SEC = 1.5
VOICE = "zh-CN-YunxiNeural"
VOICE_RATE = "+10%"

FONT_SC_PATH = r"C:\Windows\Fonts\NotoSansSC-VF.ttf"
FONT_MONO_PATH = r"C:\Windows\Fonts\consola.ttf"
if not Path(FONT_MONO_PATH).exists():
    FONT_MONO_PATH = FONT_SC_PATH

# ---------------- Script & Subtitles ----------------
SCENES = [
    {
        "id": "hook",
        "narration": "大家好，这里是硅基！嫌桌面翻译软件动辄几百兆太占内存，还要来回复制粘贴？我直接开源了一款只有400KB的翻译神器ZF翻译，免费免Key，国内直连秒用！",
        "subtitles": [
            "大家好，这里是硅基Si！",
            "受够了翻译软件几百兆太卡、来回复制粘贴？",
            "我开源了一款仅 400KB 的翻译神器 ZF翻译",
            "免费免 API Key，国内直连秒开！",
        ],
    },
    {
        "id": "alt_t",
        "narration": "第一个最上头的功能叫原地替换。不管你在微信、Discord还是浏览器里打完中文，根本不用手动全选，直接按一下Alt加T，瞬间原地变成地道英文回车就能发，还会无损恢复你的原剪贴板！",
        "subtitles": [
            "核心神技 1：Alt + T 输入框原地替换",
            "微信 / Discord / 浏览器打完中文不用全选",
            "按一下 Alt+T，原地秒变地道英文直接发！",
            "替换完自动无损恢复原剪贴板",
        ],
    },
    {
        "id": "alt_q",
        "narration": "第二个功能是划词秒弹浮岛。看英文文档、报错日志或外网帖子，选中文字按一下Alt加Q，鼠标旁边毫秒级弹出极光圆角小卡片，不抢焦点，点一下就能图钉固定或切换中日韩英。",
        "subtitles": [
            "核心神技 2：Alt + Q 划词秒弹浮岛",
            "看文档、看代码报错，选中按 Alt+Q 秒出译文",
            "鼠标旁无边框浮窗，不抢当前窗口焦点",
            "支持图钉固定、一键复制与中英日韩秒切",
        ],
    },
    {
        "id": "speed",
        "narration": "它用纯点Net8原生写就，零浏览器内核、单文件绿色运行。启动静默预热，翻译时谷歌双节点加微软必应国内直连三路并发竞速，谁快用谁，重复查询更是零毫秒瞬出！",
        "subtitles": [
            "纯 .NET 8 Win32 原生打造，零 WebView 内核",
            "Google 双节点 + 微软 Bing 国内直连三路竞速",
            "谁先返回立刻用谁，免折腾免配置 API Key",
            "内置内存缓存，重复查询 0ms 瞬出！",
        ],
    },
    {
        "id": "themes",
        "narration": "颜值也没妥协！内置极光浮岛、赛博全息、青瓷护眼、苹果瓷白等八套主题和七色调色，窗口和划词浮岛实时同步变色，干活一整天看着都舒服。",
        "subtitles": [
            "颜值拉满：内置 8 套深浅护眼主题 + 7 色调色",
            "极光浮岛 / 赛博全息 / 青瓷护眼 / 苹果瓷白",
            "主窗口、划词浮岛与状态胶囊同步变色！",
        ],
    },
    {
        "id": "outro",
        "narration": "ZF翻译已经在GitHub完全开源，单文件双击即用，获取方式放在简介里。关注硅基Si，下期分享Win和Mac通用的AI桌面端按需自选安装脚本，我们下期见！",
        "subtitles": [
            "ZF翻译已 MIT 全开源，400KB 单文件双击即用",
            "GitHub 开源地址与下载方式请看简介",
            "关注「硅基Si」，下期发 Win+Mac AI 桌面端自选安装器！",
        ],
    },
]

_FONT_CACHE = {}


def get_font(size: int, weight: int = 700, mono: bool = False):
    key = (size, weight, mono)
    if key in _FONT_CACHE:
        return _FONT_CACHE[key]
    path = FONT_MONO_PATH if mono else FONT_SC_PATH
    f = ImageFont.truetype(path, size)
    if not mono:
        try:
            f.set_variation_by_axes([weight])
        except Exception:
            pass
    _FONT_CACHE[key] = f
    return f


def ease_out_cubic(t: float) -> float:
    t = max(0.0, min(1.0, t))
    return 1.0 - (1.0 - t) ** 3


def ease_in_out(t: float) -> float:
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)


# ---------------- Audio & Subtitles ----------------
def probe_duration(path: Path) -> float:
    out = subprocess.check_output(
        [
            "ffprobe",
            "-v",
            "error",
            "-show_entries",
            "format=duration",
            "-of",
            "default=noprint_wrappers=1:nokey=1",
            str(path),
        ],
        text=True,
    ).strip()
    return float(out)


async def generate_tts_segments():
    durations = []
    for i, sc in enumerate(SCENES):
        mp3_path = WORK_DIR / f"voice_{i:02d}_{sc['id']}.mp3"
        if not mp3_path.exists() or mp3_path.stat().st_size < 1000:
            comm = edge_tts.Communicate(sc["narration"], voice=VOICE, rate=VOICE_RATE)
            await comm.save(str(mp3_path))
        dur = probe_duration(mp3_path)
        durations.append((mp3_path, dur))
        print(f"  [配音] {sc['id']:<10} {dur:.2f}s", flush=True)
    return durations


def synthesize_bgm_and_sfx(total_sec: float, cue_times: list[float], out_wav: Path):
    sr = 48000
    n = int(total_sec * sr)
    t = np.arange(n, dtype=np.float32) / sr

    chords = [
        [220.00, 261.63, 329.63, 392.00, 493.88],
        [174.61, 220.00, 261.63, 329.63, 392.00],
        [130.81, 196.00, 246.94, 293.66, 329.63],
        [196.00, 246.94, 293.66, 329.63, 440.00],
    ]
    pad = np.zeros(n, dtype=np.float32)
    chord_len = 3.6
    for idx in range(int(math.ceil(total_sec / chord_len))):
        s0 = int(idx * chord_len * sr)
        s1 = min(n, int((idx + 1) * chord_len * sr))
        seg_len = s1 - s0
        if seg_len <= 0:
            continue
        seg_t = np.arange(seg_len, dtype=np.float32) / sr
        env = np.minimum(1.0, seg_t / 0.5) * np.minimum(1.0, (chord_len - seg_t) / 0.7)
        env = np.clip(env, 0.0, 1.0)
        sig = np.zeros(seg_len, dtype=np.float32)
        for freq in chords[idx % len(chords)]:
            sig += np.sin(2.0 * np.pi * freq * seg_t) * 0.16
            sig += np.sin(2.0 * np.pi * (freq * 0.5) * seg_t) * 0.08
        pad[s0:s1] += sig * env

    pad *= (0.85 + 0.15 * np.sin(2.0 * np.pi * 0.55 * t)) * 0.052
    cover_s = int(COVER_SEC * sr)
    pad[:cover_s] = 0.0
    fade_in = int(0.8 * sr)
    if cover_s + fade_in < n:
        pad[cover_s : cover_s + fade_in] *= np.linspace(0.0, 1.0, fade_in, dtype=np.float32)
    fade_out = int(1.4 * sr)
    if fade_out < n:
        pad[-fade_out:] *= np.linspace(1.0, 0.0, fade_out, dtype=np.float32)

    sfx = np.zeros(n, dtype=np.float32)
    for ct in cue_times:
        start = int(ct * sr)
        dur_s = int(0.32 * sr)
        if start + dur_s >= n:
            continue
        ct_arr = np.arange(dur_s, dtype=np.float32) / sr
        env = np.exp(-ct_arr * 15.0)
        chime = (
            np.sin(2.0 * np.pi * 932.3 * ct_arr) * 0.52
            + np.sin(2.0 * np.pi * 1396.9 * ct_arr) * 0.48
        ) * env * 0.11
        sfx[start : start + dur_s] += chime

    left = np.clip(pad + sfx, -0.95, 0.95)
    right = np.clip(pad * 0.98 + sfx, -0.95, 0.95)
    pcm = (np.stack([left, right], axis=1) * 32767.0).astype(np.int16)
    with wave.open(str(out_wav), "wb") as wf:
        wf.setnchannels(2)
        wf.setsampwidth(2)
        wf.setframerate(sr)
        wf.writeframes(pcm.tobytes())


def build_master_audio(voice_segments, scene_starts, total_sec, out_audio_wav: Path):
    bgm_wav = WORK_DIR / "bgm_sfx.wav"
    cues = [scene_starts[i] for i in range(1, len(scene_starts))]
    cues.append(scene_starts[1] + 5.0)  # Alt+T instant swap chime
    cues.append(scene_starts[2] + 3.2)  # Alt+Q popup chime
    cues.append(scene_starts[3] + 4.0)  # Racing engine win chime
    synthesize_bgm_and_sfx(total_sec, cues, bgm_wav)

    cmd = ["ffmpeg", "-y", "-i", str(bgm_wav)]
    filter_parts = ["[0:a]aformat=sample_fmts=fltp:sample_rates=48000:channel_layouts=stereo[bgm]"]
    mix_inputs = ["[bgm]"]
    for idx, (mp3_path, _) in enumerate(voice_segments):
        cmd.extend(["-i", str(mp3_path)])
        delay_ms = int(round(scene_starts[idx] * 1000))
        filter_parts.append(
            f"[{idx + 1}:a]aformat=sample_fmts=fltp:sample_rates=48000:channel_layouts=stereo,"
            f"volume=1.35,adelay={delay_ms}|{delay_ms}[v{idx}]"
        )
        mix_inputs.append(f"[v{idx}]")

    filter_parts.append(
        f"{''.join(mix_inputs)}amix=inputs={len(mix_inputs)}:duration=first:normalize=0,"
        f"alimiter=limit=0.95[aout]"
    )
    cmd.extend(
        ["-filter_complex", ";".join(filter_parts), "-map", "[aout]", "-ar", "48000", "-ac", "2", str(out_audio_wav)]
    )
    subprocess.run(cmd, check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


def fmt_ass_time(sec: float) -> str:
    h = int(sec // 3600)
    m = int((sec % 3600) // 60)
    s = sec % 60
    return f"{h}:{m:02d}:{s:05.2f}"


def generate_ass_subtitles(scene_starts, voice_segments, out_ass: Path, w: int, h: int, vertical: bool = False):
    font_size = 54 if vertical else 60
    margin_v = 230 if vertical else 46
    header = f"""[Script Info]
ScriptType: v4.00+
PlayResX: {w}
PlayResY: {h}
WrapStyle: 0
ScaledBorderAndShadow: yes

[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Default,Noto Sans SC Bold,{font_size},&H00FFFFFF,&H000000FF,&H000066FF,&H80000000,-1,0,0,0,100,100,1,0,1,5,2,2,42,42,{margin_v},1

[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
"""
    lines = [header]
    for idx, sc in enumerate(SCENES):
        start_t = scene_starts[idx]
        dur = voice_segments[idx][1]
        subs = sc["subtitles"]
        weights = [max(4, len(s)) for s in subs]
        total_w = sum(weights)
        cur = start_t
        for s_text, wt in zip(subs, weights):
            seg_d = dur * (wt / total_w)
            t0 = fmt_ass_time(cur)
            t1 = fmt_ass_time(cur + max(0.3, seg_d - 0.04))
            lines.append(f"Dialogue: 0,{t0},{t1},Default,,0,0,0,,{s_text}\n")
            cur += seg_d
    out_ass.write_text("".join(lines), encoding="utf-8-sig")


# ---------------- Shared Drawing Primitives ----------------
def create_aurora_bg(w: int, h: int) -> Image.Image:
    y = np.linspace(0, 1, h, dtype=np.float32)[:, None]
    x = np.linspace(0, 1, w, dtype=np.float32)[None, :]
    r = 10 + 20 * (1 - y) + 38 * np.exp(-((x - 0.22) ** 2 / 0.10 + (y - 0.18) ** 2 / 0.14))
    g = 14 + 22 * (1 - y) + 46 * np.exp(-((x - 0.78) ** 2 / 0.12 + (y - 0.26) ** 2 / 0.16))
    b = 28 + 38 * (1 - y) + 92 * np.exp(-((x - 0.25) ** 2 / 0.13 + (y - 0.20) ** 2 / 0.15))
    b += 70 * np.exp(-((x - 0.80) ** 2 / 0.15 + (y - 0.78) ** 2 / 0.18))
    g += 28 * np.exp(-((x - 0.50) ** 2 / 0.18 + (y - 0.86) ** 2 / 0.16))
    rgb = np.stack([np.clip(r, 0, 255), np.clip(g, 0, 255), np.clip(b, 0, 255)], axis=2).astype(np.uint8)
    img = Image.fromarray(rgb, mode="RGB").convert("RGBA")
    overlay = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(overlay)
    step = 64
    for gx in range(32, w, step):
        for gy in range(32, h, step):
            d.ellipse((gx - 1, gy - 1, gx + 1, gy + 1), fill=(148, 163, 184, 24))
    return Image.alpha_composite(img, overlay)


def make_circle_avatar(size: int) -> Image.Image:
    av = Image.open(AVATAR_PATH).convert("RGBA").resize((size, size), Image.Resampling.LANCZOS)
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).ellipse((2, 2, size - 2, size - 2), fill=255)
    out = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    out.paste(av, (0, 0), mask)
    ImageDraw.Draw(out).ellipse((2, 2, size - 2, size - 2), outline=(125, 211, 252, 220), width=max(2, size // 36))
    return out


def draw_card(d: ImageDraw.ImageDraw, box, radius=22, fill=(15, 23, 42, 230), outline=(99, 102, 241, 160), width=2):
    d.rounded_rectangle(box, radius=radius, fill=fill, outline=outline, width=width)


def draw_dots(d: ImageDraw.ImageDraw, x, y, r=7, gap=22):
    for i, c in enumerate([(255, 95, 86, 255), (255, 189, 46, 255), (39, 201, 63, 255)]):
        cx = x + i * gap
        d.ellipse((cx - r, y - r, cx + r, y + r), fill=c)


def draw_pill(d: ImageDraw.ImageDraw, x, y, text, bg=(30, 58, 138, 210), fg=(186, 230, 253, 255), border=(56, 189, 248, 190), font_size=24):
    f = get_font(font_size, 700)
    bb = d.textbbox((0, 0), text, font=f)
    tw, th = bb[2] - bb[0], bb[3] - bb[1]
    px, py = 22, 11
    h = th + py * 2
    box = (x, y, x + tw + px * 2, y + h)
    d.rounded_rectangle(box, radius=min(18, h // 2), fill=bg, outline=border, width=2)
    d.text((x + px - bb[0], y + py - bb[1]), text, font=f, fill=fg)
    return box[2]


def draw_bar(d: ImageDraw.ImageDraw, x, y, w, h, ratio, color=(56, 189, 248, 255)):
    ratio = max(0.0, min(1.0, ratio))
    d.rounded_rectangle((x, y, x + w, y + h), radius=h // 2, fill=(30, 41, 59, 230))
    fw = int(w * ratio)
    if fw > h:
        d.rounded_rectangle((x, y, x + fw, y + h), radius=h // 2, fill=color)


def draw_brand_corner(canvas: Image.Image, avatar_sm: Image.Image, w: int, top_y: int = 34):
    # Top-right subtle 「硅基Si」 brand badge
    d = ImageDraw.Draw(canvas)
    av_sz = avatar_sm.size[0]
    pw = av_sz + 132
    ph = av_sz + 14
    x0 = w - pw - 44
    y0 = top_y
    d.rounded_rectangle((x0, y0, x0 + pw, y0 + ph), radius=ph // 2, fill=(15, 23, 42, 200), outline=(148, 163, 184, 150), width=2)
    canvas.alpha_composite(avatar_sm, (x0 + 7, y0 + 7))
    f1 = get_font(24, 800)
    d.text((x0 + av_sz + 18, y0 + (ph - 28) // 2), "硅基", font=f1, fill=(248, 250, 252, 245))
    d.text((x0 + av_sz + 70, y0 + (ph - 28) // 2), "Si", font=f1, fill=(125, 211, 252, 255))


def draw_keycap(d: ImageDraw.ImageDraw, x, y, text, active=False, font_size=28):
    f = get_font(font_size, 800)
    bb = d.textbbox((0, 0), text, font=f)
    tw, th = bb[2] - bb[0], bb[3] - bb[1]
    px, py = 24, 12
    w_box = tw + px * 2
    h_box = th + py * 2
    bg = (56, 189, 248, 240) if active else (30, 41, 59, 240)
    fg = (15, 23, 42, 255) if active else (241, 245, 249, 255)
    bd = (186, 230, 253, 255) if active else (100, 116, 139, 220)
    d.rounded_rectangle((x, y, x + w_box, y + h_box), radius=14, fill=bg, outline=bd, width=3)
    d.text((x + px - bb[0], y + py - bb[1]), text, font=f, fill=fg)
    return x + w_box


def render_cover(w: int, h: int, base_bg: Image.Image, avatar_md: Image.Image, vertical: bool = False) -> Image.Image:
    canvas = base_bg.copy()
    d = ImageDraw.Draw(canvas)

    # Subtle decorative preview cards in background
    if not vertical:
        draw_card(d, (80, 180, 620, 880), radius=26, fill=(15, 23, 42, 130), outline=(99, 102, 241, 90), width=2)
        draw_dots(d, 112, 214)
        draw_card(d, (1300, 180, 1840, 880), radius=26, fill=(15, 23, 42, 130), outline=(56, 189, 248, 90), width=2)
        draw_dots(d, 1332, 214)
    else:
        draw_card(d, (80, 180, w - 80, h - 220), radius=32, fill=(15, 23, 42, 110), outline=(99, 102, 241, 90), width=2)
        draw_dots(d, 120, 224, r=9, gap=26)

    scale = 2
    txt_layer = Image.new("RGBA", (w * scale, h * scale), (0, 0, 0, 0))
    sh_layer = Image.new("RGBA", (w * scale, h * scale), (0, 0, 0, 0))
    td = ImageDraw.Draw(txt_layer)
    sd = ImageDraw.Draw(sh_layer)

    lines = ["400KB神器", "原地秒翻译", "开源免费"]
    fsize = (128 if vertical else 124) * scale
    font = get_font(fsize, 900)
    gap = 30 * scale

    metrics = []
    total_h = 0
    for ln in lines:
        bb = td.textbbox((0, 0), ln, font=font, stroke_width=11 * scale)
        lw, lh = bb[2] - bb[0], bb[3] - bb[1]
        metrics.append((ln, lw, lh, bb[0], bb[1]))
        total_h += lh
    total_h += gap * (len(lines) - 1)

    cur_y = (h * scale - total_h) // 2 - (40 * scale)
    for ln, lw, lh, bx, by in metrics:
        cx = (w * scale - lw) // 2 - bx
        cy = cur_y - by
        sd.text((cx + 8 * scale, cy + 12 * scale), ln, font=font, fill=(0, 0, 0, 195), stroke_width=13 * scale, stroke_fill=(0, 0, 0, 195))
        td.text((cx, cy), ln, font=font, fill=(226, 29, 72, 255), stroke_width=11 * scale, stroke_fill=(255, 255, 255, 255))
        cur_y += lh + gap

    # Bottom pill inside safe zone
    sub_f = get_font((40 if vertical else 36) * scale, 800)
    sub_txt = "硅基Si 开源 · 免Key · Alt+T / Alt+Q"
    sbb = td.textbbox((0, 0), sub_txt, font=sub_f)
    sw, sh = sbb[2] - sbb[0], sbb[3] - sbb[1]
    px, py = 36 * scale, 18 * scale
    bh = sh + py * 2
    bx0 = (w * scale - sw) // 2 - px
    by0 = cur_y + 34 * scale
    td.rounded_rectangle((bx0, by0, bx0 + sw + px * 2, by0 + bh), radius=min(24 * scale, bh // 2), fill=(15, 23, 42, 238), outline=(56, 189, 248, 225), width=4 * scale)
    td.text((bx0 + px - sbb[0], by0 + py - sbb[1]), sub_txt, font=sub_f, fill=(248, 250, 252, 255))

    sh_layer = sh_layer.filter(ImageFilter.GaussianBlur(radius=14 * scale))
    comp = Image.alpha_composite(sh_layer, txt_layer).resize((w, h), Image.Resampling.LANCZOS)
    canvas = Image.alpha_composite(canvas, comp)

    # Small brand avatar top center above title
    av_sz = avatar_md.size[0]
    av_y = (h // 2 - (360 if vertical else 345)) - av_sz // 2
    if av_y > 30:
        canvas.alpha_composite(avatar_md, ((w - av_sz) // 2, av_y))

    return canvas.convert("RGB")


# ---------------- Scene Renderer (Unified 16:9 + 9:16) ----------------
THEMES_PALETTE = [
    ("极光液态浮岛", (15, 23, 42, 240), (99, 102, 241, 255), (248, 250, 252, 255)),
    ("赛博全息指挥舱", (10, 18, 36, 240), (34, 211, 238, 255), (224, 242, 254, 255)),
    ("青瓷护眼", (223, 234, 226, 245), (52, 128, 92, 255), (27, 56, 42, 255)),
    ("苹果瓷白", (245, 247, 250, 245), (37, 99, 235, 255), (15, 23, 42, 255)),
    ("松林夜色", (35, 42, 46, 240), (167, 192, 128, 255), (211, 198, 170, 255)),
    ("摩卡慕斯", (30, 30, 46, 240), (203, 166, 247, 255), (205, 214, 244, 255)),
    ("暖纸禅意", (246, 240, 228, 245), (194, 98, 56, 255), (58, 44, 34, 255)),
    ("苹果液态琉璃", (18, 22, 32, 240), (125, 211, 252, 255), (241, 245, 249, 255)),
]


def render_frame(scene_id: str, lt: float, dur: float, base_bg: Image.Image, avatar_sm: Image.Image, avatar_lg: Image.Image, w: int, h: int, vertical: bool) -> np.ndarray:
    canvas = base_bg.copy()
    d = ImageDraw.Draw(canvas)
    draw_brand_corner(canvas, avatar_sm, w, top_y=52 if vertical else 30)

    pad_x = 68 if vertical else 100
    top_tag_y = 148 if vertical else 52
    top_title_y = 216 if vertical else 116
    content_w = w - pad_x * 2

    def header(tag, title_l1, title_l2=None):
        draw_pill(d, pad_x, top_tag_y, tag, font_size=24 if vertical else 23)
        d.text((pad_x, top_title_y), title_l1, font=get_font(52 if vertical else 50, 900), fill=(248, 250, 252, 255))
        if title_l2:
            d.text((pad_x, top_title_y + 66), title_l2, font=get_font(46 if vertical else 44, 800), fill=(125, 211, 252, 255))

    # ---------------- Scene 1: Hook (400KB vs 280MB) ----------------
    if scene_id == "hook":
        p = ease_out_cubic(lt / 0.65)
        dy = int((1 - p) * 32)
        header("硅基Si · 开源首发", "仅 400KB 的桌面翻译神器", "ZF翻译 · 免费免 Key 国内直连" if vertical else None)

        cy = (390 if vertical else 230) + dy
        ch = 460 if vertical else 320
        draw_card(d, (pad_x, cy, w - pad_x, cy + ch), radius=26, fill=(15, 23, 42, 235), outline=(99, 102, 241, 200), width=3)
        draw_dots(d, pad_x + 32, cy + 32)
        d.text((pad_x + 120, cy + 18), "体积与内存占用实测对比", font=get_font(26, 800), fill=(203, 213, 225, 255))

        # Bar 1: Traditional Electron App
        r_big = ease_out_cubic((lt - 0.5) / 1.1)
        by1 = cy + (108 if vertical else 92)
        d.text((pad_x + 36, by1), "传统 Electron / WebView 翻译软件", font=get_font(28 if vertical else 26, 700), fill=(248, 113, 113, 255))
        bar_w = content_w - 72
        draw_bar(d, pad_x + 36, by1 + 48, bar_w, 30, 0.92 * r_big, (239, 68, 68, 240))
        d.text((pad_x + 36, by1 + 90), "~ 260 MB 安装包 · 后台常驻吃内存 · 弹窗慢", font=get_font(23, 600), fill=(148, 163, 184, 255))

        # Bar 2: ZF翻译
        r_zf = ease_out_cubic((lt - 1.2) / 0.9)
        by2 = by1 + (175 if vertical else 132)
        d.text((pad_x + 36, by2), "ZF翻译 (.NET 8 Win32 原生单文件)", font=get_font(30 if vertical else 28, 900), fill=(74, 222, 128, 255))
        draw_bar(d, pad_x + 36, by2 + 48, bar_w, 30, max(0.03, 0.05 * r_zf), (34, 197, 94, 255))
        d.text((pad_x + 36 + int(bar_w * 0.08), by2 + 45), "400 KB (0.4 MB) · 毫秒级冷启动！", font=get_font(26, 900), fill=(134, 239, 172, 255))

        # Feature badges row/grid
        feats = [
            ("Alt + T", "输入框原地变英文", (99, 102, 241, 220)),
            ("Alt + Q", "鼠标旁秒弹浮岛", (14, 165, 233, 220)),
            ("0 配置", "免 API Key 国内直连", (16, 185, 129, 220)),
            ("MIT 开源", "单文件绿色即用", (245, 158, 11, 220)),
        ]
        if vertical:
            gy0 = cy + ch + 46
            cw = (content_w - 28) // 2
            for i, (k, v, bc) in enumerate(feats):
                col_i, row_i = i % 2, i // 2
                fp = ease_out_cubic((lt - 1.4 - i * 0.2) / 0.45)
                if fp <= 0:
                    continue
                fx = pad_x + col_i * (cw + 28)
                fy = gy0 + row_i * 210 + int((1 - fp) * 30)
                draw_card(d, (fx, fy, fx + cw, fy + 182), radius=22, fill=(15, 23, 42, 230), outline=bc, width=3)
                d.text((fx + 28, fy + 34), k, font=get_font(44, 900), fill=(255, 255, 255, 255))
                d.text((fx + 28, fy + 108), v, font=get_font(28, 700), fill=(203, 213, 225, 255))
        else:
            gy0 = cy + ch + 38
            cw = (content_w - 24 * 3) // 4
            for i, (k, v, bc) in enumerate(feats):
                fp = ease_out_cubic((lt - 1.4 - i * 0.2) / 0.45)
                if fp <= 0:
                    continue
                fx = pad_x + i * (cw + 24)
                fy = gy0 + int((1 - fp) * 30)
                draw_card(d, (fx, fy, fx + cw, fy + 210), radius=22, fill=(15, 23, 42, 230), outline=bc, width=3)
                d.text((fx + 26, fy + 38), k, font=get_font(42, 900), fill=(255, 255, 255, 255))
                d.text((fx + 26, fy + 118), v, font=get_font(25, 700), fill=(203, 213, 225, 255))

    # ---------------- Scene 2: Alt+T In-place Replace Demo ----------------
    elif scene_id == "alt_t":
        header("核心神技 1 · 发自己", "打完中文按一下 Alt + T", "原地秒变地道英文直接发！" if vertical else None)

        box_y = 390 if vertical else 225
        box_h = 840 if vertical else 620
        draw_card(d, (pad_x, box_y, w - pad_x, box_y + box_h), radius=26, fill=(12, 18, 32, 242), outline=(99, 102, 241, 200), width=3)
        draw_dots(d, pad_x + 34, box_y + 34)
        d.text((pad_x + 124, box_y + 20), "微信 / Discord / 浏览器 / VS Code 任意输入框", font=get_font(26 if vertical else 25, 700), fill=(148, 163, 184, 255))
        d.line((pad_x, box_y + 72, w - pad_x, box_y + 72), fill=(30, 41, 59, 255), width=2)

        # Previous chat message bubble
        draw_card(d, (pad_x + 42, box_y + 112, w - pad_x - 160, box_y + 230), radius=18, fill=(30, 41, 59, 210), outline=(71, 85, 105, 160), width=2)
        d.text((pad_x + 70, box_y + 132), "Alex (GitHub Contributor)", font=get_font(22, 700), fill=(125, 211, 252, 255))
        d.text((pad_x + 70, box_y + 168), "Hey! Does your new tool need an OpenAI API key?", font=get_font(27 if vertical else 28, 600), fill=(226, 232, 240, 255))

        # Status pill floating above input box during translation
        pressed = lt >= 4.2
        translating = 4.2 <= lt < 5.2
        replaced = lt >= 5.2

        inp_y = box_y + (390 if vertical else 315)
        inp_h = 175 if vertical else 140

        if translating:
            draw_pill(d, pad_x + 56, inp_y - 68, "ZF翻译 · 三引擎并发翻译中...", bg=(49, 46, 129, 240), fg=(199, 210, 254, 255), border=(129, 140, 248, 255), font_size=24)
        elif replaced:
            draw_pill(d, pad_x + 56, inp_y - 68, "原地替换完成 (138ms) · 已无损恢复原剪贴板", bg=(6, 78, 59, 240), fg=(167, 243, 208, 255), border=(52, 211, 153, 255), font_size=24)

        # Input box
        inp_bd = (52, 211, 153, 255) if replaced else ((129, 140, 248, 255) if translating else (56, 189, 248, 200))
        draw_card(d, (pad_x + 42, inp_y, w - pad_x - 42, inp_y + inp_h), radius=18, fill=(20, 29, 48, 245), outline=inp_bd, width=3)

        cn_text = "完全不需要！400KB 免Key 国内直接就能用。"
        en_text = "Not at all! Only 400KB, no API key needed."
        if not replaced:
            chars = int(min(len(cn_text), max(0.0, lt - 0.5) * 14))
            cursor = "|" if int(lt * 4) % 2 == 0 else ""
            shown = cn_text[:chars] + cursor
            d.text((pad_x + 70, inp_y + 44), shown, font=get_font(34 if vertical else 36, 700), fill=(248, 250, 252, 255))
        else:
            d.text((pad_x + 70, inp_y + 44), en_text, font=get_font(34 if vertical else 36, 800), fill=(134, 239, 172, 255))

        # Keycap indicator at bottom of card
        ky = inp_y + inp_h + (75 if vertical else 46)
        kx = draw_keycap(d, pad_x + 52, ky, "Alt", active=pressed, font_size=30)
        d.text((kx + 18, ky + 10), "+", font=get_font(32, 900), fill=(148, 163, 184, 255))
        kx2 = draw_keycap(d, kx + 54, ky, "T", active=pressed, font_size=30)
        tip = "无需全选 · 按下即原地替换！" if not replaced else "按回车直接发送，全程零切换窗口！"
        d.text((kx2 + 30, ky + 14), tip, font=get_font(26 if vertical else 28, 800), fill=(253, 224, 71, 255) if not replaced else (134, 239, 172, 255))

    # ---------------- Scene 3: Alt+Q Hover Island Demo ----------------
    elif scene_id == "alt_q":
        header("核心神技 2 · 看别人", "划词按 Alt + Q 秒弹浮岛", "不抢焦点 · 支持图钉与多语种" if vertical else None)

        doc_y = 390 if vertical else 225
        doc_h = 880 if vertical else 620
        draw_card(d, (pad_x, doc_y, w - pad_x, doc_y + doc_h), radius=26, fill=(12, 18, 32, 240), outline=(56, 189, 248, 175), width=2)
        draw_dots(d, pad_x + 34, doc_y + 34)
        d.text((pad_x + 124, doc_y + 20), "GitHub / 技术文档 / 终端报错页面", font=get_font(25, 700), fill=(148, 163, 184, 255))
        d.line((pad_x, doc_y + 72, w - pad_x, doc_y + 72), fill=(30, 41, 59, 255), width=2)

        # Highlighted selection animation
        sel_p = ease_out_cubic((lt - 0.6) / 1.4)
        src_line = "Zero WebView overhead, native Win32 rendering."
        line_y = doc_y + 128
        f_doc = get_font(32 if vertical else 36, 700)
        lbb = d.textbbox((0, 0), src_line, font=f_doc)
        sel_w = int((lbb[2] - lbb[0] + 24) * sel_p)
        if sel_w > 4:
            d.rounded_rectangle((pad_x + 42, line_y - 8, pad_x + 42 + sel_w, line_y + 52), radius=8, fill=(56, 189, 248, 105))
        d.text((pad_x + 52, line_y), src_line, font=get_font(32 if vertical else 36, 700), fill=(241, 245, 249, 255))
        d.text((pad_x + 52, line_y + 70), "Instant translation without stealing focus.", font=get_font(28 if vertical else 30, 500), fill=(100, 116, 139, 220))

        # Keycap indicator
        pressed = lt >= 2.6
        ky = doc_y + 260
        kx = draw_keycap(d, pad_x + 52, ky, "Alt", active=pressed, font_size=28)
        d.text((kx + 16, ky + 10), "+", font=get_font(30, 900), fill=(148, 163, 184, 255))
        draw_keycap(d, kx + 48, ky, "Q", active=pressed, font_size=28)

        # Floating Glass Island Pop-up
        if lt >= 2.8:
            pop = ease_out_cubic((lt - 2.8) / 0.45)
            py = doc_y + (380 if vertical else 240) + int((1 - pop) * 30)
            px0 = pad_x + (36 if vertical else 480)
            px1 = w - pad_x - 36
            ph = 410 if vertical else 335
            draw_card(d, (px0, py, px1, py + ph), radius=24, fill=(22, 30, 54, 246), outline=(129, 140, 248, 240), width=3)
            draw_pill(d, px0 + 28, py + 24, "ZF翻译 · 极光浮岛 (116ms)", bg=(49, 46, 129, 235), fg=(199, 210, 254, 255), border=(129, 140, 248, 220), font_size=22)
            d.text((px0 + 30, py + 100), "零 WebView 开销，纯原生 Win32 渲染。", font=get_font(36 if vertical else 38, 900), fill=(255, 255, 255, 255))
            d.text((px0 + 30, py + 166), "毫秒级弹出译文，绝不抢占当前窗口焦点。", font=get_font(26, 600), fill=(186, 230, 253, 255))

            # Action buttons strip
            by = py + ph - 82
            bx = draw_pill(d, px0 + 30, by, "图钉固定", bg=(30, 41, 59, 235), fg=(226, 232, 240, 255), border=(71, 85, 105, 200), font_size=21)
            bx = draw_pill(d, bx + 16, by, "一键复制", bg=(6, 78, 59, 235), fg=(167, 243, 208, 255), border=(52, 211, 153, 210), font_size=21)
            draw_pill(d, bx + 16, by, "中 / 英 / 日 / 韩", bg=(30, 58, 138, 235), fg=(186, 230, 253, 255), border=(56, 189, 248, 210), font_size=21)

    # ---------------- Scene 4: 3-Engine Concurrent Racing ----------------
    elif scene_id == "speed":
        header("硬核底座 · 免 API Key", "三引擎并发竞速 · 谁快用谁", "重复查询 0ms 内存瞬出" if vertical else None)

        sy = 390 if vertical else 235
        tracks = [
            ("路线 1 · 微软 Bing 国内直连", "国内免代理稳定直连", 1.1, 2.7, (52, 211, 153, 255), "128 ms · 最先返回 [采用]"),
            ("路线 2 · Google 主节点", "并发抢跑自动择优", 1.1, 3.4, (56, 189, 248, 255), "215 ms · 备用通道"),
            ("路线 3 · Google 备用节点", "故障自动容灾切换", 1.1, 3.9, (129, 140, 248, 255), "268 ms · 容灾护航"),
            ("内存级缓存命中", "相同文本二次查询", 3.6, 3.85, (250, 204, 21, 255), "0 ms · 瞬间直出"),
        ]
        row_h = 195 if vertical else 142
        row_gap = 28 if vertical else 20
        for i, (name, desc, t0, t1, col, result_txt) in enumerate(tracks):
            ry = sy + i * (row_h + row_gap)
            ratio = 0.0 if lt < t0 else min(1.0, (lt - t0) / max(0.08, (t1 - t0)))
            done = ratio >= 1.0
            draw_card(d, (pad_x, ry, w - pad_x, ry + row_h), radius=22, fill=(15, 23, 42, 236), outline=col if done else (71, 85, 105, 160), width=3 if (i == 0 and done) else 2)
            d.text((pad_x + 32, ry + 22), name, font=get_font(32 if vertical else 30, 800), fill=(255, 255, 255, 255))
            d.text((pad_x + 32, ry + 68), desc, font=get_font(23, 600), fill=(148, 163, 184, 255))
            bar_w = content_w - 64 if vertical else content_w - 420
            bar_y = ry + (122 if vertical else 102)
            draw_bar(d, pad_x + 32, bar_y, bar_w, 22, ratio, col)
            if done:
                if vertical:
                    d.text((pad_x + 32, ry + 152), result_txt, font=get_font(25, 800), fill=col)
                else:
                    d.text((w - pad_x - 360, ry + 94), result_txt, font=get_font(25, 800), fill=col)

    # ---------------- Scene 5: 8 Themes Live Showcase ----------------
    elif scene_id == "themes":
        header("颜值天花板 · 实时换肤", "8 套深浅护眼主题 + 7 色调色", "窗口与浮岛全部同步变色" if vertical else None)

        active_idx = int(lt * 1.1) % len(THEMES_PALETTE)
        gy = 400 if vertical else 235
        cols = 2 if vertical else 4
        rows = 4 if vertical else 2
        gap_x = 24
        gap_y = 24
        cw = (content_w - gap_x * (cols - 1)) // cols
        ch = 210 if vertical else 290

        for idx, (tname, bg_c, acc_c, fg_c) in enumerate(THEMES_PALETTE):
            r_i, c_i = idx // cols, idx % cols
            x0 = pad_x + c_i * (cw + gap_x)
            y0 = gy + r_i * (ch + gap_y)
            is_act = idx == active_idx
            draw_card(d, (x0, y0, x0 + cw, y0 + ch), radius=22, fill=bg_c, outline=acc_c if is_act else (100, 116, 139, 130), width=5 if is_act else 2)
            draw_dots(d, x0 + 26, y0 + 26, r=6, gap=18)
            d.text((x0 + 24, y0 + 68), tname, font=get_font(30 if vertical else 32, 900), fill=fg_c)
            # Mini translated preview line inside each theme card
            d.rounded_rectangle((x0 + 24, y0 + 122, x0 + cw - 24, y0 + ch - 24), radius=14, fill=(acc_c[0], acc_c[1], acc_c[2], 45), outline=acc_c, width=2)
            d.text((x0 + 38, y0 + 138), "Alt+T / Alt+Q 同步换肤", font=get_font(22, 700), fill=fg_c)

    # ---------------- Scene 6: 硅基Si Brand Outro ----------------
    elif scene_id == "outro":
        op = ease_out_cubic(lt / 0.65)
        dy = int((1 - op) * 32)
        cy0 = (260 if vertical else 135) + dy
        cy1 = (1480 if vertical else 875) + dy
        draw_card(d, (pad_x, cy0, w - pad_x, cy1), radius=34, fill=(15, 23, 42, 238), outline=(99, 102, 241, 220), width=3)

        av_sz = avatar_lg.size[0]
        canvas.alpha_composite(avatar_lg, ((w - av_sz) // 2, cy0 + (85 if vertical else 55)))

        ty = cy0 + (85 if vertical else 55) + av_sz + 32
        f_brand = get_font(68 if vertical else 62, 900)
        b_txt = "硅基Si"
        bb = d.textbbox((0, 0), b_txt, font=f_brand)
        d.text(((w - (bb[2] - bb[0])) // 2, ty), b_txt, font=f_brand, fill=(255, 255, 255, 255))

        sub = "前沿 AI 资讯 · 免费开源效率工具"
        f_sub = get_font(34 if vertical else 32, 700)
        sbb = d.textbbox((0, 0), sub, font=f_sub)
        d.text(((w - (sbb[2] - sbb[0])) // 2, ty + 90), sub, font=f_sub, fill=(125, 211, 252, 255))

        # Repo & Next Episode cards
        ny = ty + (185 if vertical else 160)
        draw_card(d, (pad_x + 56, ny, w - pad_x - 56, ny + (155 if vertical else 120)), radius=20, fill=(30, 41, 59, 220), outline=(52, 211, 153, 210), width=2)
        d.text((pad_x + 86, ny + 22), "开源地址 (MIT)：github.com/ZF-BJ/zf-translate", font=get_font(30 if vertical else 30, 800), fill=(134, 239, 172, 255))
        d.text((pad_x + 86, ny + 74), "仅 400KB 单文件绿色运行 · 下载见简介", font=get_font(26, 600), fill=(226, 232, 240, 255))

        ny2 = ny + (190 if vertical else 148)
        draw_card(d, (pad_x + 56, ny2, w - pad_x - 56, ny2 + (145 if vertical else 110)), radius=20, fill=(49, 46, 129, 200), outline=(165, 180, 252, 210), width=2)
        d.text((pad_x + 86, ny2 + 22), "下期预告：Win + Mac AI 桌面端自选安装神器", font=get_font(30 if vertical else 30, 800), fill=(253, 224, 71, 255))
        d.text((pad_x + 86, ny2 + 72), "Antigravity / ChatGPT / Claude 想装哪个勾哪个", font=get_font(25, 600), fill=(226, 232, 240, 255))

        cta_y = ny2 + (195 if vertical else 138)
        cta_txt = "点赞 · 收藏 · 关注「硅基Si」不错过每期免费工具！"
        f_cta = get_font(32 if vertical else 34, 900)
        cbb = d.textbbox((0, 0), cta_txt, font=f_cta)
        d.rounded_rectangle((pad_x + 56, cta_y, w - pad_x - 56, cta_y + 84), radius=20, fill=(226, 29, 72, 235))
        d.text(((w - (cbb[2] - cbb[0])) // 2, cta_y + 20), cta_txt, font=f_cta, fill=(255, 255, 255, 255))

    return np.asarray(canvas.convert("RGB"))


def render_mp4(w: int, h: int, vertical: bool, out_mp4: Path, master_wav: Path, scene_starts, scene_durs, voice_segments):
    tag = "9:16 竖屏" if vertical else "16:9 横屏"
    print(f"\n[渲染] 开始生成 {tag} ({w}x{h} @ {FPS}fps NVENC) -> {out_mp4.name}", flush=True)
    ass_path = WORK_DIR / (f"subs_{'v' if vertical else 'h'}.ass")
    generate_ass_subtitles(scene_starts, voice_segments, ass_path, w, h, vertical=vertical)

    base_bg = create_aurora_bg(w, h)
    avatar_sm = make_circle_avatar(54 if vertical else 48)
    avatar_md = make_circle_avatar(168 if vertical else 140)
    avatar_lg = make_circle_avatar(230 if vertical else 190)

    cover_img = render_cover(w, h, base_bg, avatar_md, vertical=vertical)
    if not vertical:
        cover_img.save(COVER_LANDSCAPE, quality=95)
        pw = int(h * 3 / 4)
        cover_img.crop(((w - pw) // 2, 0, (w - pw) // 2 + pw, h)).save(COVER_PORTRAIT, quality=95)

    ass_escaped = str(ass_path).replace("\\", "/").replace(":", "\\:")
    ffmpeg_cmd = [
        "ffmpeg", "-y",
        "-f", "rawvideo", "-vcodec", "rawvideo", "-pix_fmt", "rgb24",
        "-s", f"{w}x{h}", "-r", str(FPS), "-i", "-",
        "-i", str(master_wav),
        "-vf", f"ass='{ass_escaped}',format=yuv420p",
        "-c:v", "h264_nvenc", "-preset", "p5", "-cq", "20", "-b:v", "0",
        "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k",
        "-movflags", "+faststart", "-shortest",
        str(out_mp4),
    ]

    log_path = WORK_DIR / f"ffmpeg_{'v' if vertical else 'h'}.log"
    with open(log_path, "wb") as logf:
        proc = subprocess.Popen(ffmpeg_cmd, stdin=subprocess.PIPE, stdout=subprocess.DEVNULL, stderr=logf)
        assert proc.stdin is not None
        cover_bytes = np.asarray(cover_img).tobytes()
        for _ in range(int(round(COVER_SEC * FPS))):
            proc.stdin.write(cover_bytes)
        for idx, sc in enumerate(SCENES):
            sdur = scene_durs[idx]
            nf = int(round(sdur * FPS))
            print(f"  [{tag}] 场景 {idx + 1}/{len(SCENES)} ({sc['id']}) - {nf} 帧", flush=True)
            for f in range(nf):
                frame = render_frame(sc["id"], f / FPS, sdur, base_bg, avatar_sm, avatar_lg, w, h, vertical)
                proc.stdin.write(frame.tobytes())
        proc.stdin.close()
        ret = proc.wait()
    if ret != 0:
        raise RuntimeError(f"FFmpeg 失败:\n{log_path.read_text(encoding='utf-8', errors='ignore')[-1200:]}")
    print(f"  [完成] {out_mp4} ({out_mp4.stat().st_size / (1024 * 1024):.2f} MB)", flush=True)


# ---------------- Xiaohongshu 3:4 HD Cards (1242x1660) ----------------
def render_xiaohongshu_cards():
    print("\n[小红书] 正在生成 4 张 3:4 超清图文卡片 (1242x1660)...", flush=True)
    cw, ch = 1242, 1660
    bg = create_aurora_bg(cw, ch)
    av_sm = make_circle_avatar(68)
    av_md = make_circle_avatar(170)

    def save_card(img: Image.Image, idx: int, slug: str):
        p = OUT_XHS_DIR / f"0{idx}_{slug}.jpg"
        img.convert("RGB").save(p, quality=96)
        return p

    # Card 1: High-CTR Cover
    c1 = bg.copy()
    d = ImageDraw.Draw(c1)
    draw_card(d, (72, 92, cw - 72, ch - 92), radius=40, fill=(15, 23, 42, 185), outline=(99, 102, 241, 180), width=3)
    c1.alpha_composite(av_md, ((cw - 170) // 2, 165))
    draw_pill(d, 445, 365, "硅基Si · 开源免费神器", bg=(30, 58, 138, 235), fg=(186, 230, 253, 255), border=(56, 189, 248, 220), font_size=30)

    for i, (ln, col) in enumerate([("仅 400KB！", (134, 239, 172, 255)), ("原地秒翻译", (255, 255, 255, 255)), ("电脑神级小工具", (253, 224, 71, 255))]):
        f = get_font(112, 900)
        bb = d.textbbox((0, 0), ln, font=f)
        d.text(((cw - (bb[2] - bb[0])) // 2, 485 + i * 160), ln, font=f, fill=col)

    draw_card(d, (130, 1015, cw - 130, 1375), radius=28, fill=(22, 32, 58, 235), outline=(56, 189, 248, 200), width=2)
    bullets = [
        "1. 打完中文按 Alt+T 原地变地道英文直接发",
        "2. 任意软件划词按 Alt+Q 鼠标旁秒弹浮岛",
        "3. 免 API Key · 国内直连 · 8 套护眼主题",
        "4. MIT 完全开源 · 0.4MB 单文件绿色运行",
    ]
    for i, btxt in enumerate(bullets):
        d.text((175, 1055 + i * 76), btxt, font=get_font(34, 700), fill=(241, 245, 249, 255))

    d.text((390, 1445), "向左滑动看核心功能图解  >>>", font=get_font(34, 800), fill=(125, 211, 252, 255))
    save_card(c1, 1, "封面")

    # Card 2: Alt+T & Alt+Q Shortcuts
    c2 = bg.copy()
    d = ImageDraw.Draw(c2)
    draw_brand_corner(c2, av_sm, cw, top_y=52)
    draw_pill(d, 76, 62, "核心双快捷键 · 丝滑到上瘾", font_size=28)
    d.text((76, 140), "看别人 & 发自己，两键全搞定", font=get_font(56, 900), fill=(255, 255, 255, 255))

    # Block 1: Alt+T
    draw_card(d, (76, 260, cw - 76, 860), radius=30, fill=(15, 23, 42, 238), outline=(99, 102, 241, 220), width=3)
    draw_pill(d, 118, 300, "快捷键 1 · Alt + T (输入框原地替换)", bg=(49, 46, 129, 235), fg=(199, 210, 254, 255), border=(129, 140, 248, 230), font_size=28)
    d.text((118, 392), "微信 / Discord / 浏览器 / VS Code 打完中文", font=get_font(36, 800), fill=(255, 255, 255, 255))
    d.text((118, 452), "不用全选！直接按 Alt+T 原地替换成英文回车发", font=get_font(30, 600), fill=(186, 230, 253, 255))
    draw_card(d, (118, 535, cw - 118, 650), radius=18, fill=(30, 41, 59, 230), outline=(71, 85, 105, 200), width=2)
    d.text((150, 570), "输入：400KB 免Key 国内直接能用吗？", font=get_font(32, 700), fill=(226, 232, 240, 255))
    d.text((540, 666), "↓  按下 Alt + T (138ms)  ↓", font=get_font(28, 800), fill=(253, 224, 71, 255))
    draw_card(d, (118, 715, cw - 118, 825), radius=18, fill=(6, 78, 59, 220), outline=(52, 211, 153, 230), width=2)
    d.text((150, 748), "原地变：Only 400KB, works directly with no API key!", font=get_font(30, 800), fill=(167, 243, 208, 255))

    # Block 2: Alt+Q
    draw_card(d, (76, 910, cw - 76, 1545), radius=30, fill=(15, 23, 42, 238), outline=(56, 189, 248, 220), width=3)
    draw_pill(d, 118, 950, "快捷键 2 · Alt + Q (划词秒弹极光浮岛)", bg=(12, 74, 110, 235), fg=(186, 230, 253, 255), border=(56, 189, 248, 230), font_size=28)
    d.text((118, 1042), "任意软件选中外文，按一下 Alt+Q 秒出译文", font=get_font(36, 800), fill=(255, 255, 255, 255))
    for i, item in enumerate([
        "• 鼠标旁无边框圆角浮窗，不抢当前软件焦点",
        "• 点外部自动消失，也支持图钉置顶固定对照看",
        "• 一键复制 / 原地替换 / 中英日韩多语种切换",
        "• 翻译完自动无损还原原剪贴板，绝不丢复制内容",
    ]):
        d.text((118, 1130 + i * 86), item, font=get_font(32, 600), fill=(226, 232, 240, 255))
    save_card(c2, 2, "核心双快捷键")

    # Card 3: 400KB + 3-Engine Speed
    c3 = bg.copy()
    d = ImageDraw.Draw(c3)
    draw_brand_corner(c3, av_sm, cw, top_y=52)
    draw_pill(d, 76, 62, "硬核性能 · 告别臃肿卡顿", font_size=28)
    d.text((76, 140), "为什么只有 400KB 还这么快？", font=get_font(56, 900), fill=(255, 255, 255, 255))

    cards3 = [
        ("纯 .NET 8 Win32 原生渲染", "拒绝 Electron / WebView 套壳，体积仅传统软件", "的 1/600，后台常驻几乎零内存占用。", (52, 211, 153, 230)),
        ("免 API Key · 三引擎并发竞速", "Google 双节点 + 微软 Bing 国内直连同时请求，", "谁先返回立刻采用谁，免折腾免配置。", (56, 189, 248, 230)),
        ("启动后台预热 + 0ms 内存缓存", "软件启动即静默预热 TLS 连接与 Token，", "重复查过的词句 0 毫秒瞬间直出。", (129, 140, 248, 230)),
        ("单文件绿色运行 · MIT 开源", "双击 ZF翻译.exe 直接运行，不写垃圾注册表，", "全部源码公开透明、可自由审计修改。", (250, 204, 21, 230)),
    ]
    for i, (t, l1, l2, bc) in enumerate(cards3):
        y0 = 265 + i * 315
        draw_card(d, (76, y0, cw - 76, y0 + 275), radius=28, fill=(15, 23, 42, 238), outline=bc, width=3)
        d.text((120, y0 + 38), f"0{i + 1}  {t}", font=get_font(42, 900), fill=bc)
        d.text((120, y0 + 124), l1, font=get_font(33, 600), fill=(241, 245, 249, 255))
        d.text((120, y0 + 180), l2, font=get_font(33, 600), fill=(241, 245, 249, 255))
    save_card(c3, 3, "极速黑科技")

    # Card 4: 8 Themes + Download Guide
    c4 = bg.copy()
    d = ImageDraw.Draw(c4)
    draw_brand_corner(c4, av_sm, cw, top_y=52)
    draw_pill(d, 76, 62, "高颜值换肤 & 免费获取", font_size=28)
    d.text((76, 140), "8 套护眼主题 + 免费开源地址", font=get_font(56, 900), fill=(255, 255, 255, 255))

    tw = (cw - 152 - 28) // 2
    for idx, (tname, bg_c, acc_c, fg_c) in enumerate(THEMES_PALETTE):
        ri, ci = idx // 2, idx % 2
        x0 = 76 + ci * (tw + 28)
        y0 = 260 + ri * 175
        draw_card(d, (x0, y0, x0 + tw, y0 + 148), radius=22, fill=bg_c, outline=acc_c, width=3)
        draw_dots(d, x0 + 26, y0 + 26, r=6, gap=18)
        d.text((x0 + 26, y0 + 66), tname, font=get_font(34, 900), fill=fg_c)

    draw_card(d, (76, 1000, cw - 76, 1555), radius=30, fill=(15, 23, 42, 242), outline=(99, 102, 241, 230), width=3)
    c4.alpha_composite(av_sm, (118, 1042))
    d.text((206, 1054), "硅基Si · 持续开源好用不折腾的小工具", font=get_font(36, 900), fill=(255, 255, 255, 255))
    d.text((118, 1152), "GitHub 开源项目：ZF-BJ / zf-translate", font=get_font(36, 800), fill=(134, 239, 172, 255))
    d.text((118, 1222), "系统支持：Windows 10 / 11 (.NET 8 桌面运行时)", font=get_font(30, 600), fill=(203, 213, 225, 255))
    d.text((118, 1288), "下载方式：GitHub Releases 直接下 ZF翻译.exe", font=get_font(30, 600), fill=(203, 213, 225, 255))
    d.rounded_rectangle((118, 1390, cw - 118, 1495), radius=22, fill=(226, 29, 72, 235))
    d.text((190, 1420), "点赞收藏防走丢 · 评论区告诉我你还想要啥工具！", font=get_font(34, 900), fill=(255, 255, 255, 255))
    save_card(c4, 4, "8套主题与开源获取")
    print(f"  [完成] 4 张小红书 3:4 图文已保存到: {OUT_XHS_DIR}", flush=True)


# ---------------- 5-Platform Distinct Copy & Config ----------------
def export_5platform_copy():
    cfg = {
        "video": str(MP4_VERTICAL),
        "video_landscape": str(MP4_LANDSCAPE),
        "video_vertical": str(MP4_VERTICAL),
        "thumbnail_landscape": str(COVER_LANDSCAPE),
        "thumbnail_portrait": str(COVER_PORTRAIT),
        "xiaohongshu_images": [
            str(OUT_XHS_DIR / "01_封面.jpg"),
            str(OUT_XHS_DIR / "02_核心双快捷键.jpg"),
            str(OUT_XHS_DIR / "03_极速黑科技.jpg"),
            str(OUT_XHS_DIR / "04_8套主题与开源获取.jpg"),
        ],
        "platforms": ["douyin", "bilibili", "kuaishou", "tencent"],
        "platform_overrides": {
            "douyin": {
                "video": str(MP4_VERTICAL),
                "title": "仅400KB！开源桌面翻译神器，打完中文按一下原地变英文",
                "desc": "受够了动辄几百兆的翻译软件？我用.NET8原生写了款仅400KB的绿色小神器ZF翻译：微信/浏览器打完中文不用全选，按Alt+T原地变英文直接发！免费免Key国内直连，MIT全开源，地址看评论区/主页~",
                "tags": ["效率神器", "电脑软件", "开源项目", "翻译软件", "AI工具"],
            },
            "bilibili": {
                "video": str(MP4_LANDSCAPE),
                "title": "【MIT开源】我写了一款仅 400KB 的 Windows 原生翻译神器：零 WebView、免 Key 三路并发竞速、Alt+T 原地替换！",
                "desc": "大家好，这里是「硅基Si」开号第一期！\n很多桌面翻译软件基于 Electron/WebView 又大又卡，还只能划词不能直接把打好的字原地翻成外语发送。\n所以我基于 .NET 8 Win32 原生渲染写了这款仅 ~400KB 的单文件工具【ZF翻译】：\n1. Alt+T 输入框原地替换：无需全选，自动抓取整框/选中文本翻成外语并无损恢复剪贴板；\n2. Alt+Q 划词秒弹极光浮岛：鼠标旁毫秒级弹窗、不抢焦点、支持图钉固定与多语种切换；\n3. 免 API Key 三引擎并发竞速：Google 双节点 + 微软 Bing 国内直连同时请求，重复查询 0ms 缓存瞬出；\n4. 内置 8 套深浅护眼主题 + 7 色强调色实时换肤。\n\nGitHub 开源仓库：https://github.com/ZF-BJ/zf-translate （MIT 协议，欢迎 Star！）\n下期将分享 Win+Mac 通用的 AI 桌面端按需自选安装器，记得一键三连关注！",
                "tid": 230,
                "tags": ["开源项目", "软件推荐", "效率工具", "翻译软件", "Windows", "编程", "DotNet", "AI工具", "硅基Si"],
            },
            "kuaishou": {
                "video": str(MP4_VERTICAL),
                "title": "不到半兆的电脑翻译神器，免费不占内存，按一下中文直接变英文！",
                "desc": "自己做的免费绿色小软件，双击直接打开不用装！聊天查资料按一下Alt+T中文立马变英文，选词按Alt+Q直接弹翻译，国内直连特别快，老电脑用着也不卡！",
                "tags": ["电脑技巧", "软件分享", "实用工具"],
            },
            "tencent": {
                "video": str(MP4_VERTICAL),
                "short_title": "400KB开源翻译神器",
                "title": "免费开源！仅 400KB 的 Windows 原生双向翻译工具，办公效率翻倍",
                "desc": "日常看外文资料、发英文消息，再也不用切网页来回复制粘贴了：\n✅ 极度轻量：仅 400KB 单文件绿色运行，不占内存\n✅ 双向提效：Alt+Q 划词秒弹译文，Alt+T 输入框原地变英文并恢复剪贴板\n✅ 开箱即用：免 API Key，国内直连微软 Bing + Google 三路竞速\n✅ 护眼高颜值：自带青瓷护眼、苹果瓷白等 8 套主题\n\n项目已在 GitHub MIT 开源（搜索 ZF-BJ/zf-translate），关注「硅基Si」获取更多实用效率工具。",
                "tags": ["效率工具", "软件推荐", "办公神器", "开源软件", "AI工具"],
            },
            "xiaohongshu": {
                "type": "image_post",
                "title": "被问爆的400KB免费翻译神器🔥打完中文秒变英文",
                "desc": "打工人/程序员/留学生真的会谢！\n受够了动辄200MB、开着还弹广告的翻译软件，干脆自己开源了一个仅 400KB 的 Windows 原生极速翻译工具「ZF翻译」⚡\n\n🌟 最上头的 2 个神仙动作：\n1️⃣ Alt + T 输入框原地替换：在微信、浏览器、代码编辑器里打完中文，不用全选！按一下原地直接变成英文回车发送，还会自动恢复原剪贴板！\n2️⃣ Alt + Q 划词秒弹浮岛：看英文论文/报错/外网帖子，选中一按鼠标旁毫秒弹译文，绝不抢焦点，还能图钉置顶～\n\n✨ 为什么推荐给所有人：\n▫️ 完全免费 MIT 开源，免配置 API Key\n▫️ 微软 Bing 国内直连 + Google 双节点并发竞速，快到离谱\n▫️ 自带青瓷护眼、苹果瓷白、极光浮岛等 8 套神仙主题\n▫️ 单文件双击即用，老电脑也能零负担流畅跑\n\n📦 获取方式：GitHub 搜索「ZF-BJ/zf-translate」在 Releases 下载 ZF翻译.exe 即可（Win10/11 通用）\n\n这里是「硅基Si」，每天分享前沿 AI 动态 & 顺手造点不折腾的免费小工具，下期发 Win+Mac AI 桌面端按需自选安装器，蹲住不迷路✨",
                "tags": ["宝藏软件分享", "免费开源软件", "打工人效率神器", "翻译软件推荐", "Windows必备软件", "AI工具"],
            },
        },
    }
    PUBLISH_JSON.write_text(json.dumps(cfg, ensure_ascii=False, indent=2), encoding="utf-8")

    md_lines = ["# 「硅基Si」开号第 1 期《ZF翻译》五平台差异化发布指南\n"]
    labels = {
        "bilibili": "哔哩哔哩（发 16:9 横屏视频）",
        "douyin": "抖音（发 9:16 竖屏视频）",
        "kuaishou": "快手（发 9:16 竖屏视频）",
        "tencent": "微信视频号（发 9:16 竖屏视频）",
        "xiaohongshu": "小红书（发 4 张 3:4 超清图文卡片）",
    }
    for k, label in labels.items():
        p = cfg["platform_overrides"][k]
        md_lines.append(f"## {label}\n")
        if p.get("short_title"):
            md_lines.append(f"- **短标题**：`{p['short_title']}`\n")
        md_lines.append(f"- **标题**：{p['title']}\n")
        md_lines.append(f"- **标签**：{' '.join('#' + t for t in p['tags'])}\n")
        md_lines.append(f"- **正文**：\n\n```\n{p['desc']}\n```\n")
    COPY_MD.write_text("\n".join(md_lines), encoding="utf-8")
    print(f"  [文案] 5 平台差异化文案与配置已导出 -> {COPY_MD}", flush=True)


def main():
    print("==============================================================")
    print("  「硅基Si」开号第 1 期 ·《ZF翻译》全平台素材自动生产引擎")
    print("==============================================================")
    voice_segments = asyncio.run(generate_tts_segments())

    gap_sec = 0.35
    scene_starts, scene_durs = [], []
    cur = COVER_SEC
    for i, (_, vdur) in enumerate(voice_segments):
        scene_starts.append(cur)
        sdur = vdur + (gap_sec if i < len(voice_segments) - 1 else 0.75)
        scene_durs.append(sdur)
        cur += sdur
    total_sec = cur
    print(f"  [时间轴] 总时长: {total_sec:.2f}s (含 {COVER_SEC}s 封面)", flush=True)

    master_wav = WORK_DIR / "master_audio.wav"
    build_master_audio(voice_segments, scene_starts, total_sec, master_wav)

    # 1. 16:9 Landscape MP4 (B站)
    render_mp4(1920, 1080, False, MP4_LANDSCAPE, master_wav, scene_starts, scene_durs, voice_segments)
    # 2. 9:16 Vertical MP4 (抖音 / 快手 / 微信视频号)
    render_mp4(1080, 1920, True, MP4_VERTICAL, master_wav, scene_starts, scene_durs, voice_segments)
    # 3. 4 Xiaohongshu 3:4 HD Cards
    render_xiaohongshu_cards()
    # 4. 5-Platform Distinct Copy & Config
    export_5platform_copy()
    print("\n全部素材生产完毕！", flush=True)


if __name__ == "__main__":
    main()
