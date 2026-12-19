using System;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ShaderCacheCleaner
{
    // Stores settings/history beside the EXE when that folder is writable;
    // falls back to LocalAppData when launched from a protected location.
    public static class AppPaths
    {
        private static string ResolveDataDirectory()
        {
            string portable = AppContext.BaseDirectory;
            try
            {
                string probe = Path.Combine(portable, ".scc_write_test");
                using (FileStream fs = new FileStream(probe, FileMode.Create, FileAccess.Write, FileShare.None))
                    fs.WriteByte(0);
                File.Delete(probe);
                return portable;
            }
            catch
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShaderCacheCleaner");
            }
        }

        public static readonly string DataDirectory = ResolveDataDirectory();
    }
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    public class CacheItem
    {
        public string Name;
        public string Path;
        public long Size;
        public bool Exists;
        public string Note;
        public bool NeedsAdmin;
        public bool Steam;
        public string Vendor;
        public int Tier;
    }

    public class GpuTheme
    {
        public string BadgeText;
        public Color Accent;
        public Color SoftBg;

        public static GpuTheme FromVendor(string vendor)
        {
            string v = (vendor ?? "").ToUpperInvariant();
            if (v == "AMD")
            {
                return new GpuTheme
                {
                    BadgeText = "AMD",
                    Accent = Color.FromArgb(255, 78, 88),
                    SoftBg = Color.FromArgb(61, 30, 36)
                };
            }
            if (v == "NVIDIA")
            {
                return new GpuTheme
                {
                    BadgeText = "NVIDIA",
                    Accent = Color.FromArgb(118, 185, 0),
                    SoftBg = Color.FromArgb(29, 48, 25)
                };
            }
            if (v == "BOTH")
            {
                return new GpuTheme
                {
                    BadgeText = "AMD + NVIDIA",
                    Accent = Color.FromArgb(151, 126, 255),
                    SoftBg = Color.FromArgb(42, 34, 66)
                };
            }
            if (v == "INTEL")
            {
                return new GpuTheme
                {
                    BadgeText = "INTEL",
                    Accent = Color.FromArgb(48, 166, 255),
                    SoftBg = Color.FromArgb(24, 43, 65)
                };
            }
            return new GpuTheme
            {
                BadgeText = "SHARED",
                Accent = Color.FromArgb(130, 142, 160),
                SoftBg = Color.FromArgb(36, 41, 50)
            };
        }
    }

    public static class UiDraw
    {
        public static readonly Color BgWindow = Color.FromArgb(16, 18, 22);
        public static readonly Color BgCard = Color.FromArgb(22, 25, 31);
        public static readonly Color BgRow = Color.FromArgb(28, 32, 40);
        public static readonly Color BgRowMuted = Color.FromArgb(23, 26, 32);
        public static readonly Color BgInput = Color.FromArgb(30, 34, 42);
        public static readonly Color BorderSubtle = Color.FromArgb(48, 54, 66);
        public static readonly Color TextMuted = Color.FromArgb(150, 158, 172);
        public static readonly Color BgSurface = Color.FromArgb(19, 24, 32);
        public static readonly Color BgElevated = Color.FromArgb(27, 34, 44);

        public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = Math.Max(2, radius * 2);
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRounded(Graphics g, Rectangle rect, Color color, int radius)
        {
            if (rect.Width <= 1 || rect.Height <= 1) return;
            SmoothingMode oldMode = g.SmoothingMode;
            PixelOffsetMode oldOffset = g.PixelOffsetMode;
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                using (GraphicsPath path = RoundedRect(rect, radius))
                using (SolidBrush brush = new SolidBrush(color))
                    g.FillPath(brush, path);
            }
            finally
            {
                g.SmoothingMode = oldMode;
                g.PixelOffsetMode = oldOffset;
            }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static void ApplyDarkTitleBar(IntPtr handle)
        {
            try
            {
                int useDark = 1;
                if (DwmSetWindowAttribute(handle, 20, ref useDark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(handle, 19, ref useDark, sizeof(int));
            }
            catch { }
        }

        public static void DrawOutline(Graphics g, Rectangle rect, Color color, int thickness)
        {
            if (rect.Width <= 1 || rect.Height <= 1) return;
            using (Pen p = new Pen(color, thickness))
                g.DrawRectangle(p, 0, 0, rect.Width - 1, rect.Height - 1);
        }

        public static void DrawBottomBorder(Graphics g, Control c, Color color, int thickness)
        {
            using (SolidBrush b = new SolidBrush(color))
                g.FillRectangle(b, 0, c.Height - thickness, c.Width, thickness);
        }
    }

    public class BufferedPanel : Panel
    {
        public BufferedPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }
    }

    public class RoundedButton : Button
    {
        public Color HoverBackColor = Color.FromArgb(46, 52, 64);
        public Color AccentBorderColor = UiDraw.BorderSubtle;
        private bool hovered;

        public RoundedButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = UiDraw.BgInput;
            ForeColor = Color.White;
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 9F, FontStyle.Regular);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color bg = !Enabled ? Color.FromArgb(25, 28, 34) : (hovered ? HoverBackColor : BackColor);
            Color bd = !Enabled ? Color.FromArgb(40, 45, 54) : AccentBorderColor;
            Color fg = !Enabled ? Color.FromArgb(95, 102, 114) : ForeColor;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            UiDraw.FillRounded(e.Graphics, rect, bg, 8);
            using (GraphicsPath path = UiDraw.RoundedRect(rect, 8))
            using (Pen pen = new Pen(bd, 1))
                e.Graphics.DrawPath(pen, path);

            TextFormatFlags alignFlags = TextFormatFlags.HorizontalCenter;
            if (TextAlign == ContentAlignment.MiddleLeft || TextAlign == ContentAlignment.TopLeft || TextAlign == ContentAlignment.BottomLeft)
                alignFlags = TextFormatFlags.Left;
            else if (TextAlign == ContentAlignment.MiddleRight || TextAlign == ContentAlignment.TopRight || TextAlign == ContentAlignment.BottomRight)
                alignFlags = TextFormatFlags.Right;
            TextRenderer.DrawText(
                e.Graphics, Text, Font,
                new Rectangle(12, 0, Math.Max(0, ClientRectangle.Width - 24), ClientRectangle.Height),
                fg, alignFlags | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    // Redesigned UI layer: the original scanning/deletion workflow is intentionally preserved.
    public class MainForm : Form
    {
        private const string AppVersion = "0.1.0";
        private Timer uiAnimationTimer;
        private int animationPhase = 0;
        private BufferedPanel headerPanel;
        private BufferedPanel modeBar;
        private BufferedPanel actionBar;
        private BufferedPanel expertBar;
        private BufferedPanel listPanel;
        private BufferedPanel warningBanner;
        private BufferedPanel footerBar;
        private BufferedPanel resultView;
        private BufferedPanel sidebarPanel;
        private BufferedPanel summaryPanel;
        private Label statCountValue;
        private Label statSizeValue;
        private Label statModeValue;

        private Label titleLabel;
        private Label adminLabel;
        private Label vendorBadge;
        private Label ageLabel;
        private Label statusLabel;
        private Label footerLabel;

        private RoundedButton elevateBtn;
        private RoundedButton btnLight;
        private RoundedButton btnDeep;
        private RoundedButton btnExpert;
        private RoundedButton refreshBtn;
        private RoundedButton cleanAllBtn;
        private RoundedButton historyBtn;
        private RoundedButton selectAllBtn;
        private RoundedButton clearSelBtn;
        private RoundedButton expertCleanBtn;

        private ComboBox cmbAge;
        private ComboBox cmbLang;
        private TextBox txtSearch;
        private CheckBox chkShowEmpty;
        private ToolTip pathTip = new ToolTip();

        private int currentMode = 1;
        private string currentVendor = "Unknown";
        private string gpuDisplayText = "GPU";
        private bool isScanning = false;
        private int scanVersion = 0;
        private string lastLogText = "";

        private List<CacheItem> allScannedItems = new List<CacheItem>();
        private List<CacheItem> visibleItems = new List<CacheItem>();
        private Dictionary<string, bool> checkedMap = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        private static readonly string HistoryFile = Path.Combine(AppPaths.DataDirectory, "history.log");

        public MainForm()
        {
            Loc.LoadSavedOrSystem();

            Text = "Shader Cache Cleaner " + AppVersion;
            ClientSize = new Size(1420, 900);
            MinimumSize = new Size(1180, 760);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = UiDraw.BgWindow;
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 9.5F);
            AutoScaleMode = AutoScaleMode.Dpi;
            DoubleBuffered = true;

            uiAnimationTimer = new Timer { Interval = 35 };
            uiAnimationTimer.Tick += (s, e) =>
            {
                animationPhase = (animationPhase + 13) % Math.Max(1, ClientSize.Width);
                if (headerPanel != null) headerPanel.Invalidate();
            };
            FormClosed += (s, e) =>
            {
                if (uiAnimationTimer != null) { uiAnimationTimer.Stop(); uiAnimationTimer.Dispose(); }
            };

            BuildLayout();
            ApplyTheme();
            ApplyLanguage();
            ActiveControl = listPanel;

            HandleCreated += (s, e) => UiDraw.ApplyDarkTitleBar(Handle);
            Load += (s, e) => Scan();
        }

        private RoundedButton MakeModeButton(string text, int x, int y, int w)
        {
            return new RoundedButton
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, 32),
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                BackColor = UiDraw.BgCard,
                HoverBackColor = Color.FromArgb(36, 42, 52),
                AccentBorderColor = UiDraw.BorderSubtle
            };
        }

        private RoundedButton MakeActionButton(string text, int x, int y, int w)
        {
            return new RoundedButton
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, 30),
                Font = new Font("Segoe UI", 8.8F),
                BackColor = UiDraw.BgInput,
                HoverBackColor = Color.FromArgb(46, 54, 68),
                AccentBorderColor = UiDraw.BorderSubtle
            };
        }

        private void BuildLayout()
        {
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            const int side = 218;
            GpuTheme initialTheme = GpuTheme.FromVendor(currentVendor);

            // Fixed navigation rail: the app now has a dashboard-style composition.
            sidebarPanel = new BufferedPanel
            {
                Location = new Point(0, 0),
                Size = new Size(side, h),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left,
                BackColor = Color.FromArgb(13, 17, 24)
            };
            sidebarPanel.Paint += (s, e) =>
            {
                using (Pen p = new Pen(UiDraw.BorderSubtle))
                    e.Graphics.DrawLine(p, sidebarPanel.Width - 1, 0, sidebarPanel.Width - 1, sidebarPanel.Height);
                using (SolidBrush b = new SolidBrush(GpuTheme.FromVendor(currentVendor).Accent))
                    e.Graphics.FillRectangle(b, 0, 0, 3, sidebarPanel.Height);
            };

            Label brandMark = new Label
            {
                Location = new Point(22, 24),
                Size = new Size(46, 46),
                Text = "SC",
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 16F, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = UiDraw.BgElevated
            };
            brandMark.Paint += (s, e) =>
            {
                using (Pen p = new Pen(GpuTheme.FromVendor(currentVendor).Accent, 2))
                    e.Graphics.DrawRectangle(p, 1, 1, brandMark.Width - 3, brandMark.Height - 3);
            };
            Label brandTitle = new Label
            {
                Location = new Point(78, 25),
                Size = new Size(124, 24),
                Text = "SHADER CACHE",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.2F, FontStyle.Bold)
            };
            Label brandSub = new Label
            {
                Location = new Point(78, 49),
                Size = new Size(120, 20),
                Text = "CLEANER  •  v" + AppVersion,
                ForeColor = UiDraw.TextMuted,
                Font = new Font("Segoe UI", 8F)
            };
            Label navCaption = new Label
            {
                Location = new Point(22, 112),
                Size = new Size(170, 20),
                Text = "РАБОЧЕЕ ПРОСТРАНСТВО",
                ForeColor = Color.FromArgb(105, 116, 133),
                Font = new Font("Segoe UI", 7.5F, FontStyle.Bold)
            };

            btnLight = MakeModeButton(Loc.T("mode_light"), 14, 145, side - 28);
            btnDeep = MakeModeButton(Loc.T("mode_deep"), 14, 191, side - 28);
            btnExpert = MakeModeButton(Loc.T("mode_expert"), 14, 237, side - 28);
            btnLight.Size = btnDeep.Size = btnExpert.Size = new Size(side - 28, 38);
            btnLight.TextAlign = ContentAlignment.MiddleLeft;
            btnDeep.TextAlign = ContentAlignment.MiddleLeft;
            btnExpert.TextAlign = ContentAlignment.MiddleLeft;
            btnLight.Click += (s, e) => SetMode(1);
            btnDeep.Click += (s, e) => SetMode(2);
            btnExpert.Click += (s, e) => SetMode(3);

            BufferedPanel sideGpuCard = new BufferedPanel
            {
                Location = new Point(14, h - 154),
                Size = new Size(side - 28, 82),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = UiDraw.BgCard
            };
            sideGpuCard.Paint += (s, e) =>
            {
                UiDraw.DrawOutline(e.Graphics, sideGpuCard.ClientRectangle, UiDraw.BorderSubtle, 1);
                using (SolidBrush b = new SolidBrush(GpuTheme.FromVendor(currentVendor).Accent))
                    e.Graphics.FillRectangle(b, 0, 0, 3, sideGpuCard.Height);
            };
            Label gpuCaption = new Label
            {
                Location = new Point(12, 10),
                Size = new Size(150, 18),
                Text = "ОБНАРУЖЕННАЯ ВИДЕОКАРТА",
                ForeColor = UiDraw.TextMuted,
                Font = new Font("Segoe UI", 7.2F, FontStyle.Bold)
            };
            vendorBadge = new Label
            {
                Location = new Point(12, 31),
                Size = new Size(side - 54, 24),
                Text = "AUTO",
                ForeColor = initialTheme.Accent,
                BackColor = initialTheme.SoftBg,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };
            sideGpuCard.Controls.AddRange(new Control[] { gpuCaption, vendorBadge });

            cmbLang = new ComboBox
            {
                Location = new Point(14, h - 58),
                Size = new Size(side - 28, 30),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = UiDraw.BgInput,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            cmbLang.Items.AddRange(new object[] { "Русский", "English", "Українська", "中文" });
            string[] codes = { "ru", "en", "uk", "zh" };
            cmbLang.SelectedIndex = Math.Max(0, Array.IndexOf(codes, Loc.CurrentLang));
            cmbLang.SelectedIndexChanged += (s, e) =>
            {
                if (cmbLang.SelectedIndex >= 0 && cmbLang.SelectedIndex < codes.Length)
                {
                    Loc.SetLang(codes[cmbLang.SelectedIndex]);
                    ApplyLanguage();
                }
            };
            sidebarPanel.Controls.AddRange(new Control[] { brandMark, brandTitle, brandSub, navCaption,
                btnLight, btnDeep, btnExpert, sideGpuCard, cmbLang });

            int mainX = side + 26;
            int mainW = w - mainX - 26;
            headerPanel = new BufferedPanel
            {
                Location = new Point(mainX, 20),
                Size = new Size(mainW, 78),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = UiDraw.BgSurface
            };
            headerPanel.Paint += (s, e) =>
            {
                using (SolidBrush b = new SolidBrush(UiDraw.BgSurface))
                    e.Graphics.FillRectangle(b, headerPanel.ClientRectangle);
                GpuTheme t = GpuTheme.FromVendor(currentVendor);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(28, t.Accent)))
                    e.Graphics.FillRectangle(b, 0, 0, 4, headerPanel.Height);
                using (Pen p = new Pen(UiDraw.BorderSubtle))
                    e.Graphics.DrawRectangle(p, 0, 0, headerPanel.Width - 1, headerPanel.Height - 1);
                if (isScanning)
                {
                    int sw = Math.Max(70, headerPanel.Width / 5);
                    int x = animationPhase % (headerPanel.Width + sw) - sw;
                    using (SolidBrush glow = new SolidBrush(Color.FromArgb(120, t.Accent)))
                        e.Graphics.FillRectangle(glow, Math.Max(4, x), headerPanel.Height - 3,
                            Math.Max(0, Math.Min(sw, headerPanel.Width - Math.Max(4, x))), 3);
                }
                else using (SolidBrush b = new SolidBrush(t.Accent))
                    e.Graphics.FillRectangle(b, 0, headerPanel.Height - 3, headerPanel.Width, 3);
            };
            titleLabel = new Label
            {
                Location = new Point(24, 15),
                Size = new Size(mainW - 330, 30),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Text = Loc.T("dashboard_title"),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 15F, FontStyle.Bold)
            };
            adminLabel = new Label
            {
                Location = new Point(25, 48),
                Size = new Size(mainW - 340, 20),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Text = gpuDisplayText + "  •  " + (IsUserAdmin() ? Loc.T("admin_yes") : Loc.T("admin_no")),
                ForeColor = UiDraw.TextMuted,
                Font = new Font("Segoe UI", 8.5F)
            };
            elevateBtn = new RoundedButton
            {
                Text = Loc.T("elevate"),
                Location = new Point(mainW - 238, 25),
                Size = new Size(214, 30),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                BackColor = Color.FromArgb(56, 38, 16),
                HoverBackColor = Color.FromArgb(78, 52, 22),
                AccentBorderColor = Color.FromArgb(220, 155, 45),
                ForeColor = Color.FromArgb(255, 218, 128),
                Visible = !IsUserAdmin()
            };
            elevateBtn.Click += (s, e) => RestartAsAdmin();
            headerPanel.Controls.AddRange(new Control[] { titleLabel, adminLabel, elevateBtn });

            modeBar = new BufferedPanel { Location = new Point(mainX, 108), Size = new Size(mainW, 1), BackColor = Color.Transparent };
            actionBar = new BufferedPanel
            {
                Location = new Point(mainX, 112),
                Size = new Size(mainW, 48),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.Transparent
            };
            refreshBtn = MakeActionButton("↻  " + Loc.T("scan"), 0, 7, 132);
            refreshBtn.Size = new Size(132, 34);
            refreshBtn.Click += (s, e) => Scan();
            cleanAllBtn = MakeActionButton("✦  " + Loc.T("clean"), 142, 7, 150);
            cleanAllBtn.Size = new Size(150, 34);
            cleanAllBtn.Click += (s, e) => DeleteSelected();
            historyBtn = MakeActionButton(Loc.T("history"), 302, 7, 112);
            historyBtn.Size = new Size(112, 34);
            historyBtn.Click += (s, e) => ShowHistory();
            ageLabel = new Label
            {
                Location = new Point(mainW - 310, 13),
                Size = new Size(116, 24),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Text = Loc.T("age_label"),
                ForeColor = UiDraw.TextMuted,
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 8.5F)
            };
            cmbAge = new ComboBox
            {
                Location = new Point(mainW - 184, 10),
                Size = new Size(184, 28),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = UiDraw.BgInput,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            cmbAge.Items.AddRange(new object[] { Loc.T("age_all"), Loc.T("age_7"), Loc.T("age_14"), Loc.T("age_30"), Loc.T("age_90") });
            cmbAge.SelectedIndex = 0;
            cmbAge.SelectedIndexChanged += (s, e) => { if (IsHandleCreated) Scan(); };
            actionBar.Controls.AddRange(new Control[] { refreshBtn, cleanAllBtn, historyBtn, ageLabel, cmbAge });

            summaryPanel = new BufferedPanel
            {
                Location = new Point(mainX, 172),
                Size = new Size(mainW, 106),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.Transparent
            };
            int gap = 12, cardW = (mainW - gap * 2) / 3;
            statCountValue = AddDashboardCard(summaryPanel, "НАЙДЕНО КАТЕГОРИЙ", "—", 0, cardW, initialTheme.Accent);
            statSizeValue = AddDashboardCard(summaryPanel, "ОБЪЁМ КЭША", "—", cardW + gap, cardW, initialTheme.Accent);
            statModeValue = AddDashboardCard(summaryPanel, "ТЕКУЩИЙ РЕЖИМ", "ЛЁГКАЯ ОЧИСТКА", (cardW + gap) * 2, cardW, initialTheme.Accent);

            expertBar = new BufferedPanel
            {
                Location = new Point(mainX, 292),
                Size = new Size(mainW, 44),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = UiDraw.BgCard,
                Visible = false
            };
            expertBar.Paint += (s, e) => UiDraw.DrawOutline(e.Graphics, expertBar.ClientRectangle, UiDraw.BorderSubtle, 1);
            txtSearch = new TextBox
            {
                Location = new Point(12, 10),
                Size = new Size(260, 24),
                BackColor = UiDraw.BgInput,
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            txtSearch.TextChanged += (s, e) => RenderList();
            selectAllBtn = MakeActionButton(Loc.T("select_all"), 282, 7, 112);
            selectAllBtn.Click += (s, e) => SetAllVisibleChecked(true);
            clearSelBtn = MakeActionButton(Loc.T("clear_sel"), 402, 7, 108);
            clearSelBtn.Click += (s, e) => SetAllVisibleChecked(false);
            expertCleanBtn = MakeActionButton(Loc.T("clean_sel"), mainW - 238, 7, 226);
            expertCleanBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            expertCleanBtn.Click += (s, e) => DeleteSelected();
            expertBar.Controls.AddRange(new Control[] { txtSearch, selectAllBtn, clearSelBtn, expertCleanBtn });

            listPanel = new BufferedPanel
            {
                Location = new Point(mainX, 292),
                Size = new Size(mainW, h - 424),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                AutoScroll = true,
                BackColor = UiDraw.BgCard
            };
            listPanel.Paint += (s, e) =>
            {
                using (SolidBrush b = new SolidBrush(UiDraw.BgCard)) e.Graphics.FillRectangle(b, listPanel.ClientRectangle);
                UiDraw.DrawOutline(e.Graphics, listPanel.ClientRectangle, UiDraw.BorderSubtle, 1);
            };

            warningBanner = new BufferedPanel
            {
                Location = new Point(mainX, h - 112),
                Size = new Size(mainW, 36),
                Padding = new Padding(14, 2, 14, 2),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.FromArgb(46, 35, 16)
            };
            warningBanner.Paint += (s, e) => UiDraw.DrawOutline(e.Graphics, warningBanner.ClientRectangle, Color.FromArgb(180, 125, 32), 1);
            statusLabel = new Label
            {
                Dock = DockStyle.Fill,
                ForeColor = Color.FromArgb(255, 206, 102),
                Font = new Font("Segoe UI", 8.5F),
                TextAlign = ContentAlignment.MiddleLeft,
                Text = Loc.T("warn_recompile")
            };
            warningBanner.Controls.Add(statusLabel);

            footerBar = new BufferedPanel
            {
                Location = new Point(mainX, h - 66),
                Size = new Size(mainW, 34),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = Color.Transparent
            };
            footerLabel = new Label
            {
                Location = new Point(0, 4),
                Size = new Size(mainW - 270, 26),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                AutoEllipsis = true,
                ForeColor = UiDraw.TextMuted,
                Font = new Font("Segoe UI", 8.5F),
                TextAlign = ContentAlignment.MiddleLeft
            };
            chkShowEmpty = new CheckBox
            {
                Location = new Point(mainW - 250, 6),
                Size = new Size(250, 24),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                CheckAlign = ContentAlignment.MiddleRight,
                TextAlign = ContentAlignment.MiddleRight,
                Text = Loc.T("show_empty"),
                Font = new Font("Segoe UI", 8.2F),
                ForeColor = UiDraw.TextMuted,
                Checked = false
            };
            chkShowEmpty.CheckedChanged += (s, e) => RenderList();
            footerBar.Controls.AddRange(new Control[] { footerLabel, chkShowEmpty });

            resultView = new BufferedPanel
            {
                Location = new Point(side, 0),
                Size = new Size(w - side, h),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = UiDraw.BgWindow,
                Visible = false
            };
            Controls.AddRange(new Control[] { sidebarPanel, headerPanel, modeBar, actionBar, summaryPanel,
                expertBar, listPanel, warningBanner, footerBar, resultView });
            sidebarPanel.BringToFront();
            resultView.BringToFront();
        }

        private Label AddDashboardCard(Control parent, string caption, string value, int x, int width, Color accent)
        {
            BufferedPanel card = new BufferedPanel
            {
                Location = new Point(x, 0),
                Size = new Size(width, 96),
                BackColor = UiDraw.BgElevated
            };
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = UiDraw.RoundedRect(new Rectangle(0, 0, card.Width - 1, card.Height - 1), 10))
                using (SolidBrush b = new SolidBrush(UiDraw.BgElevated))
                using (Pen p = new Pen(UiDraw.BorderSubtle))
                {
                    e.Graphics.FillPath(b, path); e.Graphics.DrawPath(p, path);
                }
                using (SolidBrush b = new SolidBrush(GpuTheme.FromVendor(currentVendor).Accent))
                    e.Graphics.FillRectangle(b, 14, 14, 3, 66);
            };
            Label cap = new Label
            {
                Location = new Point(28, 16),
                Size = new Size(width - 42, 18),
                Text = caption,
                ForeColor = UiDraw.TextMuted,
                Font = new Font("Segoe UI", 7.5F, FontStyle.Bold)
            };
            Label val = new Label
            {
                Location = new Point(28, 39),
                Size = new Size(width - 42, 38),
                Text = value,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 17F, FontStyle.Bold),
                AutoEllipsis = true
            };
            card.Controls.AddRange(new Control[] { cap, val }); parent.Controls.Add(card);
            return val;
        }

        private void SetMode(int mode)
        {
            if (isScanning || currentMode == mode) return;
            currentMode = mode;
            bool expert = currentMode == 3;
            expertBar.Visible = expert;
            int mainX = 244;
            int mainW = ClientSize.Width - mainX - 26;
            expertBar.Location = new Point(mainX, 292);
            listPanel.Location = expert ? new Point(mainX, 344) : new Point(mainX, 292);
            listPanel.Size = expert
                ? new Size(mainW, ClientSize.Height - 476)
                : new Size(mainW, ClientSize.Height - 424);
            ApplyTheme();
            Scan();
        }

        private void ApplyLanguage()
        {
            btnLight.Text = Loc.T("mode_light");
            btnDeep.Text = Loc.T("mode_deep");
            btnExpert.Text = Loc.T("mode_expert");
            refreshBtn.Text = Loc.T("scan");
            cleanAllBtn.Text = Loc.T("clean");
            historyBtn.Text = Loc.T("history");
            ageLabel.Text = Loc.T("age_label");
            chkShowEmpty.Text = Loc.T("show_empty");
            selectAllBtn.Text = Loc.T("select_all");
            clearSelBtn.Text = Loc.T("clear_sel");
            expertCleanBtn.Text = Loc.T("clean_sel");
            elevateBtn.Text = Loc.T("elevate");
            statusLabel.Text = Loc.T("warn_recompile");
            adminLabel.Text = gpuDisplayText + "   •   " + (IsUserAdmin() ? Loc.T("admin_yes") : Loc.T("admin_no"));

            int prevAge = Math.Max(0, cmbAge.SelectedIndex);
            bool wasScanning = isScanning;
            isScanning = true;
            cmbAge.Items.Clear();
            cmbAge.Items.AddRange(new object[]
            {
                Loc.T("age_all"), Loc.T("age_7"), Loc.T("age_14"), Loc.T("age_30"), Loc.T("age_90")
            });
            cmbAge.SelectedIndex = Math.Min(prevAge, cmbAge.Items.Count - 1);
            isScanning = wasScanning;

            UpdateFooterText();
            RenderList();
        }

        private void ApplyTheme()
        {
            GpuTheme theme = GpuTheme.FromVendor(currentVendor);

            vendorBadge.Text = theme.BadgeText + "  •  " + gpuDisplayText;
            vendorBadge.BackColor = theme.SoftBg;
            vendorBadge.ForeColor = theme.Accent;

            titleLabel.Text = Loc.T("dashboard_title");
            adminLabel.Text = gpuDisplayText + "   •   " + (IsUserAdmin() ? Loc.T("admin_yes") : Loc.T("admin_no"));
            elevateBtn.Visible = !IsUserAdmin();

            btnLight.BackColor = currentMode == 1 ? theme.SoftBg : UiDraw.BgCard;
            btnDeep.BackColor = currentMode == 2 ? theme.SoftBg : UiDraw.BgCard;
            btnExpert.BackColor = currentMode == 3 ? theme.SoftBg : UiDraw.BgCard;

            btnLight.ForeColor = currentMode == 1 ? Color.White : UiDraw.TextMuted;
            btnDeep.ForeColor = currentMode == 2 ? Color.White : UiDraw.TextMuted;
            btnExpert.ForeColor = currentMode == 3 ? Color.White : UiDraw.TextMuted;

            btnLight.AccentBorderColor = currentMode == 1 ? theme.Accent : UiDraw.BorderSubtle;
            btnDeep.AccentBorderColor = currentMode == 2 ? theme.Accent : UiDraw.BorderSubtle;
            btnExpert.AccentBorderColor = currentMode == 3 ? theme.Accent : UiDraw.BorderSubtle;

            cleanAllBtn.BackColor = theme.SoftBg;
            cleanAllBtn.HoverBackColor = ControlPaint.Light(theme.SoftBg, 0.12F);
            cleanAllBtn.AccentBorderColor = theme.Accent;
            cleanAllBtn.ForeColor = Color.White;

            refreshBtn.AccentBorderColor = Color.FromArgb(70, theme.Accent);
            refreshBtn.HoverBackColor = theme.SoftBg;

            expertCleanBtn.BackColor = theme.SoftBg;
            expertCleanBtn.HoverBackColor = ControlPaint.Light(theme.SoftBg, 0.12F);
            expertCleanBtn.AccentBorderColor = theme.Accent;
            expertCleanBtn.ForeColor = Color.White;

            UpdateScanControlsState();

            headerPanel.Invalidate();
            vendorBadge.Invalidate();
            btnLight.Invalidate();
            btnDeep.Invalidate();
            btnExpert.Invalidate();
            cleanAllBtn.Invalidate();
            refreshBtn.Invalidate();
            expertCleanBtn.Invalidate();
            listPanel.Invalidate();
        }

        private void UpdateScanControlsState()
        {
            bool enabled = !isScanning;
            btnLight.Enabled = enabled;
            btnDeep.Enabled = enabled;
            btnExpert.Enabled = enabled;
            refreshBtn.Enabled = enabled;
            cleanAllBtn.Enabled = enabled;
            expertCleanBtn.Enabled = enabled;
        }

        private bool IsUserAdmin()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        private void RestartAsAdmin()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = Application.ExecutablePath,
                    UseShellExecute = true,
                    Verb = "runas"
                };
                Process.Start(psi);
                Application.Exit();
            }
            catch { }
        }

        private int GetAgeFilterDays()
        {
            switch (cmbAge.SelectedIndex)
            {
                case 1: return 7;
                case 2: return 14;
                case 3: return 30;
                case 4: return 90;
                default: return -1;
            }
        }

        private async void Scan()
        {
            int version = ++scanVersion;
            int mode = currentMode;
            int ageDays = GetAgeFilterDays();

            isScanning = true;
            if (uiAnimationTimer != null && !uiAnimationTimer.Enabled) uiAnimationTimer.Start();
            UpdateScanControlsState();
            footerLabel.Text = Loc.T("scanning");
            headerPanel.Invalidate();

            try
            {
                var scanResult = await Task.Run(() => PerformScanBackground(mode, ageDays));
                if (version != scanVersion || IsDisposed) return;

                currentVendor = scanResult.Vendor;
                gpuDisplayText = scanResult.GpuDisplay;
                allScannedItems = scanResult.Items;
            }
            catch (Exception ex)
            {
                if (version == scanVersion && !IsDisposed)
                    MessageBox.Show("Не удалось выполнить сканирование:\n" + ex.Message,
                        "Shader Cache Cleaner " + AppVersion, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (version == scanVersion && !IsDisposed)
                {
                    isScanning = false;
                    if (uiAnimationTimer != null) uiAnimationTimer.Stop();
                    ApplyTheme();
                    UpdateFooterText();
                    RenderList();
                    headerPanel.Invalidate();
                }
            }
        }

        private class ScanPayload
        {
            public string Vendor;
            public string GpuDisplay;
            public List<CacheItem> Items;
        }

        private ScanPayload PerformScanBackground(int mode, int ageDays)
        {
            List<string> gpuNames = GetGpuNames();
            string vendor = DetectVendor(gpuNames);
            string display = FormatGpuDisplay(gpuNames);

            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string localLow = Path.GetFullPath(Path.Combine(local, "..", "LocalLow"));
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);

            List<CacheItem> all = new List<CacheItem>
            {
                MakeItem("AMD DxCache (DX 9/10/11)", Path.Combine(local, @"AMD\DxCache"), "DirectX shader cache (AMD)", "AMD", 1),
                MakeItem("AMD DxcCache (DX 12)", Path.Combine(local, @"AMD\DxcCache"), "DirectX 12 shader cache (AMD)", "AMD", 1),
                MakeItem("AMD VkCache (Vulkan)", Path.Combine(local, @"AMD\VkCache"), "Vulkan pipeline cache (AMD)", "AMD", 2),
                MakeItem("AMD GLCache (OpenGL)", Path.Combine(local, @"AMD\GLCache"), "OpenGL shader cache (AMD)", "AMD", 2),

                MakeItem("NVIDIA DXCache", Path.Combine(local, @"NVIDIA\DXCache"), "DirectX shader cache (NVIDIA)", "NVIDIA", 1),
                MakeItem("NVIDIA PerDriverVersion\\DXCache", Path.Combine(local, @"NVIDIA\PerDriverVersion\DXCache"), "Per-driver DirectX cache (NVIDIA)", "NVIDIA", 1),
                MakeItem("NVIDIA PerDriverCache\\DXCache", Path.Combine(local, @"NVIDIA\PerDriverCache\DXCache"), "Per-driver DirectX cache (NVIDIA)", "NVIDIA", 1),
                MakeItem("NVIDIA GLCache", Path.Combine(local, @"NVIDIA\GLCache"), "OpenGL shader cache (NVIDIA)", "NVIDIA", 2),
                MakeItem("NVIDIA NV_Cache (Legacy)", Path.Combine(local, @"NVIDIA Corporation\NV_Cache"), "Legacy driver shader cache", "NVIDIA", 2),
                MakeItem("NVIDIA DXCache (LocalLow)", Path.Combine(localLow, @"NVIDIA\DXCache"), "Unity / LocalLow DirectX cache", "NVIDIA", 2),
                MakeItem("NVIDIA NV_Cache (ProgramData)", Path.Combine(programData, @"NVIDIA Corporation\NV_Cache"), "System-wide legacy cache", "NVIDIA", 2, true),

                MakeItem("Windows D3DSCache (DirectX)", Path.Combine(local, "D3DSCache"), "Shared Windows DirectX cache", "Shared", 1),
                MakeItem("Intel ShaderCache", Path.Combine(local, @"Intel\ShaderCache"), "Intel graphics shader cache", "Intel", 2)
            };

            if (mode >= 2)
            {
                foreach (CacheItem g in GetSteamShaderCaches(ageDays))
                    all.Add(g);
            }

            List<CacheItem> filtered = new List<CacheItem>();
            foreach (CacheItem item in all)
            {
                if (!VendorMatches(item.Vendor, vendor)) continue;
                if (mode == 1 && item.Tier > 1) continue;
                if (mode == 2 && item.Tier > 2) continue;

                item.Exists = Directory.Exists(item.Path);
                if (!item.Steam)
                    item.Size = item.Exists ? GetFilteredFolderSize(item.Path, ageDays) : 0;

                filtered.Add(item);
            }

            return new ScanPayload
            {
                Vendor = vendor,
                GpuDisplay = display,
                Items = filtered
            };
        }

        private CacheItem MakeItem(string name, string path, string note, string vendor, int tier, bool needsAdmin = false)
        {
            return new CacheItem
            {
                Name = name,
                Path = path,
                Note = note,
                Vendor = vendor,
                Tier = tier,
                NeedsAdmin = needsAdmin
            };
        }

        private bool VendorMatches(string itemVendor, string systemVendor)
        {
            if (systemVendor == "Unknown") return true;
            if (itemVendor == "Shared" || itemVendor == "Steam") return true;
            if (systemVendor == "Both") return itemVendor == "AMD" || itemVendor == "NVIDIA";
            return itemVendor == systemVendor;
        }

        private List<string> GetGpuNames()
        {
            List<string> names = new List<string>();
            string[] ignored = { "virtual", "usb mobile", "basic display", "basic render", "rdp", "parsec", "mirage" };

            try
            {
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey key = baseKey.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    if (key == null) return names;
                    foreach (string sub in key.GetSubKeyNames())
                    {
                        if (sub.Length != 4 || !sub.All(char.IsDigit)) continue;
                        try
                        {
                            using (RegistryKey subKey = key.OpenSubKey(sub))
                            {
                                string desc = subKey?.GetValue("DriverDesc") as string;
                                if (string.IsNullOrWhiteSpace(desc)) continue;
                                string low = desc.ToLowerInvariant();
                                if (ignored.Any(ig => low.Contains(ig))) continue;
                                if (!names.Contains(desc)) names.Add(desc);
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return names;
        }

        private string FormatGpuDisplay(List<string> names)
        {
            if (names.Count > 0)
            {
                string result = string.Join(" + ", names);
                if (result.Length > 60) result = result.Substring(0, 57) + "...";
                return result;
            }
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            bool amd = Directory.Exists(Path.Combine(local, @"AMD\DxCache"));
            bool nvidia = Directory.Exists(Path.Combine(local, @"NVIDIA\DXCache"));
            if (amd && nvidia) return "AMD + NVIDIA";
            if (amd) return "AMD GPU";
            if (nvidia) return "NVIDIA GPU";
            return "GPU";
        }

        private string DetectVendor(List<string> names)
        {
            string joined = string.Join(" ", names).ToUpperInvariant();
            bool amd = joined.Contains("RADEON") || joined.Contains("ATI ");
            bool nvidia = joined.Contains("NVIDIA") || joined.Contains("GEFORCE") || joined.Contains("RTX") || joined.Contains("GTX");
            bool intel = joined.Contains("INTEL");
            if (amd && nvidia) return "Both";
            if (amd) return "AMD";
            if (nvidia) return "NVIDIA";
            if (intel) return "Intel";

            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            bool amdDir = Directory.Exists(Path.Combine(local, @"AMD\DxCache"));
            bool nvDir = Directory.Exists(Path.Combine(local, @"NVIDIA\DXCache"));
            if (amdDir && nvDir) return "Both";
            if (amdDir) return "AMD";
            if (nvDir) return "NVIDIA";
            return "Unknown";
        }

        private List<string> GetSteamRoots()
        {
            List<string> roots = new List<string>();

            try
            {
                using (RegistryKey hkcu = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    string sp = hkcu?.GetValue("SteamPath") as string;
                    if (!string.IsNullOrWhiteSpace(sp)) roots.Add(sp);
                }
            }
            catch { }

            try
            {
                using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32)
                    .OpenSubKey(@"SOFTWARE\Valve\Steam"))
                {
                    string ip = hklm?.GetValue("InstallPath") as string;
                    if (!string.IsNullOrWhiteSpace(ip)) roots.Add(ip);
                }
            }
            catch { }

            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (!string.IsNullOrWhiteSpace(pf86)) roots.Add(Path.Combine(pf86, "Steam"));

            // Common non-default layouts. Additional libraries are read from libraryfolders.vdf below.
            try
            {
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    if (!drive.IsReady || drive.DriveType != DriveType.Fixed) continue;
                    string[] candidates = {
                        Path.Combine(drive.RootDirectory.FullName, "Steam"),
                        Path.Combine(drive.RootDirectory.FullName, "SteamLibrary")
                    };
                    foreach (string candidate in candidates)
                        if (Directory.Exists(Path.Combine(candidate, "steamapps"))) roots.Add(candidate);
                }
            }
            catch { }

            List<string> normalized = new List<string>();
            foreach (string root in roots)
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(root)) continue;
                    string full = Path.GetFullPath(root.Trim().Replace('/', '\\')).TrimEnd('\\');
                    if (Directory.Exists(Path.Combine(full, "steamapps"))) normalized.Add(full);
                }
                catch { }
            }
            return normalized.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private List<CacheItem> GetSteamShaderCaches(int ageDays)
        {
            List<CacheItem> result = new List<CacheItem>();
            List<string> libraries = new List<string>();

            foreach (string steamRoot in GetSteamRoots())
            {
                libraries.Add(steamRoot);
                string vdf = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
                if (!File.Exists(vdf)) continue;

                try
                {
                    string vdfText = File.ReadAllText(vdf);
                    // In modern Steam VDF, each library is a numbered object and
                    // its path is stored on a nested "path" line. Also accept legacy format.
                    foreach (Match match in Regex.Matches(vdfText,
                        @"""path""\s+""((?:\\.|[^""])*)""", RegexOptions.IgnoreCase))
                    {
                        try
                        {
                            string raw = match.Groups[1].Value.Replace("\\\\", "\\").Replace("\\\"", "\"").Trim();
                            if (string.IsNullOrWhiteSpace(raw)) continue;
                            string full = Path.GetFullPath(raw);
                            if (Directory.Exists(Path.Combine(full, "steamapps")))
                                libraries.Add(full.TrimEnd('\\'));
                        }
                        catch { }
                    }
                    foreach (Match match in Regex.Matches(vdfText,
                        @"(?m)^\s*""\d+""\s+""((?:\\.|[^""])*)"""))
                    {
                        try
                        {
                            string raw = match.Groups[1].Value.Replace("\\\\", "\\").Trim();
                            if (string.IsNullOrWhiteSpace(raw)) continue;
                            string full = Path.GetFullPath(raw);
                            if (Directory.Exists(Path.Combine(full, "steamapps")))
                                libraries.Add(full.TrimEnd('\\'));
                        }
                        catch { }
                    }
                }
                catch { }
            }

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string library in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string steamApps = Path.Combine(library, "steamapps");
                string shaderRoot = Path.Combine(steamApps, "shadercache");
                HashSet<string> appIdsWithManifest = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                // Enumerate ALL installed Steam games from appmanifest files, not only
                // games that already happen to have a shadercache directory.
                try
                {
                    foreach (string manifest in Directory.GetFiles(steamApps, "appmanifest_*.acf", SearchOption.TopDirectoryOnly))
                    {
                        string file = Path.GetFileName(manifest);
                        Match idMatch = Regex.Match(file ?? "", @"^appmanifest_(\d+)\.acf$", RegexOptions.IgnoreCase);
                        if (!idMatch.Success) continue;

                        string appId = idMatch.Groups[1].Value;
                        appIdsWithManifest.Add(appId);
                        string cachePath = Path.Combine(shaderRoot, appId);
                        if (!seen.Add(cachePath)) continue;

                        string gameName = "Steam: " + appId;
                        try
                        {
                            Match nameMatch = Regex.Match(File.ReadAllText(manifest),
                                @"""name""\s+""((?:\\.|[^""])*)""", RegexOptions.IgnoreCase);
                            if (nameMatch.Success)
                                gameName = "Steam: " + nameMatch.Groups[1].Value.Replace("\\\\", "\\").Replace("\\\"", "\"");
                        }
                        catch { }

                        CacheItem item = MakeItem(gameName, cachePath, "Steam shader cache", "Steam", 2);
                        item.Steam = true;
                        item.Exists = Directory.Exists(cachePath) && !IsReparsePoint(cachePath);
                        item.Size = item.Exists ? GetFilteredFolderSize(cachePath, ageDays) : 0;
                        result.Add(item);
                    }
                }
                catch { }

                // Also include cache folders whose game is no longer installed (orphan caches).
                if (Directory.Exists(shaderRoot) && !IsReparsePoint(shaderRoot))
                {
                    try
                    {
                        foreach (string appDir in Directory.GetDirectories(shaderRoot))
                        {
                            string appId = Path.GetFileName(appDir);
                            if (!Regex.IsMatch(appId ?? "", @"^\d{1,12}$") || IsReparsePoint(appDir)) continue;
                            if (appIdsWithManifest.Contains(appId)) continue;
                            if (!seen.Add(appDir)) continue;

                            CacheItem item = MakeItem("Steam: " + appId + " (orphan cache)",
                                appDir, "Steam shader cache", "Steam", 2);
                            item.Steam = true;
                            item.Exists = true;
                            item.Size = GetFilteredFolderSize(appDir, ageDays);
                            result.Add(item);
                        }
                    }
                    catch { }
                }
            }
            return result;
        }

        private static bool IsReparsePoint(string path)
        {
            try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
            catch { return true; }
        }

        private void UpdateFooterText()
        {
            long total = allScannedItems.Sum(i => i.Size);
            string modeName = currentMode == 1
                ? Loc.T("mode_light")
                : (currentMode == 2 ? Loc.T("mode_deep") : Loc.T("mode_expert"));
            footerLabel.Text = string.Format(
                Loc.T("footer_found"),
                allScannedItems.Count,
                FormatSize(total),
                modeName,
                currentVendor);
            if (statCountValue != null) statCountValue.Text = allScannedItems.Count.ToString("N0");
            if (statSizeValue != null) statSizeValue.Text = FormatSize(total);
            if (statModeValue != null) statModeValue.Text = currentMode == 1 ? "ЛЁГКАЯ" : (currentMode == 2 ? "ГЛУБОКАЯ" : "ЭКСПЕРТ");
        }

        private void RenderList()
        {
            listPanel.SuspendLayout();
            listPanel.Controls.Clear();
            visibleItems.Clear();

            bool expert = currentMode == 3;
            bool showEmpty = chkShowEmpty != null && chkShowEmpty.Checked;
            string query = (expert && txtSearch != null) ? txtSearch.Text.Trim().ToLowerInvariant() : "";

            int rowWidth = Math.Max(420, listPanel.ClientSize.Width - 28);
            int y = 10;

            foreach (CacheItem item in allScannedItems)
            {
                if (!showEmpty && (!item.Exists || item.Size == 0)) continue;
                if (query.Length > 0)
                {
                    bool hit = (item.Name ?? "").ToLowerInvariant().Contains(query)
                        || (item.Path ?? "").ToLowerInvariant().Contains(query)
                        || (item.Note ?? "").ToLowerInvariant().Contains(query);
                    if (!hit) continue;
                }

                visibleItems.Add(item);
                BuildRow(item, expert, y, rowWidth);
                y += 88;
            }

            listPanel.AutoScrollMinSize = new Size(0, y + 6);
            listPanel.ResumeLayout();
        }

        private void SetAllVisibleChecked(bool value)
        {
            foreach (CacheItem item in visibleItems)
                checkedMap[item.Path] = value;
            RenderList();
        }

        private void BuildRow(CacheItem item, bool expert, int y, int width)
        {
            GpuTheme theme = GpuTheme.FromVendor(item.Vendor);

            bool rowHovered = false;
            BufferedPanel row = new BufferedPanel
            {
                Location = new Point(10, y),
                Size = new Size(width, 78),
                BackColor = item.Exists ? UiDraw.BgRow : UiDraw.BgRowMuted
            };
            row.MouseEnter += (s, e) => { rowHovered = true; row.Invalidate(); };
            row.MouseLeave += (s, e) => { rowHovered = false; row.Invalidate(); };
            row.Paint += (s, pe) =>
            {
                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle cardRect = new Rectangle(0, 0, row.Width - 1, row.Height - 1);
                Color surface = rowHovered ? Color.FromArgb(37, 44, 55) : row.BackColor;
                using (GraphicsPath path = UiDraw.RoundedRect(cardRect, 10))
                using (SolidBrush fill = new SolidBrush(surface))
                using (Pen pen = new Pen(rowHovered ? Color.FromArgb(85, theme.Accent) : UiDraw.BorderSubtle, 1))
                {
                    pe.Graphics.FillPath(fill, path);
                    pe.Graphics.DrawPath(pen, path);
                }
                using (GraphicsPath stripe = UiDraw.RoundedRect(new Rectangle(0, 13, 4, row.Height - 26), 2))
                using (SolidBrush accentBrush = new SolidBrush(theme.Accent))
                    pe.Graphics.FillPath(accentBrush, stripe);
            };

            int textX = 16;
            if (expert)
            {
                bool isChecked = false;
                checkedMap.TryGetValue(item.Path, out isChecked);
                CheckBox chk = new CheckBox
                {
                    Location = new Point(14, 26),
                    Size = new Size(20, 20),
                    Checked = isChecked
                };
                chk.CheckedChanged += (s, e) =>
                {
                    checkedMap[item.Path] = chk.Checked;
                    RenderList();
                };
                row.Controls.Add(chk);
                textX = 42;
            }

            string noteText = item.Note;
            if (item.NeedsAdmin && !IsUserAdmin())
                noteText += " " + Loc.T("needs_admin");

            int textWidth = Math.Max(180, width - textX - 312);

            Label nameLbl = new Label
            {
                Location = new Point(textX, 14),
                Size = new Size(textWidth, 22),
                AutoEllipsis = true,
                ForeColor = item.Exists ? Color.White : UiDraw.TextMuted,
                Font = new Font("Segoe UI", 9.6F, FontStyle.Bold),
                Text = item.Name
            };

            Label noteLbl = new Label
            {
                Location = new Point(textX, 40),
                Size = new Size(textWidth, 18),
                AutoEllipsis = true,
                ForeColor = UiDraw.TextMuted,
                Font = new Font("Segoe UI", 8.2F),
                Text = noteText
            };

            pathTip.SetToolTip(nameLbl, item.Path);
            pathTip.SetToolTip(noteLbl, item.Path);

            Label sizeLbl = new Label
            {
                Location = new Point(width - 298, 20),
                Size = new Size(96, 32),
                TextAlign = ContentAlignment.MiddleRight,
                Font = new Font("Segoe UI", 9.4F, FontStyle.Bold),
                ForeColor = (item.Exists && item.Size > 0) ? theme.Accent : UiDraw.TextMuted,
                Text = FormatSize(item.Size)
            };

            RoundedButton delBtn = new RoundedButton
            {
                Text = Loc.T("delete"),
                Location = new Point(width - 190, 20),
                Size = new Size(90, 32),
                BackColor = Color.FromArgb(62, 28, 34),
                HoverBackColor = Color.FromArgb(86, 36, 44),
                AccentBorderColor = Color.FromArgb(145, 52, 66),
                ForeColor = Color.FromArgb(255, 190, 198),
                Enabled = item.Exists && item.Size > 0
            };
            delBtn.Click += (s, e) => DeleteOne(item);

            RoundedButton openBtn = new RoundedButton
            {
                Text = Loc.T("open"),
                Location = new Point(width - 92, 20),
                Size = new Size(80, 32),
                BackColor = UiDraw.BgInput,
                HoverBackColor = Color.FromArgb(46, 56, 70),
                AccentBorderColor = UiDraw.BorderSubtle,
                ForeColor = Color.White,
                Enabled = item.Exists
            };
            openBtn.Click += (s, e) =>
            {
                try { Process.Start(new ProcessStartInfo(item.Path) { UseShellExecute = true }); }
                catch { }
            };

            row.Controls.AddRange(new Control[] { nameLbl, noteLbl, sizeLbl, delBtn, openBtn });
            listPanel.Controls.Add(row);
        }

        private List<string> GetFilesSafe(string rootPath)
        {
            List<string> files = new List<string>();
            if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath) || IsReparsePoint(rootPath))
                return files;

            Stack<string> dirs = new Stack<string>();
            dirs.Push(rootPath);
            while (dirs.Count > 0)
            {
                string current = dirs.Pop();
                try
                {
                    foreach (string file in Directory.GetFiles(current))
                    {
                        try
                        {
                            if ((File.GetAttributes(file) & FileAttributes.ReparsePoint) == 0)
                                files.Add(file);
                        }
                        catch { }
                    }
                }
                catch { }
                try
                {
                    foreach (string dir in Directory.GetDirectories(current))
                    {
                        if (!IsReparsePoint(dir)) dirs.Push(dir);
                    }
                }
                catch { }
            }
            return files;
        }

        private List<string> GetFilesToDelete(string path, int ageDays)
        {
            List<string> result = new List<string>();
            DateTime cutoff = ageDays > 0 ? DateTime.Now.AddDays(-ageDays) : DateTime.MaxValue;
            foreach (string file in GetFilesSafe(path))
            {
                try
                {
                    if (ageDays <= 0 || File.GetLastWriteTime(file) < cutoff)
                        result.Add(file);
                }
                catch { }
            }
            return result;
        }

        private long GetFilteredFolderSize(string path, int ageDays)
        {
            long sum = 0;
            foreach (string file in GetFilesToDelete(path, ageDays))
            {
                try { sum += new FileInfo(file).Length; } catch { }
            }
            return sum;
        }

        private List<string> GetRunningLaunchers()
        {
            string[] names = { "steam", "EpicGamesLauncher", "Battle.net" };
            List<string> found = new List<string>();
            foreach (string n in names)
            {
                try
                {
                    if (Process.GetProcessesByName(n).Length > 0)
                        found.Add(n);
                }
                catch { }
            }
            return found;
        }

        private void DeleteOne(CacheItem item)
        {
            ExecuteDelete(new List<CacheItem> { item });
        }

        private void DeleteSelected()
        {
            List<CacheItem> targets = currentMode == 3
                ? visibleItems.Where(i =>
                {
                    bool c = false;
                    checkedMap.TryGetValue(i.Path, out c);
                    return c && i.Exists && i.Size > 0;
                }).ToList()
                : allScannedItems.Where(i => i.Exists && i.Size > 0).ToList();

            if (targets.Count == 0)
            {
                MessageBox.Show(Loc.T("clean"), "Shader Cache Cleaner", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            List<string> running = GetRunningLaunchers();
            string msg = Loc.T("clean") + ": " + targets.Count + "\n" + Loc.T("warn_recompile");
            if (running.Count > 0)
                msg += "\n\nRunning: " + string.Join(", ", running);

            if (MessageBox.Show(msg, "Shader Cache Cleaner", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                ExecuteDelete(targets);
        }

        private void ExecuteDelete(List<CacheItem> targets)
        {
            int ageDays = GetAgeFilterDays();
            Stopwatch sw = Stopwatch.StartNew();
            StringBuilder log = new StringBuilder();
            log.AppendLine("Shader Cache Cleaner " + AppVersion + " — " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            log.AppendLine("GPU: " + gpuDisplayText);
            log.AppendLine(new string('-', 60));

            int deleted = 0;
            int failed = 0;
            long freed = 0;

            bool steamRunning = false;
            try { steamRunning = Process.GetProcessesByName("steam").Length > 0; } catch { }

            foreach (CacheItem item in targets)
            {
                if (!item.Exists) continue;
                if (item.Steam && steamRunning)
                {
                    failed++;
                    log.AppendLine(item.Name + " (" + item.Path + "): skipped — Steam is running");
                    continue;
                }
                int d = 0, f = 0;
                long b = 0;
                foreach (string file in GetFilesToDelete(item.Path, ageDays))
                {
                    long len = 0;
                    try { len = new FileInfo(file).Length; } catch { }
                    try
                    {
                        File.Delete(file);
                        d++;
                        b += len;
                    }
                    catch
                    {
                        f++;
                    }
                }
                deleted += d;
                failed += f;
                freed += b;
                log.AppendLine(item.Name + " (" + item.Path + "): deleted=" + d + ", freed=" + FormatSize(b) + ", skipped=" + f);
            }

            sw.Stop();
            log.AppendLine(new string('-', 60));
            log.AppendLine("Total: deleted=" + deleted + ", freed=" + FormatSize(freed) + ", skipped=" + failed + ", time=" + sw.Elapsed.TotalSeconds.ToString("0.0") + "s");

            lastLogText = log.ToString();
            SaveHistory(DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " | " + FormatSize(freed) + " | files: " + deleted + " | skipped: " + failed);
            ShowResultView(freed, deleted, failed, sw.Elapsed);
        }

        private void SaveHistory(string line)
        {
            try
            {
                string dir = Path.GetDirectoryName(HistoryFile);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.AppendAllText(HistoryFile, line + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }

        private void ShowHistory()
        {
            try
            {
                string text = File.Exists(HistoryFile) ? File.ReadAllText(HistoryFile, Encoding.UTF8) : "—";
                MessageBox.Show(string.IsNullOrWhiteSpace(text) ? "—" : text, Loc.T("history"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch { }
        }

        private void ShowResultView(long freed, int deleted, int failed, TimeSpan elapsed)
        {
            GpuTheme theme = GpuTheme.FromVendor(currentVendor);
            resultView.Controls.Clear();

            int rw = resultView.Width;
            Label title = new Label
            {
                Location = new Point(20, 82),
                Size = new Size(rw - 40, 42),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 18F, FontStyle.Bold),
                ForeColor = theme.Accent,
                Text = Loc.T("result_title")
            };
            Label resultSubtitle = new Label
            {
                Location = new Point(30, 124),
                Size = new Size(rw - 60, 24),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = UiDraw.TextMuted,
                Text = "Операция завершена  •  " + gpuDisplayText + "  •  версия " + AppVersion
            };

            int gap = 22;
            int cardW = Math.Min(270, Math.Max(210, (rw - 120 - gap * 2) / 3));
            int startX = Math.Max(20, (rw - (cardW * 3 + gap * 2)) / 2);

            resultView.Controls.Add(title);
            resultView.Controls.Add(resultSubtitle);
            resultView.Controls.Add(BuildStatCard(Loc.T("stat_freed"), FormatSize(freed), startX, 166, cardW, theme.Accent));
            resultView.Controls.Add(BuildStatCard(Loc.T("stat_files"), deleted.ToString("N0"), startX + cardW + gap, 166, cardW, theme.Accent));
            resultView.Controls.Add(BuildStatCard(Loc.T("stat_time"), elapsed.TotalSeconds.ToString("0.0") + " " + Loc.T("sec"), startX + (cardW + gap) * 2, 166, cardW, theme.Accent));
            Label failedLabel = new Label
            {
                Location = new Point(30, 310),
                Size = new Size(rw - 60, 24),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 9F),
                ForeColor = failed > 0 ? Color.FromArgb(255, 190, 100) : Color.FromArgb(104, 210, 155),
                Text = failed > 0 ? "Не удалось удалить файлов: " + failed.ToString("N0") : "Ошибок при удалении нет"
            };
            resultView.Controls.Add(failedLabel);

            RoundedButton backBtn = new RoundedButton
            {
                Text = Loc.T("btn_back"),
                Location = new Point(rw / 2 - 256, 380),
                Size = new Size(268, 40),
                BackColor = theme.SoftBg,
                AccentBorderColor = theme.Accent,
                Font = new Font("Segoe UI", 9.2F, FontStyle.Bold)
            };
            backBtn.Click += (s, e) =>
            {
                resultView.Visible = false;
                Scan();
            };

            RoundedButton logBtn = new RoundedButton
            {
                Text = Loc.T("btn_log"),
                Location = new Point(rw / 2 + 28, 380),
                Size = new Size(228, 40),
                Font = new Font("Segoe UI", 9.2F)
            };
            logBtn.Click += (s, e) =>
            {
                try
                {
                    string p = Path.Combine(Path.GetTempPath(), "ShaderCacheCleaner_last_log.txt");
                    File.WriteAllText(p, lastLogText ?? "", Encoding.UTF8);
                    Process.Start(new ProcessStartInfo(p) { UseShellExecute = true });
                }
                catch { }
            };

            resultView.Controls.Add(backBtn);
            resultView.Controls.Add(logBtn);
            resultView.Visible = true;
            resultView.BringToFront();
        }

        private BufferedPanel BuildStatCard(string caption, string value, int x, int y, int width, Color accent)
        {
            BufferedPanel card = new BufferedPanel
            {
                Location = new Point(x, y),
                Size = new Size(width, 126),
                BackColor = UiDraw.BgElevated
            };
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                Rectangle r = new Rectangle(0, 0, card.Width - 1, card.Height - 1);
                using (GraphicsPath path = UiDraw.RoundedRect(r, 12))
                using (Pen pen = new Pen(Color.FromArgb(170, accent), 1.2F))
                using (SolidBrush fill = new SolidBrush(UiDraw.BgElevated))
                {
                    e.Graphics.FillPath(fill, path);
                    e.Graphics.DrawPath(pen, path);
                }
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(24, accent)))
                    e.Graphics.FillRectangle(glow, 1, 1, card.Width - 2, 3);
            };

            Label val = new Label
            {
                Location = new Point(10, 25),
                Size = new Size(width - 20, 46),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 18F, FontStyle.Bold),
                ForeColor = Color.White,
                Text = value
            };

            Label cap = new Label
            {
                Location = new Point(10, 78),
                Size = new Size(width - 20, 25),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 9F),
                ForeColor = UiDraw.TextMuted,
                Text = caption
            };

            card.Controls.Add(val);
            card.Controls.Add(cap);
            return card;
        }

        private string FormatSize(long bytes)
        {
            if (bytes >= 1073741824) return (bytes / 1073741824.0).ToString("0.00") + " GB";
            if (bytes >= 1048576) return (bytes / 1048576.0).ToString("0.0") + " MB";
            if (bytes >= 1024) return (bytes / 1024.0).ToString("0") + " KB";
            return bytes + " B";
        }
    }
}


// Localization class embedded in this single source file.
namespace ShaderCacheCleaner
{
    public static class Loc
    {
        public static string CurrentLang = "ru";
        private static readonly string LangFile = Path.Combine(AppPaths.DataDirectory, "lang.txt");

        private static readonly Dictionary<string, Dictionary<string, string>> Dict =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
            {
                ["ru"] = new Dictionary<string, string>
                {
                    ["dashboard_title"] = "ПАНЕЛЬ УПРАВЛЕНИЯ",
                    ["mode_light"] = "Лёгкая очистка",
                    ["mode_deep"] = "Глубокая очистка",
                    ["mode_expert"] = "Режим эксперта",
                    ["scan"] = "Сканировать",
                    ["clean"] = "Очистить кэш",
                    ["history"] = "История",
                    ["age_label"] = "Удалять файлы:",
                    ["age_all"] = "ВСЕ файлы",
                    ["age_7"] = "старше 7 дней",
                    ["age_14"] = "старше 14 дней",
                    ["age_30"] = "старше 30 дней",
                    ["age_90"] = "старше 90 дней",
                    ["show_empty"] = "Показать пустые / ненайденные",
                    ["select_all"] = "Выбрать все",
                    ["clear_sel"] = "Снять все",
                    ["clean_sel"] = "Очистить выбранное",
                    ["delete"] = "Удалить",
                    ["open"] = "Открыть",
                    ["elevate"] = "Перезапустить от админа",
                    ["admin_yes"] = "Права: Администратор — доступны все системные кэши",
                    ["admin_no"] = "Права: Пользователь — кэши ProgramData могут не удаляться",
                    ["needs_admin"] = "(нужен запуск от админа)",
                    ["scanning"] = "Сканирование...",
                    ["footer_found"] = "Найдено: {0} кэшей на {1}  •  {2}  •  {3}",
                    ["warn_recompile"] = "После очистки первый запуск игр будет дольше — шейдеры пересоберутся.",
                    ["result_title"] = "ОЧИСТКА УСПЕШНО ЗАВЕРШЕНА!",
                    ["stat_freed"] = "Освобождено места",
                    ["stat_files"] = "Удалено файлов",
                    ["stat_time"] = "Время очистки",
                    ["btn_back"] = "На главную / Сканировать снова",
                    ["btn_log"] = "Открыть лог очистки",
                    ["sec"] = "сек"
                },
                ["en"] = new Dictionary<string, string>
                {
                    ["dashboard_title"] = "CONTROL PANEL",
                    ["mode_light"] = "Light clean",
                    ["mode_deep"] = "Deep clean",
                    ["mode_expert"] = "Expert mode",
                    ["scan"] = "Scan",
                    ["clean"] = "Clean cache",
                    ["history"] = "History",
                    ["age_label"] = "Delete files:",
                    ["age_all"] = "ALL files",
                    ["age_7"] = "older than 7 days",
                    ["age_14"] = "older than 14 days",
                    ["age_30"] = "older than 30 days",
                    ["age_90"] = "older than 90 days",
                    ["show_empty"] = "Show empty / missing",
                    ["select_all"] = "Select all",
                    ["clear_sel"] = "Clear all",
                    ["clean_sel"] = "Clean selected",
                    ["delete"] = "Delete",
                    ["open"] = "Open",
                    ["elevate"] = "Restart as admin",
                    ["admin_yes"] = "Rights: Administrator — all system caches available",
                    ["admin_no"] = "Rights: User — ProgramData caches may fail to delete",
                    ["needs_admin"] = "(requires admin)",
                    ["scanning"] = "Scanning...",
                    ["footer_found"] = "Found: {0} caches ({1})  •  {2}  •  {3}",
                    ["warn_recompile"] = "First game launch after cleaning will take longer while shaders recompile.",
                    ["result_title"] = "CLEANUP COMPLETED!",
                    ["stat_freed"] = "Space freed",
                    ["stat_files"] = "Files deleted",
                    ["stat_time"] = "Elapsed time",
                    ["btn_back"] = "Home / Scan again",
                    ["btn_log"] = "Open cleanup log",
                    ["sec"] = "s"
                },
                ["uk"] = new Dictionary<string, string>
                {
                    ["dashboard_title"] = "ПАНЕЛЬ КЕРУВАННЯ",
                    ["mode_light"] = "Легке очищення",
                    ["mode_deep"] = "Глибоке очищення",
                    ["mode_expert"] = "Режим експерта",
                    ["scan"] = "Сканувати",
                    ["clean"] = "Очистити кеш",
                    ["history"] = "Історія",
                    ["age_label"] = "Видаляти файли:",
                    ["age_all"] = "УСІ файли",
                    ["age_7"] = "старіші за 7 днів",
                    ["age_14"] = "старіші за 14 днів",
                    ["age_30"] = "старіші за 30 днів",
                    ["age_90"] = "старіші за 90 днів",
                    ["show_empty"] = "Показати порожні / незнайдені",
                    ["select_all"] = "Вибрати всі",
                    ["clear_sel"] = "Зняти всі",
                    ["clean_sel"] = "Очистити вибране",
                    ["delete"] = "Видалити",
                    ["open"] = "Відкрити",
                    ["elevate"] = "Перезапустити від адміна",
                    ["admin_yes"] = "Права: Адміністратор — доступні всі системні кеші",
                    ["admin_no"] = "Права: Користувач — кеші ProgramData можуть не видалятися",
                    ["needs_admin"] = "(потрібен запуск від адміна)",
                    ["scanning"] = "Сканування...",
                    ["footer_found"] = "Знайдено: {0} кешів на {1}  •  {2}  •  {3}",
                    ["warn_recompile"] = "Після очищення перший запуск ігор буде довшим — шейдери перезберуться.",
                    ["result_title"] = "ОЧИЩЕННЯ УСПІШНО ЗАВЕРШЕНО!",
                    ["stat_freed"] = "Звільнено місця",
                    ["stat_files"] = "Видалено файлів",
                    ["stat_time"] = "Час очищення",
                    ["btn_back"] = "На головну / Сканувати знову",
                    ["btn_log"] = "Відкрити лог очищення",
                    ["sec"] = "с"
                },
                ["zh"] = new Dictionary<string, string>
                {
                    ["mode_light"] = "轻度清理",
                    ["mode_deep"] = "深度清理",
                    ["mode_expert"] = "专家模式",
                    ["scan"] = "扫描",
                    ["clean"] = "清理缓存",
                    ["history"] = "历史记录",
                    ["dashboard_title"] = "控制面板",
                    ["age_label"] = "删除文件:",
                    ["age_all"] = "全部文件",
                    ["age_7"] = "7 天前",
                    ["age_14"] = "14 天前",
                    ["age_30"] = "30 天前",
                    ["age_90"] = "90 天前",
                    ["show_empty"] = "显示空目录 / 未找到",
                    ["select_all"] = "全选",
                    ["clear_sel"] = "取消全选",
                    ["clean_sel"] = "清理所选",
                    ["delete"] = "删除",
                    ["open"] = "打开",
                    ["elevate"] = "以管理员重启",
                    ["admin_yes"] = "权限: 管理员 — 可访问全部系统缓存",
                    ["admin_no"] = "权限: 普通用户 — ProgramData 缓存可能无法删除",
                    ["needs_admin"] = "(需要管理员权限)",
                    ["scanning"] = "正在扫描...",
                    ["footer_found"] = "已找到: {0} 项缓存 ({1})  •  {2}  •  {3}",
                    ["warn_recompile"] = "清理后首次启动游戏会更慢，着色器需要重新编译。",
                    ["result_title"] = "清理完成！",
                    ["stat_freed"] = "已释放空间",
                    ["stat_files"] = "已删除文件",
                    ["stat_time"] = "耗时",
                    ["btn_back"] = "返回主页 / 重新扫描",
                    ["btn_log"] = "打开清理日志",
                    ["sec"] = "秒"
                }
            };

        public static void LoadSavedOrSystem()
        {
            try
            {
                if (File.Exists(LangFile))
                {
                    string saved = File.ReadAllText(LangFile).Trim();
                    if (Dict.ContainsKey(saved)) { CurrentLang = saved; return; }
                }
            }
            catch { }
            string iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
            CurrentLang = Dict.ContainsKey(iso) ? iso : "en";
        }

        public static void SetLang(string code)
        {
            if (!Dict.ContainsKey(code)) return;
            CurrentLang = code;
            try
            {
                Directory.CreateDirectory(AppPaths.DataDirectory);
                File.WriteAllText(LangFile, code);
            }
            catch { }
        }

        public static string T(string key)
        {
            if (Dict.TryGetValue(CurrentLang, out var map) && map.TryGetValue(key, out string value)) return value;
            if (Dict["en"].TryGetValue(key, out string fallback)) return fallback;
            return key;
        }
    }
}
