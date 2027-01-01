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
using System.Drawing;

namespace ExtendedControls
{
    // WCAG 2.x contrast checking of the text/background pairs of a theme

    public static class ThemeContrast
    {
        public const double AA = 4.5;           // WCAG AA, normal text

        // relative luminance, WCAG definition
        public static double Luminance(Color c)
        {
            double Lin(byte v) { double s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
            return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
        }

        // contrast ratio, 1..21
        public static double Ratio(Color a, Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            double hi = Math.Max(la, lb), lo = Math.Min(la, lb);
            return (hi + 0.05) / (lo + 0.05);
        }

        public class Issue
        {
            public string Pair { get; set; }
            public double Ratio { get; set; }
            public override string ToString() { return $"{Pair}: {Ratio:0.0}:1"; }
        }

        // returns the pairs which fall below the minimum ratio. Pairs with a transparent (unset) colour are skipped
        public static List<Issue> Check(Theme t, double minratio = AA)
        {
            var pairs = new List<Tuple<string, Color, Color>>
            {
                Tuple.Create("Labels on window", t.LabelColor, t.Form),
                Tuple.Create("Button text", t.ButtonTextColor, t.ButtonBackColor),
                Tuple.Create("Grid header", t.GridBorderText, t.GridBorderBack),
                Tuple.Create("Grid cell", t.GridCellText, t.GridCellBack),
                Tuple.Create("Grid alternate cell", t.GridCellAltText, t.GridCellAltBack),
                Tuple.Create("Text box", t.TextBlockForeColor, t.TextBlockBackColor),
                Tuple.Create("Text box error", t.TextBlockHighlightColor, t.TextBlockBackColor),
                Tuple.Create("Text box success", t.TextBlockSuccessColor, t.TextBlockBackColor),
                Tuple.Create("Menu", t.MenuFore, t.MenuBack),
                Tuple.Create("Menu selected", t.MenuSelectedText, t.MenuSelectedBack),
                Tuple.Create("Group box", t.GroupFore, t.GroupBack[0]),
                Tuple.Create("Tab strip", t.TabStripFore, t.TabStripBack[0]),
                Tuple.Create("Tab control", t.TabControlText, t.TabControlBack[0]),
            };

            var ret = new List<Issue>();
            foreach (var p in pairs)
            {
                if (p.Item2.A == 0 || p.Item3.A == 0)       // unset/transparent, cannot judge
                    continue;
                double r = Ratio(p.Item2, p.Item3);
                if (r < minratio)
                    ret.Add(new Issue { Pair = p.Item1, Ratio = r });
            }
            return ret;
        }

        public static string Report(Theme t, double minratio = AA)
        {
            var issues = Check(t, minratio);
            return issues.Count == 0 ? "" : string.Join("\r\n", issues);
        }
    }
}
