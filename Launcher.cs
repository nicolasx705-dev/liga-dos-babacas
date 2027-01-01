using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace LigaDosBabacasLauncher
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string shotPath = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--screenshot" && i + 1 < args.Length)
                    shotPath = args[i + 1];
            }
            bool first;
            using (var guard = new Mutex(true, @"Local\LigaDosBabacas.Update", out first))
            {
                if (!first && string.IsNullOrEmpty(shotPath)) { MessageBox.Show("O launcher já está aberto.", "Liga dos Babacas"); return; }
                Application.Run(new LauncherForm(shotPath));
            }
        }
    }

    internal class LauncherConfig
    {
        public string repo = "nicolasx705-dev/liga-dos-babacas";
        public string api_base = "https://api.github.com";
        public bool auto_update = true;
    }

    internal class InstalledState
    {
        public string version = "";
        public string runtime_version = "";
        public string base_version = "";
    }

    internal class ReleaseManifest
    {
        public string version = "";
        public string runtime_version = "1";
        public string base_version = "";
        public string changelog = "";
        public string runtime_asset = "Mono3D_Runtime.zip";
        public string data_asset = "Mono3D_GameData.zip";
        public string patch_asset = "";
        public string runtime_url = "";
        public string base_data_url = "";
        public string runtime_sha256 = "";
        public string data_sha256 = "";
        public string base_data_sha256 = "";
        public string patch_sha256 = "";
        public string pck_sha256 = "";
        public long pck_size, patch_size;
        public DeltaInfo[] deltas;
        public string launcher_version = "1.1.1";
        public string launcher_asset = "LigaDosBabacas_Launcher.exe";
    }

    internal class HextechButton : Control
    {
        public Color BaseColor = Color.FromArgb(24, 38, 60);
        public Color HoverColor = Color.FromArgb(36, 58, 92);
        public Color BorderColor = Color.FromArgb(200, 155, 60);
        public Color TextColor = Color.FromArgb(240, 232, 210);
        public bool IsPrimary = false;
        private bool _hover = false;
        private bool _down = false;

        public HextechButton()
        {
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);

            Color cTop, cBot, brd, fg;
            if (!Enabled)
            {
                cTop = Color.FromArgb(26, 32, 44);
                cBot = Color.FromArgb(18, 22, 32);
                brd = Color.FromArgb(70, 78, 92);
                fg = Color.FromArgb(120, 128, 142);
            }
            else if (IsPrimary)
            {
                cTop = _down ? Color.FromArgb(148, 112, 38) : (_hover ? Color.FromArgb(255, 169, 88) : Color.FromArgb(192, 148, 54));
                cBot = _down ? Color.FromArgb(110, 82, 24) : (_hover ? Color.FromArgb(164, 122, 38) : Color.FromArgb(136, 98, 28));
                brd = Color.FromArgb(246, 220, 146);
                fg = Color.FromArgb(16, 12, 6);
            }
            else
            {
                cTop = _down ? BaseColor : (_hover ? HoverColor : BaseColor);
                cBot = Color.FromArgb(Math.Max(0, cTop.R - 10), Math.Max(0, cTop.G - 10), Math.Max(0, cTop.B - 10));
                brd = _hover ? Color.FromArgb(236, 198, 108) : BorderColor;
                fg = TextColor;
            }

            if (Enabled && IsPrimary) {
                cTop = _hover ? Color.FromArgb(255,120,76) : Color.FromArgb(243,63,57);
                cBot = _down ? Color.Firebrick : Color.FromArgb(220,35,66);
                fg = Color.White;
            } else if (Enabled) {
                cTop = cBot = _hover ? Color.FromArgb(57,59,74) : Color.FromArgb(33,35,49);
                fg = Color.FromArgb(228,229,239);
            }
            using (var path = new GraphicsPath()) {
                int r = 14;
                path.AddArc(0,0,r,r,180,90);
                path.AddArc(Width-r-1,0,r,r,270,90);
                path.AddArc(Width-r-1,Height-r-1,r,r,0,90);
                path.AddArc(0,Height-r-1,r,r,90,90);
                path.CloseFigure();
                using (var br = new LinearGradientBrush(rect,cTop,cBot,30f)) g.FillPath(br,path);
                if (Focused && ShowFocusCues) g.DrawPath(Pens.White,path);
            }

            TextRenderer.DrawText(g, Text, Font, rect, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    internal class HextechProgressBar : Control
    {
        private float _value = 0f;
        public float Value
        {
            get { return _value; }
            set { _value = Math.Max(0f, Math.Min(1f, value)); Invalidate(); }
        }

        public HextechProgressBar()
        {
            DoubleBuffered = true;
            Height = 14;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var bg = new SolidBrush(Color.FromArgb(12, 18, 30)))
                g.FillRectangle(bg, rect);
            int fillW = (int)Math.Round((Width - 2) * _value);
            if (fillW > 0)
            {
                var fillRect = new Rectangle(1, 1, fillW, Height - 2);
                using (var br = new LinearGradientBrush(fillRect,
                    Color.FromArgb(237, 52, 67), Color.FromArgb(255, 169, 88), LinearGradientMode.Horizontal))
                    g.FillRectangle(br, fillRect);
            }
            using (var pen = new Pen(Color.FromArgb(140, 112, 50), 1f))
                g.DrawRectangle(pen, rect);
        }
    }

    internal class LauncherForm : Form
    {
        private const string LAUNCHER_VERSION = "1.2.1";
        private readonly string _baseDir;
        private readonly string _gameDir;
        private readonly string _cfgPath;
        private readonly string _statePath;
        private readonly string _shotPath;
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();
        private readonly HttpClient _http;

        private LauncherConfig _cfg = new LauncherConfig();
        private InstalledState _installed = new InstalledState();
        private ReleaseManifest _remoteManifest = null;
        private Dictionary<string, string> _remoteAssets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private string _remoteTag = "";
        private string _remoteBody = "";

        private Label _lblVersion;
        private Label _lblBadge;
        private Label _lblStatus;
        private Label _lblPct;
        private TextBox _txtNotes;
        private Label _transfer, _saving;
        private readonly Bitmap art = ReadArt("roster.jpg"), logo = ReadArt("brand.png");
        private static Bitmap ReadArt(string key)
        {
            using (var input = typeof(LauncherForm).Assembly.GetManifestResourceStream(key))
            using (var image = Image.FromStream(input)) return new Bitmap(image);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { art.Dispose(); logo.Dispose(); }
            base.Dispose(disposing);
        }
        private DeltaInfo PlannedDelta()
        {
            if (_remoteManifest.deltas == null || string.IsNullOrEmpty(_remoteManifest.pck_sha256)) return null;
            foreach (var d in _remoteManifest.deltas)
                if (d.from == _installed.version && d.asset == "delta-" + d.from + ".gz"
                    && Path.GetFileName(d.asset) == d.asset && d.bytes > 0 && d.bytes < _remoteManifest.patch_size)
                    return d;
            return null;
        }

        private static string SizeText(long bytes)
        {
            return bytes < 1048576 ? (bytes / 1024.0).ToString("0.0") + " KB" : (bytes / 1048576.0).ToString("0.0") + " MB";
        }

        private void ShowPlan(DeltaInfo d)
        {
            _transfer.Text = d == null ? "Pacote completo" : SizeText(d.bytes);
            _saving.Text = d == null ? "Patch  •  " + SizeText(_remoteManifest.patch_size)
                : "Economia de " + SizeText(_remoteManifest.patch_size - d.bytes);
        }

        private async Task InstallPatch(string tmpDir, string patchFile, bool incremental, CancellationToken ct)
        {
            var d = incremental ? PlannedDelta() : null;
            string url = _remoteAssets[_remoteManifest.patch_asset];
            string ready = Path.Combine(tmpDir, "ready.pck");
            bool built = false;
            if (d != null && await Task.Run(() => PatchDelta.Matches(patchFile, d.source_sha256)))
            {
                try
                {
                    string delta = Path.Combine(tmpDir, "delta.gz");
                    await DownloadFileAsync(new Uri(new Uri(url), d.asset).AbsoluteUri, delta, "Atualização incremental", ct);
                    _lblStatus.Text = "Reutilizando arquivos locais e verificando integridade…";
                    await Task.Run(() => {
                        if (!PatchDelta.Matches(delta, d.sha256)) throw new InvalidDataException();
                        PatchDelta.Build(patchFile, delta, ready, _remoteManifest.pck_size, _remoteManifest.pck_sha256);
                    });
                    built = true;
                }
                catch (Exception ex)
                {
                    ct.ThrowIfCancellationRequested();
                    Debug.WriteLine(ex);
                }
            }
            if (!built)
            {
                ShowPlan(null);
                string zip = Path.Combine(tmpDir, "patch.zip");
                await DownloadFileAsync(url, zip, "Pacote completo", ct);
                VerifySha256(zip, _remoteManifest.patch_sha256);
                string folder = Path.Combine(tmpDir, "full");
                await Task.Run(() => ExtractZipOverwrite(zip, folder));
                ready = Path.Combine(folder, "patches", "patch.pck");
                VerifySha256(ready, _remoteManifest.pck_sha256);
                string notes = Path.Combine(folder, "LEIA-ME_COMO_JOGAR_ONLINE.txt");
                if (File.Exists(notes)) File.Copy(notes, Path.Combine(_gameDir, Path.GetFileName(notes)), true);
            }
            ct.ThrowIfCancellationRequested();
            Directory.CreateDirectory(Path.GetDirectoryName(patchFile));
            if (File.Exists(patchFile)) File.Replace(ready, patchFile, null);
            else File.Move(ready, patchFile);
        }
        private HextechProgressBar _bar;
        private HextechButton _btnPlay;
        private HextechButton _btnCheck;
        private HextechButton _btnFolder;
        private HextechButton _btnRepair;

        private bool _busy = false;
        private bool _needsInstall = false;
        private bool _needsUpdate = false;
        private bool _dragging = false;
        private Point _dragStart;
        private CancellationTokenSource _cts = null;

        public LauncherForm(string shotPath)
        {
            _shotPath = shotPath;
            _baseDir = AppDomain.CurrentDomain.BaseDirectory;
            _gameDir = Path.Combine(_baseDir, "game");
            _cfgPath = Path.Combine(_baseDir, "launcher_config.json");
            _statePath = Path.Combine(_gameDir, "installed_version.json");

            _http = new HttpClient();
            _http.Timeout = TimeSpan.FromMinutes(30);
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("LigaDosBabacasLauncher/" + LAUNCHER_VERSION);
            _http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

            LoadConfigAndState();
            BuildUi();
        }

        private void LoadConfigAndState()
        {
            try
            {
                if (File.Exists(_cfgPath))
                {
                    var loaded = _json.Deserialize<LauncherConfig>(File.ReadAllText(_cfgPath, Encoding.UTF8).TrimStart('\uFEFF'));
                    if (loaded != null) _cfg = loaded;
                }
            }
            catch { }

            try
            {
                if (File.Exists(_statePath))
                {
                    var st = _json.Deserialize<InstalledState>(File.ReadAllText(_statePath, Encoding.UTF8).TrimStart('\uFEFF'));
                    if (st != null) _installed = st;
                }
            }
            catch { }
        }

        private void SaveInstalledState()
        {
            Directory.CreateDirectory(_gameDir);
            File.WriteAllText(_statePath, _json.Serialize(_installed), Encoding.UTF8);
        }

        private bool HasGameFiles()
        {
            return File.Exists(Path.Combine(_gameDir, "Mono3D_Online.exe"))
                && File.Exists(Path.Combine(_gameDir, "Mono3D_Online.pck"));
        }

        private void BuildUi()
        {
            Text = "Liga dos Babacas — Launcher";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(940, 610);
            BackColor = Color.FromArgb(9, 15, 26);
            DoubleBuffered = true;

            // Drag support on top bar
            MouseDown += (s, e) => { if (e.Button == MouseButtons.Left && e.Y < 76) { _dragging = true; _dragStart = e.Location; } };
            MouseMove += (s, e) => { if (_dragging) Location = new Point(Location.X + e.X - _dragStart.X, Location.Y + e.Y - _dragStart.Y); };
            MouseUp += (s, e) => { _dragging = false; };

            // Top window buttons
            var btnClose = new HextechButton
            {
                Text = "✕",
                Size = new Size(34, 28),
                Location = new Point(Width - 46, 12),
                BaseColor = Color.FromArgb(58, 22, 30),
                HoverColor = Color.FromArgb(148, 36, 48),
                BorderColor = Color.FromArgb(160, 62, 72),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            btnClose.Click += (s, e) => { if (_cts != null) _cts.Cancel(); Close(); };
            Controls.Add(btnClose);

            var btnMin = new HextechButton
            {
                Text = "—",
                Size = new Size(34, 28),
                Location = new Point(Width - 86, 12),
                BaseColor = Color.FromArgb(20, 30, 48),
                HoverColor = Color.FromArgb(36, 52, 78),
                BorderColor = Color.FromArgb(110, 96, 58),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            btnMin.Click += (s, e) => WindowState = FormWindowState.Minimized;
            Controls.Add(btnMin);



            _lblVersion = new Label
            {
                Text = HasGameFiles() ? ("Instalado: " + (string.IsNullOrEmpty(_installed.version) ? "local" : _installed.version)) : "Jogo ainda não instalado",
                ForeColor = Color.FromArgb(170, 186, 206),
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                AutoSize = true,
                Location = new Point(32, 243)
            };
            Controls.Add(_lblVersion);

            _lblBadge = new Label
            {
                Text = "VERIFICANDO...",
                ForeColor = Color.FromArgb(52, 214, 232),
                BackColor = Color.FromArgb(14, 34, 52),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(190, 24),
                Location = new Point(Width - 222, 240)
            };
            Controls.Add(_lblBadge);

            var lblNotesHdr = new Label
            {
                Text = "NOVIDADES DA VERSÃO",
                ForeColor = Color.FromArgb(200, 155, 60),
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(30, 289)
            };
            Controls.Add(lblNotesHdr);

            _txtNotes = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.None,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(16, 17, 26),
                ForeColor = Color.FromArgb(216, 224, 236),
                Font = new Font("Segoe UI", 10f),
                Location = new Point(32, 321),
                Size = new Size(573, 132),
                Text = "Conectando ao GitHub para buscar a versão mais recente..."
            };
            _txtNotes.TextChanged += (sender, args) => {
                _txtNotes.ScrollBars = TextRenderer.MeasureText(_txtNotes.Text, _txtNotes.Font,
                    new Size(_txtNotes.Width - 10, 10000), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height > _txtNotes.Height - 8
                    ? ScrollBars.Vertical : ScrollBars.None;
            };
            Controls.Add(_txtNotes);
            var panelColor = Color.FromArgb(29, 31, 44);
            Controls.Add(new Label { Text="DOWNLOAD DO PATCH", Location=new Point(666, 309), Size=new Size(190, 23),
                ForeColor=Color.FromArgb(246, 182, 123), BackColor=panelColor, Font=new Font("Segoe UI",9f,FontStyle.Bold) });
            _transfer = new Label {Text="Consultando", Location=new Point(664, 338), Size=new Size(200, 40),
                Font=new Font("Segoe UI",15f,FontStyle.Bold), ForeColor=Color.White, BackColor=panelColor };
            _saving = new Label {Text="Verificando versão", Location=new Point(666, 379), Size=new Size(192, 45),
                Font=new Font("Segoe UI",10f), ForeColor=Color.FromArgb(193,221,229), BackColor=panelColor };
            Controls.Add(_transfer);
            Controls.Add(_saving);
            var history = new LinkLabel { Text="Histórico de versões  ↗", Location=new Point(666, 421), AutoSize=true,
                LinkColor=Color.FromArgb(244,208,131), BackColor=panelColor, Font=new Font("Segoe UI",10f) };
            history.LinkClicked += (sender,args) => Process.Start("https://github.com/nicolasx705-dev/liga-dos-babacas/releases");
            Controls.Add(history);

            _lblStatus = new Label
            {
                Text = "Iniciando verificação...",
                ForeColor = Color.FromArgb(214, 222, 234),
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(30, 468),
                Size = new Size(Width - 130, 22)
            };
            Controls.Add(_lblStatus);

            _lblPct = new Label
            {
                Text = "",
                ForeColor = Color.FromArgb(242, 212, 134),
                BackColor = Color.Transparent,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleRight,
                Location = new Point(Width - 105, 468),
                Size = new Size(75, 22)
            };
            Controls.Add(_lblPct);

            _bar = new HextechProgressBar
            {
                Location = new Point(30, 499),
                Size = new Size(Width - 60, 6),
                Value = 0f
            };
            Controls.Add(_bar);

            // Action row
            _btnPlay = new HextechButton
            {
                Text = "VERIFICANDO...",
                IsPrimary = true,
                Enabled = false,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                Location = new Point(Width - 294, 527),
                Size = new Size(264, 56)
            };
            _btnPlay.Click += async (s, e) => await OnPrimaryAction();
            Controls.Add(_btnPlay);

            _btnCheck = new HextechButton
            {
                Text = "VERIFICAR",
                Location = new Point(30, 532),
                Size = new Size(130, 46),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            _btnCheck.Click += async (s, e) => await CheckForUpdatesAsync(false);
            Controls.Add(_btnCheck);

            _btnFolder = new HextechButton
            {
                Text = "PASTA DO JOGO",
                Location = new Point(172, 532),
                Size = new Size(150, 46),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            _btnFolder.Click += (s, e) =>
            {
                Directory.CreateDirectory(_gameDir);
                Process.Start("explorer.exe", _gameDir);
            };
            Controls.Add(_btnFolder);

            _btnRepair = new HextechButton
            {
                Text = "REPARAR",
                Location = new Point(334, 532),
                Size = new Size(125, 46),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            _btnRepair.Click += async (s, e) =>
            {
                if (_busy) return;
                _installed.version = "";
                _installed.runtime_version = "";
                _installed.base_version = "";
                await DownloadAndInstallAsync(true);
            };
            Controls.Add(_btnRepair);

            Shown += async (s, e) =>
            {
                if (!string.IsNullOrEmpty(_shotPath))
                {
                    SetBadge("PRONTO PARA JOGAR", Color.FromArgb(66, 232, 138), Color.FromArgb(14, 46, 30));
                    _lblVersion.Text = "Instalado: v1.8.11   •   Mais recente: v1.8.11";
                    _txtNotes.Text = "O elenco invadiu o launcher.\r\n\r\n• Nova arte da Liga e controles redesenhados.\r\n• Atualização incremental com verificação de integridade.";
                    _lblStatus.Text = "Tudo atualizado! Clique em JOGAR para entrar.";
                    _lblPct.Text = "100%";
                    _bar.Value = 1f;
                    _btnPlay.Text = "JOGAR";
                    _btnPlay.Enabled = true;
                    _transfer.Text = "Em dia"; _saving.Text = "Sem download pendente";
                    Refresh();
                    await Task.Delay(250);
                    using (var bmp = new Bitmap(Width, Height))
                    {
                        DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                        bmp.Save(_shotPath, System.Drawing.Imaging.ImageFormat.Png);
                    }
                    Close();
                    return;
                }
                await CheckForUpdatesAsync(_cfg.auto_update);
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.Clear(Color.FromArgb(16,17,26));
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(art, 330, -14, 610, 344);
            var ink = Color.FromArgb(16,17,26);
            using (var fade = new LinearGradientBrush(new Rectangle(329,0,104,330), ink, Color.Transparent, 0f))
                g.FillRectangle(fade,330,0,102,330);
            using (var fade = new LinearGradientBrush(new Rectangle(330,155,610,123), Color.Transparent, ink, 90f))
                g.FillRectangle(fade,330,156,610,121);
            using (var fill = new SolidBrush(ink)) g.FillRectangle(fill,0,277,Width,Height-277);
            g.DrawImage(logo, 19, 69, 366, 124);
            using (var f = new Font("Segoe UI", 9f, FontStyle.Bold))
            using (var brush = new SolidBrush(Color.FromArgb(235,176,130)))
                g.DrawString("L D B     /     ARENA ONLINE     +     v" + LAUNCHER_VERSION,f,brush,32,30);
            using (var bg = new SolidBrush(Color.FromArgb(29,31,44))) g.FillRectangle(bg,640,287,270,165);
            using (var accent = new Pen(Color.FromArgb(248,89,72),3)) g.DrawLine(accent,640,287,640,452);
        }

        private void SetBadge(string text, Color fg, Color bg)
        {
            _lblBadge.Text = text;
            _lblBadge.ForeColor = fg;
            _lblBadge.BackColor = bg;
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _btnCheck.Enabled = !busy;
            _btnRepair.Enabled = !busy && _remoteAssets.Count > 0;
            _btnPlay.Enabled = !busy;
        }

        private async Task CheckForUpdatesAsync(bool allowAutoUpdate)
        {
            if (_busy) return;
            SetBusy(true);
            _needsInstall = !HasGameFiles();
            _needsUpdate = false;
            _remoteManifest = null;
            _remoteAssets.Clear();
            _bar.Value = 0f;
            _lblPct.Text = "";
            SetBadge("VERIFICANDO...", Color.FromArgb(52, 214, 232), Color.FromArgb(14, 34, 52));
            _lblStatus.Text = "Consultando GitHub Releases (" + _cfg.repo + ")...";

            try
            {
                if (string.IsNullOrWhiteSpace(_cfg.repo) || _cfg.repo.StartsWith("SEU_USUARIO/"))
                {
                    throw new Exception("Repositório GitHub ainda não configurado em launcher_config.json.");
                }

                bool isGitHub = _cfg.api_base.TrimEnd('/').Equals("https://api.github.com", StringComparison.OrdinalIgnoreCase);
                bool loadedDirect = false;

                // Usa CDN direto do GitHub (sem limite de 60 req/h da API em IPs CGNAT!)
                if (isGitHub)
                {
                    try
                    {
                        string directUrl = "https://github.com/" + _cfg.repo + "/releases/latest/download/release_manifest.json?t=" + DateTime.UtcNow.Ticks;
                        string mraw = (await _http.GetStringAsync(directUrl)).TrimStart('\uFEFF');
                        _remoteManifest = _json.Deserialize<ReleaseManifest>(mraw);
                        if (_remoteManifest != null && !string.IsNullOrEmpty(_remoteManifest.version))
                        {
                            _remoteTag = _remoteManifest.version;
                            _remoteBody = _remoteManifest.changelog ?? "";
                            string dlBase = "https://github.com/" + _cfg.repo + "/releases/download/" + _remoteManifest.version + "/";
                            if (!string.IsNullOrEmpty(_remoteManifest.launcher_asset))
                                _remoteAssets[_remoteManifest.launcher_asset] = dlBase + _remoteManifest.launcher_asset;
                            if (!string.IsNullOrEmpty(_remoteManifest.patch_asset))
                                _remoteAssets[_remoteManifest.patch_asset] = dlBase + _remoteManifest.patch_asset;
                            if (!string.IsNullOrEmpty(_remoteManifest.runtime_url))
                                _remoteAssets[_remoteManifest.runtime_asset] = _remoteManifest.runtime_url;
                            else if (!string.IsNullOrEmpty(_remoteManifest.runtime_asset))
                                _remoteAssets[_remoteManifest.runtime_asset] = dlBase + _remoteManifest.runtime_asset;
                            if (!string.IsNullOrEmpty(_remoteManifest.base_data_url))
                                _remoteAssets[_remoteManifest.data_asset] = _remoteManifest.base_data_url;
                            else if (!string.IsNullOrEmpty(_remoteManifest.data_asset))
                                _remoteAssets[_remoteManifest.data_asset] = dlBase + _remoteManifest.data_asset;
                            loadedDirect = true;
                        }
                    }
                    catch { loadedDirect = false; }
                }

                if (!loadedDirect)
                {
                    string url = _cfg.api_base.TrimEnd('/') + "/repos/" + _cfg.repo + "/releases/latest";
                    string raw = (await _http.GetStringAsync(url)).TrimStart('\uFEFF');
                    var rel = _json.Deserialize<Dictionary<string, object>>(raw);
                    _remoteTag = rel.ContainsKey("tag_name") ? Convert.ToString(rel["tag_name"]) : "";
                    _remoteBody = rel.ContainsKey("body") ? Convert.ToString(rel["body"]) : "";

                    var assets = rel.ContainsKey("assets") ? rel["assets"] as System.Collections.ArrayList : null;
                    if (assets != null)
                    {
                        foreach (object item in assets)
                        {
                            var ad = item as Dictionary<string, object>;
                            if (ad == null) continue;
                            string name = ad.ContainsKey("name") ? Convert.ToString(ad["name"]) : "";
                            string dl = ad.ContainsKey("browser_download_url") ? Convert.ToString(ad["browser_download_url"]) : "";
                            if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(dl))
                                _remoteAssets[name] = dl;
                        }
                    }

                    if (_remoteAssets.ContainsKey("release_manifest.json"))
                    {
                        string mraw = (await _http.GetStringAsync(_remoteAssets["release_manifest.json"])).TrimStart('\uFEFF');
                        _remoteManifest = _json.Deserialize<ReleaseManifest>(mraw);
                    }
                }

                if (_remoteManifest == null)
                {
                    _remoteManifest = new ReleaseManifest { version = _remoteTag, changelog = _remoteBody };
                }
                if (string.IsNullOrEmpty(_remoteManifest.version))
                    _remoteManifest.version = _remoteTag;

                string notes = !string.IsNullOrWhiteSpace(_remoteManifest.changelog) ? _remoteManifest.changelog : _remoteBody;
                if (string.IsNullOrWhiteSpace(notes))
                    notes = "Versão " + _remoteManifest.version + " disponível no GitHub Releases.";
                _transfer.Text = "Em dia";
                _saving.Text = "Sem download pendente";
                if (!HasGameFiles()) ShowPlan(null);
                _txtNotes.Text = notes.Replace("\r\n", "\n").Replace("\n", "\r\n");

                string curVer = HasGameFiles() ? _installed.version : "";
                _lblVersion.Text = string.Format("Instalado: {0}   •   Mais recente: {1}",
                    string.IsNullOrEmpty(curVer) ? "nenhuma" : curVer, _remoteManifest.version);

                _needsInstall = !HasGameFiles();
                _needsUpdate = !_needsInstall && !string.Equals(curVer, _remoteManifest.version, StringComparison.OrdinalIgnoreCase);

                if (!_needsInstall && !_needsUpdate && !string.IsNullOrEmpty(_remoteManifest.pck_sha256))
                    _needsUpdate = !await Task.Run(() => PatchDelta.Matches(Path.Combine(_gameDir, "patches", "patch.pck"), _remoteManifest.pck_sha256));
                if (_needsInstall)
                {
                    SetBadge("PRONTO P/ INSTALAR", Color.FromArgb(242, 212, 134), Color.FromArgb(48, 38, 16));
                    _lblStatus.Text = "Versão " + _remoteManifest.version + " pronta para baixar e instalar.";
                    _btnPlay.Text = "INSTALAR " + _remoteManifest.version;
                    SetBusy(false);
                    if (allowAutoUpdate)
                        await DownloadAndInstallAsync(false);
                }
                else if (_needsUpdate)
                {
                    string targetBase = !string.IsNullOrEmpty(_remoteManifest.base_version) ? _remoteManifest.base_version : _remoteManifest.version;
                    bool isFastPatch = !string.IsNullOrEmpty(_remoteManifest.patch_asset)
                        && _remoteAssets.ContainsKey(_remoteManifest.patch_asset)
                        && string.Equals(_installed.base_version, targetBase, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(_installed.runtime_version, _remoteManifest.runtime_version, StringComparison.OrdinalIgnoreCase);
                    ShowPlan(isFastPatch ? PlannedDelta() : null);
                    isFastPatch = isFastPatch && PlannedDelta() != null;
                    SetBadge(isFastPatch ? "PATCH RÁPIDO!" : "ATUALIZAÇÃO NOVA!", Color.FromArgb(52, 214, 232), Color.FromArgb(14, 42, 58));
                    _lblStatus.Text = isFastPatch
                        ? ("Patch leve disponível (" + _remoteManifest.version + ") — baixa só o que mudou!")
                        : ("Nova versão disponível (" + _remoteManifest.version + ").");
                    _btnPlay.Text = "ATUALIZAR " + _remoteManifest.version;
                    SetBusy(false);
                    if (allowAutoUpdate)
                        await DownloadAndInstallAsync(false);
                }
                else
                {
                    SetBadge("ATUALIZADO ✓", Color.FromArgb(66, 232, 138), Color.FromArgb(14, 46, 30));
                    _lblStatus.Text = "Jogo atualizado (" + _remoteManifest.version + "). Pronto para jogar!";
                    _bar.Value = 1f;
                    _lblPct.Text = "100%";
                    _btnPlay.Text = "JOGAR";
                    SetBusy(false);
                }
            }
            catch (Exception ex)
            {
                bool canPlayOffline = HasGameFiles();
                SetBadge(canPlayOffline ? "MODO OFFLINE" : "ERRO DE CONEXÃO", Color.FromArgb(245, 162, 82), Color.FromArgb(52, 28, 14));
                _lblStatus.Text = "Não foi possível checar o GitHub: " + ex.Message;
                _txtNotes.Text = "Falha ao consultar atualizações:\r\n" + ex.Message + "\r\n\r\n"
                    + (canPlayOffline ? "Você ainda pode clicar em JOGAR para abrir a versão já instalada." : "Confira sua conexão ou o campo 'repo' em launcher_config.json.");
                _btnPlay.Text = canPlayOffline ? "JOGAR (OFFLINE)" : "TENTAR NOVAMENTE";
                SetBusy(false);
            }
        }

        private async Task OnPrimaryAction()
        {
            if (_busy) return;
            if (_needsInstall || _needsUpdate)
            {
                await DownloadAndInstallAsync(false);
                return;
            }
            if (!HasGameFiles())
            {
                await CheckForUpdatesAsync(true);
                return;
            }
            LaunchGame();
        }

        private bool IsGameRunning()
        {
            try
            {
                var procs = Process.GetProcessesByName("Mono3D_Online");
                return procs != null && procs.Length > 0;
            }
            catch { return false; }
        }

        private async Task DownloadAndInstallAsync(bool forceFull)
        {
            if (_busy) return;
            if (_remoteManifest == null || _remoteAssets.Count == 0)
            {
                await CheckForUpdatesAsync(false);
                if (_remoteManifest == null || _remoteAssets.Count == 0) return;
            }

            if (IsGameRunning())
            {
                MessageBox.Show("Feche o jogo (Mono3D_Online.exe) antes de instalar a atualização!",
                    "Jogo aberto", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SetBusy(true);
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            string tmpDir = Path.Combine(_baseDir, "_update_tmp", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmpDir);
            Directory.CreateDirectory(_gameDir);

            try
            {
                // Self-update launcher ONLY if remote version is strictly newer (never downgrade on CDN cache)
                if (IsNewerVersion(_remoteManifest.launcher_version, LAUNCHER_VERSION)
                    && _remoteAssets.ContainsKey(_remoteManifest.launcher_asset))
                {
                    SetBadge("ATUALIZANDO LAUNCHER", Color.FromArgb(52, 214, 232), Color.FromArgb(14, 42, 58));
                    // Salva fora de tmpDir para sobreviver ao finally enquanto o .bat troca o executavel
                    string newExe = Path.Combine(Path.GetTempPath(), "mono3d_launcher_new.exe");
                    await DownloadFileAsync(_remoteAssets[_remoteManifest.launcher_asset], newExe, "Atualizando Launcher", ct);
                    ApplySelfUpdate(newExe);
                    return;
                }

                string targetBase = !string.IsNullOrEmpty(_remoteManifest.base_version)
                    ? _remoteManifest.base_version
                    : _remoteManifest.version;

                string rtUrl = (!string.IsNullOrEmpty(_remoteManifest.runtime_asset) && _remoteAssets.ContainsKey(_remoteManifest.runtime_asset))
                    ? _remoteAssets[_remoteManifest.runtime_asset]
                    : _remoteManifest.runtime_url;

                string baseUrl = (!string.IsNullOrEmpty(_remoteManifest.data_asset) && _remoteAssets.ContainsKey(_remoteManifest.data_asset))
                    ? _remoteAssets[_remoteManifest.data_asset]
                    : _remoteManifest.base_data_url;

                string baseSha = !string.IsNullOrEmpty(_remoteManifest.base_data_sha256)
                    ? _remoteManifest.base_data_sha256
                    : _remoteManifest.data_sha256;

                bool hasPatch = !string.IsNullOrEmpty(_remoteManifest.patch_asset)
                    && _remoteAssets.ContainsKey(_remoteManifest.patch_asset);

                bool needRuntime = forceFull
                    || !File.Exists(Path.Combine(_gameDir, "Mono3D_Online.exe"))
                    || !string.Equals(_installed.runtime_version, _remoteManifest.runtime_version, StringComparison.OrdinalIgnoreCase);

                bool needBase = forceFull
                    || !File.Exists(Path.Combine(_gameDir, "Mono3D_Online.pck"))
                    || !string.Equals(_installed.base_version, targetBase, StringComparison.OrdinalIgnoreCase);

                string patchFile = Path.Combine(_gameDir, "patches", "patch.pck");

                SetBadge(hasPatch && !needBase && !needRuntime ? "PATCH RÁPIDO..." : "BAIXANDO...",
                    Color.FromArgb(52, 214, 232), Color.FromArgb(14, 42, 58));

                if (!string.IsNullOrEmpty(baseUrl) || hasPatch)
                {
                    if (needRuntime)
                    {
                        if (string.IsNullOrEmpty(rtUrl))
                            throw new Exception("URL do motor do jogo (Mono3D_Runtime.zip) ausente no manifesto.");
                        string rtZip = Path.Combine(tmpDir, "Mono3D_Runtime.zip");
                        await DownloadFileAsync(rtUrl, rtZip, "Baixando motor do jogo (1ª vez)", ct);
                        VerifySha256(rtZip, _remoteManifest.runtime_sha256);
                        _lblStatus.Text = "Extraindo motor do jogo...";
                        await Task.Run(() => ExtractZipOverwrite(rtZip, _gameDir));
                        File.Delete(rtZip);
                        _installed.runtime_version = _remoteManifest.runtime_version;
                    }

                    if (needBase)
                    {
                        if (string.IsNullOrEmpty(baseUrl))
                            throw new Exception("URL dos dados base (Mono3D_GameData.zip) ausente no manifesto.");
                        if (File.Exists(patchFile)) File.Delete(patchFile);
                        string dataZip = Path.Combine(tmpDir, "Mono3D_GameData.zip");
                        await DownloadFileAsync(baseUrl, dataZip, "Baixando base " + targetBase, ct);
                        VerifySha256(dataZip, baseSha);
                        _lblStatus.Text = "Extraindo base do jogo...";
                        _bar.Value = 0.94f;
                        _lblPct.Text = "94%";
                        await Task.Run(() => ExtractZipOverwrite(dataZip, _gameDir));
                        File.Delete(dataZip);
                        _installed.base_version = targetBase;
                    }

                    if (hasPatch)
                    {
                        await InstallPatch(tmpDir, patchFile, !needBase && !needRuntime, ct);
                    }
                    else if (File.Exists(patchFile))
                    {
                        // Release base limpa sem patch delta: remove patch antigo
                        File.Delete(patchFile);
                    }
                }
                else if (_remoteAssets.ContainsKey("Mono3D_Online_Amigos.zip"))
                {
                    string fullZip = Path.Combine(tmpDir, "Mono3D_Online_Amigos.zip");
                    await DownloadFileAsync(_remoteAssets["Mono3D_Online_Amigos.zip"], fullZip, "Baixando pacote " + _remoteManifest.version, ct);
                    _lblStatus.Text = "Extraindo jogo...";
                    await Task.Run(() => ExtractZipOverwrite(fullZip, _gameDir));
                    File.Delete(fullZip);
                    _installed.runtime_version = _remoteManifest.runtime_version;
                    _installed.base_version = targetBase;
                }
                else
                {
                    throw new Exception("Nenhum arquivo de atualização encontrado na release " + _remoteManifest.version);
                }

                _installed.version = _remoteManifest.version;
                SaveInstalledState();

                _needsInstall = false;
                _needsUpdate = false;
                _bar.Value = 1f;
                _lblPct.Text = "100%";
                _lblVersion.Text = string.Format("Instalado: {0}   •   Mais recente: {0}", _installed.version);
                SetBadge("ATUALIZADO ✓", Color.FromArgb(66, 232, 138), Color.FromArgb(14, 46, 30));
                _lblStatus.Text = "Atualização " + _installed.version + " concluída! Pronto para jogar.";
                _btnPlay.Text = "JOGAR";
            }
            catch (Exception ex)
            {
                SetBadge("ERRO NO DOWNLOAD", Color.FromArgb(245, 96, 96), Color.FromArgb(58, 18, 22));
                _lblStatus.Text = "Erro: " + ex.Message;
                _btnPlay.Text = "TENTAR NOVAMENTE";
            }
            finally
            {
                try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }
                SetBusy(false);
            }
        }

        private async Task DownloadFileAsync(string url, string destPath, string label, CancellationToken ct)
        {
            string part = destPath + ".part";
            if (File.Exists(part)) File.Delete(part);
            using (var resp = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                resp.EnsureSuccessStatusCode();
                long total = resp.Content.Headers.ContentLength ?? -1L;
                long received = 0L;
                var sw = Stopwatch.StartNew();
                long lastUi = 0;

                using (var src = await resp.Content.ReadAsStreamAsync())
                using (var dst = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                {
                    byte[] buf = new byte[81920];
                    int read;
                    while ((read = await src.ReadAsync(buf, 0, buf.Length, ct)) > 0)
                    {
                        await dst.WriteAsync(buf, 0, read, ct);
                        received += read;
                        long now = sw.ElapsedMilliseconds;
                        if (now - lastUi >= 120 || (total > 0 && received >= total))
                        {
                            lastUi = now;
                            double mbRec = received / (1024.0 * 1024.0);
                            double mbTot = total > 0 ? total / (1024.0 * 1024.0) : 0.0;
                            double speed = now > 100 ? (mbRec / (now / 1000.0)) : 0.0;
                            float frac = total > 0 ? (float)((double)received / total) : 0.5f;
                            _bar.Value = frac * 0.94f;
                            _lblPct.Text = total > 0 ? string.Format("{0:0}%", frac * 100f) : "...";
                            if (total > 0 && total < 1024 * 1024)
                            {
                                _lblStatus.Text = string.Format("{0}: {1:0} / {2:0} KB", label, received / 1024.0, total / 1024.0);
                            }
                            else
                            {
                                _lblStatus.Text = total > 0
                                    ? string.Format("{0}: {1:0.0} / {2:0.0} MB  ({3:0.1} MB/s)", label, mbRec, mbTot, speed)
                                    : string.Format("{0}: {1:0.0} MB ({2:0.1} MB/s)", label, mbRec, speed);
                            }
                        }
                    }
                }
            }
            if (File.Exists(destPath)) File.Delete(destPath);
            File.Move(part, destPath);
        }

        private static void VerifySha256(string filePath, string expected)
        {
            if (string.IsNullOrWhiteSpace(expected)) return;
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(filePath))
            {
                string actual = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
                if (!string.Equals(actual, expected.Trim().ToLowerInvariant(), StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Arquivo corrompido (SHA-256 inválido). Tente novamente.");
            }
        }

        private static void ExtractZipOverwrite(string zipPath, string destDir)
        {
            using (var archive = ZipFile.OpenRead(zipPath))
            {
                foreach (var entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    string outPath = Path.GetFullPath(Path.Combine(destDir, entry.FullName));
                    string dir = Path.GetDirectoryName(outPath);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    entry.ExtractToFile(outPath, true);
                }
            }
        }

        private static bool IsNewerVersion(string remoteVer, string localVer)
        {
            if (string.IsNullOrWhiteSpace(remoteVer)) return false;
            Version rv, lv;
            if (Version.TryParse(remoteVer.Trim().TrimStart('v', 'V'), out rv)
                && Version.TryParse(localVer.Trim().TrimStart('v', 'V'), out lv))
                return rv > lv;
            return false;
        }

        private void ApplySelfUpdate(string newExePath)
        {
            string curExe = Application.ExecutablePath;
            string bat = Path.Combine(Path.GetTempPath(), "mono3d_self_update.bat");
            string script = "@echo off\r\n"
                + "ping 127.0.0.1 -n 2 > nul\r\n"
                + "copy /Y \"" + newExePath + "\" \"" + curExe + "\" > nul\r\n"
                + "del /F /Q \"" + newExePath + "\" > nul 2>&1\r\n"
                + "start \"\" \"" + curExe + "\"\r\n"
                + "del \"%~f0\"\r\n";
            File.WriteAllText(bat, script, Encoding.Default);
            Process.Start(new ProcessStartInfo { FileName = bat, CreateNoWindow = true, UseShellExecute = false });
            Close();
        }

        private void LaunchGame()
        {
            string exe = Path.Combine(_gameDir, "Mono3D_Online.exe");
            if (!File.Exists(exe))
            {
                MessageBox.Show("Mono3D_Online.exe não encontrado. Clique em REPARAR.", "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                WorkingDirectory = _gameDir,
                UseShellExecute = true
            };
            Process.Start(psi);
            Close();
        }
    }
}
