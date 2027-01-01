/*
 * BetterUI: Exobiology panel. A card grid of the bodies of the current system, focused on biological signals.
 * Draws its own view from the scan data (StarScan2), it does not use the SystemDisplay renderer.
 */
using EliteDangerousCore;
using EliteDangerousCore.JournalEvents;
using ExtendedControls;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using QuickJSON;
using System.Text;
using System.Windows.Forms;

namespace EDDiscovery.UserControls
{
    public class UserControlExobiology : UserControlCommonBase
    {
        private ExoCards cards;
        private Timer redrawtimer;
        private ISystem shown_system;
        private bool pinned = false;
        private bool useweb = true;

        // EDSM/Spansh bodies are read here and kept in this panel. They are never merged into StarScan2 (FindSystem*(sys, true)):
        // the scan library treats a web scan without parent information as an "old style" scan, and discards every body of the
        // system, including the ones you scanned yourself, as soon as the next journal scan arrives.
        private readonly Dictionary<string, List<JournalScan>> webbodies = new Dictionary<string, List<JournalScan>>(StringComparer.InvariantCultureIgnoreCase);
        private readonly Dictionary<string, DateTime> webasked = new Dictionary<string, DateTime>(StringComparer.InvariantCultureIgnoreCase);

        public UserControlExobiology()
        {
            DBBaseName = "Exobiology";
            cards = new ExoCards { Dock = DockStyle.Fill };
            cards.PinClicked += (s, e) => { pinned = !pinned; PutSetting("Pinned", pinned); if (!pinned) shown_system = null; Rebuild(); };
            cards.WebClicked += (s, e) => { useweb = !useweb; PutSetting("Web", useweb); Rebuild(); };
            Controls.Add(cards);
        }

        protected override void Init()
        {
            pinned = GetSetting("Pinned", false);
            useweb = GetSetting("Web", true);
            redrawtimer = new Timer { Interval = 300 };
            redrawtimer.Tick += (s, e) => { redrawtimer.Stop(); Rebuild(); };
            DiscoveryForm.OnNewEntry += NewEntry;
            DiscoveryForm.OnHistoryChange += HistoryChanged;
        }

        protected override void InitialDisplay()
        {
            Rebuild();
        }

        protected override void Closing()
        {
            DiscoveryForm.OnNewEntry -= NewEntry;
            DiscoveryForm.OnHistoryChange -= HistoryChanged;
            redrawtimer?.Stop();
        }

        private void HistoryChanged() { Rebuild(); }

        private static readonly JournalTypeEnum[] interesting =
        {
            JournalTypeEnum.Scan, JournalTypeEnum.ScanBaryCentre, JournalTypeEnum.FSSBodySignals, JournalTypeEnum.SAASignalsFound,
            JournalTypeEnum.SAAScanComplete, JournalTypeEnum.ScanOrganic, JournalTypeEnum.FSDJump, JournalTypeEnum.Location,
            JournalTypeEnum.CarrierJump, JournalTypeEnum.ApproachBody, JournalTypeEnum.LeaveBody, JournalTypeEnum.Touchdown,
            JournalTypeEnum.Liftoff, JournalTypeEnum.SupercruiseExit, JournalTypeEnum.FSSDiscoveryScan, JournalTypeEnum.FSSAllBodiesFound,
            JournalTypeEnum.CodexEntry
        };

        private void NewEntry(HistoryEntry he)
        {
            if (Array.IndexOf(interesting, he.EntryType) >= 0)
            {
                redrawtimer.Stop();         // bursts (a whole FSS scan) redraw once
                redrawtimer.Start();
            }
        }

        private void Rebuild()
        {
            Build();
            if (useweb && shown_system != null)
                RequestWeb(shown_system);
        }

        // once per system, in the background; a failed lookup is not repeated for a few minutes
        private void RequestWeb(ISystem sys)
        {
            if (webbodies.ContainsKey(sys.Name))
                return;
            if (webasked.TryGetValue(sys.Name, out DateTime when) && (DateTime.UtcNow - when).TotalMinutes < 5)
                return;

            webasked[sys.Name] = DateTime.UtcNow;
            WebLookup(sys);
        }

        private async void WebLookup(ISystem sys)
        {
            List<JournalScan> found;
            try { found = await ExoWeb.Fetch(sys); }
            catch (Exception ex) { System.Diagnostics.Trace.WriteLine("Exobiology web lookup failed " + ex.Message); return; }

            webbodies[sys.Name] = found;
            if (!IsDisposed && shown_system != null && shown_system.Name == sys.Name)
                Build();
        }

