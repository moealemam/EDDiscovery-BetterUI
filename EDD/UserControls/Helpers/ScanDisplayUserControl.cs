/*
 * Copyright © 2019-2024 EDDiscovery development team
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

using EliteDangerousCore;
using ExtendedControls;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace EDDiscovery.UserControls
{
    public partial class ScanDisplayUserControl : UserControl
    {
        public EliteDangerousCore.StarScan2.SystemDisplay SystemDisplay { get; private set; }

        public Size ImageSize => imagebox.Image?.Size ?? Size.Empty;

        public int WidthAvailable { get { return this.Width - vScrollBarCustom.Width; } }   // available display width

        #region Init
        public ScanDisplayUserControl()
        {
            InitializeComponent();
            SystemDisplay = new EliteDangerousCore.StarScan2.SystemDisplay();
            this.AutoScaleMode = AutoScaleMode.None;            // we are dealing with graphics.. lets turn off dialog scaling.
            rtbNodeInfo.Visible = false;
            toolTip.ShowAlways = true;
            imagebox.ClickElement += ClickElement;
            SystemDisplay.Font = ExtendedControls.Theme.Current?.GetDialogFont ?? Font;
            SystemDisplay.FontUnderlined = ExtendedControls.Theme.Current?.GetScaledFont(1f, underline:true) ?? Font;
            SystemDisplay.FontLarge = ExtendedControls.Theme.Current?.GetFont ?? Font;
        // tbd    SystemDisplay.ContextMenuStripStars = contextMenuStripBodies;
        }

        #endregion

        #region Display

        // draw scannode (may be null), 
        // curmats may be null
        public void DrawSystem(EliteDangerousCore.StarScan2.SystemNode systemnode, List<MaterialCommodityMicroResource> historicmats, 
                                    List<MaterialCommodityMicroResource> curmats,string titletext = null, string[] filter=  null ) 
        {
            HideInfo();
            SystemDisplay.TextBackColor = this.BackColor;
            SystemDisplay.TextForeColor = ExtendedControls.Theme.Current.LabelColor;
            SystemDisplay.DrawSystemRender(imagebox, WidthAvailable, systemnode, historicmats, curmats, titletext, filter);
            imagebox.Render();      // replaces image..
        }

        #endregion

        #region User interaction

        private void ClickElement(object sender, MouseEventArgs e, ExtendedControls.ImageElement.Element i, object tag)
        {
            if (i != null && tag is string)
                ShowInfo((string)tag, i.Bounds.Location.X < panelStars.Width / 2);
            else
                HideInfo();
        }

        private ExtButton infoclose;

        void ShowInfo(string text, bool onright)
        {
            if (infoclose == null)
            {
                infoclose = new ExtButton { Text = "X", Size = new Size(26, 26), Visible = false, TabStop = false };
                infoclose.Click += (s, e) => HideInfo();
                panelStars.Controls.Add(infoclose);
                rtbNodeInfo.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { HideInfo(); e.Handled = true; } };
            }

            rtbNodeInfo.Text = text;
            rtbNodeInfo.Tag = onright;
            rtbNodeInfo.Visible = true;
            rtbNodeInfo.Show();
            rtbNodeInfo.BringToFront();             // it was hidden behind the image, clipping it
            ExtendedControls.Theme.Current?.Apply(infoclose);
            infoclose.Visible = true;
            infoclose.BringToFront();
            PositionInfo();
            rtbNodeInfo.Focus();                    // so Esc closes
        }

        private void panelStars_MouseDown(object sender, MouseEventArgs e)
        {
            HideInfo();
        }

        #endregion

        #region Implementation

        public void HideInfo()
        {
            rtbNodeInfo.Visible = false;
            if (infoclose != null)
                infoclose.Visible = false;
        }
        private void UserControlScan_Resize(object sender, EventArgs e)
        {
           // System.Diagnostics.Debug.WriteLine($"System Display size {Size}");
            PositionInfo();
        }

        void PositionInfo()
        {
            if (rtbNodeInfo.Visible)
            {
                int avail = panelStars.Width - panelStars.ScrollBar.Width - 20;
                int width = Math.Max(Math.Min(panelStars.Width * 7 / 16, avail), Math.Min(avail, Font.Height * 20));     // never wider than the panel, never a sliver

                int x = (rtbNodeInfo.Tag != null && ((bool)rtbNodeInfo.Tag) == true) ? avail + 10 - width : 10;
                int y = Math.Max(0, -panelStars.ScrollOffset) + 4;          // top of what is currently shown
                int maxh = Math.Max(60, panelStars.Height - 20);

                int est = rtbNodeInfo.EstimateVerticalSizeFromText();
                rtbNodeInfo.HideScrollBar = est <= maxh;                    // long reports scroll instead of being cut off
                int h = Math.Min(est, maxh);

                rtbNodeInfo.Location = new Point(Math.Max(0, x), y);
                rtbNodeInfo.Size = new Size(width, h);
                rtbNodeInfo.PerformLayout();

                if (infoclose != null)
                {
                    infoclose.Location = new Point(rtbNodeInfo.Right - infoclose.Width - 2, rtbNodeInfo.Top + 2);
                    infoclose.BringToFront();
                }
            }
        }

        public void SetBackground(Color c)
        {
            panelStars.BackColor = imagebox.BackColor = vScrollBarCustom.SliderColor = vScrollBarCustom.BackColor = c;
        }


        #endregion

        // static as it is used externally to this
        static public int HighValueForm(Form form, int v)
        {
            ConfigurableForm cf = new ConfigurableForm();
            int width = 300;
            int height = 100;

            cf.Add(new ExtendedControls.ConfigurableEntryList.Entry("UC", typeof(ExtendedControls.NumberBoxInt), v.ToStringInvariant(),
                                        new Point(5, 30), new Size(width - 5 - 20, 24), null)
            { NumberBoxLongMinimum = 1, NumberBoxLongMaximum = 1000000000 });

            cf.Add(new ExtendedControls.ConfigurableEntryList.Entry("OK", typeof(ExtendedControls.ExtButton), "OK".Tx(),
                        new Point(width - 20 - 80, height - 40), new Size(80, 24), ""));

            cf.Trigger += (dialogname, controlname, tag) =>
            {
                System.Diagnostics.Debug.WriteLine("control" + controlname);

                if (controlname.Contains("Validity:False"))
                    cf.GetControl("OK").Enabled = false;
                else if (controlname.Contains("Validity:True"))
                    cf.GetControl("OK").Enabled = true;
                else if (controlname == "OK")
                {
                    cf.ReturnResult(DialogResult.OK);
                }
                else if (controlname == "Cancel")
                {
                    cf.ReturnResult(DialogResult.Cancel);
                }
            };

            if (cf.ShowDialogCentred(form, form.Icon, "Set Valuable Minimum".Tx()) == DialogResult.OK)
            {
                return cf.GetInt("UC").Value;
            }
            else
                return int.MinValue;
        }

    }
}

