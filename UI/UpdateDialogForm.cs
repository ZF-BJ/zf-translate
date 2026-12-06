using System.Drawing.Drawing2D;
using FlashTranslate.Native;
using FlashTranslate.Services;

namespace FlashTranslate.UI;

/// <summary>
/// Antigravity 风格版本更新弹窗：展示更新日志 + 一键原地自动下载替换并重启
/// </summary>
public sealed class UpdateDialogForm : Form
{
    private readonly UpdateCheckResult _info;
    private readonly Action _requestAppExit;
    private readonly AgPillButton _updateNowBtn;
    private readonly AgPillButton _openGithubBtn;
    private readonly AgPillButton _closeBtn;
    private readonly Label _progressLabel;
    private readonly ProgressBar _progressBar;
    private CancellationTokenSource? _dlCts;

    private Point _dragStart;
    private bool _dragging;

    public UpdateDialogForm(UpdateCheckResult info, Icon appIcon, Action requestAppExit)
    {
        _info = info;
        _requestAppExit = requestAppExit;

        Text = "检查更新 · ZF翻译";
        Icon = appIcon;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        BackColor = AgTheme.ModalBg;
        ForeColor = AgTheme.Fg;
        Font = new Font("Microsoft YaHei UI", 9f);
        ClientSize = new Size(440, info.HasUpdate ? 368 : 220);

        var lights = new AgTrafficLights { Location = new Point(16, 12) };
        lights.CloseClicked += (_, _) => CancelAndClose();
        lights.MinimizeClicked += (_, _) => CancelAndClose();

        var headerCard = new AgGlassCard
        {
            Location = new Point(18, 42),
            Size = new Size(ClientSize.Width - 36, 62),
            CornerRadius = 13,
            Highlighted = info.HasUpdate
        };

        var titleLbl = new Label
        {
            Text = info.HasUpdate
                ? $"✦ 发现新版本 v{info.LatestVersion}"
                : $"✓ 当前已是最新版本 v{info.CurrentVersion}",
            Font = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold),
            ForeColor = info.HasUpdate ? AgTheme.Success : AgTheme.Fg,
            AutoSize = true,
            BackColor = headerCard.EffectiveSurfaceColor,
            Location = new Point(14, 10)
        };

        var sizeMb = info.AssetSizeBytes > 0
            ? (info.AssetSizeBytes >= 1024 * 1024
                ? $"{info.AssetSizeBytes / 1024.0 / 1024.0:F1} MB"
                : $"{info.AssetSizeBytes / 1024.0:F0} KB")
            : "";

        var subLbl = new Label
        {
            Text = info.HasUpdate
                ? $"当前 v{info.CurrentVersion} → 最新 v{info.LatestVersion}" + (string.IsNullOrEmpty(sizeMb) ? "" : $"（{info.AssetName} · {sizeMb}）")
                : "GitHub 仓库 ZF-BJ/zf-translate 暂无更新",
            Font = new Font("Microsoft YaHei UI", 9f),
            ForeColor = AgTheme.Muted,
            AutoSize = true,
            BackColor = headerCard.EffectiveSurfaceColor,
            Location = new Point(14, 34)
        };
        headerCard.Controls.AddRange([titleLbl, subLbl]);

        _progressLabel = new Label
        {
            Text = "",
            Font = new Font("Microsoft YaHei UI", 9f),
            ForeColor = AgTheme.Accent,
            BackColor = AgTheme.ModalBg,
            Location = new Point(20, ClientSize.Height - 78),
            Size = new Size(ClientSize.Width - 40, 20),
            Visible = false
        };

        _progressBar = new ProgressBar
        {
            Location = new Point(20, ClientSize.Height - 56),
            Size = new Size(ClientSize.Width - 40, 8),
            Style = ProgressBarStyle.Continuous,
            Minimum = 0,
            Maximum = 100,
            Visible = false
        };

