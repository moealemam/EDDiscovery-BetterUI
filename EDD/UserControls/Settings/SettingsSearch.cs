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

using ExtendedControls;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace EDDiscovery.UserControls
{
    // Settings: a search box which filters the setting groups, and the groups reflow to fit the panel width
    // (they used to be fixed in 3 columns, which clipped in narrow/vertical windows)
    public partial class Settings
    {
        private ExtTextBox searchbox;
        private Panel searchpanel;
        private int lastreflowwidth = -1;

        private void InitSettingsSearch()
        {
            if (searchpanel != null)
                return;

            searchpanel = new Panel { Dock = DockStyle.Top, Height = Font.Height * 2 + 8 };

            var lab = new System.Windows.Forms.Label { Text = "Search settings".Tx(), AutoSize = true, Location = new Point(8, 10) };
            searchbox = new ExtTextBox { Location = new Point(8, 8), Size = new Size(260, Font.Height + 12) };
            var appearance = new ExtButton { Text = "Appearance...".Tx(), Size = new Size(140, 28) };
            appearance.Click += (s, e) => DiscoveryForm.ShowAppearance();

            searchpanel.Controls.Add(lab);
            searchpanel.Controls.Add(searchbox);
            searchpanel.Controls.Add(appearance);

            Controls.Add(searchpanel);
            extPanelScroll.BringToFront();                 // fill control must be first in z-order so the search panel docks above it

            Theme.Current.ApplyStd(searchpanel);

            // place after theming, as font sizes matter. Theming can leave the composite text box with no height, so set it explicitly
            searchbox.AutoSize = false;
            searchbox.Size = new Size(Math.Max(220, Font.Height * 16), Font.Height + 12);
            lab.Location = new Point(8, (searchpanel.Height - lab.Height) / 2);
            searchbox.Location = new Point(lab.Right + 8, (searchpanel.Height - searchbox.Height) / 2);
            appearance.Location = new Point(searchbox.Right + 16, (searchpanel.Height - appearance.Height) / 2);

            searchbox.TextChanged += (s, e) => ReflowSettingGroups();
            extPanelScroll.SizeChanged += (s, e) =>
            {
                if (extPanelScroll.ClientSize.Width != lastreflowwidth)
                    ReflowSettingGroups();
            };

            ReflowSettingGroups();
        }

        private static void CollectText(Control c, List<string> into)
        {
            if (!string.IsNullOrWhiteSpace(c.Text))
                into.Add(c.Text);
            foreach (Control ch in c.Controls)
                CollectText(ch, into);
        }

        // true if every word typed is in the group title or the text of any control inside it
        private static bool GroupMatches(Control group, string[] words)
        {
            if (words.Length == 0)
                return true;

            var texts = new List<string>();
            CollectText(group, texts);
            string all = string.Join(" ", texts).ToLowerInvariant();
            return words.All(w => all.Contains(w));
        }

        private void ReflowSettingGroups()
        {
            if (extPanelScroll == null || searchbox == null)
                return;

            string[] words = (searchbox.Text ?? "").ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var groups = extPanelScroll.Controls.OfType<ExtGroupBox>().ToList();

            int avail = extPanelScroll.ClientSize.Width - extPanelScroll.ScrollBarWidth - 12;
            lastreflowwidth = extPanelScroll.ClientSize.Width;

            int gap = 6, x = gap, y = gap, rowh = 0;

            extPanelScroll.SuspendLayout();
            foreach (var g in groups)
            {
                bool show = GroupMatches(g, words);
                g.Visible = show;
                if (!show)
                    continue;

                bool fullwidth = ReferenceEquals(g, groupBoxCommanders);      // commanders is sized to the panel width
                if (fullwidth)
                {
                    if (x > gap) { y += rowh + gap; x = gap; rowh = 0; }
                    g.Width = Math.Max(200, avail);
                }
                else if (x > gap && x + g.Width > avail)                      // wrap
                {
                    y += rowh + gap; x = gap; rowh = 0;
                }

                extPanelScroll.ChangeChildLocation(g, new Point(x, y));
                x += g.Width + gap;
                rowh = Math.Max(rowh, g.Height);

                if (fullwidth)
                {
                    y += rowh + gap; x = gap; rowh = 0;
                }
            }
            extPanelScroll.ResumeLayout(true);
        }
    }
}
