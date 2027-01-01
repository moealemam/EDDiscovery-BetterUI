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

using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace ExtendedControls
{
    // Column priority for a DataGridView: each column is given the minimum grid width (at the standard font) it is worth showing at.
    // When the grid is narrower the column is hidden, and shown again when it widens. Only columns hidden by this class are
    // shown again, so columns the user has hidden themselves stay hidden.

    public class ResponsiveColumns
    {
        private readonly DataGridView dgv;
        private readonly List<KeyValuePair<DataGridViewColumn, int>> rules = new List<KeyValuePair<DataGridViewColumn, int>>();
        private readonly HashSet<DataGridViewColumn> autohidden = new HashSet<DataGridViewColumn>();
        private const int nominalfontheight = 17;      // Segoe UI 10pt at 96 dpi, the reference for the widths given

        public ResponsiveColumns(DataGridView g)
        {
            dgv = g;
            dgv.SizeChanged += (s, e) => Update();
            dgv.FontChanged += (s, e) => Update();
        }

        // hide this column when the grid is narrower than minwidth (nominal pixels)
        public ResponsiveColumns Add(DataGridViewColumn col, int minwidth)
        {
            rules.Add(new KeyValuePair<DataGridViewColumn, int>(col, minwidth));
            return this;
        }

        public void Update()
        {
            if (dgv.IsDisposed || dgv.Width < 1)
                return;

            double scale = Math.Max(0.5, (double)dgv.Font.Height / nominalfontheight);
            int w = dgv.ClientSize.Width;

            foreach (var r in rules)
            {
                bool fits = w >= r.Value * scale;

                if (!fits && r.Key.Visible)
                {
                    r.Key.Visible = false;
                    autohidden.Add(r.Key);
                }
                else if (fits && autohidden.Contains(r.Key))
                {
                    r.Key.Visible = true;
                    autohidden.Remove(r.Key);
                }
            }
        }
    }
}