        private void Build()
        {
            var last = DiscoveryForm.History.GetLast;
            if (last == null)
            {
                cards.SetData(null, new List<ExoCards.Card>(), "Waiting for a system");
                return;
            }

            if (!pinned || shown_system == null)
                shown_system = last.System;

            var node = DiscoveryForm.History.StarScan2.FindSystemSynchronous(shown_system, false);     // what the journal knows, no web lookup
            cards.WebOn = useweb;
            int? playerbody = (last.System.Name == shown_system.Name && last.Status.HasBodyID) ? last.Status.BodyID : null;

            List<JournalScan> web = null;
            if (useweb)
                webbodies.TryGetValue(shown_system.Name, out web);

            double? playerdist = null;
            if (playerbody.HasValue)
            {
                var pn = node?.FindBody(playerbody.Value);
                playerdist = pn?.DistLS ?? pn?.Scan?.DistanceFromArrivalLS ?? web?.FirstOrDefault(x => x.BodyID == playerbody.Value)?.DistanceFromArrivalLS;
            }

            var list = new List<ExoCards.Card>();
            var webused = new HashSet<JournalScan>();

            if (node != null)
            {
                var bodies = node.Bodies(x => !x.IsBarycentre && !x.IsStar && !x.IsRingOrBelt && x.BeltData == null && !(x.CanonicalNameOrOwnName ?? "").Contains("Belt Cluster") && (x.Scan != null || x.CountBioSignals > 0)).ToList();

                foreach (var b in bodies)
                {
                    var w = FindWeb(web, b);
                    if (w != null) webused.Add(w);
                    list.Add(MakeCard(b, w, playerbody, playerdist));
                }
            }

            if (web != null)                                    // bodies you have not scanned, from EDSM/Spansh
                foreach (var w in web)
                    if (!webused.Contains(w) && w.IsPlanet && !(w.BodyName ?? "").Contains("Belt Cluster"))
                        list.Add(MakeCard(null, w, playerbody, playerdist));

            list.Sort((a, b) => (a.DistStar ?? double.MaxValue).CompareTo(b.DistStar ?? double.MaxValue));      // by distance from the main star

            cards.Pinned = pinned;
            cards.SetData(shown_system.Name, list, list.Count == 0 ? "No bodies scanned yet in this system" : null);
        }

        private static JournalScan FindWeb(List<JournalScan> web, EliteDangerousCore.StarScan2.BodyNode b)
        {
            if (web == null)
                return null;

            int? id = b.BodyID;
            var found = id.HasValue ? web.FirstOrDefault(x => x.BodyID == id) : null;
            if (found != null)
                return found;

            string name = b.CanonicalNameOrOwnName;
            return name == null ? null : web.FirstOrDefault(x => string.Equals(x.BodyName, name, StringComparison.InvariantCultureIgnoreCase));
        }

        // b is what the journal knows of the body (null for a body only known from the web), w is the EDSM/Spansh record (may be null)
        private ExoCards.Card MakeCard(EliteDangerousCore.StarScan2.BodyNode b, JournalScan w, int? playerbody, double? playerdist)
        {
            var c = new ExoCards.Card();
            var sd = b?.Scan ?? w;

            int? bodyid = b != null ? b.BodyID : w.BodyID;
            string fullname = b != null ? (b.CanonicalNameOrOwnName ?? b.OwnName ?? ("Body " + bodyid)) : (w.BodyName ?? ("Body " + bodyid));
            c.Name = fullname;
            if (shown_system != null && c.Name.StartsWith(shown_system.Name, StringComparison.InvariantCultureIgnoreCase) && c.Name.Length > shown_system.Name.Length)
                c.Name = c.Name.Substring(shown_system.Name.Length).Trim();         // the system name is already in the header

            c.Image = sd?.GetImage();
            c.Abv = PlanetAbv(sd?.PlanetTypeText);
            c.Landable = sd != null && sd.IsLandable;
            c.Atmosphere = sd != null && sd.HasAtmosphere;
            c.Mapped = b != null && b.IsMapped;
            c.FromWeb = b == null || b.WebCreatedNode;
            c.Gravity = sd?.nSurfaceGravityG;
            c.Temperature = sd?.nSurfaceTemperature;
            c.Scanned = b?.Scan != null;
            c.DistStar = b?.DistLS ?? (sd != null ? (double?)sd.DistanceFromArrivalLS : null);
            c.IsPlayer = playerbody.HasValue && playerbody == bodyid;
            if (!c.IsPlayer && playerdist.HasValue && c.DistStar.HasValue)
                c.DistPlayer = Math.Abs(c.DistStar.Value - playerdist.Value);

            // the journal is authoritative; the web only fills in the life signals you have not seen yet
            bool journalsignals = b != null && b.CountBioSignals > 0;
            bool websignals = !journalsignals && w != null && w.CountBioSignals > 0;
            c.Signals = journalsignals ? b.CountBioSignals : websignals ? w.CountBioSignals : 0;
            c.SignalsFromWeb = websignals && !c.FromWeb;

            var genuses = journalsignals ? b.Genuses : websignals ? w.Genuses : null;
            var organics = b?.Organics != null ? new List<JournalScanOrganic>(b.Organics) : new List<JournalScanOrganic>();
            var used = new HashSet<string>();

            if (genuses != null)
                foreach (var g in genuses)
                    AddLine(c, g.Genus_Localised, organics, used);

            foreach (var gname in organics.Select(o => o.Genus_Localised ?? o.Genus).Distinct())      // scanned, but the genus list was never seen
                if (gname != null && !used.Contains(gname.ToLowerInvariant()))
                    AddLine(c, gname, organics, used);

            int unknown = c.Signals - c.Lines.Count;
            for (int i = 0; i < unknown; i++)
                c.Lines.Add(new ExoCards.Line { Genus = "Unidentified signal", Pips = 0 });

            c.Info = BodyInfo(fullname, c, sd, organics);
            return c;
        }

