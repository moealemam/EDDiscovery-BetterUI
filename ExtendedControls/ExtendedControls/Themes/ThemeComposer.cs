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
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ExtendedControls
{
    // A theme is composed of three independent parts:
    //   palette    - the colours (a Theme from ThemeList)
    //   typography - font family/size/style
    //   options    - scrollbar style, button style, tab position/shape, alternate grid rows
    // ThemeComposer combines them, so the user does not need one built-in theme per permutation.

    public class ThemeTypography
    {
        public string Name { get; set; }
        public string FontName { get; set; }
        public float FontSize { get; set; }
        public FontStyle FontStyle { get; set; } = FontStyle.Regular;
    }

    public class ThemeOptions
    {
        public const string ScrollStandard = "Standard", ScrollSkinny = "Skinny", ScrollSkinnyButtons = "Skinny with buttons";

        public string ScrollBars { get; set; } = ScrollSkinny;
        public string ButtonStyle { get; set; } = Theme.ButtonstyleFlat;                  // one of Theme.ButtonStyles
        public string TabPosition { get; set; } = TabAlignment.Top.ToString();            // TabAlignment name
        public string TabShape { get; set; } = null;                                      // TabStyle name, null keeps palette's
        public bool AlternateGridRows { get; set; } = false;
        public bool WindowsFrame { get; set; } = true;                                    // native window frame (needed for Windows snap layouts, FancyZones)

        // read the options currently in force from a theme
        public static ThemeOptions FromTheme(Theme t)
        {
            return new ThemeOptions
            {
                ScrollBars = !t.SkinnyScrollBars ? ScrollStandard : t.SkinnyScrollBarsHaveButtons ? ScrollSkinnyButtons : ScrollSkinny,
                ButtonStyle = t.ButtonStyle,
                TabPosition = t.MainTabControlPosition ?? TabAlignment.Top.ToString(),
                TabShape = t.MainTabControlTabShape,
                AlternateGridRows = t.GridCellAltBack.ToArgb() != t.GridCellBack.ToArgb(),
                WindowsFrame = t.WindowsFrame,
            };
        }
    }

    public static class ThemeComposer
    {
        public static readonly string[] ScrollBarStyles = { ThemeOptions.ScrollStandard, ThemeOptions.ScrollSkinny, ThemeOptions.ScrollSkinnyButtons };
        public static readonly string[] TabPositions = { TabAlignment.Top.ToString(), TabAlignment.Left.ToString(), TabAlignment.Right.ToString() };
        public static readonly string[] TabShapes =
        {
            new TabStyleSquare().Name, new TabStyleRoundedEdge().Name, new TabStyleAngled().Name,
            new TabStyleRoundedButtons().Name, new TabStyleLeftSlant().Name, new TabStyleRightSlant().Name, new TabStyleRail().Name
        };

        // typography presets which are installed on this machine
        public static List<ThemeTypography> Typographies()
        {
            bool windows = Environment.OSVersion.Platform == PlatformID.Win32NT;
            string ui = windows ? "Segoe UI" : "Ubuntu Sans";
            if (!FontHandler.IsFontAvailable(ui))
                ui = windows ? "Microsoft Sans Serif" : "DejaVu Sans";
            string classic = windows ? "Verdana" : "DejaVu Sans";

            var l = new List<ThemeTypography>
            {
                new ThemeTypography { Name = "Compact", FontName = ui, FontSize = 9F },
                new ThemeTypography { Name = "Standard", FontName = ui, FontSize = 10F },
                new ThemeTypography { Name = "Comfortable", FontName = ui, FontSize = 11.5F },
                new ThemeTypography { Name = "Large print", FontName = ui, FontSize = 14F },
            };

            if (FontHandler.IsFontAvailable(classic))
                l.Add(new ThemeTypography { Name = "Classic (" + classic + ")", FontName = classic, FontSize = 10F });
            if (FontHandler.IsFontAvailable("Euro Caps"))
                l.Add(new ThemeTypography { Name = "Elite (Euro Caps)", FontName = "Euro Caps", FontSize = 12F });

            return l;
        }

        // find the typography preset matching a theme's font, null if none (custom)
        public static ThemeTypography MatchTypography(Theme t, List<ThemeTypography> list)
        {
            return list.Find(x => x.FontName == t.FontName && Math.Abs(x.FontSize - t.FontSize) < 0.1f);
        }

        // compose a NEW theme: palette copied, typography and options applied over it. Pass null to keep the palette's own
        public static Theme Compose(Theme palette, ThemeTypography typography, ThemeOptions options, string name = null)
        {
            Theme t = new Theme(palette, name ?? palette.Name);

            if (typography != null)
            {
                t.FontName = typography.FontName;
                t.FontSize = typography.FontSize;
                t.FontStyle = typography.FontStyle;
            }

            if (options != null)
            {
                t.SkinnyScrollBars = options.ScrollBars != ThemeOptions.ScrollStandard;
                t.SkinnyScrollBarsHaveButtons = options.ScrollBars == ThemeOptions.ScrollSkinnyButtons;

                if (options.ButtonStyle != null && Array.IndexOf(Theme.ButtonStyles, options.ButtonStyle) >= 0)
                {
                    t.ButtonStyle = options.ButtonStyle;
                    t.MainTabControlStyle = options.ButtonStyle;
                }

                t.WindowsFrame = options.WindowsFrame;

                if (options.TabPosition != null)
                    t.MainTabControlPosition = options.TabPosition;
                if (options.TabShape != null)
                    t.MainTabControlTabShape = options.TabShape;

                if (options.AlternateGridRows)
                {
                    if (t.GridCellAltBack.ToArgb() == t.GridCellBack.ToArgb())      // only if palette has none
                        t.GridCellAltBack = Blend(t.GridCellBack, t.GridCellText, 0.07f);
                }
                else
                    t.GridCellAltBack = t.GridCellBack;
            }

            return t;
        }

        // blend a towards b by fraction f
        public static Color Blend(Color a, Color b, float f)
        {
            return Color.FromArgb(255, (int)(a.R + (b.R - a.R) * f), (int)(a.G + (b.G - a.G) * f), (int)(a.B + (b.B - a.B) * f));
        }
    }
}
