/*
 * Copyright 2026 EDDiscovery BetterUI contributors
 *
 * Licensed under the Apache License, Version 2.0 (the "License"); you may not use this
 * file except in compliance with the License. You may obtain a copy of the License at
 *
 * http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software distributed under
 * the License is distributed on an "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF
 * ANY KIND, either express or implied. See the License for the specific language
 * governing permissions and limitations under the License.
 */

using BaseUtils;
using EliteDangerousCore.DB;
using ExtendedControls;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace EDDiscovery
{
    // Appearance: one place to pick palette, typography, text size and the visual options independently.
    // Also Ctrl+= / Ctrl+- / Ctrl+0 to change the text size anywhere in the app.

    public partial class EDDiscoveryForm
    {
        private const string TextScaleKey = "ThemeTextScale";
        private const string GridTextScaleKey = "ThemeGridTextScale";
        private const string HeaderAddOnsKey = "HeaderAddOnButtons";

        private const string ShortcutsText =
            "Ctrl+K\tCommand palette: search panels, tabs, actions\r\n" +
            "Ctrl+T\tOpen a panel (palette)\r\n" +
            "Ctrl+1 .. 9\tGo to tab\r\n" +
            "Ctrl+W\tClose current tab\r\n" +
            "Ctrl+B\tCollapse / expand navigation rail\r\n" +
            "Ctrl+=  Ctrl+-  Ctrl+0\tText size larger / smaller / reset\r\n" +
            "Ctrl+Shift+A\tAppearance";
        private static readonly int[] ScalePercents = { 70, 80, 90, 100, 110, 125, 150, 175, 200, 250 };

        // called once the saved theme is loaded, before it is applied
        private void MigrateThemeFrame()
        {
            // one-time: themes saved before BetterUI use the custom frame, which blocks Windows Snap/FancyZones. Move to the Windows frame once; the user can turn it off again in Appearance
            if (!UserDatabase.Instance.GetSetting("BetterUIFrameMigrated2", false))
            {
                UserDatabase.Instance.PutSetting("BetterUIFrameMigrated2", true);
                if (Environment.OSVersion.Platform == PlatformID.Win32NT && !Theme.Current.WindowsFrame)
                {
                    Theme.Current.WindowsFrame = true;
                    SaveThemeToDB(Theme.Current);      // the theme is stored as one JSON setting
                }
            }
        }

        private void InitAppearance()
        {
            ExtTabControl.RailCollapsed = UserDatabase.Instance.GetSetting("NavRailCollapsed", false);
            InitLayoutMode();
            checkForNewReleaseToolStripMenuItem.Visible = false;        // fork: upstream releases are not updates for this build
            Theme.TextScale = LoadScale(TextScaleKey);
            Theme.GridTextScale = LoadScale(GridTextScaleKey);

            var item = new ToolStripMenuItem("Appearance...".Tx()) { ShortcutKeyDisplayString = "Ctrl+Shift+A" };
            item.Click += (s, e) => ShowAppearance();
            bool addonbuttons = UserDatabase.Instance.GetSetting(HeaderAddOnsKey, false);
            buttonExtManageAddOns.Visible = buttonExtEditAddOns.Visible = addonbuttons;     // same functions are in the Add-Ons menu

            var shortcuts = new ToolStripMenuItem("Keyboard shortcuts...".Tx());
            shortcuts.Click += (s, e) => ExtendedControls.MessageBoxTheme.Show(this, ShortcutsText, "Keyboard shortcuts".Tx(), MessageBoxButtons.OK);
            helpToolStripMenuItem.DropDownItems.Insert(0, shortcuts);
            helpToolStripMenuItem.DropDownItems.Insert(1, new ToolStripSeparator());

            var palette = new ToolStripMenuItem("Command palette...".Tx()) { ShortcutKeyDisplayString = "Ctrl+K" };
            palette.Click += (s, e) => ShowCommandPalette("");
            toolsToolStripMenuItem.DropDownItems.Insert(0, palette);
            toolsToolStripMenuItem.DropDownItems.Insert(1, item);
            toolsToolStripMenuItem.DropDownItems.Insert(2, new ToolStripSeparator());
        }

        private static float LoadScale(string key)
        {
            string v = UserDatabase.Instance.GetSetting(key, "1");
            return float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : 1.0f;
        }

        private static void SaveScales()
        {
            UserDatabase.Instance.PutSetting(TextScaleKey, Theme.TextScale.ToString(CultureInfo.InvariantCulture));
            UserDatabase.Instance.PutSetting(GridTextScaleKey, Theme.GridTextScale.ToString(CultureInfo.InvariantCulture));
        }

        // Ctrl+= bigger, Ctrl+- smaller, Ctrl+0 reset, Ctrl+Shift+A appearance dialog
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (TryNavigationKey(keyData))
                return true;

            if (keyData == (Keys.Control | Keys.Oemplus) || keyData == (Keys.Control | Keys.Add))
            {
                ChangeTextScale(Theme.TextScale * 1.1f);
                return true;
            }
            else if (keyData == (Keys.Control | Keys.OemMinus) || keyData == (Keys.Control | Keys.Subtract))
            {
                ChangeTextScale(Theme.TextScale / 1.1f);
                return true;
            }
            else if (keyData == (Keys.Control | Keys.D0) || keyData == (Keys.Control | Keys.NumPad0))
            {
                ChangeTextScale(1.0f);
                return true;
            }
            else if (keyData == (Keys.Control | Keys.Shift | Keys.A))
            {
                ShowAppearance();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        // moved to a monitor with a different DPI: fonts/controls get rescaled, but the main tab control's tab sizes need the theme re-applied
        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            if (IsHandleCreated && Visible && Theme.Current != null)
                BeginInvoke(new Action(() => tabControlMain.ThemeAsMainTab(NavigationThemeForMode(Theme.Current))));     // just the tabs, not a full re-theme
        }

        public void ToggleNavigationRail()
        {
            ExtTabControl.RailCollapsed = !ExtTabControl.RailCollapsed;
            UserDatabase.Instance.PutSetting("NavRailCollapsed", ExtTabControl.RailCollapsed);
            ReapplyThemeLater();
        }

        private void ChangeTextScale(float scale)
        {
            Theme.TextScale = (float)Math.Round(scale, 2);
            SaveScales();
            ReapplyThemeLater();
        }

        // theme change while a tab control event is active can crash, so always defer (see Settings theme combo)
        private void ReapplyThemeLater()
        {
            BeginInvoke(new Action(() => { ApplyTheme(); }));
        }

        private static string PercentText(float scale)
        {
            int pc = (int)Math.Round(scale * 100);
            return pc + "%";
        }

        private static float ParsePercent(string text, float def)
        {
            return int.TryParse((text ?? "").Replace("%", "").Trim(), out int v) ? v / 100.0f : def;
        }

        public void ShowAppearance()
        {
            const string keepcurrent = "Keep current";

            var cur = Theme.Current;
            var typos = ThemeComposer.Typographies();
            var curopts = ThemeOptions.FromTheme(cur);
            var match = ThemeComposer.MatchTypography(cur, typos);

            var palettes = ThemeList.GetThemeNames();
            string curpalette = palettes.Contains(cur.Name) ? cur.Name : keepcurrent;
            palettes.Insert(0, keepcurrent);                           // keep current colours (custom/edited themes)

            var typonames = new List<string> { keepcurrent };
            typonames.AddRange(typos.Select(x => $"{x.Name} - {x.FontName} {x.FontSize}"));

            var scales = ScalePercents.Select(x => x + "%").ToList();
            string curscale = PercentText(Theme.TextScale), curgrid = PercentText(Theme.GridTextScale);
            if (!scales.Contains(curscale)) scales.Add(curscale);
            if (!scales.Contains(curgrid)) scales.Add(curgrid);

            ConfigurableForm frm = new ConfigurableForm();

            int vpos = 24, vspacing = 32;
            Size lsize = new Size(170, 24), csize = new Size(260, 24);
            Point lp = new Point(8, 0);

            void Combo(string label, string name, IEnumerable<string> items, string sel, string tip)
            {
                frm.AddLabelAndEntry(label, lp, ref vpos, vspacing, lsize,
                    new ConfigurableEntryList.Entry(name, sel, new Point(int.MinValue, 0), csize, tip, items));
            }

            Combo("Colours".Tx(), "palette", palettes, curpalette, "Colour palette");
            Combo("Typography".Tx(), "typo", typonames, match != null ? typonames[typos.IndexOf(match) + 1] : keepcurrent, "Font family and base size");
            Combo("Text size".Tx(), "scale", scales, curscale, "Scales all text. Also Ctrl+= / Ctrl+- / Ctrl+0 anywhere");
            Combo("Table text size".Tx(), "gridscale", scales, curgrid, "Extra scaling for data tables only");
            Combo("Scroll bars".Tx(), "scroll", ThemeComposer.ScrollBarStyles, curopts.ScrollBars, "Scroll bar style");
            Combo("Buttons".Tx(), "button", Theme.ButtonStyles, curopts.ButtonStyle, "Button style");
            const string navtop = "Tabs along the top", navleft = "Navigation rail on the left", navright = "Navigation rail on the right";
            bool currail = curopts.TabShape == "Rail";
            string curnav = currail ? (curopts.TabPosition == "Right" ? navright : navleft) : navtop;
            Combo("Navigation".Tx(), "nav", new[] { navtop, navleft, navright }, curnav, "Main navigation layout. Ctrl+B collapses the rail to icons");
            string toptabshape = curopts.TabShape == null || curopts.TabShape == "Rail" ? "Angled" : curopts.TabShape;
            Combo("Tab shape (top tabs)".Tx(), "tabshape", ThemeComposer.TabShapes.Where(x => x != "Rail").ToArray(), toptabshape, "Shape of tabs when along the top");

            Combo("Layout".Tx(), "layout", LayoutChoices, LayoutOverride, "Automatic adapts to narrow and portrait windows");
            frm.Add(new ConfigurableEntryList.Entry("narrowrail", NarrowAutoRail, "Icon rail in narrow windows".Tx(), new Point(8, vpos), new Size(430, 24), "Switch navigation to a compact icon rail when the window is narrow"));
            vpos += vspacing;
            frm.Add(new ConfigurableEntryList.Entry("frame", curopts.WindowsFrame, "Windows window frame (snap, FancyZones)".Tx(), new Point(8, vpos), new Size(430, 24), "Use the standard Windows title bar and borders. Needed for Snap Layouts and PowerToys FancyZones"));
            vpos += vspacing;
            frm.Add(new ConfigurableEntryList.Entry("addons", UserDatabase.Instance.GetSetting(HeaderAddOnsKey, false), "Show add-on buttons in the header".Tx(), new Point(8, vpos), new Size(430, 24), "These are also in the Add-Ons menu"));
            vpos += vspacing;
            frm.Add(new ConfigurableEntryList.Entry("altrows", curopts.AlternateGridRows, "Alternate table row colours".Tx(), new Point(8, vpos), new Size(430, 24), "Shade every other table row"));
            vpos += vspacing;

            string issues = ThemeContrast.Report(cur);
            frm.Add(new ConfigurableEntryList.Entry("contrast", typeof(System.Windows.Forms.Label),
                issues.Length == 0 ? "Current colours: all text meets WCAG AA contrast.".Tx() : "Low contrast in current colours:\r\n".Tx() + issues,
                new Point(8, vpos), new Size(430, issues.Length == 0 ? 24 : 24 + 16 * issues.Split('\n').Length), null));
            vpos += issues.Length == 0 ? 40 : 40 + 16 * issues.Split('\n').Length;

            frm.Add(new ConfigurableEntryList.Entry("reset", typeof(ExtButton), "Reset".Tx(), new Point(8, vpos), new Size(100, 28), "Back to Modern Dark, standard size"));
            frm.AddOK(new Point(250, vpos), "Apply".Tx());
            frm.AddCancel(new Point(350, vpos));
            frm.InstallStandardTriggers();

            bool reset = false;
            frm.Trigger += (name, control, obj) =>
            {
                if (control == "reset")
                {
                    reset = true;
                    frm.ReturnResult(DialogResult.OK);
                }
            };

            // the form sizes itself before per-monitor DPI/font scaling finishes, which can clip the bottom/right (and hide the buttons).
            // once shown, grow it to the nominal layout size times the scale factor that was actually applied
            int nominalw = 470, nominalh = vpos + 28 + 70;
            frm.Shown += (s, e) => frm.BeginInvoke(new Action(() =>
            {
                SizeF f = frm.CurrentAutoScaleFactor();
                Size need = new Size((int)(nominalw * f.Width), (int)(nominalh * f.Height));
                if (frm.ClientSize.Width < need.Width || frm.ClientSize.Height < need.Height)
                    frm.ClientSize = new Size(Math.Max(frm.ClientSize.Width, need.Width), Math.Max(frm.ClientSize.Height, need.Height));
            }));

            if (frm.ShowDialogCentred(this, this.Icon, "Appearance".Tx(), closeicon: true) != DialogResult.OK)
                return;

            Theme result;

            if (reset)
            {
                Theme.TextScale = Theme.GridTextScale = 1.0f;
                ThemeList.SetThemeByName(ThemeList.ModernDarkName);
                result = Theme.Current;
            }
            else
            {
                string palname = frm.Get("palette");
                Theme palette = palname == keepcurrent ? cur : ThemeList.FindTheme(palname) ?? cur;

                string tyname = frm.Get("typo");
                int tyi = typonames.IndexOf(tyname) - 1;
                // when the palette is changed and the font was left alone, the new palette brings its own font (otherwise an old theme's font sticks)
                bool palettechanged = palname != keepcurrent && !palname.Equals(cur.Name, StringComparison.OrdinalIgnoreCase);
                ThemeTypography ty = tyi >= 0 ? typos[tyi]
                                    : palettechanged ? new ThemeTypography { FontName = palette.FontName, FontSize = palette.FontSize, FontStyle = palette.FontStyle }
                                    : new ThemeTypography { FontName = cur.FontName, FontSize = cur.FontSize, FontStyle = cur.FontStyle };

                // same for the window frame: if the user did not touch the checkbox, the palette decides (Modern palettes use the Windows frame)
                bool framechecked = frm.GetBool("frame") ?? true;
                bool frame = (palettechanged && framechecked == curopts.WindowsFrame) ? palette.WindowsFrame : framechecked;

                var opts = new ThemeOptions
                {
                    ScrollBars = frm.Get("scroll"),
                    ButtonStyle = frm.Get("button"),
                    TabPosition = frm.Get("nav") == navleft ? "Left" : frm.Get("nav") == navright ? "Right" : "Top",
                    TabShape = frm.Get("nav") == navtop ? frm.Get("tabshape") : "Rail",
                    AlternateGridRows = frm.GetBool("altrows") ?? false,
                    WindowsFrame = frame,
                };

                Theme.TextScale = ParsePercent(frm.Get("scale"), 1.0f);
                Theme.GridTextScale = ParsePercent(frm.Get("gridscale"), 1.0f);

                result = ThemeComposer.Compose(palette, ty, opts);
                Theme.Current = result;
            }

            SaveScales();

            bool showaddons = reset ? false : frm.GetBool("addons") ?? false;
            UserDatabase.Instance.PutSetting(HeaderAddOnsKey, showaddons);
            buttonExtManageAddOns.Visible = buttonExtEditAddOns.Visible = showaddons;

            SetLayoutPreferences(reset ? LayoutChoices[0] : frm.Get("layout"), reset ? true : frm.GetBool("narrowrail") ?? true);

            ReapplyThemeLater();

            string newissues = ThemeContrast.Report(result);
            if (newissues.Length > 0)
                BeginInvoke(new Action(() => ExtendedControls.MessageBoxTheme.Show(this,
                    "These colour pairs are hard to read (below WCAG AA 4.5:1):\r\n\r\n".Tx() + newissues, "Low contrast".Tx(), MessageBoxButtons.OK)));
        }
    }
}
