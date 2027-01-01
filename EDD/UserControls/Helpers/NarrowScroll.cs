/*
 * BetterUI: lets a panel built from fixed-position controls inside docked bands stay usable when narrow.
 * Below the width its content needs, the panel scrolls horizontally instead of clipping controls.
 */
using System;
using System.Drawing;
using System.Windows.Forms;

namespace EDDiscovery.UserControls
{
    public static class NarrowScroll
    {
        // call after the panel has been laid out and themed (InitialDisplay). Re-measures on font change.
        public static void Apply(ScrollableControl uc)
        {
            Measure(uc);
            uc.FontChanged += (s, e) => uc.BeginInvoke((Action)(() => Measure(uc)));
            uc.SizeChanged += (s, e) => Measure(uc);          // also catches DPI scaling, which does not raise FontChanged
        }

        static void Measure(ScrollableControl uc)
        {
            if (uc.IsDisposed) return;
            int w = 0;
            foreach (Control band in uc.Controls)
            {
                if (band.Dock == DockStyle.Top || band.Dock == DockStyle.Bottom)
                {
                    if (band is TableLayoutPanel || band is FlowLayoutPanel)
                        w = Math.Max(w, band.GetPreferredSize(new Size(0, band.Height)).Width);
                    foreach (Control c in band.Controls)
                        if (c.Visible && c.Dock == DockStyle.None && c.Anchor.HasFlag(AnchorStyles.Left) && !c.Anchor.HasFlag(AnchorStyles.Right))
                            w = Math.Max(w, c.Right + band.Padding.Right + 6);
                }
            }
            uc.AutoScroll = true;
            if (uc.AutoScrollMinSize.Width != w)
                uc.AutoScrollMinSize = new Size(w, 0);
        }
    }
}