        // the short class labels the Scans display shows on its bodies
        private static string PlanetAbv(string type)
        {
            if (string.IsNullOrEmpty(type)) return null;
            string s = type.ToLowerInvariant();
            if (s.Contains("high metal content")) return "HMC";
            if (s.Contains("metal rich") || s.Contains("metal-rich")) return "MR";
            if (s.Contains("rocky ice")) return "R+I";
            if (s.Contains("rocky")) return "R";
            if (s.Contains("icy")) return "I";
            if (s.Contains("earth")) return "ELW";
            if (s.Contains("water giant")) return "WG";
            if (s.Contains("water world")) return "WW";
            if (s.Contains("ammonia world")) return "AW";
            if (s.Contains("water-based life") || s.Contains("water based life")) return "GGWBL";
            if (s.Contains("ammonia-based life") || s.Contains("ammonia based life")) return "GGABL";
            if (s.Contains("helium rich") || s.Contains("helium-rich")) return "HRGG";
            if (s.Contains("helium")) return "HGG";
            if (s.Contains("gas giant"))
            {
                int i = s.IndexOf("class ");
                if (i >= 0) return "GG " + s.Substring(i + 6).Split(' ')[0].ToUpperInvariant();
                return "GG";
            }
            return null;
        }

        private static void AddLine(ExoCards.Card c, string genus, List<JournalScanOrganic> organics, HashSet<string> used)
        {
            if (genus == null) return;
            string key = genus.ToLowerInvariant();
            if (used.Contains(key)) return;
            used.Add(key);

            var mine = organics.Where(o => string.Equals(o.Genus_Localised ?? o.Genus, genus, StringComparison.InvariantCultureIgnoreCase)).ToList();
            int pips = 0;
            string species = null;

            if (mine.Count > 0)
            {
                pips = mine.Any(o => o.ScanType == JournalScanOrganic.ScanTypeEnum.Analyse) ? 3
                     : mine.Any(o => o.ScanType == JournalScanOrganic.ScanTypeEnum.Sample) ? 2 : 1;
                var latest = mine.OrderBy(o => o.EventTimeUTC).Last();
                species = latest.Species_Localised_Short ?? latest.Species_Localised;
            }

            c.Lines.Add(new ExoCards.Line { Genus = genus, Species = species, Pips = pips });
        }

