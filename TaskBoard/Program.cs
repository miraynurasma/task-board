using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml.Serialization;
using DevExpress.LookAndFeel;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace NovaTechBoard
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            WindowsFormsSettings.EnableFormSkins();
            try { UserLookAndFeel.Default.SetSkinStyle("Office 2019 Black"); }
            catch { }

            while (true)
            {
                string user;
                using (var login = new LoginForm())
                {
                    if (login.ShowDialog() != DialogResult.OK) return;
                    user = login.UserName;
                }

                var main = new MainForm(user);
                Application.Run(main);
                if (!main.LoggedOut) return;
            }
        }
    }

    // ===================== MODELLER =====================

    public enum Priority { Low, Medium, High, Critical }
    public enum CardCmd { Open, Duplicate, Delete, MoveTo }
    public enum ColCmd { Rename, MoveLeft, MoveRight, SortPriority, SortDue, ClearCards, Delete, AddDetailed }

    public class ChecklistItem
    {
        public string Text { get; set; } = "";
        public bool Done { get; set; }
    }

    public class CommentItem
    {
        public string Author { get; set; } = "";
        public DateTime Time { get; set; } = DateTime.Now;
        public string Text { get; set; } = "";
    }

    public class TaskCard
    {
        public string Title { get; set; } = "";
        public string Description { get; set; } = "";
        public string Assignee { get; set; } = "";
        public Priority Priority { get; set; } = Priority.Medium;
        public DateTime? DueDate { get; set; }
        public DateTime Created { get; set; } = DateTime.Now;
        public List<int> Labels { get; set; } = new List<int>();
        public List<ChecklistItem> Checklist { get; set; } = new List<ChecklistItem>();
        public List<CommentItem> Comments { get; set; } = new List<CommentItem>();

        public bool Matches(string q, string who, int label)
        {
            if (!string.IsNullOrEmpty(who) && !string.Equals(Assignee, who, StringComparison.CurrentCultureIgnoreCase))
                return false;
            if (label >= 0 && !Labels.Contains(label)) return false;
            if (string.IsNullOrEmpty(q)) return true;
            return Has(Title, q) || Has(Description, q) || Has(Assignee, q);
        }

        private static bool Has(string s, string q)
        {
            return !string.IsNullOrEmpty(s) &&
                   s.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        public void CopyFrom(TaskCard o)
        {
            Title = o.Title;
            Description = o.Description;
            Assignee = o.Assignee;
            Priority = o.Priority;
            DueDate = o.DueDate;
            Created = o.Created;
            Labels = new List<int>(o.Labels);
            Checklist = o.Checklist.Select(i => new ChecklistItem { Text = i.Text, Done = i.Done }).ToList();
            Comments = o.Comments.Select(k => new CommentItem { Author = k.Author, Time = k.Time, Text = k.Text }).ToList();
        }

        public TaskCard Clone()
        {
            var c = new TaskCard();
            c.CopyFrom(this);
            return c;
        }
    }

    public class ColumnData
    {
        public string Title { get; set; } = "";
        public List<TaskCard> Cards { get; set; } = new List<TaskCard>();
    }

    public class ActivityEntry
    {
        public DateTime Time { get; set; } = DateTime.Now;
        public string User { get; set; } = "";
        public string Text { get; set; } = "";
    }

    public class BoardModel
    {
        public string Name { get; set; } = "";
        public int ThemeIndex { get; set; }
        public List<ColumnData> Columns { get; set; } = new List<ColumnData>();
        public List<ActivityEntry> Activity { get; set; } = new List<ActivityEntry>();
    }

    public class WorkspaceData
    {
        public int Active { get; set; }
        public List<BoardModel> Boards { get; set; } = new List<BoardModel>();
    }

    public static class Team
    {
        public static readonly string[] Members =
        {
            "Ayşe Kaya", "Mehmet Demir", "Zeynep Arslan",
            "Can Yıldız", "Elif Şahin", "Burak Çelik"
        };
    }

    public static class LabelSet
    {
        public static readonly string[] Names = { "Bug", "Özellik", "Tasarım", "Acil", "Doküman", "İyileştirme" };
        public static readonly Color[] Colors =
        {
            Color.FromArgb(239, 68, 68),  Color.FromArgb(59, 130, 246), Color.FromArgb(168, 85, 247),
            Color.FromArgb(249, 115, 22), Color.FromArgb(20, 184, 166), Color.FromArgb(34, 197, 94)
        };
    }

    public static class BoardThemes
    {
        public static readonly string[] Names = { "Gece", "İndigo", "Okyanus", "Şarap", "Orman", "Grafit" };
        public static readonly Color[] Back =
        {
            Color.FromArgb(15, 23, 42), Color.FromArgb(30, 27, 75), Color.FromArgb(12, 53, 71),
            Color.FromArgb(65, 26, 52), Color.FromArgb(20, 54, 40), Color.FromArgb(36, 37, 45)
        };
        public static readonly Color[] Accent =
        {
            Color.FromArgb(99, 102, 241), Color.FromArgb(129, 140, 248), Color.FromArgb(56, 189, 248),
            Color.FromArgb(236, 72, 153), Color.FromArgb(34, 197, 94), Color.FromArgb(148, 163, 184)
        };
    }

    public static class BoardStats
    {
        public static void Compute(BoardModel b, out int total, out int done, out int late, out int today)
        {
            total = done = late = today = 0;
            if (b == null) return;
            for (int i = 0; i < b.Columns.Count; i++)
            {
                bool isDone = b.Columns.Count > 1 && i == b.Columns.Count - 1;
                foreach (var c in b.Columns[i].Cards)
                {
                    total++;
                    if (isDone) { done++; continue; }
                    if (!c.DueDate.HasValue) continue;
                    var d = c.DueDate.Value.Date;
                    if (d < DateTime.Today) late++;
                    else if (d == DateTime.Today) today++;
                }
            }
        }
    }

    public static class Util
    {
        public static string Ago(DateTime t)
        {
            var s = DateTime.Now - t;
            if (s.TotalMinutes < 1) return "şimdi";
            if (s.TotalMinutes < 60) return (int)s.TotalMinutes + " dk önce";
            if (s.TotalHours < 24) return (int)s.TotalHours + " sa önce";
            if (s.TotalDays < 2) return "dün";
            return t.ToString("dd MMM HH:mm");
        }
    }

    // %AppData%\NovaTechBoard\workspace.xml
    public static class Storage
    {
        private static string FilePath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NovaTechBoard");
                return Path.Combine(dir, "workspace.xml");
            }
        }

        public static WorkspaceData Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                using (var fs = File.OpenRead(FilePath))
                    return (WorkspaceData)new XmlSerializer(typeof(WorkspaceData)).Deserialize(fs);
            }
            catch { return null; }
        }

        public static void Save(WorkspaceData data)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                using (var fs = File.Create(FilePath))
                    new XmlSerializer(typeof(WorkspaceData)).Serialize(fs, data);
            }
            catch { }
        }
    }

    public static class SampleData
    {
        private static ColumnData Col(BoardModel b, string title)
        {
            var c = new ColumnData { Title = title };
            b.Columns.Add(c);
            return c;
        }

        private static TaskCard Card(string title, string who, Priority p, int? days, string desc,
                                     int[] labels, string[] check, int checkDone, int comments)
        {
            var t = new TaskCard
            {
                Title = title,
                Assignee = who,
                Priority = p,
                Description = desc,
                DueDate = days.HasValue ? DateTime.Today.AddDays(days.Value) : (DateTime?)null,
                Created = DateTime.Now.AddDays(-3)
            };
            if (labels != null) t.Labels.AddRange(labels);
            if (check != null)
                for (int i = 0; i < check.Length; i++)
                    t.Checklist.Add(new ChecklistItem { Text = check[i], Done = i < checkDone });
            for (int i = 0; i < comments; i++)
                t.Comments.Add(new CommentItem { Author = who, Time = DateTime.Now.AddHours(-5 - i), Text = "İlerleme notlarını yakında paylaşacağım." });
            return t;
        }

        public static WorkspaceData Create()
        {
            var ws = new WorkspaceData();

            var b1 = new BoardModel { Name = "Web Platformu v2.0", ThemeIndex = 0 };
            var backlog = Col(b1, "Backlog");
            var todo = Col(b1, "Yapılacak");
            var doing = Col(b1, "Devam Ediyor");
            var review = Col(b1, "Code Review");
            var test = Col(b1, "Test");
            var done = Col(b1, "Tamamlandı");

            backlog.Cards.Add(Card("Bildirim servisi mimarisi tasarımı", "Ayşe Kaya", Priority.Low, 14, "Push ve e-posta bildirimleri için ortak altyapı.", new[] { 1, 4 }, null, 0, 0));
            backlog.Cards.Add(Card("API rate limit araştırması", "Mehmet Demir", Priority.Medium, 10, "", new[] { 5 }, null, 0, 0));
            backlog.Cards.Add(Card("Dark mode tasarım sistemi", "Elif Şahin", Priority.Low, null, "", new[] { 2 }, null, 0, 0));

            todo.Cards.Add(Card("JWT refresh token akışı", "Can Yıldız", Priority.High, 3, "Token yenileme ve oturum sonlandırma senaryoları.", new[] { 1, 3 }, new[] { "Endpoint tasarımı", "Servis katmanı", "Birim testleri" }, 0, 0));
            todo.Cards.Add(Card("Ödeme sayfası arayüzü", "Zeynep Arslan", Priority.Medium, 6, "", new[] { 2 }, null, 0, 0));

            doing.Cards.Add(Card("Dashboard raporlama modülü", "Burak Çelik", Priority.High, 2, "Haftalık ve aylık raporlar.", new[] { 1 }, new[] { "Veri sorguları", "Grafikler", "PDF dışa aktarma", "Yetki kontrolü" }, 2, 2));
            doing.Cards.Add(Card("PostgreSQL index optimizasyonu", "Mehmet Demir", Priority.Medium, 5, "", new[] { 5 }, new[] { "Yavaş sorguları bul", "Index ekle" }, 1, 0));

            review.Cards.Add(Card("Kullanıcı yetkilendirme PR #482", "Ayşe Kaya", Priority.Medium, 1, "", new[] { 1 }, null, 0, 1));
            test.Cards.Add(Card("Sipariş servisi entegrasyon testleri", "Zeynep Arslan", Priority.High, -1, "", new[] { 0, 3 }, new[] { "Test senaryoları", "Otomasyon" }, 1, 0));

            done.Cards.Add(Card("CI/CD pipeline kurulumu", "Can Yıldız", Priority.Medium, -5, "", new[] { 5 }, new[] { "Build", "Test", "Deploy" }, 3, 0));
            done.Cards.Add(Card("Giriş ekranı hata düzeltmesi", "Elif Şahin", Priority.Critical, -3, "", new[] { 0 }, null, 0, 0));

            b1.Activity.Add(new ActivityEntry { Time = DateTime.Now.AddMinutes(-12), User = "Ayşe Kaya", Text = "\"Kullanıcı yetkilendirme PR #482\" kartını Code Review listesine taşıdı" });
            b1.Activity.Add(new ActivityEntry { Time = DateTime.Now.AddHours(-3), User = "Burak Çelik", Text = "\"Dashboard raporlama modülü\" kartına yorum yaptı" });
            b1.Activity.Add(new ActivityEntry { Time = DateTime.Now.AddHours(-26), User = "Can Yıldız", Text = "\"CI/CD pipeline kurulumu\" kartını tamamladı" });
            ws.Boards.Add(b1);

            var b2 = new BoardModel { Name = "Mobil Uygulama", ThemeIndex = 1 };
            var m1 = Col(b2, "Fikirler");
            var m2 = Col(b2, "Geliştirme");
            var m3 = Col(b2, "Yayında");
            m1.Cards.Add(Card("Çevrimdışı mod desteği", "Mehmet Demir", Priority.Medium, 20, "", new[] { 1 }, null, 0, 0));
            m1.Cards.Add(Card("Biyometrik giriş", "Can Yıldız", Priority.High, 12, "", new[] { 1, 3 }, null, 0, 0));
            m2.Cards.Add(Card("Onboarding ekranları", "Elif Şahin", Priority.Medium, 4, "", new[] { 2 }, new[] { "Tasarım", "Kodlama", "Test" }, 1, 1));
            m3.Cards.Add(Card("Push bildirimleri", "Ayşe Kaya", Priority.Low, -7, "", new[] { 1 }, null, 0, 0));
            ws.Boards.Add(b2);

            return ws;
        }
    }

    // ===================== TEMA =====================

    public static class Theme
    {
        public static readonly Color TopBarBg = Color.FromArgb(10, 15, 30);
        public static readonly Color PanelBg = Color.FromArgb(17, 24, 39);
        public static readonly Color BoardBg = Color.FromArgb(15, 23, 42);
        public static readonly Color ColumnBg = Color.FromArgb(30, 41, 59);
        public static readonly Color ColumnBgHot = Color.FromArgb(40, 55, 80);
        public static readonly Color CardBg = Color.FromArgb(51, 65, 85);
        public static readonly Color CardBgHover = Color.FromArgb(64, 80, 104);
        public static readonly Color TextMain = Color.FromArgb(241, 245, 249);
        public static readonly Color TextMuted = Color.FromArgb(148, 163, 184);
        public static readonly Color Accent = Color.FromArgb(99, 102, 241);
        public static readonly Color Danger = Color.FromArgb(248, 113, 113);
        public static readonly Color Success = Color.FromArgb(34, 197, 94);
        public static readonly Color Warning = Color.FromArgb(245, 158, 11);

        public static readonly Color[] ColumnAccents =
        {
            Color.FromArgb(100, 116, 139), Color.FromArgb(56, 189, 248),
            Color.FromArgb(99, 102, 241),  Color.FromArgb(168, 85, 247),
            Color.FromArgb(245, 158, 11),  Color.FromArgb(34, 197, 94),
            Color.FromArgb(236, 72, 153),  Color.FromArgb(20, 184, 166)
        };

        private static readonly Color[] AvatarPalette =
        {
            Color.FromArgb(99, 102, 241), Color.FromArgb(236, 72, 153),
            Color.FromArgb(20, 184, 166), Color.FromArgb(245, 158, 11),
            Color.FromArgb(168, 85, 247), Color.FromArgb(14, 165, 233)
        };

        public static readonly Font CardTitle = new Font("Segoe UI Semibold", 10f);
        public static readonly Font Chip = new Font("Segoe UI", 8f, FontStyle.Bold);
        public static readonly Font Small = new Font("Segoe UI", 8.5f);
        public static readonly Font Body = new Font("Segoe UI", 10f);
        public static readonly Font Input = new Font("Segoe UI", 11f);
        public static readonly Font AvatarFont = new Font("Segoe UI", 7.5f, FontStyle.Bold);
        public static readonly Font ColumnTitle = new Font("Segoe UI Semibold", 11f);
        public static readonly Font AppTitle = new Font("Segoe UI Semibold", 14f);
        public static readonly Font BoardTitle = new Font("Segoe UI Semibold", 16f);
        public static readonly Font Big = new Font("Segoe UI Semibold", 15f);
        public static readonly Font Button = new Font("Segoe UI Semibold", 11f);

        public static Color PriorityColor(Priority p)
        {
            switch (p)
            {
                case Priority.Low: return Color.FromArgb(34, 197, 94);
                case Priority.Medium: return Color.FromArgb(245, 158, 11);
                case Priority.High: return Color.FromArgb(249, 115, 22);
                default: return Color.FromArgb(239, 68, 68);
            }
        }

        public static string PriorityText(Priority p)
        {
            switch (p)
            {
                case Priority.Low: return "DÜŞÜK";
                case Priority.Medium: return "ORTA";
                case Priority.High: return "YÜKSEK";
                default: return "KRİTİK";
            }
        }

        public static Color AvatarColor(string name)
        {
            int sum = 0;
            foreach (char c in name ?? "") sum += c;
            return AvatarPalette[sum % AvatarPalette.Length];
        }

        public static string Initials(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";
            var parts = name.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string s = parts[0].Substring(0, 1);
            if (parts.Length > 1) s += parts[parts.Length - 1].Substring(0, 1);
            return s.ToUpperInvariant();
        }

        public static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // ===================== ÇİZİM KONTROLLERİ =====================

    public class BadgeControl : Control
    {
        private readonly Color _back, _surround;
        private readonly bool _circle;
        private readonly Font _font;

        public BadgeControl(string text, Color back, Color surround, bool circle, Font font, int size)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
            Text = text;
            _back = back; _surround = surround; _circle = circle; _font = font;
            Size = new Size(size, size);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(_surround);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var b = new SolidBrush(_back))
            {
                if (_circle) g.FillEllipse(b, r);
                else using (var p = Theme.RoundRect(r, 9)) g.FillPath(b, p);
            }
            TextRenderer.DrawText(g, Text, _font, r, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    // Etiket seçici (detay penceresinde)
    public class LabelChip : Control
    {
        private bool _checked;
        private readonly Color _color;
        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set { _checked = value; Invalidate(); }
        }

        public LabelChip(string text, Color color)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
            Text = text;
            _color = color;
            Size = new Size(78, 26);
            Cursor = Cursors.Hand;
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            _checked = !_checked;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.BoardBg);
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = Theme.RoundRect(r, 8))
            {
                using (var b = new SolidBrush(_checked ? _color : Color.FromArgb(40, _color)))
                    g.FillPath(b, p);
                if (!_checked)
                    using (var pen = new Pen(Color.FromArgb(120, _color)))
                        g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, Text, Theme.Chip, r, _checked ? Color.White : _color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    public class ProgressStrip : Control
    {
        private double _value;
        public double Value { get { return _value; } set { _value = value; Invalidate(); } }

        public ProgressStrip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer, true);
            Height = 8;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.BoardBg);
            var track = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var p = Theme.RoundRect(track, 3))
            using (var b = new SolidBrush(Theme.CardBg))
                g.FillPath(b, p);
            int w = (int)(track.Width * Math.Max(0, Math.Min(1, _value)));
            if (w > 6)
            {
                var fill = new Rectangle(0, 0, w, Height - 1);
                using (var p = Theme.RoundRect(fill, 3))
                using (var b = new SolidBrush(_value >= 1 ? Theme.Success : Theme.Accent))
                    g.FillPath(b, p);
            }
        }
    }

    // Sol kenar çubuğu: pano listesi
    public class SidebarControl : Control
    {
        private List<BoardModel> _boards = new List<BoardModel>();
        private int _selected, _hover = -1;
        private const int ListTop = 118, ItemH = 46;

        public event Action<int> BoardSelected;
        public event Action AddBoardClicked;
        public event Action<int, Point> BoardMenuRequested;

        public SidebarControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void Reload(List<BoardModel> boards, int selected)
        {
            _boards = boards;
            _selected = selected;
            Invalidate();
        }

        private Rectangle ItemRect(int i)
        {
            return new Rectangle(10, ListTop + i * (ItemH + 4), Width - 20, ItemH);
        }

        private Rectangle AddRect() { return new Rectangle(Width - 46, 80, 28, 26); }

        private int Hit(Point p)
        {
            for (int i = 0; i < _boards.Count; i++)
                if (ItemRect(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.TopBarBg);

            var logo = new Rectangle(18, 20, 40, 40);
            using (var p = Theme.RoundRect(logo, 10))
            using (var b = new SolidBrush(Theme.Accent))
                g.FillPath(b, p);
            TextRenderer.DrawText(g, "T", Theme.Big, logo, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "TaskBoard", Theme.AppTitle, new Point(68, 18), Theme.TextMain);
            TextRenderer.DrawText(g, "Proje Yönetimi", Theme.Small, new Point(70, 42), Theme.TextMuted);

            TextRenderer.DrawText(g, "PANOLARIM", Theme.Chip, new Point(20, 86), Theme.TextMuted);
            var add = AddRect();
            if (add.Contains(PointToClient(Cursor.Position)))
                using (var p = Theme.RoundRect(add, 6))
                using (var b = new SolidBrush(Color.FromArgb(40, 255, 255, 255)))
                    g.FillPath(b, p);
            TextRenderer.DrawText(g, "+", Theme.Big, add, Theme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            for (int i = 0; i < _boards.Count; i++)
            {
                var r = ItemRect(i);
                bool sel = i == _selected;
                if (sel || i == _hover)
                    using (var p = Theme.RoundRect(r, 8))
                    using (var b = new SolidBrush(sel ? Color.FromArgb(45, 99, 102, 241) : Color.FromArgb(18, 255, 255, 255)))
                        g.FillPath(b, p);
                if (sel)
                    using (var b = new SolidBrush(Theme.Accent))
                        g.FillRectangle(b, r.X, r.Y + 8, 3, r.Height - 16);

                var box = new Rectangle(r.X + 14, r.Y + 13, 20, 20);
                int ti = _boards[i].ThemeIndex % BoardThemes.Accent.Length;
                using (var p = Theme.RoundRect(box, 6))
                using (var b = new SolidBrush(BoardThemes.Accent[ti]))
                    g.FillPath(b, p);
                string letter = string.IsNullOrEmpty(_boards[i].Name) ? "?" : _boards[i].Name.Substring(0, 1).ToUpperInvariant();
                TextRenderer.DrawText(g, letter, Theme.Chip, box, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                int cnt = _boards[i].Columns.Sum(c => c.Cards.Count);
                TextRenderer.DrawText(g, _boards[i].Name, Theme.CardTitle,
                    new Rectangle(r.X + 44, r.Y + 6, r.Width - 52, 18), sel ? Theme.TextMain : Color.FromArgb(203, 213, 225),
                    TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                TextRenderer.DrawText(g, cnt + " kart", Theme.Small,
                    new Rectangle(r.X + 44, r.Y + 25, r.Width - 52, 16), Theme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.NoPadding);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = Hit(e.Location);
            Cursor = (h >= 0 || AddRect().Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
            if (h != _hover) { _hover = h; }
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = -1;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            int h = Hit(e.Location);
            if (e.Button == MouseButtons.Left)
            {
                if (AddRect().Contains(e.Location)) AddBoardClicked?.Invoke();
                else if (h >= 0) BoardSelected?.Invoke(h);
            }
            else if (e.Button == MouseButtons.Right && h >= 0)
            {
                BoardMenuRequested?.Invoke(h, e.Location);
            }
        }
    }

    // Sağ panel: istatistikler
    public class StatsControl : Control
    {
        public BoardModel Model { get; set; }

        public StatsControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        private static void Row(Graphics g, string label, int value, int max, int y, Color color, int labelW)
        {
            TextRenderer.DrawText(g, label, Theme.Small, new Rectangle(24, y, labelW, 18), Theme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            int bx = 24 + labelW + 6, bw = 250 - bx;
            var track = new Rectangle(bx, y + 5, bw, 8);
            using (var p = Theme.RoundRect(track, 3))
            using (var b = new SolidBrush(Theme.CardBg))
                g.FillPath(b, p);
            int w = max <= 0 ? 0 : (int)(bw * (value / (double)max));
            if (w > 6)
                using (var p = Theme.RoundRect(new Rectangle(bx, y + 5, w, 8), 3))
                using (var b = new SolidBrush(color))
                    g.FillPath(b, p);
            TextRenderer.DrawText(g, value.ToString(), Theme.Chip, new Rectangle(254, y, 30, 18), Theme.TextMain,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.PanelBg);
            TextRenderer.DrawText(g, "İSTATİSTİKLER", Theme.Chip, new Point(24, 16), Theme.TextMuted);
            if (Model == null) return;

            int total, done, late, today;
            BoardStats.Compute(Model, out total, out done, out late, out today);
            double pct = total == 0 ? 0 : done / (double)total;

            var ring = new Rectangle(28, 46, 88, 88);
            using (var pen = new Pen(Theme.CardBg, 10))
                g.DrawEllipse(pen, ring);
            if (pct > 0)
                using (var pen = new Pen(Theme.Success, 10))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawArc(pen, ring, -90f, (float)(pct >= 1 ? 359.9 : 360 * pct));
                }
            TextRenderer.DrawText(g, "%" + (int)Math.Round(pct * 100), Theme.Big, ring, Theme.TextMain,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            string[] names = { "Toplam kart", "Tamamlanan", "Geciken", "Bugün bitecek" };
            int[] vals = { total, done, late, today };
            Color[] cols = { Theme.TextMuted, Theme.Success, Theme.Danger, Theme.Warning };
            for (int i = 0; i < 4; i++)
            {
                int y = 50 + i * 24;
                using (var b = new SolidBrush(cols[i]))
                    g.FillEllipse(b, 140, y + 6, 8, 8);
                TextRenderer.DrawText(g, names[i], Theme.Small, new Point(154, y + 1), Theme.TextMuted);
                TextRenderer.DrawText(g, vals[i].ToString(), Theme.CardTitle,
                    new Rectangle(220, y - 1, 56, 20), Theme.TextMain,
                    TextFormatFlags.Right | TextFormatFlags.NoPadding);
            }

            TextRenderer.DrawText(g, "ÖNCELİK DAĞILIMI", Theme.Chip, new Point(24, 158), Theme.TextMuted);
            var all = Model.Columns.SelectMany(c => c.Cards).ToList();
            int max = 1;
            var pc = new int[4];
            foreach (var k in all) pc[(int)k.Priority]++;
            foreach (int v in pc) max = Math.Max(max, v);
            for (int i = 0; i < 4; i++)
                Row(g, Theme.PriorityText((Priority)i), pc[i], max, 182 + i * 26, Theme.PriorityColor((Priority)i), 56);

            TextRenderer.DrawText(g, "KİŞİ BAZINDA İŞ YÜKÜ", Theme.Chip, new Point(24, 298), Theme.TextMuted);
            var groups = all.GroupBy(k => string.IsNullOrWhiteSpace(k.Assignee) ? "Atanmamış" : k.Assignee)
                            .OrderByDescending(grp => grp.Count()).Take(4).ToList();
            int gmax = 1;
            foreach (var grp in groups) gmax = Math.Max(gmax, grp.Count());
            for (int i = 0; i < groups.Count; i++)
                Row(g, groups[i].Key, groups[i].Count(), gmax, 322 + i * 26, Theme.AvatarColor(groups[i].Key), 84);
        }
    }

    // Sağ panel: etkinlik akışı
    public class ActivityControl : Control
    {
        public BoardModel Model { get; set; }

        public ActivityControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.PanelBg);
            using (var pen = new Pen(Theme.ColumnBg))
                g.DrawLine(pen, 20, 0, Width - 20, 0);
            TextRenderer.DrawText(g, "SON ETKİNLİKLER", Theme.Chip, new Point(24, 14), Theme.TextMuted);
            if (Model == null) return;

            if (Model.Activity.Count == 0)
            {
                TextRenderer.DrawText(g, "Henüz etkinlik yok.", Theme.Small, new Point(24, 42), Theme.TextMuted);
                return;
            }

            var flags = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
            int y = 40, tw = Width - 24 - 56;
            foreach (var a in Model.Activity)
            {
                string text = a.User + " " + a.Text;
                var sz = TextRenderer.MeasureText(text, Theme.Small, new Size(tw, 2000), flags);
                int h = Math.Max(32, sz.Height + 18);
                if (y + h > Height) break;

                var av = new Rectangle(24, y, 24, 24);
                using (var b = new SolidBrush(Theme.AvatarColor(a.User)))
                    g.FillEllipse(b, av);
                TextRenderer.DrawText(g, Theme.Initials(a.User), Theme.AvatarFont, av, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

                TextRenderer.DrawText(g, text, Theme.Small, new Rectangle(56, y, tw, sz.Height), Theme.TextMain, flags);
                TextRenderer.DrawText(g, Util.Ago(a.Time), Theme.Chip, new Point(56, y + sz.Height + 3), Theme.TextMuted);
                y += h + 6;
            }
        }
    }

    // ===================== KART =====================

    public class CardControl : XtraUserControl
    {
        public TaskCard Data { get; private set; }
        public event Action<CardCmd, int> Command;

        private readonly bool _done;
        private bool _hover, _dragged;
        private Point _mouseDown;
        private int _titleH, _labelsH, _rowY;

        public CardControl(TaskCard data, bool done)
        {
            Data = data;
            _done = done;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Margin = new Padding(0, 0, 0, 8);
            Cursor = Cursors.Hand;
            Width = 280;
            Height = ComputeHeight(Width);
        }

        private int ComputeHeight(int w)
        {
            var flags = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
            int lineH = TextRenderer.MeasureText("Ag", Theme.CardTitle, new Size(1000, 1000), TextFormatFlags.NoPadding).Height;
            int tw = Math.Max(60, w - 32);
            int th = TextRenderer.MeasureText(Data.Title ?? "", Theme.CardTitle, new Size(tw, 10000), flags).Height;
            _titleH = Math.Min(Math.Max(th, lineH), lineH * 3);
            _labelsH = Data.Labels.Count > 0 ? 18 : 0;
            _rowY = 10 + _labelsH + _titleH + 8;
            return _rowY + 32;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Data == null) return;
            int h = ComputeHeight(Width);
            if (h != Height) Height = h;
        }

        private static int Chip(Graphics g, int x, int y, int limit, string text, Color c)
        {
            int w = TextRenderer.MeasureText(text, Theme.Chip).Width + 10;
            if (x + w > limit) return x;
            var r = new Rectangle(x, y, w, 20);
            using (var p = Theme.RoundRect(r, 6))
            using (var b = new SolidBrush(Color.FromArgb(45, c)))
                g.FillPath(b, p);
            TextRenderer.DrawText(g, text, Theme.Chip, r, c,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            return x + w + 6;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : Theme.ColumnBg);

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            var prio = Theme.PriorityColor(Data.Priority);

            using (var path = Theme.RoundRect(rect, 10))
            {
                using (var b = new SolidBrush(_hover ? Theme.CardBgHover : Theme.CardBg))
                    g.FillPath(b, path);

                var state = g.Save();
                g.SetClip(path, CombineMode.Intersect);
                using (var b = new SolidBrush(prio))
                    g.FillRectangle(b, 0, 0, 5, Height);
                g.Restore(state);

                using (var pen = new Pen(Color.FromArgb(60, 255, 255, 255)))
                    g.DrawPath(pen, path);
            }

            if (_labelsH > 0)
            {
                int lx = 16;
                foreach (int idx in Data.Labels)
                {
                    if (idx < 0 || idx >= LabelSet.Colors.Length) continue;
                    using (var p = Theme.RoundRect(new Rectangle(lx, 10, 36, 8), 4))
                    using (var b = new SolidBrush(LabelSet.Colors[idx]))
                        g.FillPath(b, p);
                    lx += 42;
                }
            }

            TextRenderer.DrawText(g, Data.Title, Theme.CardTitle,
                new Rectangle(16, 10 + _labelsH, Width - 32, _titleH), Theme.TextMain,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            bool hasWho = !string.IsNullOrWhiteSpace(Data.Assignee);
            int limit = hasWho ? Width - 16 - 26 - 6 : Width - 16;
            int x = 16, y = _rowY;

            x = Chip(g, x, y, limit, Theme.PriorityText(Data.Priority), prio);

            if (Data.DueDate.HasValue)
            {
                var d = Data.DueDate.Value.Date;
                int diff = (d - DateTime.Today).Days;
                string text; Color col;
                if (_done) { text = "✓ " + d.ToString("dd MMM"); col = Theme.Success; }
                else if (diff < 0) { text = "Gecikti · " + d.ToString("dd MMM"); col = Theme.Danger; }
                else if (diff == 0) { text = "Bugün"; col = Theme.Warning; }
                else if (diff == 1) { text = "Yarın"; col = Theme.TextMuted; }
                else { text = d.ToString("dd MMM"); col = Theme.TextMuted; }
                x = Chip(g, x, y, limit, text, col);
            }

            if (Data.Checklist.Count > 0)
            {
                int dn = Data.Checklist.Count(k => k.Done);
                x = Chip(g, x, y, limit, "✓ " + dn + "/" + Data.Checklist.Count,
                         dn == Data.Checklist.Count ? Theme.Success : Theme.TextMuted);
            }

            if (Data.Comments.Count > 0)
                x = Chip(g, x, y, limit, "✉ " + Data.Comments.Count, Theme.TextMuted);

            if (!string.IsNullOrWhiteSpace(Data.Description))
                x = Chip(g, x, y, limit, "☰", Theme.TextMuted);

            if (hasWho)
            {
                var av = new Rectangle(Width - 16 - 26, y - 3, 26, 26);
                using (var b = new SolidBrush(Theme.AvatarColor(Data.Assignee)))
                    g.FillEllipse(b, av);
                TextRenderer.DrawText(g, Theme.Initials(Data.Assignee), Theme.AvatarFont, av, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _mouseDown = e.Location;
            _dragged = false;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (e.Button != MouseButtons.Left) return;

            var drag = SystemInformation.DragSize;
            if (Math.Abs(e.X - _mouseDown.X) > drag.Width / 2 ||
                Math.Abs(e.Y - _mouseDown.Y) > drag.Height / 2)
            {
                _dragged = true;
                DoDragDrop(Data, DragDropEffects.Move);
                if (IsDisposed) return;
                _hover = ClientRectangle.Contains(PointToClient(Cursor.Position));
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && !_dragged &&
                Math.Abs(e.X - _mouseDown.X) < 5 && Math.Abs(e.Y - _mouseDown.Y) < 5)
                Command?.Invoke(CardCmd.Open, 0);
        }
    }

    // ===================== LİSTE =====================

    public class ColumnControl : PanelControl
    {
        private readonly ColumnData _data;
        private readonly string[] _names;
        private readonly int _index, _total;
        private readonly bool _isDone;

        private readonly PanelControl _accent, _header;
        private readonly LabelControl _title, _count;
        private readonly SimpleButton _btnMenu, _btnAdd;
        private readonly TextEdit _quick;
        private readonly XtraScrollableControl _scroll;
        private readonly FlowLayoutPanel _flow;

        public event Action<TaskCard, CardCmd, int> CardCommand;
        public event Action<ColumnData, ColCmd> ColumnCommand;
        public event Action<ColumnData, string> QuickAdd;
        public event Action<TaskCard, ColumnData, int> CardDropped;
        public event Action<Point> DragMoved;

        public ColumnData Data { get { return _data; } }
        private IEnumerable<CardControl> Cards { get { return _flow.Controls.OfType<CardControl>(); } }

        public ColumnControl(ColumnData data, Color accent, string[] names, int index, int total)
        {
            _data = data; _names = names; _index = index; _total = total;
            _isDone = total > 1 && index == total - 1;

            Width = 300;
            Margin = new Padding(0, 0, 14, 0);
            BorderStyle = BorderStyles.NoBorder;
            SetBack(this, Theme.ColumnBg);

            _accent = NewPanel(DockStyle.Top, 4, accent);
            _header = NewPanel(DockStyle.Top, 48, Theme.ColumnBg);

            _title = new LabelControl
            {
                Text = data.Title,
                AutoSizeMode = LabelAutoSizeMode.None,
                Location = new Point(16, 13),
                Size = new Size(180, 22)
            };
            _title.Appearance.Font = Theme.ColumnTitle;
            _title.Appearance.ForeColor = Theme.TextMain;
            _title.Appearance.TextOptions.Trimming = Trimming.EllipsisCharacter;
            _title.Appearance.Options.UseFont = true;
            _title.Appearance.Options.UseForeColor = true;
            _title.DoubleClick += (s, e) => ColumnCommand?.Invoke(_data, ColCmd.Rename);

            _count = new LabelControl
            {
                Text = data.Cards.Count.ToString(),
                AutoSizeMode = LabelAutoSizeMode.None,
                Size = new Size(40, 20),
                Location = new Point(Width - 12 - 30 - 6 - 40, 15),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _count.Appearance.BackColor = Theme.CardBg;
            _count.Appearance.ForeColor = Theme.TextMuted;
            _count.Appearance.Font = Theme.Chip;
            _count.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            _count.Appearance.TextOptions.VAlignment = VertAlignment.Center;
            _count.Appearance.Options.UseBackColor = true;
            _count.Appearance.Options.UseForeColor = true;
            _count.Appearance.Options.UseFont = true;

            _btnMenu = new SimpleButton
            {
                Text = "•••",
                Size = new Size(30, 24),
                Location = new Point(Width - 12 - 30, 12),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                AllowFocus = false
            };
            _btnMenu.LookAndFeel.UseDefaultLookAndFeel = false;
            _btnMenu.LookAndFeel.Style = LookAndFeelStyle.UltraFlat;
            _btnMenu.Appearance.BackColor = Theme.ColumnBg;
            _btnMenu.Appearance.ForeColor = Theme.TextMuted;
            _btnMenu.Appearance.Options.UseBackColor = true;
            _btnMenu.Appearance.Options.UseForeColor = true;

            var menu = BuildColumnMenu();
            _btnMenu.Click += (s, e) => menu.Show(_btnMenu, new Point(0, _btnMenu.Height));
            _header.ContextMenuStrip = menu;

            _header.Controls.Add(_title);
            _header.Controls.Add(_count);
            _header.Controls.Add(_btnMenu);

            _scroll = new XtraScrollableControl
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(10, 4, 10, 4),
                BackColor = Theme.ColumnBg
            };

            _flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = Theme.ColumnBg
            };
            _flow.SizeChanged += (s, e) =>
            {
                foreach (var c in Cards) c.Width = _flow.ClientSize.Width;
            };
            _scroll.Controls.Add(_flow);

            _btnAdd = new SimpleButton { Text = "+  Kart ekle", Dock = DockStyle.Bottom, Height = 44, AllowFocus = false };
            _btnAdd.LookAndFeel.UseDefaultLookAndFeel = false;
            _btnAdd.LookAndFeel.Style = LookAndFeelStyle.UltraFlat;
            StyleAddButton(false);
            _btnAdd.MouseEnter += (s, e) => StyleAddButton(true);
            _btnAdd.MouseLeave += (s, e) => StyleAddButton(false);
            _btnAdd.Click += (s, e) => ShowQuick();

            _quick = new TextEdit { Dock = DockStyle.Bottom, Visible = false };
            _quick.Properties.AutoHeight = false;
            _quick.Height = 40;
            _quick.Properties.Appearance.Font = Theme.Body;
            _quick.Properties.Appearance.Options.UseFont = true;
            _quick.Properties.NullValuePrompt = "Başlık yazıp Enter'a basın";
            _quick.Properties.NullValuePromptShowForEmptyValue = true;
            _quick.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                    string title = (_quick.Text ?? "").Trim();
                    if (title.Length > 0) QuickAdd?.Invoke(_data, title);
                }
                else if (e.KeyCode == Keys.Escape)
                {
                    e.Handled = true;
                    HideQuick();
                }
            };
            _quick.Leave += (s, e) => HideQuick();

            Controls.Add(_scroll);
            Controls.Add(_quick);
            Controls.Add(_btnAdd);
            Controls.Add(_header);
            Controls.Add(_accent);

            foreach (Control c in new Control[] { this, _header, _scroll, _flow, _btnAdd })
            {
                c.AllowDrop = true;
                c.DragEnter += Drag_Enter;
                c.DragOver += Drag_Over;
                c.DragLeave += (s, e) => SetHot(false);
                c.DragDrop += Drag_Drop;
            }

            foreach (var card in data.Cards) AddCardControl(card);
        }

        public bool IsDone { get { return _isDone; } }

        private ContextMenuStrip BuildColumnMenu()
        {
            var m = new ContextMenuStrip();
            m.Items.Add("Kart ekle (ayrıntılı)", null, (s, e) => ColumnCommand?.Invoke(_data, ColCmd.AddDetailed));
            m.Items.Add("Yeniden adlandır", null, (s, e) => ColumnCommand?.Invoke(_data, ColCmd.Rename));
            m.Items.Add(new ToolStripSeparator());
            var left = m.Items.Add("Sola taşı", null, (s, e) => ColumnCommand?.Invoke(_data, ColCmd.MoveLeft));
            var right = m.Items.Add("Sağa taşı", null, (s, e) => ColumnCommand?.Invoke(_data, ColCmd.MoveRight));
            left.Enabled = _index > 0;
            right.Enabled = _index < _total - 1;
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Önceliğe göre sırala", null, (s, e) => ColumnCommand?.Invoke(_data, ColCmd.SortPriority));
            m.Items.Add("Bitiş tarihine göre sırala", null, (s, e) => ColumnCommand?.Invoke(_data, ColCmd.SortDue));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Tüm kartları sil", null, (s, e) => ColumnCommand?.Invoke(_data, ColCmd.ClearCards));
            m.Items.Add("Listeyi sil", null, (s, e) => ColumnCommand?.Invoke(_data, ColCmd.Delete));
            return m;
        }

        private ContextMenuStrip BuildCardMenu(TaskCard t)
        {
            var m = new ContextMenuStrip();
            m.Items.Add("Aç / Düzenle", null, (s, e) => CardCommand?.Invoke(t, CardCmd.Open, 0));
            m.Items.Add("Kopyala", null, (s, e) => CardCommand?.Invoke(t, CardCmd.Duplicate, 0));
            var mv = new ToolStripMenuItem("Listeye taşı");
            for (int i = 0; i < _names.Length; i++)
            {
                if (i == _index) continue;
                int k = i;
                mv.DropDownItems.Add(_names[i], null, (s, e) => CardCommand?.Invoke(t, CardCmd.MoveTo, k));
            }
            if (mv.DropDownItems.Count > 0) m.Items.Add(mv);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Sil", null, (s, e) => CardCommand?.Invoke(t, CardCmd.Delete, 0));
            return m;
        }

        private void AddCardControl(TaskCard t)
        {
            var card = new CardControl(t, _isDone);
            card.Command += (cmd, arg) => CardCommand?.Invoke(t, cmd, arg);
            card.ContextMenuStrip = BuildCardMenu(t);
            _flow.Controls.Add(card);
            card.Width = Math.Max(100, _flow.ClientSize.Width);
        }

        private void ShowQuick()
        {
            _btnAdd.Visible = false;
            _quick.Text = "";
            _quick.Visible = true;
            _quick.Focus();
        }

        private void HideQuick()
        {
            if (IsDisposed || Disposing) return;
            _quick.Visible = false;
            _btnAdd.Visible = true;
        }

        public void Filter(string q, string who, int label)
        {
            bool active = !string.IsNullOrEmpty(q) || !string.IsNullOrEmpty(who) || label >= 0;
            int visible = 0;
            foreach (var c in Cards)
            {
                bool ok = c.Data.Matches(q, who, label);
                c.Visible = ok;
                if (ok) visible++;
            }
            _count.Text = active ? visible + "/" + _data.Cards.Count : _data.Cards.Count.ToString();
        }

        private void Drag_Enter(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(typeof(TaskCard)))
            {
                e.Effect = DragDropEffects.Move;
                SetHot(true);
            }
            else e.Effect = DragDropEffects.None;
        }

        private void Drag_Over(object sender, DragEventArgs e)
        {
            Drag_Enter(sender, e);
            DragMoved?.Invoke(new Point(e.X, e.Y));
        }

        private void Drag_Drop(object sender, DragEventArgs e)
        {
            SetHot(false);
            var card = e.Data.GetData(typeof(TaskCard)) as TaskCard;
            if (card == null) return;
            var pt = _flow.PointToClient(new Point(e.X, e.Y));
            int idx = 0;
            bool placed = false;
            foreach (var c in Cards)
            {
                if (c.Data == card) continue;
                if (c.Visible && pt.Y < c.Top + c.Height / 2) { placed = true; break; }
                idx++;
            }
            if (!placed) idx = _data.Cards.Count(k => k != card);
            CardDropped?.Invoke(card, _data, idx);
        }

        private void SetHot(bool hot)
        {
            var back = hot ? Theme.ColumnBgHot : Theme.ColumnBg;
            SetBack(this, back);
            SetBack(_header, back);
            _scroll.BackColor = back;
            _flow.BackColor = back;
            foreach (var c in Cards) c.Invalidate();
            if (!hot) StyleAddButton(false);
        }

        private void StyleAddButton(bool hover)
        {
            _btnAdd.Appearance.BackColor = hover ? Theme.CardBg : Theme.ColumnBg;
            _btnAdd.Appearance.ForeColor = hover ? Theme.TextMain : Theme.TextMuted;
            _btnAdd.Appearance.Font = Theme.CardTitle;
            _btnAdd.Appearance.Options.UseBackColor = true;
            _btnAdd.Appearance.Options.UseForeColor = true;
            _btnAdd.Appearance.Options.UseFont = true;
        }

        private static PanelControl NewPanel(DockStyle dock, int height, Color back)
        {
            var p = new PanelControl { Dock = dock, Height = height, BorderStyle = BorderStyles.NoBorder };
            SetBack(p, back);
            return p;
        }

        private static void SetBack(PanelControl p, Color c)
        {
            p.Appearance.BackColor = c;
            p.Appearance.Options.UseBackColor = true;
        }
    }

    // ===================== KART DETAY PENCERESİ =====================

    public class CardDetailForm : XtraForm
    {
        private readonly TaskCard _work;
        private readonly string _user;
        private readonly bool _isNew;
        private PanelControl _root;

        private readonly TextEdit _title = new TextEdit();
        private readonly MemoEdit _desc = new MemoEdit();
        private readonly ComboBoxEdit _prio = new ComboBoxEdit();
        private readonly ComboBoxEdit _who = new ComboBoxEdit();
        private readonly DateEdit _due = new DateEdit();
        private readonly TextEdit _newItem = new TextEdit();
        private readonly TextEdit _newComment = new TextEdit();
        private readonly List<LabelChip> _chips = new List<LabelChip>();
        private ProgressStrip _progress;
        private LabelControl _lblProgress;
        private FlowLayoutPanel _chkFlow, _cmtFlow;

        public bool DeleteRequested { get; private set; }
        public bool DuplicateRequested { get; private set; }
        public TaskCard Result { get { return _work; } }

        public CardDetailForm(TaskCard src, string user, bool isNew)
        {
            _work = src.Clone();
            _user = user;
            _isNew = isNew;

            Text = isNew ? "Yeni Kart" : "Kart Ayrıntıları";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(780, 650);

            _root = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder };
            _root.Appearance.BackColor = Theme.BoardBg;
            _root.Appearance.Options.UseBackColor = true;
            Controls.Add(_root);

            BuildLeft();
            BuildRight();

            _title.Text = _work.Title;
            _desc.Text = _work.Description;
            _prio.SelectedIndex = (int)_work.Priority;
            _who.Text = _work.Assignee;
            _due.EditValue = _work.DueDate;
            for (int i = 0; i < _chips.Count; i++) _chips[i].Checked = _work.Labels.Contains(i);
            RefreshChecklist();
            RefreshComments();
            Shown += (s, e) => { if (_isNew) _title.Focus(); };
        }

        private void Cap(string text, int x, int y)
        {
            var l = new LabelControl { Text = text, Location = new Point(x, y) };
            l.Appearance.Font = Theme.Chip;
            l.Appearance.ForeColor = Theme.TextMuted;
            l.Appearance.Options.UseFont = true;
            l.Appearance.Options.UseForeColor = true;
            _root.Controls.Add(l);
        }

        private SimpleButton Btn(string text, Rectangle r, Color back, Color fore, EventHandler click)
        {
            var b = new SimpleButton { Text = text, Location = r.Location, Size = r.Size, AllowFocus = false };
            b.LookAndFeel.UseDefaultLookAndFeel = false;
            b.LookAndFeel.Style = LookAndFeelStyle.UltraFlat;
            b.Appearance.BackColor = back;
            b.Appearance.ForeColor = fore;
            b.Appearance.Font = Theme.CardTitle;
            b.Appearance.Options.UseBackColor = true;
            b.Appearance.Options.UseForeColor = true;
            b.Appearance.Options.UseFont = true;
            b.Click += click;
            _root.Controls.Add(b);
            return b;
        }

        private static void FontOf(BaseEdit ed, Font f)
        {
            ed.Properties.Appearance.Font = f;
            ed.Properties.Appearance.Options.UseFont = true;
        }

        private void BuildLeft()
        {
            const int x = 24, w = 500;

            _title.Properties.AutoHeight = false;
            FontOf(_title, Theme.AppTitle);
            _title.Location = new Point(x, 20);
            _title.Size = new Size(w, 40);
            _title.Properties.NullValuePrompt = "Kart başlığı";
            _title.Properties.NullValuePromptShowForEmptyValue = true;
            _root.Controls.Add(_title);

            Cap("ETİKETLER", x, 74);
            for (int i = 0; i < LabelSet.Names.Length; i++)
            {
                var chip = new LabelChip(LabelSet.Names[i], LabelSet.Colors[i]);
                chip.Location = new Point(x + i * 84, 94);
                _chips.Add(chip);
                _root.Controls.Add(chip);
            }

            Cap("AÇIKLAMA", x, 134);
            FontOf(_desc, Theme.Body);
            _desc.Location = new Point(x, 154);
            _desc.Size = new Size(w, 80);
            _root.Controls.Add(_desc);

            Cap("KONTROL LİSTESİ", x, 246);
            _lblProgress = new LabelControl { Text = "0/0", Location = new Point(x + w - 30, 246) };
            _lblProgress.Appearance.Font = Theme.Chip;
            _lblProgress.Appearance.ForeColor = Theme.TextMuted;
            _lblProgress.Appearance.Options.UseFont = true;
            _lblProgress.Appearance.Options.UseForeColor = true;
            _root.Controls.Add(_lblProgress);

            _progress = new ProgressStrip { Location = new Point(x, 268), Size = new Size(w, 8) };
            _root.Controls.Add(_progress);

            var chkHost = new XtraScrollableControl { Location = new Point(x, 284), Size = new Size(w, 100), BackColor = Theme.BoardBg };
            _chkFlow = NewFlow();
            chkHost.Controls.Add(_chkFlow);
            _root.Controls.Add(chkHost);

            FontOf(_newItem, Theme.Body);
            _newItem.Location = new Point(x, 392);
            _newItem.Size = new Size(w - 96, 28);
            _newItem.Properties.NullValuePrompt = "Yeni madde ekle...";
            _newItem.Properties.NullValuePromptShowForEmptyValue = true;
            _newItem.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.Handled = true; e.SuppressKeyPress = true; AddChecklistItem(); }
            };
            _root.Controls.Add(_newItem);
            Btn("Ekle", new Rectangle(x + w - 90, 392, 90, 28), Theme.CardBg, Theme.TextMain, (s, e) => AddChecklistItem());

            Cap("YORUMLAR", x, 436);
            var cmtHost = new XtraScrollableControl { Location = new Point(x, 456), Size = new Size(w, 100), BackColor = Theme.BoardBg };
            _cmtFlow = NewFlow();
            cmtHost.Controls.Add(_cmtFlow);
            _root.Controls.Add(cmtHost);

            FontOf(_newComment, Theme.Body);
            _newComment.Location = new Point(x, 566);
            _newComment.Size = new Size(w - 96, 28);
            _newComment.Properties.NullValuePrompt = "Yorum yaz...";
            _newComment.Properties.NullValuePromptShowForEmptyValue = true;
            _newComment.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.Handled = true; e.SuppressKeyPress = true; AddComment(); }
            };
            _root.Controls.Add(_newComment);
            Btn("Gönder", new Rectangle(x + w - 90, 566, 90, 28), Theme.CardBg, Theme.TextMain, (s, e) => AddComment());
        }

        private static FlowLayoutPanel NewFlow()
        {
            return new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = Theme.BoardBg
            };
        }

        private void BuildRight()
        {
            const int x = 556, w = 200;

            Cap("ÖNCELİK", x, 74);
            _prio.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
            _prio.Properties.Items.AddRange(new object[] { "Düşük", "Orta", "Yüksek", "Kritik" });
            FontOf(_prio, Theme.Body);
            _prio.Location = new Point(x, 94);
            _prio.Size = new Size(w, 28);
            _root.Controls.Add(_prio);

            Cap("ATANAN KİŞİ", x, 134);
            _who.Properties.Items.AddRange(Team.Members);
            FontOf(_who, Theme.Body);
            _who.Location = new Point(x, 154);
            _who.Size = new Size(w, 28);
            _root.Controls.Add(_who);

            Cap("BİTİŞ TARİHİ", x, 194);
            _due.Properties.NullText = "Tarih seçilmedi";
            _due.Properties.AllowNullInput = DefaultBoolean.True;
            FontOf(_due, Theme.Body);
            _due.Location = new Point(x, 214);
            _due.Size = new Size(w, 28);
            _root.Controls.Add(_due);

            var info = new LabelControl { Text = "Oluşturulma: " + _work.Created.ToString("dd MMM yyyy HH:mm"), Location = new Point(x, 256) };
            info.Appearance.Font = Theme.Small;
            info.Appearance.ForeColor = Theme.TextMuted;
            info.Appearance.Options.UseFont = true;
            info.Appearance.Options.UseForeColor = true;
            _root.Controls.Add(info);

            Btn(_isNew ? "Kartı Ekle" : "Kaydet", new Rectangle(x, 470, w, 40), Theme.Accent, Color.White, OnSave);
            var cancel = Btn("Vazgeç", new Rectangle(x, 518, w, 36), Theme.ColumnBg, Theme.TextMuted,
                             (s, e) => { DialogResult = DialogResult.Cancel; });
            CancelButton = cancel;

            if (!_isNew)
            {
                Btn("Kopyala", new Rectangle(x, 564, 96, 32), Theme.ColumnBg, Theme.TextMain, OnDuplicate);
                Btn("Sil", new Rectangle(x + 104, 564, 96, 32), Theme.ColumnBg, Theme.Danger, OnDelete);
            }
        }

        // ---- kontrol listesi ----

        private void AddChecklistItem()
        {
            string t = (_newItem.Text ?? "").Trim();
            if (t.Length == 0) return;
            _work.Checklist.Add(new ChecklistItem { Text = t });
            _newItem.Text = "";
            RefreshChecklist();
            _newItem.Focus();
        }

        private void RefreshChecklist()
        {
            _chkFlow.SuspendLayout();
            foreach (Control c in _chkFlow.Controls.Cast<Control>().ToList())
            {
                _chkFlow.Controls.Remove(c);
                c.Dispose();
            }

            foreach (var item in _work.Checklist)
            {
                var it = item;
                var row = new PanelControl { Width = 466, Height = 28, BorderStyle = BorderStyles.NoBorder, Margin = new Padding(0, 0, 0, 2) };
                row.Appearance.BackColor = Theme.BoardBg;
                row.Appearance.Options.UseBackColor = true;

                var cb = new CheckEdit { Dock = DockStyle.Fill };
                cb.Properties.Caption = it.Text;
                cb.Checked = it.Done;
                cb.CheckedChanged += (s, e) => { it.Done = cb.Checked; UpdateProgress(); };

                var del = new SimpleButton { Text = "✕", Width = 28, Dock = DockStyle.Right, AllowFocus = false };
                del.LookAndFeel.UseDefaultLookAndFeel = false;
                del.LookAndFeel.Style = LookAndFeelStyle.UltraFlat;
                del.Appearance.BackColor = Theme.BoardBg;
                del.Appearance.ForeColor = Theme.TextMuted;
                del.Appearance.Options.UseBackColor = true;
                del.Appearance.Options.UseForeColor = true;
                del.Click += (s, e) =>
                {
                    _work.Checklist.Remove(it);
                    BeginInvoke(new Action(RefreshChecklist));
                };

                row.Controls.Add(cb);
                row.Controls.Add(del);
                _chkFlow.Controls.Add(row);
            }
            _chkFlow.ResumeLayout();
            UpdateProgress();
        }

        private void UpdateProgress()
        {
            int n = _work.Checklist.Count;
            int d = _work.Checklist.Count(k => k.Done);
            _progress.Value = n == 0 ? 0 : d / (double)n;
            _lblProgress.Text = d + "/" + n;
        }

        // ---- yorumlar ----

        private void AddComment()
        {
            string t = (_newComment.Text ?? "").Trim();
            if (t.Length == 0) return;
            _work.Comments.Add(new CommentItem { Author = _user, Time = DateTime.Now, Text = t });
            _newComment.Text = "";
            RefreshComments();
            _newComment.Focus();
        }

        private void RefreshComments()
        {
            _cmtFlow.SuspendLayout();
            foreach (Control c in _cmtFlow.Controls.Cast<Control>().ToList())
            {
                _cmtFlow.Controls.Remove(c);
                c.Dispose();
            }

            foreach (var k in _work.Comments.OrderByDescending(c => c.Time))
            {
                var head = new LabelControl { Text = k.Author + "  ·  " + k.Time.ToString("dd MMM HH:mm"), AutoSizeMode = LabelAutoSizeMode.None, Size = new Size(466, 16) };
                head.Appearance.Font = Theme.Chip;
                head.Appearance.ForeColor = Theme.TextMuted;
                head.Appearance.Options.UseFont = true;
                head.Appearance.Options.UseForeColor = true;
                head.Margin = new Padding(0);

                var body = new LabelControl { Text = k.Text, AutoSizeMode = LabelAutoSizeMode.Vertical, Width = 466 };
                body.Appearance.Font = Theme.Body;
                body.Appearance.ForeColor = Theme.TextMain;
                body.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
                body.Appearance.Options.UseFont = true;
                body.Appearance.Options.UseForeColor = true;
                body.Margin = new Padding(0, 0, 0, 10);

                _cmtFlow.Controls.Add(head);
                _cmtFlow.Controls.Add(body);
            }
            _cmtFlow.ResumeLayout();
        }

        // ---- kaydet / sil / kopyala ----

        private bool Apply()
        {
            if (string.IsNullOrWhiteSpace(_title.Text))
            {
                XtraMessageBox.Show(this, "Başlık boş olamaz.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _title.Focus();
                return false;
            }
            _work.Title = _title.Text.Trim();
            _work.Description = (_desc.Text ?? "").Trim();
            _work.Priority = (Priority)Math.Max(0, _prio.SelectedIndex);
            _work.Assignee = (_who.Text ?? "").Trim();
            _work.DueDate = _due.EditValue is DateTime d ? (DateTime?)d : null;
            _work.Labels = new List<int>();
            for (int i = 0; i < _chips.Count; i++)
                if (_chips[i].Checked) _work.Labels.Add(i);
            return true;
        }

        private void OnSave(object sender, EventArgs e)
        {
            if (Apply()) DialogResult = DialogResult.OK;
        }

        private void OnDuplicate(object sender, EventArgs e)
        {
            if (!Apply()) return;
            DuplicateRequested = true;
            DialogResult = DialogResult.OK;
        }

        private void OnDelete(object sender, EventArgs e)
        {
            var r = XtraMessageBox.Show(this, "Bu kart kalıcı olarak silinsin mi?", "Onay",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) return;
            DeleteRequested = true;
            DialogResult = DialogResult.OK;
        }
    }

    // ===================== ANA FORM =====================

    public class MainForm : XtraForm
    {
        private readonly string _userName;
        private WorkspaceData _ws;

        private PanelControl _sideHost, _userBar, _content, _top, _side;
        private SidebarControl _sidebar;
        private StatsControl _stats;
        private ActivityControl _activity;
        private XtraScrollableControl _scroll;
        private FlowLayoutPanel _cols;
        private LabelControl _lblTitle, _lblSub, _lblUser;
        private TextEdit _search;
        private ComboBoxEdit _whoFilter, _labelFilter;
        private SimpleButton _btnNewCard, _btnAddList, _btnLogout, _btnPanel, _btnBoardMenu;
        private BadgeControl _avatar;

        public bool LoggedOut { get; private set; }

        private BoardModel Board { get { return _ws.Boards[_ws.Active]; } }

        public MainForm(string userName)
        {
            _userName = userName;
            Text = "TaskBoard • Proje Yönetim Sistemi";
            ClientSize = new Size(1440, 820);
            MinimumSize = new Size(1280, 700);
            StartPosition = FormStartPosition.CenterScreen;

            _ws = Storage.Load();
            if (_ws == null || _ws.Boards.Count == 0) _ws = SampleData.Create();
            if (_ws.Active < 0 || _ws.Active >= _ws.Boards.Count) _ws.Active = 0;

            BuildUi();
            RefreshAll();
        }

        // ---------- yardımcılar ----------

        private static void Style(SimpleButton b, Color back, Color fore, Font font)
        {
            b.AllowFocus = false;
            b.LookAndFeel.UseDefaultLookAndFeel = false;
            b.LookAndFeel.Style = LookAndFeelStyle.UltraFlat;
            b.Appearance.BackColor = back;
            b.Appearance.ForeColor = fore;
            b.Appearance.Font = font;
            b.Appearance.Options.UseBackColor = true;
            b.Appearance.Options.UseForeColor = true;
            b.Appearance.Options.UseFont = true;
        }

        private static void StyleLabel(LabelControl l, Font f, Color c)
        {
            l.Appearance.Font = f;
            l.Appearance.ForeColor = c;
            l.Appearance.Options.UseFont = true;
            l.Appearance.Options.UseForeColor = true;
        }

        private static void SetBack(PanelControl p, Color c)
        {
            p.Appearance.BackColor = c;
            p.Appearance.Options.UseBackColor = true;
        }

        // ---------- arayüz ----------

        private void BuildUi()
        {
            _sidebar = new SidebarControl { Dock = DockStyle.Fill };
            _sidebar.BoardSelected += i => { _ws.Active = i; Storage.Save(_ws); RefreshAll(); };
            _sidebar.AddBoardClicked += NewBoard;
            _sidebar.BoardMenuRequested += (i, pt) => ShowBoardMenu(i, _sidebar, pt);

            _avatar = new BadgeControl(Theme.Initials(_userName), Theme.AvatarColor(_userName),
                                       Theme.TopBarBg, true, Theme.AvatarFont, 34);
            _avatar.Location = new Point(16, 15);

            _lblUser = new LabelControl { Text = _userName, Location = new Point(58, 23) };
            StyleLabel(_lblUser, Theme.Body, Theme.TextMuted);

            _btnLogout = new SimpleButton { Text = "Çıkış", Size = new Size(64, 30), Location = new Point(240 - 16 - 64, 17), Anchor = AnchorStyles.Top | AnchorStyles.Right };
            Style(_btnLogout, Theme.ColumnBg, Theme.TextMuted, Theme.Small);
            _btnLogout.Click += (s, e) => { LoggedOut = true; Close(); };

            _userBar = new PanelControl { Dock = DockStyle.Bottom, Height = 64, BorderStyle = BorderStyles.NoBorder };
            SetBack(_userBar, Theme.TopBarBg);
            _userBar.Controls.Add(_avatar);
            _userBar.Controls.Add(_lblUser);
            _userBar.Controls.Add(_btnLogout);

            _sideHost = new PanelControl { Dock = DockStyle.Left, Width = 240, BorderStyle = BorderStyles.NoBorder };
            SetBack(_sideHost, Theme.TopBarBg);
            _sideHost.Controls.Add(_sidebar);
            _sideHost.Controls.Add(_userBar);

            _content = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder };
            SetBack(_content, Theme.BoardBg);

            _scroll = new XtraScrollableControl { Dock = DockStyle.Fill, BackColor = Theme.BoardBg };
            _scroll.SizeChanged += (s, e) => ResizeColumns();

            _cols = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight,
                Location = new Point(20, 18),
                BackColor = Theme.BoardBg
            };

            _btnAddList = new SimpleButton { Text = "+  Yeni liste ekle", Width = 300, Height = 48 };
            _btnAddList.Margin = new Padding(0, 0, 20, 0);
            Style(_btnAddList, Color.FromArgb(24, 34, 52), Theme.TextMuted, Theme.CardTitle);
            _btnAddList.Click += (s, e) => NewColumn();

            _scroll.Controls.Add(_cols);

            _side = new PanelControl { Dock = DockStyle.Right, Width = 300, BorderStyle = BorderStyles.NoBorder };
            SetBack(_side, Theme.PanelBg);
            _stats = new StatsControl { Dock = DockStyle.Top, Height = 440 };
            _activity = new ActivityControl { Dock = DockStyle.Fill };
            _side.Controls.Add(_activity);
            _side.Controls.Add(_stats);

            _top = new PanelControl { Dock = DockStyle.Top, Height = 72, BorderStyle = BorderStyles.NoBorder };
            SetBack(_top, Theme.TopBarBg);

            _lblTitle = new LabelControl { Text = "", Location = new Point(24, 10), Cursor = Cursors.Hand };
            StyleLabel(_lblTitle, Theme.BoardTitle, Theme.TextMain);
            _lblTitle.Click += (s, e) => RenameBoard(_ws.Active);

            _lblSub = new LabelControl { Text = "", Location = new Point(26, 44) };
            StyleLabel(_lblSub, Theme.Small, Theme.TextMuted);

            _search = new TextEdit { Width = 170 };
            _search.Properties.NullValuePrompt = "Ara...  (Ctrl+F)";
            _search.Properties.NullValuePromptShowForEmptyValue = true;
            _search.Properties.Appearance.Font = Theme.Body;
            _search.Properties.Appearance.Options.UseFont = true;
            _search.EditValueChanged += (s, e) => ApplyFilter();

            _whoFilter = new ComboBoxEdit { Width = 130 };
            _whoFilter.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
            _whoFilter.Properties.Items.Add("Tüm kişiler");
            _whoFilter.Properties.Items.AddRange(Team.Members);
            _whoFilter.Properties.Appearance.Font = Theme.Body;
            _whoFilter.Properties.Appearance.Options.UseFont = true;
            _whoFilter.SelectedIndex = 0;
            _whoFilter.SelectedIndexChanged += (s, e) => ApplyFilter();

            _labelFilter = new ComboBoxEdit { Width = 130 };
            _labelFilter.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
            _labelFilter.Properties.Items.Add("Tüm etiketler");
            _labelFilter.Properties.Items.AddRange(LabelSet.Names);
            _labelFilter.Properties.Appearance.Font = Theme.Body;
            _labelFilter.Properties.Appearance.Options.UseFont = true;
            _labelFilter.SelectedIndex = 0;
            _labelFilter.SelectedIndexChanged += (s, e) => ApplyFilter();

            _btnNewCard = new SimpleButton { Text = "+  Yeni Kart", Size = new Size(110, 36) };
            Style(_btnNewCard, Theme.Accent, Color.White, Theme.CardTitle);
            _btnNewCard.Click += (s, e) => NewCardInFirstColumn();

            _btnPanel = new SimpleButton { Text = "Panel", Size = new Size(64, 36) };
            Style(_btnPanel, Theme.ColumnBg, Theme.TextMain, Theme.CardTitle);
            _btnPanel.Click += (s, e) => { _side.Visible = !_side.Visible; ResizeColumns(); };

            _btnBoardMenu = new SimpleButton { Text = "•••", Size = new Size(40, 36) };
            Style(_btnBoardMenu, Theme.ColumnBg, Theme.TextMain, Theme.CardTitle);
            _btnBoardMenu.Click += (s, e) => ShowBoardMenu(_ws.Active, _btnBoardMenu, new Point(0, _btnBoardMenu.Height));

            _top.Controls.Add(_lblTitle);
            _top.Controls.Add(_lblSub);
            _top.Controls.Add(_search);
            _top.Controls.Add(_whoFilter);
            _top.Controls.Add(_labelFilter);
            _top.Controls.Add(_btnNewCard);
            _top.Controls.Add(_btnPanel);
            _top.Controls.Add(_btnBoardMenu);
            _top.Resize += (s, e) => LayoutTopBar();
            LayoutTopBar();

            _content.Controls.Add(_scroll);
            _content.Controls.Add(_side);
            _content.Controls.Add(_top);

            Controls.Add(_content);
            Controls.Add(_sideHost);
        }

        private void LayoutTopBar()
        {
            int h = _top.Height;
            int x = _top.Width - 20;
            _btnBoardMenu.Location = new Point(x - _btnBoardMenu.Width, (h - _btnBoardMenu.Height) / 2);
            x = _btnBoardMenu.Left - 8;
            _btnPanel.Location = new Point(x - _btnPanel.Width, (h - _btnPanel.Height) / 2);
            x = _btnPanel.Left - 8;
            _btnNewCard.Location = new Point(x - _btnNewCard.Width, (h - _btnNewCard.Height) / 2);
            x = _btnNewCard.Left - 16;
            _labelFilter.Location = new Point(x - _labelFilter.Width, (h - _labelFilter.Height) / 2);
            x = _labelFilter.Left - 8;
            _whoFilter.Location = new Point(x - _whoFilter.Width, (h - _whoFilter.Height) / 2);
            x = _whoFilter.Left - 8;
            _search.Location = new Point(x - _search.Width, (h - _search.Height) / 2);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F)) { _search.Focus(); _search.SelectAll(); return true; }
            if (keyData == (Keys.Control | Keys.N)) { NewCardInFirstColumn(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ---------- yenileme ----------

        private void Commit(string activity = null)
        {
            if (activity != null) Log(activity);
            Storage.Save(_ws);
            if (IsHandleCreated) BeginInvoke(new Action(RefreshAll));
            else RefreshAll();
        }

        private void Log(string text)
        {
            Board.Activity.Insert(0, new ActivityEntry { Time = DateTime.Now, User = _userName, Text = text });
            while (Board.Activity.Count > 60) Board.Activity.RemoveAt(Board.Activity.Count - 1);
        }

        private void RefreshAll()
        {
            ApplyBoardTheme();
            RebuildBoard();
            _sidebar.Reload(_ws.Boards, _ws.Active);
            UpdateHeader();
        }

        private void ApplyBoardTheme()
        {
            var back = BoardThemes.Back[Board.ThemeIndex % BoardThemes.Back.Length];
            SetBack(_content, back);
            _scroll.BackColor = back;
            _cols.BackColor = back;
        }

        private void RebuildBoard()
        {
            int sx = -_scroll.AutoScrollPosition.X;

            _cols.SuspendLayout();
            foreach (var c in _cols.Controls.OfType<ColumnControl>().ToList())
            {
                _cols.Controls.Remove(c);
                c.Dispose();
            }

            var names = Board.Columns.Select(c => c.Title).ToArray();
            for (int i = 0; i < Board.Columns.Count; i++)
            {
                var cc = new ColumnControl(Board.Columns[i], Theme.ColumnAccents[i % Theme.ColumnAccents.Length],
                                           names, i, Board.Columns.Count);
                cc.CardCommand += OnCardCommand;
                cc.ColumnCommand += OnColumnCommand;
                cc.QuickAdd += OnQuickAdd;
                cc.CardDropped += OnCardDropped;
                cc.DragMoved += OnDragMoved;
                _cols.Controls.Add(cc);
            }

            if (_btnAddList.Parent == null) _cols.Controls.Add(_btnAddList);
            else _cols.Controls.SetChildIndex(_btnAddList, _cols.Controls.Count - 1);
            _cols.ResumeLayout(true);

            ResizeColumns();
            ApplyFilter();

            try { _scroll.AutoScrollPosition = new Point(Math.Max(0, sx), 0); }
            catch { }
        }

        private void ResizeColumns()
        {
            int h = Math.Max(300, _scroll.ClientSize.Height - 18 - 18 - 20);
            foreach (var c in _cols.Controls.OfType<ColumnControl>()) c.Height = h;
            _btnAddList.Height = 48;
        }

        private void UpdateHeader()
        {
            _lblTitle.Text = Board.Name;
            int total, done, late, today;
            BoardStats.Compute(Board, out total, out done, out late, out today);
            _lblSub.Text = string.Format("{0} kart   •   {1} tamamlandı   •   {2} geciken   •   {3} liste",
                                         total, done, late, Board.Columns.Count);
            _stats.Model = Board;
            _activity.Model = Board;
            _stats.Invalidate();
            _activity.Invalidate();
        }

        private void ApplyFilter()
        {
            string q = (_search.Text ?? "").Trim();
            string who = _whoFilter.SelectedIndex > 0 ? _whoFilter.Text : "";
            int label = _labelFilter.SelectedIndex - 1;
            foreach (var c in _cols.Controls.OfType<ColumnControl>()) c.Filter(q, who, label);
        }

        // ---------- kart işlemleri ----------

        private ColumnData FindColumn(TaskCard card)
        {
            return Board.Columns.FirstOrDefault(c => c.Cards.Contains(card));
        }

        private void OnCardCommand(TaskCard card, CardCmd cmd, int arg)
        {
            var col = FindColumn(card);
            if (col == null) return;

            switch (cmd)
            {
                case CardCmd.Open:
                    OpenCard(card, col);
                    break;
                case CardCmd.Duplicate:
                    DuplicateCard(card, col);
                    Commit("\"" + card.Title + "\" kartını kopyaladı");
                    break;
                case CardCmd.Delete:
                    var r = XtraMessageBox.Show(this, "Bu kart silinsin mi?", "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (r != DialogResult.Yes) return;
                    col.Cards.Remove(card);
                    Commit("\"" + card.Title + "\" kartını sildi");
                    break;
                case CardCmd.MoveTo:
                    if (arg >= 0 && arg < Board.Columns.Count)
                        MoveCard(card, Board.Columns[arg], int.MaxValue);
                    break;
            }
        }

        private void DuplicateCard(TaskCard card, ColumnData col)
        {
            var copy = card.Clone();
            copy.Title += " (kopya)";
            copy.Created = DateTime.Now;
            col.Cards.Insert(col.Cards.IndexOf(card) + 1, copy);
        }

        private void OpenCard(TaskCard card, ColumnData col)
        {
            using (var f = new CardDetailForm(card, _userName, false))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;

                if (f.DeleteRequested)
                {
                    col.Cards.Remove(card);
                    Commit("\"" + card.Title + "\" kartını sildi");
                    return;
                }

                var r = f.Result;
                bool newComment = r.Comments.Count > card.Comments.Count;
                bool newAssignee = !string.IsNullOrEmpty(r.Assignee) && r.Assignee != card.Assignee;
                card.CopyFrom(r);

                if (f.DuplicateRequested) DuplicateCard(card, col);

                string act;
                if (f.DuplicateRequested) act = "\"" + card.Title + "\" kartını kopyaladı";
                else if (newComment) act = "\"" + card.Title + "\" kartına yorum yaptı";
                else if (newAssignee) act = "\"" + card.Title + "\" kartını " + card.Assignee + " kişisine atadı";
                else act = "\"" + card.Title + "\" kartını güncelledi";
                Commit(act);
            }
        }

        private void NewCardDialog(ColumnData col)
        {
            using (var f = new CardDetailForm(new TaskCard(), _userName, true))
            {
                if (f.ShowDialog(this) != DialogResult.OK) return;
                var t = f.Result;
                t.Created = DateTime.Now;
                col.Cards.Add(t);
                Commit("\"" + t.Title + "\" kartını " + col.Title + " listesinde oluşturdu");
            }
        }

        private void NewCardInFirstColumn()
        {
            var first = Board.Columns.FirstOrDefault();
            if (first == null)
            {
                XtraMessageBox.Show(this, "Önce bir liste ekleyin.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            NewCardDialog(first);
        }

        private void OnQuickAdd(ColumnData col, string title)
        {
            col.Cards.Add(new TaskCard { Title = title, Created = DateTime.Now });
            Commit("\"" + title + "\" kartını " + col.Title + " listesinde oluşturdu");
        }

        private void OnCardDropped(TaskCard card, ColumnData target, int index)
        {
            BeginInvoke(new Action(() => MoveCard(card, target, index)));
        }

        private void MoveCard(TaskCard card, ColumnData target, int index)
        {
            var src = FindColumn(card);
            if (src == null) return;
            int oldIdx = src.Cards.IndexOf(card);
            src.Cards.RemoveAt(oldIdx);
            if (index > target.Cards.Count) index = target.Cards.Count;
            if (index < 0) index = 0;
            target.Cards.Insert(index, card);

            if (src != target)
            {
                bool done = Board.Columns.Count > 1 && Board.Columns.Last() == target;
                Commit(done
                    ? "\"" + card.Title + "\" kartını tamamladı"
                    : "\"" + card.Title + "\" kartını " + target.Title + " listesine taşıdı");
            }
            else Commit();
        }

        private void OnDragMoved(Point screen)
        {
            var p = _scroll.PointToClient(screen);
            int d = 0;
            if (p.X < 70) d = -30;
            else if (p.X > _scroll.Width - 70) d = 30;
            if (d == 0) return;
            try
            {
                int x = Math.Max(0, -_scroll.AutoScrollPosition.X + d);
                _scroll.AutoScrollPosition = new Point(x, -_scroll.AutoScrollPosition.Y);
            }
            catch { }
        }

        // ---------- liste işlemleri ----------

        private void OnColumnCommand(ColumnData col, ColCmd cmd)
        {
            int i = Board.Columns.IndexOf(col);
            if (i < 0) return;

            switch (cmd)
            {
                case ColCmd.AddDetailed:
                    NewCardDialog(col);
                    break;
                case ColCmd.Rename:
                    string name = XtraInputBox.Show("Liste adı:", "Yeniden adlandır", col.Title);
                    if (string.IsNullOrWhiteSpace(name)) return;
                    col.Title = name.Trim();
                    Commit("bir listeyi \"" + col.Title + "\" olarak yeniden adlandırdı");
                    break;
                case ColCmd.MoveLeft:
                    if (i == 0) return;
                    Board.Columns.RemoveAt(i);
                    Board.Columns.Insert(i - 1, col);
                    Commit();
                    break;
                case ColCmd.MoveRight:
                    if (i >= Board.Columns.Count - 1) return;
                    Board.Columns.RemoveAt(i);
                    Board.Columns.Insert(i + 1, col);
                    Commit();
                    break;
                case ColCmd.SortPriority:
                    col.Cards = col.Cards.OrderByDescending(k => (int)k.Priority).ToList();
                    Commit(col.Title + " listesini önceliğe göre sıraladı");
                    break;
                case ColCmd.SortDue:
                    col.Cards = col.Cards.OrderBy(k => k.DueDate ?? DateTime.MaxValue).ToList();
                    Commit(col.Title + " listesini bitiş tarihine göre sıraladı");
                    break;
                case ColCmd.ClearCards:
                    if (col.Cards.Count == 0) return;
                    var r1 = XtraMessageBox.Show(this, col.Cards.Count + " kart silinsin mi?", "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (r1 != DialogResult.Yes) return;
                    int n = col.Cards.Count;
                    col.Cards.Clear();
                    Commit(col.Title + " listesindeki " + n + " kartı sildi");
                    break;
                case ColCmd.Delete:
                    string msg = col.Cards.Count == 0 ? "Bu liste silinsin mi?" : "Bu liste ve içindeki " + col.Cards.Count + " kart silinsin mi?";
                    var r2 = XtraMessageBox.Show(this, msg, "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                    if (r2 != DialogResult.Yes) return;
                    Board.Columns.Remove(col);
                    Commit("\"" + col.Title + "\" listesini sildi");
                    break;
            }
        }

        private void NewColumn()
        {
            string name = XtraInputBox.Show("Liste adı:", "Yeni Liste", "");
            if (string.IsNullOrWhiteSpace(name)) return;
            Board.Columns.Add(new ColumnData { Title = name.Trim() });
            Commit("\"" + name.Trim() + "\" listesini ekledi");
        }

        // ---------- pano işlemleri ----------

        private void NewBoard()
        {
            string name = XtraInputBox.Show("Pano adı:", "Yeni Pano", "");
            if (string.IsNullOrWhiteSpace(name)) return;
            var b = new BoardModel { Name = name.Trim(), ThemeIndex = _ws.Boards.Count % BoardThemes.Back.Length };
            b.Columns.Add(new ColumnData { Title = "Yapılacak" });
            b.Columns.Add(new ColumnData { Title = "Devam Ediyor" });
            b.Columns.Add(new ColumnData { Title = "Tamamlandı" });
            _ws.Boards.Add(b);
            _ws.Active = _ws.Boards.Count - 1;
            Log("panoyu oluşturdu");
            Commit();
        }

        private void RenameBoard(int i)
        {
            if (i < 0 || i >= _ws.Boards.Count) return;
            string name = XtraInputBox.Show("Pano adı:", "Yeniden adlandır", _ws.Boards[i].Name);
            if (string.IsNullOrWhiteSpace(name)) return;
            _ws.Boards[i].Name = name.Trim();
            Commit();
        }

        private void DeleteBoard(int i)
        {
            if (_ws.Boards.Count <= 1)
            {
                XtraMessageBox.Show(this, "En az bir pano bulunmalı.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var r = XtraMessageBox.Show(this, "\"" + _ws.Boards[i].Name + "\" panosu ve tüm kartları silinsin mi?",
                "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) return;
            _ws.Boards.RemoveAt(i);
            _ws.Active = Math.Min(_ws.Active, _ws.Boards.Count - 1);
            Commit();
        }

        // ---------- PDF rapor ----------

        private static string PrioText(Priority p)
        {
            switch (p)
            {
                case Priority.Low: return "Düşük";
                case Priority.Medium: return "Orta";
                case Priority.High: return "Yüksek";
                default: return "Kritik";
            }
        }

        private void ExportPdf(int i)
        {
            if (i < 0 || i >= _ws.Boards.Count) return;
            var board = _ws.Boards[i];

            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "PDF dosyası (*.pdf)|*.pdf";
                dlg.FileName = board.Name + " - Rapor.pdf";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    var table = new System.Data.DataTable();
                    table.Columns.Add("Liste");
                    table.Columns.Add("Kart");
                    table.Columns.Add("Atanan kişi");
                    table.Columns.Add("Öncelik");
                    table.Columns.Add("Bitiş tarihi");
                    table.Columns.Add("Kontrol listesi");
                    table.Columns.Add("Yorum");

                    foreach (var col in board.Columns)
                    {
                        foreach (var c in col.Cards)
                        {
                            int done = c.Checklist.Count(x => x.Done);
                            table.Rows.Add(
                                col.Title,
                                c.Title,
                                c.Assignee,
                                PrioText(c.Priority),
                                c.DueDate.HasValue ? c.DueDate.Value.ToString("dd.MM.yyyy") : "",
                                c.Checklist.Count > 0 ? done + "/" + c.Checklist.Count : "",
                                c.Comments.Count.ToString());
                        }
                    }

                    var grid = new DevExpress.XtraGrid.GridControl();
                    var view = new DevExpress.XtraGrid.Views.Grid.GridView(grid);
                    grid.MainView = view;
                    grid.ViewCollection.Add(view);
                    grid.BindingContext = new BindingContext();
                    grid.DataSource = table;
                    grid.ForceInitialize();
                    view.OptionsView.ColumnAutoWidth = true;
                    view.OptionsPrint.AutoWidth = true;
                    view.OptionsPrint.PrintHeader = true;

                    grid.ExportToPdf(dlg.FileName);

                    Log("\"" + board.Name + "\" panosunun PDF raporunu oluşturdu");
                    Storage.Save(_ws);
                    RefreshAll();

                    XtraMessageBox.Show(this, "PDF rapor oluşturuldu:" + Environment.NewLine + dlg.FileName,
                        "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    XtraMessageBox.Show(this, "PDF oluşturulamadı: " + ex.Message,
                        "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void ShowBoardMenu(int i, Control anchor, Point pt)
        {
            if (i < 0 || i >= _ws.Boards.Count) return;
            var m = new ContextMenuStrip();
            m.Items.Add("Yeniden adlandır", null, (s, e) => RenameBoard(i));

            var colors = new ToolStripMenuItem("Arka plan rengi");
            for (int k = 0; k < BoardThemes.Names.Length; k++)
            {
                int kk = k;
                colors.DropDownItems.Add(BoardThemes.Names[k], null, (s, e) =>
                {
                    _ws.Boards[i].ThemeIndex = kk;
                    Commit();
                });
            }
            m.Items.Add(colors);
            m.Items.Add("PDF rapor oluştur", null, (s, e) => ExportPdf(i));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Panoyu sil", null, (s, e) => DeleteBoard(i));
            m.Show(anchor, pt);
        }
    }

    // ===================== GİRİŞ EKRANI =====================

    public class LoginForm : XtraForm
    {
        private readonly TextEdit _user = new TextEdit();
        private readonly TextEdit _pass = new TextEdit();
        private readonly CheckEdit _show = new CheckEdit();
        private readonly LabelControl _error;
        private readonly SimpleButton _login = new SimpleButton();

        public string UserName { get; private set; }

        // Demo kullanıcılar (ileride veritabanından okunacak)
        private static readonly Dictionary<string, string> Users =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "admin", "1234" },
                { "ayse", "1234" },
                { "mehmet", "1234" }
            };

        public LoginForm()
        {
            Text = "TaskBoard • Giriş";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(420, 490);

            var root = new PanelControl { Dock = DockStyle.Fill, BorderStyle = BorderStyles.NoBorder };
            root.Appearance.BackColor = Theme.BoardBg;
            root.Appearance.Options.UseBackColor = true;
            Controls.Add(root);

            const int x = 50, w = 320;

            var logo = new BadgeControl("T", Theme.Accent, Theme.BoardBg, false, Theme.AppTitle, 44);
            logo.Location = new Point(188, 40);
            root.Controls.Add(logo);

            root.Controls.Add(Lbl("TaskBoard", new Rectangle(0, 98, 420, 30), Theme.AppTitle, Theme.TextMain, true));
            root.Controls.Add(Lbl("Hesabınıza giriş yapın", new Rectangle(0, 130, 420, 20), Theme.Body, Theme.TextMuted, true));

            root.Controls.Add(Lbl("Kullanıcı adı", new Rectangle(x, 188, w, 20), Theme.Small, Theme.TextMuted, false));
            PrepareInput(_user, new Point(x, 210), w);
            root.Controls.Add(_user);

            root.Controls.Add(Lbl("Şifre", new Rectangle(x, 264, w, 20), Theme.Small, Theme.TextMuted, false));
            PrepareInput(_pass, new Point(x, 286), w);
            _pass.Properties.UseSystemPasswordChar = true;
            root.Controls.Add(_pass);

            _show.Location = new Point(x, 336);
            _show.Width = 200;
            _show.Properties.Caption = "Şifreyi göster";
            _show.Properties.Appearance.ForeColor = Theme.TextMuted;
            _show.Properties.Appearance.Options.UseForeColor = true;
            _show.CheckedChanged += (s, e) => _pass.Properties.UseSystemPasswordChar = !_show.Checked;
            root.Controls.Add(_show);

            _error = Lbl("", new Rectangle(x, 364, w, 20), Theme.Small, Theme.Danger, false);
            root.Controls.Add(_error);

            _login.Text = "Giriş Yap";
            _login.Location = new Point(x, 390);
            _login.Size = new Size(w, 44);
            _login.AllowFocus = false;
            _login.LookAndFeel.UseDefaultLookAndFeel = false;
            _login.LookAndFeel.Style = LookAndFeelStyle.UltraFlat;
            _login.Appearance.BackColor = Theme.Accent;
            _login.Appearance.ForeColor = Color.White;
            _login.Appearance.Font = Theme.Button;
            _login.Appearance.Options.UseBackColor = true;
            _login.Appearance.Options.UseForeColor = true;
            _login.Appearance.Options.UseFont = true;
            _login.Click += (s, e) => DoLogin();
            root.Controls.Add(_login);

            root.Controls.Add(Lbl("Demo: admin / 1234", new Rectangle(0, 452, 420, 20), Theme.Small, Theme.TextMuted, true));

            _user.EditValueChanged += (s, e) => _error.Text = "";
            _pass.EditValueChanged += (s, e) => _error.Text = "";
            AcceptButton = _login;
            Shown += (s, e) => _user.Focus();
        }

        private static void PrepareInput(TextEdit t, Point loc, int width)
        {
            t.Properties.AutoHeight = false;
            t.Properties.Appearance.Font = Theme.Input;
            t.Properties.Appearance.Options.UseFont = true;
            t.Location = loc;
            t.Size = new Size(width, 40);
        }

        private static LabelControl Lbl(string text, Rectangle r, Font font, Color color, bool center)
        {
            var l = new LabelControl
            {
                Text = text,
                AutoSizeMode = LabelAutoSizeMode.None,
                Location = r.Location,
                Size = r.Size
            };
            l.Appearance.Font = font;
            l.Appearance.ForeColor = color;
            l.Appearance.Options.UseFont = true;
            l.Appearance.Options.UseForeColor = true;
            if (center) l.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
            return l;
        }

        private void DoLogin()
        {
            string u = (_user.Text ?? "").Trim();
            string p = _pass.Text ?? "";
            string real;

            if (u.Length > 0 && Users.TryGetValue(u, out real) && real == p)
            {
                UserName = char.ToUpper(u[0]) + u.Substring(1);
                DialogResult = DialogResult.OK;
            }
            else
            {
                _error.Text = "Kullanıcı adı veya şifre hatalı.";
                _pass.Text = "";
                _pass.Focus();
            }
        }
    }
}