using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace HASwapper
{
    public class MainForm : Form
    {
        private Panel topBar, pakStrip, categoryBar, mainCols, panelBottom;
        private Panel panelSource, panelTarget, divider;
        private Label lblTitle, lblSubtitle, lblPakPath, lblStatus, lblCount;
        private Button btnBrowsePak, btnSwap, btnRevert;
        private TextBox txtSourceSearch, txtTargetSearch;
        private FlowLayoutPanel flowSource, flowTarget;
        private Label lblSourceHint, lblTargetHint;
        private Label lblSourceHeader, lblTargetHeader;
        private ProgressBar pbScan;

        private List<CosmeticItem> allCosmetics = new List<CosmeticItem>();
        private HashSet<string> pakIdSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private string pakFilePath = "";
        private string currentCategory = "outfit";
        private CosmeticItem selectedSource = null;
        private CosmeticItem selectedTarget = null;

        private static readonly HttpClient Http = new HttpClient();
        private readonly Dictionary<string, Image> _imgCache = new Dictionary<string, Image>();

        private static readonly Color Bg = Color.FromArgb(6, 6, 10);
        private static readonly Color Surface = Color.FromArgb(11, 11, 18);
        private static readonly Color Card = Color.FromArgb(17, 17, 28);
        private static readonly Color Border = Color.FromArgb(34, 34, 54);
        private static readonly Color Accent = Color.FromArgb(255, 190, 0);
        private static readonly Color Cyan = Color.FromArgb(90, 215, 255);
        private static readonly Color TextMain = Color.FromArgb(220, 220, 250);
        private static readonly Color TextDim = Color.FromArgb(80, 80, 120);
        private static readonly Color Danger = Color.FromArgb(255, 70, 70);
        private static readonly Color Success = Color.FromArgb(60, 220, 120);

        private static Color RarityColor(string r) => (r ?? "").ToLowerInvariant() switch
        {
            "legendary" => Color.FromArgb(255, 180, 25),
            "epic" => Color.FromArgb(180, 70, 255),
            "rare" => Color.FromArgb(45, 150, 255),
            "uncommon" => Color.FromArgb(60, 200, 60),
            _ => Color.FromArgb(70, 70, 100)
        };

        private static readonly Dictionary<string, string> BackendMap = new()
        {
            { "outfit",   "AthenaCharacter" },
            { "backpack", "AthenaBackpack"  },
            { "pickaxe",  "AthenaPickaxe"   },
            { "emote",    "AthenaDance"     },
            { "glider",   "AthenaGlider"    },
        };

        private static readonly (string key, string label)[] Categories =
        {
            ("outfit",   "Outfits"    ),
            ("backpack", "Back Bling" ),
            ("pickaxe",  "Pickaxes"   ),
            ("emote",    "Emotes"     ),
            ("glider",   "Gliders"    ),
        };

        public MainForm()
        {
            Http.DefaultRequestHeaders.UserAgent.ParseAdd(
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) HASwapper/1.0");
            BuildUI();
            LoadCosmetics();
        }

        private void BuildUI()
        {
            SuspendLayout();
            Text = "HA Swapper";
            Size = new Size(1300, 820);
            MinimumSize = new Size(1000, 680);
            BackColor = Bg;
            ForeColor = TextMain;
            Font = new Font("Segoe UI", 9.5f);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;

            BuildTopBar();
            BuildPakStrip();
            BuildCategoryBar();
            BuildColumns();
            BuildBottomBar();

            Controls.Add(mainCols);
            Controls.Add(categoryBar);
            Controls.Add(pakStrip);
            Controls.Add(topBar);
            Controls.Add(panelBottom);
            ResumeLayout(false);
        }

        private void BuildTopBar()
        {
            topBar = new Panel { Dock = DockStyle.Top, Height = 76, BackColor = Surface };
            topBar.Paint += (s, e) =>
            {
                var g = e.Graphics;
                using var ln = new LinearGradientBrush(
                    new Point(0, topBar.Height - 2), new Point(topBar.Width, topBar.Height - 2),
                    Color.FromArgb(200, Accent), Color.FromArgb(0, Accent));
                g.FillRectangle(ln, 0, topBar.Height - 2, topBar.Width, 2);
                using var glow = new LinearGradientBrush(
                    new Point(0, 0), new Point(0, topBar.Height),
                    Color.FromArgb(14, 255, 190, 0), Color.Transparent);
                g.FillRectangle(glow, 0, 0, topBar.Width, topBar.Height);
            };

            lblTitle = new Label
            {
                Text = "HA SWAPPER",
                Font = new Font("Segoe UI Black", 24f, FontStyle.Bold),
                ForeColor = Accent,
                AutoSize = true,
                Location = new Point(22, 10)
            };
            lblSubtitle = new Label
            {
                Text = "Lawin PAK Skin Swapper  ·  Local Use Only",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = TextDim,
                AutoSize = true,
                Location = new Point(25, 50)
            };
            topBar.Controls.AddRange(new Control[] { lblTitle, lblSubtitle });
        }

        private void BuildPakStrip()
        {
            pakStrip = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = Color.FromArgb(9, 9, 15) };
            pakStrip.Paint += (s, e) =>
                e.Graphics.DrawLine(new Pen(Border), 0, pakStrip.Height - 1, pakStrip.Width, pakStrip.Height - 1);

            btnBrowsePak = MakeBtn("Browse PAK", Accent, Color.Black, 140, 34);
            btnBrowsePak.Location = new Point(14, 8);
            btnBrowsePak.Click += BtnBrowsePak_Click;

            lblPakPath = new Label
            {
                Text = "No PAK selected  —  showing all cosmetics from JSON",
                ForeColor = TextDim,
                Font = new Font("Segoe UI", 8.5f),
                AutoSize = false,
                Size = new Size(900, 34),
                Location = new Point(166, 8),
                TextAlign = ContentAlignment.MiddleLeft
            };

            pbScan = new ProgressBar
            {
                Visible = false,
                Size = new Size(200, 3),
                Style = ProgressBarStyle.Marquee,
                MarqueeAnimationSpeed = 20
            };

            pakStrip.Controls.AddRange(new Control[] { btnBrowsePak, lblPakPath, pbScan });
        }

        private void BuildCategoryBar()
        {
            categoryBar = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Surface };
            categoryBar.Paint += (s, e) =>
            {
                e.Graphics.DrawLine(new Pen(Border), 0, 0, categoryBar.Width, 0);
                e.Graphics.DrawLine(new Pen(Border), 0, categoryBar.Height - 1, categoryBar.Width, categoryBar.Height - 1);
            };

            int x = 14;
            foreach (var cat in Categories)
            {
                string key = cat.key;
                bool active = key == currentCategory;

                var btn = new Button
                {
                    Size = new Size(120, 34),
                    Location = new Point(x, 10),
                    BackColor = active ? Color.FromArgb(38, 28, 0) : Color.FromArgb(14, 14, 24),
                    FlatStyle = FlatStyle.Flat,
                    Tag = key,
                    Cursor = Cursors.Hand,
                    Text = cat.label,
                    ForeColor = active ? Accent : TextDim,
                    Font = new Font("Segoe UI Semibold", 8.5f, active ? FontStyle.Bold : FontStyle.Regular),
                    TextAlign = ContentAlignment.MiddleCenter,
                };
                btn.FlatAppearance.BorderSize = 1;
                btn.FlatAppearance.BorderColor = active ? Accent : Border;
                btn.Click += CatBtn_Click;
                categoryBar.Controls.Add(btn);
                x += 128;
            }
        }

        private void BuildColumns()
        {
            mainCols = new Panel { Dock = DockStyle.Fill, BackColor = Bg };

            panelSource = BuildSkinPanel("SOURCE", "Skin you own in this PAK",
                out txtSourceSearch, out flowSource, out lblSourceHint, out lblSourceHeader);
            txtSourceSearch.TextChanged += (s, e) => RefreshSource();

            panelTarget = BuildSkinPanel("TARGET", "Swap destination",
                out txtTargetSearch, out flowTarget, out lblTargetHint, out lblTargetHeader);
            lblTargetHint.Text = "Select a source skin first";
            txtTargetSearch.TextChanged += (s, e) => RefreshTarget();

            divider = new Panel { Width = 1, BackColor = Border };

            mainCols.Controls.Add(divider);
            mainCols.Controls.Add(panelTarget);
            mainCols.Controls.Add(panelSource);
            mainCols.Resize += (s, e) => DoLayout();
        }

        private void BuildBottomBar()
        {
            panelBottom = new Panel { Dock = DockStyle.Bottom, Height = 68, BackColor = Surface };
            panelBottom.Paint += (s, e) =>
            {
                e.Graphics.DrawLine(new Pen(Border), 0, 0, panelBottom.Width, 0);
                using var glow = new LinearGradientBrush(
                    new Point(0, 0), new Point(0, panelBottom.Height),
                    Color.FromArgb(10, 255, 190, 0), Color.Transparent);
                e.Graphics.FillRectangle(glow, 0, 0, panelBottom.Width, panelBottom.Height);
            };

            btnSwap = MakeBtn("SWAP SKINS", Accent, Color.Black, 158, 44);
            btnSwap.Font = new Font("Segoe UI Black", 10f, FontStyle.Bold);
            btnSwap.Location = new Point(16, 12);
            btnSwap.Click += BtnSwap_Click;

            btnRevert = MakeBtn("REVERT", Danger, Color.White, 114, 44);
            btnRevert.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            btnRevert.Location = new Point(184, 12);
            btnRevert.Click += BtnRevert_Click;

            lblStatus = new Label
            {
                Text = "Load a PAK file, then pick source → target skins.",
                ForeColor = TextDim,
                Font = new Font("Segoe UI", 8.5f),
                AutoSize = true,
                Location = new Point(314, 26)
            };

            lblCount = new Label
            {
                Text = "",
                ForeColor = TextDim,
                Font = new Font("Segoe UI", 8f),
                AutoSize = true,
                Anchor = AnchorStyles.Right | AnchorStyles.Top
            };

            panelBottom.Controls.AddRange(new Control[] { btnSwap, btnRevert, lblStatus, lblCount });
            panelBottom.Resize += (s, e) =>
                lblCount.Location = new Point(panelBottom.Width - lblCount.Width - 16, 28);
        }

        private Panel BuildSkinPanel(string heading, string sub,
            out TextBox search, out FlowLayoutPanel flow,
            out Label hint, out Label header)
        {
            var panel = new Panel { BackColor = Bg };

            var hdr = new Label
            {
                Text = heading,
                Font = new Font("Segoe UI Black", 11f, FontStyle.Bold),
                ForeColor = Cyan,
                AutoSize = true,
                Location = new Point(16, 14)
            };
            var subLbl = new Label
            {
                Text = sub,
                Font = new Font("Segoe UI", 8f),
                ForeColor = TextDim,
                AutoSize = true,
                Location = new Point(16, 38)
            };
            var srch = new TextBox
            {
                PlaceholderText = "Search by name or ID…",
                Location = new Point(16, 60),
                Width = 220,
                Height = 30,
                BackColor = Card,
                ForeColor = TextMain,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.5f)
            };
            var lbl = new Label
            {
                Text = "Loading…",
                ForeColor = TextDim,
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Location = new Point(16, 104)
            };
            var flw = new FlowLayoutPanel
            {
                Location = new Point(0, 98),
                AutoScroll = true,
                BackColor = Bg,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(8, 6, 0, 8)
            };

            panel.Controls.AddRange(new Control[] { hdr, subLbl, srch, flw, lbl });
            header = hdr; search = srch; flow = flw; hint = lbl;
            return panel;
        }

        private void DoLayout()
        {
            int half = mainCols.Width / 2;
            int h = mainCols.Height;
            panelSource.SetBounds(0, 0, half - 1, h);
            divider.SetBounds(half - 1, 0, 1, h);
            panelTarget.SetBounds(half, 0, half, h);

            foreach (var p in new[] { panelSource, panelTarget })
            {
                p.Controls.OfType<TextBox>().First().Width = p.Width - 32;
                p.Controls.OfType<FlowLayoutPanel>().First().SetBounds(0, 98, p.Width, h - 98);
            }
        }

        private void LoadCosmetics()
        {
            string jsonPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "cosmetics.json");
            if (!File.Exists(jsonPath))
            {
                SetStatus("cosmetics.json not found next to the exe.", Danger);
                return;
            }

            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(jsonPath));
                JsonElement root = doc.RootElement.ValueKind == JsonValueKind.Array
                    ? doc.RootElement
                    : doc.RootElement.GetProperty("data");

                foreach (JsonElement el in root.EnumerateArray())
                {
                    if (!el.TryGetProperty("id", out var idEl)) continue;
                    string id = idEl.GetString();
                    if (string.IsNullOrWhiteSpace(id)) continue;

                    string backend = "";
                    if (el.TryGetProperty("type", out var typeEl) &&
                        typeEl.TryGetProperty("backendValue", out var backendEl))
                        backend = backendEl.GetString();

                    string rarity = "";
                    if (el.TryGetProperty("rarity", out var rEl) &&
                        rEl.TryGetProperty("value", out var rVal))
                        rarity = rVal.GetString();

                    string icon = "";
                    if (el.TryGetProperty("images", out var imgEl) &&
                        imgEl.TryGetProperty("smallIcon", out var iconEl))
                        icon = iconEl.GetString();

                    allCosmetics.Add(new CosmeticItem
                    {
                        Id = id,
                        Name = Str(el, "name", "Unknown"),
                        Description = Str(el, "description"),
                        Rarity = rarity,
                        BackendType = backend,
                        SmallIcon = icon,
                    });
                }

                SetStatus($"✓ Loaded {allCosmetics.Count:N0} cosmetics.", Success);
                RefreshSource();
            }
            catch (Exception ex)
            {
                SetStatus($"JSON error: {ex.Message}", Danger);
            }
        }

        private static string Str(JsonElement el, string k, string def = "")
            => el.TryGetProperty(k, out var v) ? (v.GetString() ?? def) : def;

        private void ParsePakIds(string pakPath)
        {
            pakIdSet.Clear();

            byte[] rawBytes = File.ReadAllBytes(pakPath);

            var sb = new StringBuilder(rawBytes.Length);
            foreach (byte b in rawBytes)
            {
                if (b >= 32 && b <= 126) sb.Append((char)b);
                else if (sb.Length > 0) sb.Append(' ');
            }

            var matches = System.Text.RegularExpressions.Regex.Matches(
                sb.ToString(),
                @"(CID_|BID_|EID_|Pickaxe_|Backpack_|Glider_)[A-Za-z0-9_]+"
            );

            foreach (System.Text.RegularExpressions.Match m in matches)
                pakIdSet.Add(m.Value);

            lblCount.Text = $"Found {pakIdSet.Count} IDs in PAK";
            lblCount.Location = new Point(panelBottom.Width - lblCount.Width - 16, 28);
            SetStatus($"✓ Found {pakIdSet.Count} IDs in PAK", Success);
        }

        private bool IdInPak(string jsonId)
        {
            foreach (var p in pakIdSet)
                if (p.Equals(jsonId, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private List<CosmeticItem> GetCategoryItems()
        {
            if (!BackendMap.TryGetValue(currentCategory, out string backend))
                return new List<CosmeticItem>();

            return allCosmetics
                .Where(c => string.Equals(c.BackendType, backend, StringComparison.OrdinalIgnoreCase))
                .Where(c => IdInPak(c.Id))
                .ToList();
        }

        private void RefreshSource()
        {
            selectedSource = null;
            selectedTarget = null;

            string q = txtSourceSearch.Text.Trim();
            var items = GetCategoryItems().Where(c => Matches(c, q)).OrderBy(c => c.Name).ToList();

            PopulateFlow(flowSource, items, true);

            lblSourceHint.Text = pakIdSet.Count > 0
                ? "No matching cosmetics found in this PAK for this category."
                : "No cosmetics found — check cosmetics.json.";
            lblSourceHint.Visible = items.Count == 0;

            lblCount.Text = $"{items.Count:N0} source  |  — target";
            lblCount.Location = new Point(panelBottom.Width - lblCount.Width - 16, 28);

            ClearFlow(flowTarget);
            lblTargetHint.Text = "Select a source skin first";
            lblTargetHint.Visible = true;
        }

        private void RefreshTarget()
        {
            if (selectedSource == null) return;

            string q = txtTargetSearch.Text.Trim();
            var items = GetCategoryItems()
                .Where(c =>
                    c.Id.Length == selectedSource.Id.Length &&
                    !c.Id.Equals(selectedSource.Id, StringComparison.OrdinalIgnoreCase) &&
                    Matches(c, q))
                .OrderBy(c => c.Name).ToList();

            PopulateFlow(flowTarget, items, false);

            lblTargetHint.Text = $"No compatible skins (ID length must match: {selectedSource.Id.Length} chars).";
            lblTargetHint.Visible = items.Count == 0;

            lblCount.Text = lblCount.Text.Replace("— target", $"{items.Count:N0} target");
            lblCount.Location = new Point(panelBottom.Width - lblCount.Width - 16, 28);
        }

        private static bool Matches(CosmeticItem c, string q)
            => string.IsNullOrEmpty(q)
            || c.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
            || c.Id.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;

        private void PopulateFlow(FlowLayoutPanel flow, List<CosmeticItem> items, bool isSource)
        {
            flow.SuspendLayout();
            ClearFlow(flow);
            foreach (var item in items) flow.Controls.Add(BuildCard(item, isSource));
            flow.ResumeLayout();
        }

        private void ClearFlow(FlowLayoutPanel flow)
        {
            var old = flow.Controls.Cast<Control>().ToList();
            flow.Controls.Clear();
            foreach (var c in old) c.Dispose();
        }

        private Panel BuildCard(CosmeticItem item, bool isSource)
        {
            Color rc = RarityColor(item.Rarity);

            var p = new Panel
            {
                Size = new Size(128, 168),
                BackColor = Card,
                Cursor = Cursors.Hand,
                Margin = new Padding(5, 5, 0, 0),
                Tag = item
            };

            p.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                bool sel = isSource ? ReferenceEquals(selectedSource, item)
                                    : ReferenceEquals(selectedTarget, item);

                using var rarBr = new LinearGradientBrush(new Rectangle(0, 0, p.Width, 4),
                    rc, Color.FromArgb(0, rc), LinearGradientMode.Horizontal);
                g.FillRectangle(rarBr, 0, 0, p.Width, 4);

                if (sel)
                {
                    g.FillRectangle(new SolidBrush(Color.FromArgb(40, Accent)), 0, 0, p.Width, p.Height);
                    using var selPen = new Pen(Accent, 1.5f);
                    g.DrawRectangle(selPen, 1, 1, p.Width - 3, p.Height - 3);
                }
                else
                {
                    using var bPen = new Pen(Border, 1);
                    g.DrawRectangle(bPen, 0, 0, p.Width - 1, p.Height - 1);
                }
            };

            var pic = new PictureBox
            {
                Size = new Size(114, 114),
                Location = new Point(7, 8),
                BackColor = Color.FromArgb(10, 10, 18),
                SizeMode = PictureBoxSizeMode.Zoom,
                Cursor = Cursors.Hand
            };

            pic.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var dot = new SolidBrush(rc);
                e.Graphics.FillEllipse(dot, pic.Width - 12, 3, 8, 8);
            };

            LoadImageAsync(item.SmallIcon, pic);

            var lbl = new Label
            {
                Text = item.Name,
                Font = new Font("Segoe UI", 7.5f),
                ForeColor = TextMain,
                Size = new Size(114, 36),
                Location = new Point(7, 126),
                TextAlign = ContentAlignment.TopCenter,
                AutoEllipsis = true
            };

            p.Controls.AddRange(new Control[] { pic, lbl });

            Action onClick = () =>
            {
                if (isSource)
                {
                    selectedSource = item;
                    selectedTarget = null;
                    foreach (Control c in flowSource.Controls) c.Invalidate();
                    RefreshTarget();
                    SetStatus($"Source: {item.Name}  ({item.Id})  —  now pick a target.", Cyan);
                }
                else
                {
                    selectedTarget = item;
                    foreach (Control c in flowTarget.Controls) c.Invalidate();
                    SetStatus($"Ready: {selectedSource?.Name} ⇄ {item.Name}  —  press SWAP SKINS.", Accent);
                }
            };

            p.Click += (s, e) => onClick();
            pic.Click += (s, e) => onClick();
            lbl.Click += (s, e) => onClick();
            return p;
        }

        private void LoadImageAsync(string url, PictureBox target)
        {
            if (string.IsNullOrWhiteSpace(url)) return;

            lock (_imgCache)
            {
                if (_imgCache.TryGetValue(url, out Image cached))
                { target.Image = cached; return; }
            }

            Task.Run(async () =>
            {
                try
                {
                    byte[] bytes = await Http.GetByteArrayAsync(url).ConfigureAwait(false);
                    Image copy;
                    using (var ms = new MemoryStream(bytes))
                    using (var raw = Image.FromStream(ms))
                        copy = new Bitmap(raw);

                    lock (_imgCache) _imgCache.TryAdd(url, copy);

                    if (!target.IsDisposed)
                        target.BeginInvoke(new Action(() =>
                        {
                            if (!target.IsDisposed) target.Image = copy;
                        }));
                }
                catch { }
            });
        }

        private void CatBtn_Click(object sender, EventArgs e)
        {
            currentCategory = (string)((Button)sender).Tag;
            selectedSource = null;
            selectedTarget = null;

            foreach (Button b in categoryBar.Controls.OfType<Button>())
            {
                bool active = (string)b.Tag == currentCategory;
                b.BackColor = active ? Color.FromArgb(38, 28, 0) : Color.FromArgb(14, 14, 24);
                b.ForeColor = active ? Accent : TextDim;
                b.Font = new Font("Segoe UI Semibold", 8.5f, active ? FontStyle.Bold : FontStyle.Regular);
                b.FlatAppearance.BorderColor = active ? Accent : Border;
            }
            RefreshSource();
        }

        private void BtnBrowsePak_Click(object sender, EventArgs e)
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Select your Fortnite PAK file",
                Filter = "PAK files (*.pak)|*.pak|All files (*.*)|*.*"
            };
            if (dlg.ShowDialog() != DialogResult.OK) return;

            pakFilePath = dlg.FileName;
            lblPakPath.Text = pakFilePath;
            lblPakPath.ForeColor = Success;
            pbScan.Visible = true;
            pbScan.Location = new Point(162, pakStrip.Height - 5);
            SetStatus("Scanning PAK for cosmetic IDs…", Cyan);
            Application.DoEvents();

            ParsePakIds(pakFilePath);
            pbScan.Visible = false;
            selectedSource = null;
            selectedTarget = null;
            RefreshSource();
        }

        private void BtnSwap_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(pakFilePath))
            { SetStatus("Select a PAK file first.", Danger); return; }
            if (selectedSource == null || selectedTarget == null)
            { SetStatus("Select both a source and a target skin.", Danger); return; }

            string src = selectedSource.Name;
            string tgt = selectedTarget.Name;
            string srcId = selectedSource.Id;
            string tgtId = selectedTarget.Id;

            SetStatus($"Swapping {src} ⇄ {tgt}…", Cyan);
            Application.DoEvents();
            try
            {
                PakSwapper.SwapBidirectional(pakFilePath, srcId, tgtId);
                SetStatus($"✓  Swapped: {src} ⇄ {tgt}", Success);
                ParsePakIds(pakFilePath);
                RefreshSource();
                RefreshTarget();
            }
            catch (Exception ex) { SetStatus($"Swap failed: {ex.Message}", Danger); }
        }

        private void BtnRevert_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(pakFilePath)) { SetStatus("No PAK loaded.", Danger); return; }
            try
            {
                PakSwapper.Revert(pakFilePath);
                SetStatus("✓  Reverted to original backup.", Success);
                ParsePakIds(pakFilePath);
                RefreshSource();
            }
            catch (Exception ex) { SetStatus($"Revert failed: {ex.Message}", Danger); }
        }

        private void SetStatus(string msg, Color col)
        { lblStatus.Text = msg; lblStatus.ForeColor = col; }

        private static Button MakeBtn(string text, Color back, Color fore, int w, int h)
        {
            var b = new Button
            {
                Text = text,
                BackColor = back,
                ForeColor = fore,
                FlatStyle = FlatStyle.Flat,
                Size = new Size(w, h),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                TextAlign = ContentAlignment.MiddleCenter
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }
    }

    public class CosmeticItem
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string Rarity { get; set; }
        public string BackendType { get; set; }
        public string SmallIcon { get; set; }
    }

    public static class PakSwapper
    {
        public static void SwapBidirectional(string pakPath, string idA, string idB)
        {
            // 1. Create backup
            string backup = pakPath + ".haswapper.bak";
            if (!File.Exists(backup))
                File.Copy(pakPath, backup);

            // 2. Read the file
            byte[] data = File.ReadAllBytes(pakPath);

            byte[] bytesA = Encoding.ASCII.GetBytes(idA);
            byte[] bytesB = Encoding.ASCII.GetBytes(idB);

            if (bytesA.Length != bytesB.Length)
                throw new Exception("IDs must have the same length for safe swapping.");

            // Temporary placeholder
            byte[] temp = new byte[bytesA.Length];
            for (int i = 0; i < temp.Length; i++) temp[i] = 0x01;

            // 3. Find all positions of both IDs
            var posA = FindAllBytePositions(data, bytesA);
            var posB = FindAllBytePositions(data, bytesB);

            // 4. Filter: keep positions that are NOT in asset paths
            //    Paths always contain "/Game/" or similar before the ID
            var defA = FilterDefinitionPositions(data, posA, bytesA.Length);
            var defB = FilterDefinitionPositions(data, posB, bytesB.Length);

            int passA = defA.Count;
            int passB = defB.Count;
            int passTemp = 0;

            if (passA == 0 && passB == 0)
                throw new Exception(
                    $"Neither '{idA}' nor '{idB}' found in definition blocks.\n" +
                    $"Check if these IDs exist in this PAK file.");

            // Step 1: idA → temp
            foreach (int offset in defA)
                Buffer.BlockCopy(temp, 0, data, offset, temp.Length);

            // Step 2: idB → idA
            foreach (int offset in defB)
                Buffer.BlockCopy(bytesA, 0, data, offset, bytesA.Length);

            // Step 3: temp → idB (everywhere, safe because 0x01 never appears naturally)
            ReplaceAll(data, temp, bytesB, ref passTemp);

            // 5. Write back
            File.WriteAllBytes(pakPath, data);
        }

        /// <summary>
        /// Finds ALL byte positions of a pattern in data
        /// </summary>
        private static List<int> FindAllBytePositions(byte[] data, byte[] pattern)
        {
            var positions = new List<int>();
            for (int i = 0; i <= data.Length - pattern.Length; i++)
            {
                bool match = true;
                for (int j = 0; j < pattern.Length; j++)
                    if (data[i + j] != pattern[j]) { match = false; break; }

                if (match)
                {
                    positions.Add(i);
                    i += pattern.Length - 1; // skip overlapping
                }
            }
            return positions;
        }

        /// <summary>
        /// Keeps only positions that are NOT preceded by a readable ASCII path.
        /// Path references have "/" within ~80 bytes before the ID.
        /// Definition blocks have binary garbage (non-printable) before the ID.
        /// </summary>
        private static List<int> FilterDefinitionPositions(byte[] data, List<int> positions, int idLen)
        {
            var filtered = new List<int>();

            foreach (int pos in positions)
            {
                // Look backwards up to 100 bytes for a "/Game/" pattern
                bool isInPath = false;
                int scanStart = Math.Max(0, pos - 100);

                for (int i = scanStart; i < pos - 4; i++)
                {
                    // Check for "/Game/" or "/Game" pattern
                    if (data[i] == '/' &&
                        data[i + 1] == 'G' &&
                        data[i + 2] == 'a' &&
                        data[i + 3] == 'm' &&
                        data[i + 4] == 'e')
                    {
                        isInPath = true;
                        break;
                    }
                }

                if (!isInPath)
                    filtered.Add(pos);
            }

            return filtered;
        }

        /// <summary>
        /// Replace all occurrences unconditionally
        /// </summary>
        private static void ReplaceAll(byte[] data, byte[] find, byte[] replace, ref int count)
        {
            for (int i = 0; i <= data.Length - find.Length; i++)
            {
                bool match = true;
                for (int j = 0; j < find.Length; j++)
                    if (data[i + j] != find[j]) { match = false; break; }

                if (match)
                {
                    Buffer.BlockCopy(replace, 0, data, i, replace.Length);
                    count++;
                    i += replace.Length - 1;
                }
            }
        }

        public static void Revert(string pakPath)
        {
            string backup = pakPath + ".haswapper.bak";
            if (!File.Exists(backup))
                throw new Exception("No backup found – PAK has not been swapped yet.");
            File.Copy(backup, pakPath, overwrite: true);
            File.Delete(backup);
        }
    }
}