        private static string BodyInfo(string name, ExoCards.Card c, JournalScan sd, List<JournalScanOrganic> organics)
        {
            var sb = new StringBuilder();
            sb.AppendLine(name);

            if (sd != null)
            {
                sb.AppendLine(sd.PlanetTypeText + (sd.IsLandable ? ", landable" : ""));
                sb.AppendLine("Distance from arrival: " + sd.DistanceFromArrivalText);
                if (sd.nSurfaceGravityG.HasValue) sb.AppendLine("Gravity: " + sd.nSurfaceGravityG.Value.ToString("0.00") + " g");
                if (sd.HasAtmosphere) sb.AppendLine("Atmosphere: " + sd.AtmosphereTranslated);
                if (sd.AtmosphericCompositionList.HasChars()) sb.AppendLine("Composition: " + sd.AtmosphericCompositionList);
                if (sd.nSurfaceTemperature.HasValue) sb.AppendLine("Surface temperature: " + sd.nSurfaceTemperature.Value.ToString("0") + " K");
                if (sd.nSurfacePressure.HasValue) sb.AppendLine("Pressure: " + (sd.nSurfacePressure.Value / 101325.0).ToString("0.###") + " atm");
                if (sd.HasMeaningfulVolcanism) sb.AppendLine("Volcanism: " + sd.VolcanismTranslated);
            }

            if (c.FromWeb) sb.AppendLine("Source: EDSM/Spansh web data. You have not scanned or mapped this body.");
            else if (c.SignalsFromWeb) sb.AppendLine("Life signals: EDSM/Spansh web data. You have not mapped this body yet.");
            sb.AppendLine("Biological signals: " + c.Signals);
            if (organics.Count > 0)
                sb.Append(JournalScanOrganic.OrganicListString(organics, 0, false, Environment.NewLine));

            return sb.ToString().TrimEnd();
        }
    }

    // EDSM/Spansh bodies for a system, read the way the scan library reads them but returned to the caller instead of being
    // merged into the shared scan data (see the note in UserControlExobiology). Follows the user's web lookup setting.
    internal static class ExoWeb
    {
        public static async System.Threading.Tasks.Task<List<JournalScan>> Fetch(ISystem sys)
        {
            var lookup = EliteConfigInstance.InstanceConfig.WebLookup;
            bool spansh = lookup == WebExternalDataLookup.Spansh || lookup == WebExternalDataLookup.SpanshThenEDSM || lookup == WebExternalDataLookup.All;
            bool edsm = lookup == WebExternalDataLookup.EDSM || lookup == WebExternalDataLookup.SpanshThenEDSM || lookup == WebExternalDataLookup.All;

            var scans = new List<JournalScan>();

            if (spansh)
            {
                var dump = await EliteDangerousCore.Spansh.SpanshClass.GetSpanshDumpAsync(sys, true, true);
                var tokens = dump != null ? EliteDangerousCore.Spansh.SpanshClass.GetJournalScansJsonsFromDump(dump) : null;
                if (tokens != null)
                    foreach (QuickJSON.JToken t in tokens)
                    {
                        var o = t.Object();
                        if (o != null)
                            scans.Add(new JournalScan(o));
                    }
            }

            if (edsm && (lookup != WebExternalDataLookup.SpanshThenEDSM || scans.Count == 0))      // SpanshThenEDSM: only when Spansh had nothing
            {
                var res = await EliteDangerousCore.EDSM.EDSMClass.GetBodiesListAsync(sys, true);
                if (res?.Bodies != null)
                    foreach (var e in res.Bodies)
                        if (!scans.Any(x => (x.BodyID.HasValue && x.BodyID == e.BodyID) || string.Equals(x.BodyName, e.BodyName, StringComparison.InvariantCultureIgnoreCase)))
                            scans.Add(e);
            }

            return scans;
        }
    }

    // the drawing surface. Own scrolling (wheel + draggable thin bar) so it follows the theme
    public class ExoCards : Control
    {
        public class Line { public string Genus; public string Species; public int Pips; }
        public class Card
        {
            public string Name, Info, Abv;
            public Image Image;
            public bool Landable, Atmosphere, Mapped, Scanned, IsPlayer, FromWeb, SignalsFromWeb;
            public double? Gravity, Temperature;
            public double? DistStar, DistPlayer;
            public int Signals;
            public List<Line> Lines = new List<Line>();
            public Rectangle Bounds;
            public bool Complete => Signals > 0 && Lines.Count > 0 && Lines.All(l => l.Pips == 3);
            public int Done => Lines.Count(l => l.Pips == 3);
        }

        private static Image atmosphereicon;
        private static Image AtmosphereIcon
        {
            get
            {
                if (atmosphereicon == null)
                {
                    var asm = typeof(EDDiscovery.Icons.Controls).Assembly;
                    using (var st = asm.GetManifestResourceStream("EDDiscovery.Icons.Controls.Scan.Bodies.Atmosphere.png"))
                        atmosphereicon = st != null ? Image.FromStream(st) : new Bitmap(1, 1);
                }
                return atmosphereicon;
            }
        }

        public event EventHandler PinClicked;
        public event EventHandler WebClicked;
        public bool Pinned { get; set; }
        public bool WebOn { get; set; }