        if (info.HasUpdate)
        {
            var notesCard = new AgGlassCard
            {
                Location = new Point(18, 114),
                Size = new Size(ClientSize.Width - 36, 152),
                CornerRadius = 13,
                UseInputSurface = true,
                Padding = new Padding(10)
            };

            var notesBox = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = AgTheme.InputBg,
                ForeColor = AgTheme.FgSoft,
                Font = new Font("Microsoft YaHei UI", 9f),
                ScrollBars = RichTextBoxScrollBars.Vertical,
                Text = string.IsNullOrWhiteSpace(info.ReleaseNotes)
                    ? "该版本包含性能优化与问题修复。"
                    : info.ReleaseNotes.Trim()
            };
            notesCard.Controls.Add(notesBox);
            Controls.Add(notesCard);
        }

        int btnY = ClientSize.Height - 44;

        _openGithubBtn = new AgPillButton
        {
            Text = "前往 GitHub",
            Variant = AgButtonVariant.Secondary,
            CornerRadius = 9,
            Size = new Size(106, 32),
            Location = new Point(18, btnY),
            Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Regular)
        };
        _openGithubBtn.Click += (_, _) => SponsorForm.OpenUrl(_info.ReleasePageUrl);

        _closeBtn = new AgPillButton
        {
            Text = info.HasUpdate ? "稍后再说" : "关闭",
            Variant = info.HasUpdate ? AgButtonVariant.Secondary : AgButtonVariant.Primary,
            CornerRadius = 9,
            Size = new Size(88, 32),
            Location = new Point(info.HasUpdate ? ClientSize.Width - 236 : ClientSize.Width - 106, btnY),
            Font = new Font("Microsoft YaHei UI", 9f, info.HasUpdate ? FontStyle.Regular : FontStyle.Bold)
        };
        _closeBtn.Click += (_, _) => CancelAndClose();

        _updateNowBtn = new AgPillButton
        {
            Text = "✦ 一键更新重启",
            Variant = AgButtonVariant.Primary,
            CornerRadius = 9,
            Size = new Size(124, 32),
            Location = new Point(ClientSize.Width - 142, btnY),
            Visible = info.HasUpdate && !string.IsNullOrEmpty(info.DownloadUrl)
        };
        _updateNowBtn.Click += StartOneClickUpdateAsync;

        Controls.AddRange([lights, headerCard, _progressLabel, _progressBar, _openGithubBtn, _closeBtn, _updateNowBtn]);
        WireDrag(this);
        WireDrag(headerCard);

        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) CancelAndClose();
        };
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Win32.ApplyWin11DarkRoundedCorners(Handle, AgTheme.IsLight);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        AgTheme.ConfigureHighQuality(g);
        AgTheme.PaintThemeBackdrop(g, ClientRectangle);
        using var border = new Pen(AgTheme.Blend(AgTheme.Accent, AgTheme.Border, 0.38f), 1.2f);
        g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
    }

    private async void StartOneClickUpdateAsync(object? sender, EventArgs e)
    {
        if (string.IsNullOrEmpty(_info.DownloadUrl)) return;

        _updateNowBtn.Enabled = false;
        _updateNowBtn.Text = "正在下载...";
        _progressLabel.Visible = true;
        _progressLabel.ForeColor = AgTheme.Accent;
        _progressLabel.Text = "正在从 GitHub 下载新版本...";
        _progressBar.Visible = true;
        _progressBar.Value = 0;

        _dlCts = new CancellationTokenSource();
        var progress = new Progress<int>(pct =>
        {
            if (IsDisposed) return;
            _progressBar.Value = Math.Clamp(pct, 0, 100);
            _progressLabel.Text = $"正在下载 v{_info.LatestVersion} ... {pct}%";
        });

        try
        {
            await UpdateService.DownloadAndLaunchUpdaterAsync(_info.DownloadUrl, progress, _dlCts.Token);
            _progressLabel.ForeColor = AgTheme.Success;
            _progressLabel.Text = "✓ 下载完成，正在自动替换并重启新版本...";
            await Task.Delay(350);
            Close();
            _requestAppExit();
        }
        catch (OperationCanceledException)
        {
            _progressLabel.Text = "已取消下载";
            _updateNowBtn.Enabled = true;
            _updateNowBtn.Text = "✦ 一键更新重启";
        }
        catch (Exception ex)
        {
            _progressLabel.ForeColor = AgTheme.Error;
            _progressLabel.Text = $"下载失败：{ex.Message}";
            _updateNowBtn.Enabled = true;
            _updateNowBtn.Text = "重试更新";
        }
    }

    private void CancelAndClose()
    {
        _dlCts?.Cancel();
        Close();
    }

    private void WireDrag(Control ctrl)
    {
        ctrl.MouseDown += (_, e) => { if (e.Button == MouseButtons.Left) { _dragging = true; _dragStart = e.Location; } };
        ctrl.MouseMove += (_, e) => { if (_dragging) Location = new Point(Left + e.X - _dragStart.X, Top + e.Y - _dragStart.Y); };
        ctrl.MouseUp += (_, _) => _dragging = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _dlCts?.Dispose();
        base.Dispose(disposing);
    }
}
