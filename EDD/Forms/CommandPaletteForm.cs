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

namespace EDDiscovery.Forms
{
    public class PaletteCommand
    {
        public string Title;            // what the user searches and sees
        public string Category;         // e.g. "Open panel", "Pop out", "Go to tab", "Action"
        public string Shortcut;         // optional, display only
        public Image Icon;              // optional
        public Action Run;
    }

    // Quick-search popup (Ctrl+K): type a few letters of any panel, tab or action, Up/Down, Enter.
    public class CommandPaletteForm : Form
    {
        public PaletteCommand Chosen { get; private set; }

        private readonly List<PaletteCommand> all;
        private List<PaletteCommand> shown = new List<PaletteCommand>();
        private readonly TextBox box;
        private readonly ListBox list;
        private readonly Label hint;
        private readonly Theme theme;

        public CommandPaletteForm(IEnumerable<PaletteCommand> commands, string initialtext = "")
        {
            all = commands.ToList();
            theme = Theme.Current;

            Font font = theme.GetFont;
            Color border = theme.ButtonBorderColor.A == 0 ? Color.Gray : theme.ButtonBorderColor;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            BackColor = border;                 // the 1px frame
            Padding = new Padding(1);
            Font = font;

            box = new TextBox
            {
                Dock = DockStyle.Top,
                BorderStyle = BorderStyle.None,
                Font = new Font(font.FontFamily, font.Size * 1.25f),
                BackColor = theme.TextBlockBackColor,
                ForeColor = theme.TextBlockForeColor,
            };

            list = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = font.Height + 10,
                BackColor = theme.GridCellBack,
                ForeColor = theme.GridCellText,
                IntegralHeight = false,
            };

            hint = new Label
            {
                Dock = DockStyle.Bottom,
                Height = font.Height + 8,
                Text = "  Up/Down select   Enter run   Esc close",
                BackColor = theme.Form,
                ForeColor = ThemeComposer.Blend(theme.Form, theme.LabelColor, 0.75f),
                TextAlign = ContentAlignment.MiddleLeft,
            };

            var pad = new Panel { Dock = DockStyle.Top, Height = box.Font.Height + 18, BackColor = theme.TextBlockBackColor, Padding = new Padding(12, 9, 12, 0) };
            pad.Controls.Add(box);

            Controls.Add(list);             // order matters for docking: fill first, then edges
            Controls.Add(hint);
            Controls.Add(pad);

            int w = font.Height * 42, rows = 9;
            ClientSize = new Size(w, pad.Height + rows * list.ItemHeight + hint.Height);

            box.TextChanged += (s, e) => Filter();
            box.KeyDown += Box_KeyDown;
            list.DrawItem += List_DrawItem;
            list.MouseClick += (s, e) => { if (list.IndexFromPoint(e.Location) >= 0) Choose(); };
            Deactivate += (s, e) => { if (Chosen == null && Visible) Close(); };
            Shown += (s, e) => { box.Focus(); box.SelectionStart = box.TextLength; };

            box.Text = initialtext;
            Filter();
        }

        // position near the top centre of the owner
        public void PositionOver(Form owner)
        {
            Location = new Point(owner.Left + (owner.Width - Width) / 2, owner.Top + Math.Min(owner.Height / 8, 120));
            Rectangle wa = Screen.FromControl(owner).WorkingArea;
            Location = new Point(Math.Max(wa.Left, Math.Min(Left, wa.Right - Width)), Math.Max(wa.Top, Math.Min(Top, wa.Bottom - Height)));
        }

        // every word typed must appear in the category or title. Title-prefix matches first
        public static List<PaletteCommand> Match(IEnumerable<PaletteCommand> cmds, string text)
        {
            string[] words = (text ?? "").ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
                return cmds.ToList();

            return cmds.Select(c => new { c, t = c.Title.ToLowerInvariant(), all = (c.Category + " " + c.Title).ToLowerInvariant() })
                       .Where(x => words.All(w => x.all.Contains(w)))
                       .OrderBy(x => x.t.StartsWith(words[0]) ? 0 : x.t.Contains(words[0]) ? 1 : 2)
                       .ThenBy(x => x.t)
                       .Select(x => x.c).ToList();
        }

        private void Filter()
        {
            shown = Match(all, box.Text);
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var c in shown)
                list.Items.Add(c.Title);
            list.EndUpdate();
            if (list.Items.Count > 0)
                list.SelectedIndex = 0;
        }

        private void Box_KeyDown(object sender, KeyEventArgs e)
        {
            int n = list.Items.Count;
            if (e.KeyCode == Keys.Down && n > 0) { list.SelectedIndex = Math.Min(n - 1, list.SelectedIndex + 1); e.Handled = e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Up && n > 0) { list.SelectedIndex = Math.Max(0, list.SelectedIndex - 1); e.Handled = e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.PageDown && n > 0) { list.SelectedIndex = Math.Min(n - 1, list.SelectedIndex + 8); e.Handled = e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.PageUp && n > 0) { list.SelectedIndex = Math.Max(0, list.SelectedIndex - 8); e.Handled = e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Enter) { Choose(); e.Handled = e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Escape) { Close(); e.Handled = e.SuppressKeyPress = true; }
        }

        private void Choose()
        {
            int i = list.SelectedIndex;
            if (i >= 0 && i < shown.Count)
            {
                Chosen = shown[i];
                Close();
            }
        }

        private void List_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= shown.Count)
                return;

            var c = shown[e.Index];
            bool sel = (e.State & DrawItemState.Selected) != 0;
            Color back = sel ? theme.GridHighlightBack : theme.GridCellBack;
            Color fore = sel ? theme.GridCellText : theme.GridCellText;
            Color muted = ThemeComposer.Blend(back, fore, 0.7f);

            using (var bb = new SolidBrush(back))
                e.Graphics.FillRectangle(bb, e.Bounds);

            int x = e.Bounds.X + 10;
            if (c.Icon != null)
            {
                int s = e.Bounds.Height - 8;
                e.Graphics.DrawImage(c.Icon, new Rectangle(x, e.Bounds.Y + 4, s, s));
                x += s + 8;
            }

            var tf = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            string right = string.IsNullOrEmpty(c.Shortcut) ? c.Category : c.Category + "   " + c.Shortcut;
            Size rs = TextRenderer.MeasureText(right, Font);
            var rr = new Rectangle(e.Bounds.Right - rs.Width - 12, e.Bounds.Y, rs.Width + 8, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, right, Font, rr, muted, tf);
            TextRenderer.DrawText(e.Graphics, c.Title, Font, new Rectangle(x, e.Bounds.Y, rr.Left - x - 8, e.Bounds.Height), fore, tf);
        }
    }
}