        private List<Card> cards = new List<Card>();
        private string system, message;
        private int scroll = 0, contentheight = 0;
        private Rectangle scrollthumb, pinrect, webrect, closerect, popuprect;
        private bool draggingthumb; private int dragoffset;
        private Card popup;

        private static readonly Color green = Color.FromArgb(76, 187, 110), amber = Color.FromArgb(232, 170, 45);

        public ExoCards()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
        }

        public void SetData(string systemname, List<Card> list, string msg)
        {
            system = systemname; cards = list ?? new List<Card>(); message = msg; popup = null;
            Relayout(); Invalidate();
        }

        private static Color Blend(Color a, Color b, float t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }
        private Color Fore => ExtendedControls.Theme.Current?.LabelColor ?? ForeColor;
        private Color Back => BackColor;
        private int FH => Font.Height;
        private int Pad => Math.Max(6, FH / 2);

        // header takes FH*4.2 (title + summary + bar)
        private int HeaderHeight => (int)(FH * 4.4);

        private void Relayout()
        {
            int w = Math.Max(100, Width - Pad * 2 - FH);        // leave room for the scroll bar
            int cardmin = FH * 20;
            int cols = Math.Max(1, (w + Pad) / (cardmin + Pad));
            int cw = (w - Pad * (cols - 1)) / cols;

            int y = HeaderHeight, x = 0, col = 0, rowh = 0;
            var row = new List<Card>();

            Action flush = () =>
            {
                foreach (var c in row) c.Bounds = new Rectangle(c.Bounds.X, c.Bounds.Y, c.Bounds.Width, rowh);
                y += rowh + Pad; row.Clear(); rowh = 0; col = 0; x = 0;
            };

            foreach (var c in cards)
            {
                int h = CardHeight(c);
                c.Bounds = new Rectangle(Pad + col * (cw + Pad), y, cw, h);
                rowh = Math.Max(rowh, h);
                row.Add(c);
                col++;
                if (col == cols) flush();
            }
            if (row.Count > 0) flush();

            contentheight = y + Pad;
            scroll = Math.Max(0, Math.Min(scroll, contentheight - Height));
        }

