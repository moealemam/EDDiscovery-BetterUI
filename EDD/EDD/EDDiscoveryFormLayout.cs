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

using EliteDangerousCore.DB;
using ExtendedControls;
using System;
using System.Windows.Forms;

namespace EDDiscovery
{
    // Responsive layout: Wide (landscape), Compact (narrow) and Vertical (portrait, tall and narrow).
    //   Compact/Vertical: the navigation becomes a collapsed icon rail (optional)
    //   Vertical: every split in the main tabs is transposed, so side by side panels stack
    // Detection uses the client size with hysteresis, or the user can force a mode in Appearance.

    public partial class EDDiscoveryForm
    {
        public enum LayoutModes { Wide, Compact, Vertical }

        public static readonly string[] LayoutChoices = { "Automatic", "Wide", "Compact", "Vertical" };

        private const string LayoutOverrideKey = "LayoutModeOverride";
        private const string NarrowRailKey = "NarrowAutoRail";

        public LayoutModes LayoutMode { get; private set; } = LayoutModes.Wide;
        private string layoutoverride = LayoutChoices[0];
        private bool narrowautorail = false;       // off by default: switching top tabs to a rail recreates the tab control, which takes seconds
        private Timer layouttimer;

        private void InitLayoutMode()
        {
            layoutoverride = UserDatabase.Instance.GetSetting(LayoutOverrideKey, LayoutChoices[0]);
            narrowautorail = UserDatabase.Instance.GetSetting(NarrowRailKey, false);

            // the minimum size is applied in WndProc (WM_GETMINMAXINFO). Setting MinimumSize is not used: WinForms autoscale multiplies it
            // by the font/DPI scale again, which made the window unresizable by FancyZones/Snap with larger fonts

            Shown += (s, e) => BeginInvoke(new Action(() => { if (tabControlMain.TabPages.Count > 0) tabControlMain.RemeasureTabs(); }));     // tabs made before the themed/scaled font was set can be too narrow for it
            layouttimer = new Timer { Interval = 250 };
            layouttimer.Tick += (s, e) => { layouttimer.Stop(); UpdateLayoutMode(); };
            Resize += (s, e) => { if (FormShownOnce && layouttimer != null) { layouttimer.Stop(); layouttimer.Start(); } };      // debounce while dragging
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct MMI { public System.Drawing.Point Reserved, MaxSize, MaxPosition, MinTrack, MaxTrack; }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x0024 && m.LParam != IntPtr.Zero)      // WM_GETMINMAXINFO: narrow windows are supported, but not silly ones
            {
                float dpi = DeviceDpi / 96.0f;
                var mmi = (MMI)System.Runtime.InteropServices.Marshal.PtrToStructure(m.LParam, typeof(MMI));
                mmi.MinTrack = new System.Drawing.Point((int)(420 * dpi), (int)(360 * dpi));
                System.Runtime.InteropServices.Marshal.StructureToPtr(mmi, m.LParam, false);
            }
        }

        public void SetLayoutPreferences(string overridechoice, bool narrowrail)
        {
            layoutoverride = overridechoice;
            narrowautorail = narrowrail;
            UserDatabase.Instance.PutSetting(LayoutOverrideKey, layoutoverride);
            UserDatabase.Instance.PutSetting(NarrowRailKey, narrowautorail);
            UpdateLayoutMode();
        }

        public string LayoutOverride { get { return layoutoverride; } }
        public bool NarrowAutoRail { get { return narrowautorail; } }

        private LayoutModes DetectLayoutMode()
        {
            if (layoutoverride == "Wide") return LayoutModes.Wide;
            if (layoutoverride == "Compact") return LayoutModes.Compact;
            if (layoutoverride == "Vertical") return LayoutModes.Vertical;

            float dpi = DeviceDpi / 96.0f;
            double w = ClientSize.Width, h = Math.Max(1, ClientSize.Height);
            double aspect = w / h;

            bool wasvertical = LayoutMode == LayoutModes.Vertical;
            bool wascompact = LayoutMode != LayoutModes.Wide;

            // stack when the window is portrait, or too narrow for side by side panels
            if (aspect < (wasvertical ? 0.95 : 0.85) || w < (wasvertical ? 760 : 700) * dpi)      // hysteresis so it does not flap at the boundary
                return LayoutModes.Vertical;
            if (w < (wascompact ? 980 : 900) * dpi)
                return LayoutModes.Compact;
            return LayoutModes.Wide;
        }

        public void UpdateLayoutMode()
        {
            if (WindowState == FormWindowState.Minimized)
                return;

            LayoutModes mode = DetectLayoutMode();
            if (mode == LayoutMode)
                return;

            System.Diagnostics.Debug.WriteLine($"Layout mode {LayoutMode} -> {mode} client {ClientSize}");
            LayoutMode = mode;
            ApplyLayoutMode();
        }

        // apply current mode. Safe to call again
        public void ApplyLayoutMode()
        {
            bool vertical = LayoutMode == LayoutModes.Vertical;
            bool narrow = LayoutMode != LayoutModes.Wide;

            var sw = System.Diagnostics.Stopwatch.StartNew();
            foreach (TabPage p in tabControlMain.TabPages)
                (p.Controls.Count > 0 ? p.Controls[0] as UserControls.UserControlContainerSplitter : null)?.SetPortraitLayout(narrow);       // compact windows stack too, side by side columns clip below ~900px
            long tsplit = sw.ElapsedMilliseconds;

            ExtTabControl.RailAutoCollapsed = narrow && narrowautorail;

            // only the navigation changes. A full ApplyTheme re-themes every control in every tab and takes seconds, so do not use it here
            SuspendLayout();
            tabControlMain.SuspendLayout();
            try { tabControlMain.ThemeAsMainTab(NavigationThemeForMode(Theme.Current)); }
            finally { tabControlMain.ResumeLayout(true); ResumeLayout(true); }
            System.Diagnostics.Debug.WriteLine($"Layout {LayoutMode}: splitters {tsplit}ms, total {sw.ElapsedMilliseconds}ms");
        }

        // the theme for the main tab control: in narrow windows use an icon rail, as top tabs do not fit many panels
        private Theme NavigationThemeForMode(Theme t)
        {
            if (LayoutMode == LayoutModes.Wide || !narrowautorail || t.MainTabControlTabShape == "Rail")
                return t;

            var c = new Theme(t);
            c.MainTabControlPosition = System.Windows.Forms.TabAlignment.Left.ToString();
            c.MainTabControlTabShape = "Rail";
            return c;
        }
    }
}
