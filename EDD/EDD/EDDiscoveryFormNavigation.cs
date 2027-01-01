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

using EDDiscovery.Forms;
using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace EDDiscovery
{
    // Keyboard-first navigation: command palette and tab shortcuts.
    //   Ctrl+K        command palette (panels, tabs, actions)
    //   Ctrl+T        command palette pre-filtered to opening a panel
    //   Ctrl+1..9     go to tab N       Ctrl+W  close current tab
    //   Ctrl+Shift+A  Appearance        Ctrl+= / Ctrl+- / Ctrl+0  text size

    public partial class EDDiscoveryForm
    {
        private bool commandpaletteopen = false;

        private bool TryNavigationKey(Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.K)) { ShowCommandPalette(""); return true; }
            if (keyData == (Keys.Control | Keys.B)) { ToggleNavigationRail(); return true; }
            if (keyData == (Keys.Control | Keys.T)) { ShowCommandPalette("open "); return true; }

            if (keyData >= (Keys.Control | Keys.D1) && keyData <= (Keys.Control | Keys.D9))
            {
                int n = (int)(keyData & Keys.KeyCode) - (int)Keys.D1;       // 0..8
                if (n < tabControlMain.TabCount)
                    tabControlMain.SelectedIndex = n;
                return true;
            }

            if (keyData == (Keys.Control | Keys.W))
            {
                CloseCurrentTab();
                return true;
            }

            return false;
        }

        private void CloseCurrentTab()
        {
            int n = tabControlMain.SelectedIndex;
            if (n >= 0 && n < tabControlMain.TabCount && !IsNonRemovableTab(n))
            {
                BeginInvoke(new Action(() => tabControlMain.RemoveTab(n)));     // not from inside the key event
            }
        }

        public List<PaletteCommand> BuildPaletteCommands()
        {
            var l = new List<PaletteCommand>();

            foreach (var pi in PanelInformation.GetUserSelectablePanelInfo(true))
            {
                var info = pi;
                if (!info.PopOutOnly)
                    l.Add(new PaletteCommand { Title = info.Description, Category = info.Group.Length > 0 ? "Open - " + info.Group : "Open panel", Icon = info.TabIcon, Run = () => SelectTabPage(info.PopoutID, true, false) });

                l.Add(new PaletteCommand { Title = info.Description, Category = info.Group.Length > 0 ? "Pop out - " + info.Group : "Pop out", Icon = info.TabIcon, Run = () => PopOuts.PopOut(info.PopoutID) });
            }

            for (int i = 0; i < tabControlMain.TabCount; i++)
            {
                int index = i;
                l.Add(new PaletteCommand
                {
                    Title = tabControlMain.TabPages[i].Text,
                    Category = "Go to tab",
                    Shortcut = i < 9 ? "Ctrl+" + (i + 1) : null,
                    Run = () => tabControlMain.SelectedIndex = index
                });
            }

            l.Add(new PaletteCommand { Title = "Appearance...", Category = "Action", Shortcut = "Ctrl+Shift+A", Run = ShowAppearance });
            l.Add(new PaletteCommand { Title = "Collapse / expand navigation rail", Category = "Action", Shortcut = "Ctrl+B", Run = ToggleNavigationRail });
            l.Add(new PaletteCommand { Title = "Text size: larger", Category = "Action", Shortcut = "Ctrl+=", Run = () => ChangeTextScale(ExtendedControls.Theme.TextScale * 1.1f) });
            l.Add(new PaletteCommand { Title = "Text size: smaller", Category = "Action", Shortcut = "Ctrl+-", Run = () => ChangeTextScale(ExtendedControls.Theme.TextScale / 1.1f) });
            l.Add(new PaletteCommand { Title = "Text size: reset", Category = "Action", Shortcut = "Ctrl+0", Run = () => ChangeTextScale(1.0f) });
            l.Add(new PaletteCommand { Title = "Edit theme colours...", Category = "Action", Run = EditTheme });
            l.Add(new PaletteCommand { Title = "Refresh history", Category = "Action", Run = () => RefreshHistoryAsync() });
            l.Add(new PaletteCommand { Title = "Close current tab", Category = "Action", Shortcut = "Ctrl+W", Run = CloseCurrentTab });

            return l;
        }

        public void ShowCommandPalette(string initialtext)
        {
            if (commandpaletteopen)
                return;

            commandpaletteopen = true;
            var frm = new CommandPaletteForm(BuildPaletteCommands(), initialtext);
            frm.PositionOver(this);
            frm.FormClosed += (s, e) =>
            {
                commandpaletteopen = false;
                var chosen = frm.Chosen;
                if (chosen != null)
                    BeginInvoke(new Action(() => chosen.Run()));        // run after the popup has gone
            };
            frm.Show(this);
        }
    }
}