        private int CardHeight(Card c)
        {
            int head = (int)(FH * 4.4f);
            int lines = c.Signals > 0 || c.Lines.Count > 0 ? c.Lines.Count * (int)(FH * 1.5f) + (int)(FH * 0.4f) : (int)(FH * 1.2f);
            return head + lines + Pad;
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); Relayout(); Invalidate(); }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); Relayout(); Invalidate(); }

        protected override void OnPaint(PaintEventArgs pe)
        {
            var g = pe.Graphics;
            g.Clear(Back);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;

            using (var bold = new Font(Font, FontStyle.Bold))
            using (var big = new Font(Font.FontFamily, Font.Size * 1.35f, FontStyle.Bold))
            using (var small = new Font(Font.FontFamily, Font.Size * 0.85f))
            {
                var clip = new Rectangle(0, HeaderHeight - Pad, Width, Height);
                g.SetClip(clip);

                foreach (var c in cards)
                    if (c.Bounds.Bottom - scroll >= 0 && c.Bounds.Top - scroll <= Height)
                        DrawCard(g, c, bold, small);

                g.ResetClip();

                using (var hb = new SolidBrush(Back))               // cards scroll under the header
                    g.FillRectangle(hb, 0, 0, Width, HeaderHeight - Pad);
                DrawHeader(g, big, bold, small);

                if (message != null)
                    TextRenderer.DrawText(g, message, Font, new Rectangle(Pad, HeaderHeight, Width - Pad * 2, FH * 3), Blend(Fore, Back, 0.35f), TextFormatFlags.Left | TextFormatFlags.WordBreak);

                DrawScrollBar(g);
                if (popup != null) DrawPopup(g, bold);
            }
        }

        private void DrawHeader(Graphics g, Font big, Font bold, Font small)
        {
            string title = system ?? "Exobiology";
            TextRenderer.DrawText(g, title, big, new Point(Pad, Pad / 2), Fore, TextFormatFlags.NoPadding);

            int withlife = cards.Count(c => c.Signals > 0);
            int signals = cards.Sum(c => c.Signals);
            int lines = cards.Sum(c => c.Lines.Count(l => l.Pips > 0 || c.Signals > 0));
            int complete = cards.Sum(c => c.Done);
            int total = cards.Sum(c => Math.Max(c.Signals, c.Lines.Count));

            string summary = total == 0 ? "No biological signals found yet" :
                $"{withlife} bod{(withlife == 1 ? "y" : "ies")} with life   {signals} signal{(signals == 1 ? "" : "s")}   {complete} of {total} complete";
            int y2 = Pad / 2 + big.Height + 2;
            TextRenderer.DrawText(g, summary, Font, new Point(Pad, y2), Blend(Fore, Back, 0.25f), TextFormatFlags.NoPadding);

            // pin (keeps the chosen system while you jump)
            string pin = Pinned ? "Pinned" : "Follow";
            var sz = TextRenderer.MeasureText(pin, small);
            pinrect = new Rectangle(Width - sz.Width - Pad * 3 - FH, Pad / 2, sz.Width + Pad, sz.Height + 4);
            using (var pen = new Pen(Blend(Fore, Back, 0.5f)))
                g.DrawRoundedRectangle(pen, pinrect, 4);
            TextRenderer.DrawText(g, pin, small, pinrect, Pinned ? amber : Fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            string web = WebOn ? "Web data: on" : "Web data: off";
            var wsz = TextRenderer.MeasureText(web, small);
            webrect = new Rectangle(pinrect.X - wsz.Width - Pad * 2, pinrect.Y, wsz.Width + Pad, pinrect.Height);
            using (var pen = new Pen(Blend(Fore, Back, 0.5f)))
                g.DrawRoundedRectangle(pen, webrect, 4);
            TextRenderer.DrawText(g, web, small, webrect, WebOn ? Color.FromArgb(90, 162, 255) : Fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            // progress bar
            int by = y2 + FH + 4, bh = Math.Max(5, FH / 3), bw = Width - Pad * 2 - FH;
            using (var b = new SolidBrush(Blend(Back, Fore, 0.15f)))
                g.FillRectangle(b, Pad, by, bw, bh);
            if (total > 0)
                using (var b = new SolidBrush(complete == total ? green : amber))
                    g.FillRectangle(b, Pad, by, (int)(bw * (double)complete / total), bh);
        }

        private void DrawCard(Graphics g, Card c, Font bold, Font small)
        {
            var r = c.Bounds;
            r.Offset(0, -scroll);         // TextRenderer ignores Graphics transforms, so scroll by moving the card
            bool dim = c.Complete, muted = c.Signals == 0 && c.Lines.Count == 0;
            Color cardback = Blend(Back, Fore, muted ? 0.04f : 0.09f);
            float fade = dim ? 0.45f : muted ? 0.35f : 0f;         // blend text towards back
            Color fore = Blend(Fore, Back, fade);

            using (var path = RoundRect(r, 8))
            {
                using (var b = new SolidBrush(cardback)) g.FillPath(b, path);
                Color border = c.IsPlayer ? Color.FromArgb(90, 162, 255) : Blend(Back, Fore, 0.22f);
                using (var pen = new Pen(border, c.IsPlayer ? 2.5f : 1f)) { if (c.FromWeb) pen.DashStyle = DashStyle.Dash; g.DrawPath(pen, path); }
            }

            // body picture, with the same overlays the Scans display uses: blue ring = atmosphere, outer arc = landable
            int isz = (int)(FH * 2.6f);
            var ir = new Rectangle(r.X + Pad, r.Y + Pad - 2, isz, isz);
            var body = Rectangle.Inflate(ir, -isz / 8, -isz / 8);
            if (c.Image != null)
                g.DrawImage(c.Image, body);
            else
                using (var b = new SolidBrush(Blend(Back, Fore, 0.3f))) g.FillEllipse(b, body);

            if (c.Atmosphere)
                g.DrawImage(AtmosphereIcon, Rectangle.Inflate(body, isz / 16, isz / 16));
            if (c.Landable)
                g.DrawImage(EDDiscovery.Icons.Controls.Scan_Bodies_Landable, Rectangle.Inflate(body, isz / 8, isz / 8));

            if (c.Abv != null && c.Image != null)
            {
                using (var f = new Font(Font.FontFamily, Math.Max(7f, body.Width / 3.6f), FontStyle.Bold, GraphicsUnit.Pixel))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    var tr = new RectangleF(body.X - 4, body.Y, body.Width + 8, body.Height);
                    using (var sh = new SolidBrush(Color.FromArgb(200, 0, 0, 0)))
                        g.DrawString(c.Abv, f, sh, new RectangleF(tr.X + 1, tr.Y + 1, tr.Width, tr.Height), sf);
                    using (var tb = new SolidBrush(Color.White))
                        g.DrawString(c.Abv, f, tb, tr, sf);
                }
            }

            // name and distances
            int tx = ir.Right + Pad;
            int tw = r.Right - tx - Pad;
            TextRenderer.DrawText(g, c.Name, bold, new Rectangle(tx, r.Y + Pad - 2, tw, FH + 2), fore, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

            string dist = c.DistStar.HasValue ? Fmt(c.DistStar.Value) : "? ls";
            string second = dist;
            if (c.IsPlayer) second += "   you are here";
            else if (c.DistPlayer.HasValue) second += "   you: ~" + Fmt(c.DistPlayer.Value);
            TextRenderer.DrawText(g, second, Font, new Rectangle(tx, r.Y + Pad + FH, tw, FH + 2), c.IsPlayer ? Color.FromArgb(90, 162, 255) : fore, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

            Color webblue = Color.FromArgb(120, 176, 255);
            string state = c.FromWeb ? "Web data - not mapped by you" : c.Mapped ? "Mapped" : c.Scanned ? "Scanned" : "Signals only";
            if (c.SignalsFromWeb) state += " - life signals from web";
            Color sc = c.FromWeb || c.SignalsFromWeb ? webblue : c.Mapped ? green : Blend(fore, cardback, 0.3f);
            TextRenderer.DrawText(g, state, small, new Rectangle(tx, r.Y + Pad + FH * 2 + 1, tw, FH), sc, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

            var stats = new List<string>();
            if (c.Gravity.HasValue) stats.Add(c.Gravity.Value.ToString("0.00") + " g");
            if (c.Temperature.HasValue) stats.Add(c.Temperature.Value.ToString("0") + " K");
            if (stats.Count > 0)
                TextRenderer.DrawText(g, string.Join("    ", stats), Font, new Rectangle(ir.X, r.Y + Pad + (int)(FH * 3.0f), r.Width - Pad * 2, FH + 2), fore, TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

            // signal count, top right
            if (c.Signals > 0)
            {
                int lsz = (int)(FH * 1.3f);
                string num = c.Signals.ToString();
                var ns = TextRenderer.MeasureText(num, bold);
                var lr = new Rectangle(r.Right - Pad - ns.Width - lsz - 2, r.Y + Pad - 1, lsz, lsz);
                g.DrawImage(EDDiscovery.Icons.Controls.Scan_Bodies_SignalsBio, lr);
                TextRenderer.DrawText(g, num, bold, new Point(lr.Right + 2, r.Y + Pad), c.Complete ? green : amber, TextFormatFlags.NoPadding);
            }

            // signal lines
            int y = r.Y + (int)(FH * 4.4f);
            if (c.Lines.Count == 0)
            {
                TextRenderer.DrawText(g, "no life signals", small, new Point(r.X + Pad, y), Blend(fore, cardback, 0.35f), TextFormatFlags.NoPadding);
                return;
            }

            int lh = (int)(FH * 1.5f);
            foreach (var l in c.Lines)
            {
                int pipd = (int)(FH * 0.7f), pipgap = 4;
                int pipsw = 3 * pipd + 2 * pipgap;
                var pr = new Rectangle(r.Right - Pad - pipsw, y + (lh - pipd) / 2 - 1, pipd, pipd);
                Color pc = l.Pips == 3 ? green : l.Pips > 0 ? amber : Blend(fore, cardback, 0.55f);
                for (int i = 0; i < 3; i++)
                {
                    var one = new Rectangle(pr.X + i * (pipd + pipgap), pr.Y, pipd, pipd);
                    if (i < l.Pips) using (var b = new SolidBrush(pc)) g.FillEllipse(b, one);
                    else using (var pen = new Pen(Blend(fore, cardback, 0.5f), 1.5f)) g.DrawEllipse(pen, one);
                }

                string label = l.Species != null && l.Species.Length > 0 && l.Genus != "Unidentified signal" ? l.Genus + "  " + l.Species : l.Genus;
                int lw = pr.X - (r.X + Pad) - Pad;
                Color lc = l.Pips == 3 ? green : l.Pips > 0 ? Blend(amber, fore, 0.15f) : Blend(fore, cardback, 0.2f);
                TextRenderer.DrawText(g, label, Font, new Rectangle(r.X + Pad, y, lw, lh), lc, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                y += lh;
            }
        }

        private static string Fmt(double ls)
        {
            if (ls >= 1000) return ls.ToString("N0") + " ls";
            if (ls >= 10) return ls.ToString("0") + " ls";
            if (ls >= 0.05) return ls.ToString("0.0#") + " ls";
            return "<0.05 ls";
        }

        private static GraphicsPath RoundRect(Rectangle r, int rad)
        {
            var p = new GraphicsPath(); int d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        private void DrawScrollBar(Graphics g)
        {
            scrollthumb = Rectangle.Empty;
            int view = Height - HeaderHeight;
            if (contentheight <= Height) return;
            int track = Height - HeaderHeight;
            int th = Math.Max(FH * 2, (int)(track * (double)Height / contentheight));
            int ty = HeaderHeight + (int)((track - th) * (double)scroll / Math.Max(1, contentheight - Height));
            scrollthumb = new Rectangle(Width - Math.Max(8, FH / 2) - 2, ty, Math.Max(8, FH / 2), th);
            using (var b = new SolidBrush(Blend(Back, Fore, draggingthumb ? 0.55f : 0.35f)))
                g.FillRectangle(b, scrollthumb);
        }

        private void DrawPopup(Graphics g, Font bold)
        {
            int w = Math.Min(Width - Pad * 2, FH * 30);
            var flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.Left;
            var ts = TextRenderer.MeasureText(g, popup.Info, Font, new Size(w - Pad * 3 - FH, 0), flags);
            int h = Math.Min(Height - Pad * 2, ts.Height + Pad * 2);
            popuprect = new Rectangle((Width - w) / 2, Math.Max(Pad, (Height - h) / 2), w, h);

            using (var path = RoundRect(popuprect, 8))
            {
                using (var b = new SolidBrush(Blend(Back, Fore, 0.13f))) g.FillPath(b, path);
                using (var pen = new Pen(Blend(Back, Fore, 0.55f), 1.5f)) g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, popup.Info, Font, new Rectangle(popuprect.X + Pad, popuprect.Y + Pad, w - Pad * 3 - FH, h - Pad * 2), Fore, flags);

            closerect = new Rectangle(popuprect.Right - FH - Pad, popuprect.Y + Pad, FH, FH);
            using (var pen = new Pen(Fore, 2f))
            {
                g.DrawLine(pen, closerect.X + 3, closerect.Y + 3, closerect.Right - 3, closerect.Bottom - 3);
                g.DrawLine(pen, closerect.Right - 3, closerect.Y + 3, closerect.X + 3, closerect.Bottom - 3);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            scroll = Math.Max(0, Math.Min(Math.Max(0, contentheight - Height), scroll - Math.Sign(e.Delta) * FH * 3));
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();

            if (popup != null)
            {
                popup = null; Invalidate();         // click anywhere closes the details, including on the X
                return;
            }

            if (pinrect.Contains(e.Location)) { PinClicked?.Invoke(this, EventArgs.Empty); return; }
            if (webrect.Contains(e.Location)) { WebClicked?.Invoke(this, EventArgs.Empty); return; }

            if (!scrollthumb.IsEmpty && new Rectangle(scrollthumb.X - 6, HeaderHeight, scrollthumb.Width + 12, Height).Contains(e.Location))
            {
                draggingthumb = true;
                dragoffset = scrollthumb.Contains(e.Location) ? e.Y - scrollthumb.Y : scrollthumb.Height / 2;
                MoveThumb(e.Y);
                return;
            }

            var hit = cards.FirstOrDefault(c => c.Bounds.Contains(e.X, e.Y + scroll));
            if (hit != null && hit.Info != null) { popup = hit; Invalidate(); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (draggingthumb) MoveThumb(e.Y);
            else Cursor = (pinrect.Contains(e.Location) || webrect.Contains(e.Location) || cards.Any(c => c.Bounds.Contains(e.X, e.Y + scroll))) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); draggingthumb = false; Invalidate(); }

        private void MoveThumb(int y)
        {
            int track = Height - HeaderHeight - scrollthumb.Height;
            if (track <= 0) return;
            double f = Math.Max(0, Math.Min(1, (y - dragoffset - HeaderHeight) / (double)track));
            scroll = (int)(f * Math.Max(0, contentheight - Height));
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData) { return keyData == Keys.Escape || base.IsInputKey(keyData); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape && popup != null) { popup = null; Invalidate(); e.Handled = true; }
        }
    }

    internal static class ExoGraphicsExt
    {
        public static void DrawRoundedRectangle(this Graphics g, Pen p, Rectangle r, int rad)
        {
            int d = rad * 2;
            using (var path = new GraphicsPath())
            {
                path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                path.CloseFigure(); g.DrawPath(p, path);
            }
        }
    }
}
