// GOST (ESKD) schematic symbol converter & generator.
// Converts any EasyLib Part into a GOST-compliant symbol while preserving footprint, 3D model, and BOM parameters.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace EasyLib
{
    static class Gost
    {
        public static GostKind DetectKind(Part p)
        {
            if (p == null) return GostKind.Ic;
            string pre = (p.Prefix ?? "").Trim().ToUpperInvariant().TrimEnd('?');
            string text = ((p.Title ?? "") + " " + (p.Desc ?? "") + " " + (p.Footprint ?? "")).ToLowerInvariant();
            int pins = p.Pins.Count;

            if (pre == "R" || pre == "RN") return GostKind.Resistor;
            if (pre == "C" || pre == "CP")
            {
                if (IsPolarizedCap(p, text)) return GostKind.CapacitorPol;
                return GostKind.Capacitor;
            }
            if (pre == "L" || pre == "FB") return GostKind.Inductor;
            if (pre == "D" || pre == "VD" || pre == "LED" || pre == "DZ" || pre == "TVS") return GostKind.Diode;
            if (pre == "Y" || pre == "X" || pre == "ZQ" || pre == "BQ")
            {
                if (Regex.IsMatch(text, @"\b(crystal|resonator|mhz|khz|oscillator|xtal|fc-135|3225)\b"))
                    return GostKind.Crystal;
                if (pre == "X") return GostKind.Connector;
            }
            if (pre == "J" || pre == "P" || pre == "CN" || pre == "CON" || pre == "HDR" || pre == "XP" || pre == "XS")
                return GostKind.Connector;
            if (pre == "Q" || pre == "VT")
            {
                if (IsMosfet(p, text)) return GostKind.TransistorMosfet;
                if (IsBjt(p, text)) return GostKind.TransistorBjt;
            }

            // Fallback by keywords & pin count
            if (pins == 2)
            {
                if (Regex.IsMatch(text, @"\b(resistor|ohm|res-smd|r0402|r0603|r0805|r1206)\b")) return GostKind.Resistor;
                if (Regex.IsMatch(text, @"\b(capacitor|tantalum|electrolytic|mlcc|c0402|c0603|c0805|c1206|uf|pf|nf)\b"))
                    return IsPolarizedCap(p, text) ? GostKind.CapacitorPol : GostKind.Capacitor;
                if (Regex.IsMatch(text, @"\b(inductor|choke|ferrite|bead|uh|mh|ind-smd)\b")) return GostKind.Inductor;
                if (Regex.IsMatch(text, @"\b(diode|zener|schottky|tvs|led|rectifier|sod-|smb|sma)\b")) return GostKind.Diode;
                if (Regex.IsMatch(text, @"\b(crystal|resonator|xtal)\b")) return GostKind.Crystal;
            }
            if (Regex.IsMatch(text, @"\b(header|connector|usb|terminal|socket|receptacle|plug|hdr-)\b"))
                return GostKind.Connector;
            if (Regex.IsMatch(text, @"\b(mosfet|nmos|pmos|n-channel|p-channel)\b"))
                return GostKind.TransistorMosfet;
            if (Regex.IsMatch(text, @"\b(npn|pnp|bjt|transistor)\b") && pins <= 4)
                return GostKind.TransistorBjt;

            return GostKind.Ic;
        }

        static bool IsPolarizedCap(Part p, string text)
        {
            if (Regex.IsMatch(text, @"\b(electrolytic|tantalum|polarized|polar|polymer|alu)\b")) return true;
            foreach (SPin pin in p.Pins)
            {
                string nm = (pin.Name ?? "").Trim();
                if (nm == "+" || nm == "-" || nm.Equals("POS", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        static bool IsMosfet(Part p, string text)
        {
            if (Regex.IsMatch(text, @"\b(mosfet|nmos|pmos|n-ch|p-ch|n-channel|p-channel|powerpak|fet)\b")) return true;
            if (text.Contains("rds(on)") || text.Contains("vdss")) return true;
            bool hasG = false, hasD = false, hasS = false;
            foreach (SPin pin in p.Pins)
            {
                string nm = (pin.Name ?? "").Trim().ToUpperInvariant();
                if (nm == "G" || nm == "GATE") hasG = true;
                if (nm == "D" || nm == "DRAIN" || nm == "D1" || nm == "D2") hasD = true;
                if (nm == "S" || nm == "SOURCE" || nm == "S1" || nm == "S2") hasS = true;
            }
            return hasG && hasD && hasS;
        }

        public static string Diagnose(Part raw, Part gost, GostKind kind)
        {
            if (raw == null || gost == null || raw.NoSymbol) return "";
            List<string> w = new List<string>();
            if (raw.PartCount > 1)
                w.Add("многосекционный символ (" + raw.PartCount + " секций) объединён в 1 блок");
            if (kind == GostKind.TransistorBjt || kind == GostKind.TransistorMosfet)
            {
                bool hasNamed = false;
                foreach (SPin pin in raw.Pins)
                {
                    string nm = (pin.Name ?? "").Trim().ToUpperInvariant();
                    if (nm == "G" || nm == "D" || nm == "S" || nm == "B" || nm == "C" || nm == "E" ||
                        nm == "GATE" || nm == "DRAIN" || nm == "SOURCE" || nm == "BASE" || nm == "COLLECTOR" || nm == "EMITTER")
                    { hasNamed = true; break; }
                }
                if (!hasNamed)
                    w.Add("у транзистора нет имён выводов (G/D/S или B/C/E) — распиновка взята по порядку 1-2-3, проверьте по даташиту");
                if (kind == GostKind.TransistorMosfet && raw.Pins.Count > 8)
                    w.Add("у транзистора >8 выводов — отрисован как микросхема");
            }
            if (kind == GostKind.CapacitorPol && raw.Pins.Count >= 2)
            {
                bool hasPol = false;
                foreach (SPin pin in raw.Pins)
                {
                    string nm = (pin.Name ?? "").Trim();
                    if (nm == "+" || nm == "-" || nm.Equals("POS", StringComparison.OrdinalIgnoreCase) || nm.Equals("A", StringComparison.OrdinalIgnoreCase))
                    { hasPol = true; break; }
                }
                if (!hasPol) w.Add("полярность конденсатора определена по умолчанию (1 = +)");
            }
            if (kind == GostKind.Diode && raw.Pins.Count == 2)
            {
                string n0 = (raw.Pins[0].Name ?? "").Trim().ToUpperInvariant();
                string n1 = (raw.Pins[1].Name ?? "").Trim().ToUpperInvariant();
                if (n0 != "A" && n0 != "K" && n1 != "A" && n1 != "K")
                    w.Add("у диода нет меток A/K — анод принят за вывод 1");
            }
            return string.Join("; ", w.ToArray());
        }

        static bool IsBjt(Part p, string text)
        {
            if (Regex.IsMatch(text, @"\b(npn|pnp|bjt)\b")) return true;
            bool hasB = false, hasC = false, hasE = false;
            foreach (SPin pin in p.Pins)
            {
                string nm = (pin.Name ?? "").Trim().ToUpperInvariant();
                if (nm == "B" || nm == "BASE") hasB = true;
                if (nm == "C" || nm == "COLLECTOR") hasC = true;
                if (nm == "E" || nm == "EMITTER") hasE = true;
            }
            return hasB && hasC && hasE;
        }

        static bool IsAnalogIc(Part p)
        {
            string text = ((p.Title ?? "") + " " + (p.Desc ?? "")).ToLowerInvariant();
            if (Regex.IsMatch(text, @"\b(ldo|regulator|ams1117|lm\d+|tps\d+|opamp|op-amp|amplifier|comparator|dc-dc|buck|boost|converter|ad\d+|ina\d+|lm74700|lp5907)\b"))
                return true;
            foreach (SPin pin in p.Pins)
            {
                string nm = (pin.Name ?? "").Trim().ToUpperInvariant();
                if (nm == "ADJ" || nm == "FB" || nm == "VREF" || nm == "COMP" || nm == "IN+" || nm == "IN-")
                    return true;
            }
            return false;
        }

        public static Part Convert(Part src, GostConfig cfg, GostKind overrideKind)
        {
            if (src == null) return null;
            if (cfg == null) cfg = GostConfig.CreateDefaults();
            GostKind kind = overrideKind == GostKind.Auto ? DetectKind(src) : overrideKind;
            GostRule rule = cfg.RuleFor(kind);

            Part dst = CloneMeta(src, cfg);
            dst.Prefix = ResolvePrefix(kind, rule, src);

            if (src.NoSymbol || src.Pins.Count == 0)
            {
                // Nothing to convert if footprint-only
                dst.Shapes = CloneShapes(src.Shapes);
                dst.Pins = ClonePins(src.Pins);
                return dst;
            }

            int grid = cfg.GridMil > 0 ? cfg.GridMil : 100;

            switch (kind)
            {
                case GostKind.Resistor:
                    BuildResistor(dst, src, rule, grid);
                    break;
                case GostKind.Capacitor:
                case GostKind.CapacitorPol:
                    BuildCapacitor(dst, src, rule, grid, kind == GostKind.CapacitorPol);
                    break;
                case GostKind.Inductor:
                    BuildInductor(dst, src, rule, grid);
                    break;
                case GostKind.Diode:
                    BuildDiode(dst, src, rule, grid);
                    break;
                case GostKind.TransistorBjt:
                    if (src.Pins.Count <= 4) BuildBjt(dst, src, rule, grid);
                    else BuildIc(dst, src, cfg.Ic, grid, kind);
                    break;
                case GostKind.TransistorMosfet:
                    if (src.Pins.Count <= 8) BuildMosfet(dst, src, rule, grid);
                    else BuildIc(dst, src, cfg.Ic, grid, kind);
                    break;
                case GostKind.Crystal:
                    BuildCrystal(dst, src, rule, grid);
                    break;
                case GostKind.Connector:
                    BuildBoxPart(dst, src, rule, grid, true);
                    break;
                default:
                    BuildIc(dst, src, rule, grid, kind);
                    break;
            }

            return dst;
        }

        static string ResolvePrefix(GostKind kind, GostRule rule, Part src)
        {
            string d = (rule.Designator ?? "").Trim();
            if (kind == GostKind.Ic && rule.AutoAnalogPrefix)
            {
                if (d == "DD?" || d == "DA?" || d == "D?")
                    return IsAnalogIc(src) ? "DA?" : "DD?";
            }
            if (kind == GostKind.Diode)
            {
                string text = ((src.Title ?? "") + " " + (src.Desc ?? "")).ToLowerInvariant();
                if (d == "VD?" && Regex.IsMatch(text, @"\b(led|light emitting|светодиод)\b"))
                    return "HL?";
            }
            return d != "" ? d : src.Prefix;
        }

        static Part CloneMeta(Part src, GostConfig cfg)
        {
            Part p = new Part();
            string suffix = cfg.NameSuffix ?? "";
            p.Title = src.Title + (suffix != "" && !src.Title.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? suffix : "");
            p.Prefix = src.Prefix;
            p.Desc = src.Desc;
            p.Footprint = src.Footprint;
            p.FootprintDesc = src.FootprintDesc;
            p.Lcsc = src.Lcsc;
            p.Uuid = src.Uuid;
            p.Author = src.Author;
            p.Official = src.Official;
            p.PartCount = 1;
            p.Params = new Dictionary<string, string>(src.Params);
            p.Info = new Dictionary<string, string>(src.Info);
            p.Shops = new Dictionary<string, ShopResult>(src.Shops);
            p.Pads = src.Pads;
            p.Gfx = src.Gfx;
            p.ModelUuid = src.ModelUuid;
            p.ModelTitle = src.ModelTitle;
            p.ModelRX = src.ModelRX; p.ModelRY = src.ModelRY; p.ModelRZ = src.ModelRZ;
            p.ModelTX = src.ModelTX; p.ModelTY = src.ModelTY; p.ModelTZ = src.ModelTZ;
            p.HasOutline = src.HasOutline;
            p.Source = src.Source;
            p.KiModel = src.KiModel;
            p.StepData = src.StepData;
            p.StepName = src.StepName;
            p.StepPlacement = src.StepPlacement;
            p.NoSymbol = src.NoSymbol;
            return p;
        }

        static List<SShape> CloneShapes(List<SShape> src)
        {
            List<SShape> list = new List<SShape>();
            foreach (SShape s in src)
            {
                SShape c = new SShape
                {
                    Kind = s.Kind, Unit = s.Unit, Fill = s.Fill,
                    R = s.R, R2 = s.R2, A1 = s.A1, A2 = s.A2, Rot = s.Rot, Size = s.Size, Text = s.Text
                };
                foreach (PointD pt in s.Pts) c.Pts.Add(new PointD(pt.X, pt.Y));
                list.Add(c);
            }
            return list;
        }

        static List<SPin> ClonePins(List<SPin> src)
        {
            List<SPin> list = new List<SPin>();
            foreach (SPin p in src)
            {
                list.Add(new SPin
                {
                    Unit = p.Unit, Num = p.Num, Name = p.Name, Elec = p.Elec,
                    X = p.X, Y = p.Y, Orient = p.Orient, Len = p.Len,
                    NameVis = p.NameVis, NumVis = p.NumVis, Dot = p.Dot, Clock = p.Clock, Hidden = p.Hidden
                });
            }
            return list;
        }

        static double SnapHotLen(double bodyEdge, double minPinLen, int grid)
        {
            double target = Math.Ceiling((Math.Abs(bodyEdge) + Math.Max(grid, minPinLen)) / grid) * grid;
            return Math.Max(grid, target - Math.Abs(bodyEdge));
        }

        static void AddLine(Part p, int unit, double x1, double y1, double x2, double y2)
        {
            SShape s = new SShape { Kind = "LINE", Unit = unit };
            s.Pts.Add(new PointD(x1, y1));
            s.Pts.Add(new PointD(x2, y2));
            p.Shapes.Add(s);
        }

        static void AddRect(Part p, int unit, double x1, double y1, double x2, double y2, int fill)
        {
            SShape s = new SShape { Kind = "RECT", Unit = unit, Fill = fill };
            s.Pts.Add(new PointD(x1, y1));
            s.Pts.Add(new PointD(x2, y2));
            p.Shapes.Add(s);
        }

        static void AddPoly(Part p, int unit, int fill, params PointD[] pts)
        {
            SShape s = new SShape { Kind = "POLY", Unit = unit, Fill = fill };
            s.Pts.AddRange(pts);
            p.Shapes.Add(s);
        }

        static void AddCircle(Part p, int unit, double cx, double cy, double r, int fill)
        {
            SShape s = new SShape { Kind = "ELL", Unit = unit, R = r, R2 = r, Fill = fill };
            s.Pts.Add(new PointD(cx, cy));
            p.Shapes.Add(s);
        }

        static void AddArc(Part p, int unit, double cx, double cy, double r, double a1, double a2)
        {
            SShape s = new SShape { Kind = "ARC", Unit = unit, R = r, A1 = a1, A2 = a2 };
            s.Pts.Add(new PointD(cx, cy));
            p.Shapes.Add(s);
        }

        static void AddText(Part p, int unit, double x, double y, string text, double size)
        {
            SShape s = new SShape { Kind = "TEXT", Unit = unit, Text = text, Size = size };
            s.Pts.Add(new PointD(x, y));
            p.Shapes.Add(s);
        }

        static SPin MakePin(SPin src, int unit, double x, double y, int orient, double len, bool showName, bool showNum)
        {
            return new SPin
            {
                Unit = unit,
                Num = src != null ? src.Num : "1",
                Name = src != null ? src.Name : "",
                Elec = src != null ? src.Elec : 0,
                X = x,
                Y = y,
                Orient = orient,
                Len = len,
                NameVis = showName,
                NumVis = showNum,
                Dot = src != null && src.Dot,
                Clock = src != null && src.Clock,
                Hidden = false
            };
        }

        static void BuildResistor(Part dst, Part src, GostRule r, int grid)
        {
            bool vert = r.Orient == "V";
            double halfL = Math.Max(100, r.LengthMil) / 2.0;
            double halfW = Math.Max(60, r.WidthMil) / 2.0;
            double pinLen = SnapHotLen(halfL, r.PinLenMil, grid);
            int fill = r.FillBody ? 1 : 0;

            SPin p1 = src.Pins[0];
            SPin p2 = src.Pins.Count > 1 ? src.Pins[1] : src.Pins[0];

            if (!vert)
            {
                AddRect(dst, 1, -halfL, -halfW, halfL, halfW, fill);
                dst.Pins.Add(MakePin(p1, 1, -halfL, 0, 2, pinLen, false, r.ShowPinNum));
                dst.Pins.Add(MakePin(p2, 1, halfL, 0, 0, pinLen, false, r.ShowPinNum));
            }
            else
            {
                AddRect(dst, 1, -halfW, -halfL, halfW, halfL, fill);
                dst.Pins.Add(MakePin(p1, 1, 0, halfL, 1, pinLen, false, r.ShowPinNum));
                dst.Pins.Add(MakePin(p2, 1, 0, -halfL, 3, pinLen, false, r.ShowPinNum));
            }
        }

        static void BuildCapacitor(Part dst, Part src, GostRule r, int grid, bool polar)
        {
            bool vert = r.Orient == "V";
            double halfGap = Math.Max(30, r.LengthMil) / 2.0;
            double halfW = Math.Max(120, r.WidthMil) / 2.0;
            double pinLen = SnapHotLen(halfGap, r.PinLenMil, grid);

            SPin pos = src.Pins[0];
            SPin neg = src.Pins.Count > 1 ? src.Pins[1] : src.Pins[0];
            if (polar && src.Pins.Count >= 2)
            {
                string n1 = (src.Pins[1].Name ?? "").Trim();
                if (n1 == "+" || n1.Equals("POS", StringComparison.OrdinalIgnoreCase) || n1.Equals("A", StringComparison.OrdinalIgnoreCase))
                {
                    pos = src.Pins[1]; neg = src.Pins[0];
                }
            }

            if (!vert)
            {
                AddLine(dst, 1, -halfGap, -halfW, -halfGap, halfW);
                if (polar && (r.PolarStyle == "filled" || r.PolarStyle == "both"))
                    AddRect(dst, 1, halfGap, -halfW, halfGap + 35, halfW, 2);
                else
                    AddLine(dst, 1, halfGap, -halfW, halfGap, halfW);

                if (polar && (r.PolarStyle == "plus" || r.PolarStyle == "both"))
                {
                    double px = -halfGap - 55, py = halfW - 25;
                    AddLine(dst, 1, px - 25, py, px + 25, py);
                    AddLine(dst, 1, px, py - 25, px, py + 25);
                }

                dst.Pins.Add(MakePin(pos, 1, -halfGap, 0, 2, pinLen, false, r.ShowPinNum));
                dst.Pins.Add(MakePin(neg, 1, halfGap + (polar && (r.PolarStyle == "filled" || r.PolarStyle == "both") ? 35 : 0), 0, 0, pinLen, false, r.ShowPinNum));
            }
            else
            {
                AddLine(dst, 1, -halfW, halfGap, halfW, halfGap);
                if (polar && (r.PolarStyle == "filled" || r.PolarStyle == "both"))
                    AddRect(dst, 1, -halfW, -halfGap - 35, halfW, -halfGap, 2);
                else
                    AddLine(dst, 1, -halfW, -halfGap, halfW, -halfGap);

                if (polar && (r.PolarStyle == "plus" || r.PolarStyle == "both"))
                {
                    double px = -halfW + 25, py = halfGap + 55;
                    AddLine(dst, 1, px - 25, py, px + 25, py);
                    AddLine(dst, 1, px, py - 25, px, py + 25);
                }

                dst.Pins.Add(MakePin(pos, 1, 0, halfGap, 1, pinLen, false, r.ShowPinNum));
                dst.Pins.Add(MakePin(neg, 1, 0, -halfGap - (polar && (r.PolarStyle == "filled" || r.PolarStyle == "both") ? 35 : 0), 3, pinLen, false, r.ShowPinNum));
            }
        }

        static void BuildInductor(Part dst, Part src, GostRule r, int grid)
        {
            bool vert = r.Orient == "V";
            int arcs = Math.Max(2, Math.Min(6, r.ArcCount));
            double rad = Math.Max(30, r.LengthMil / (2.0 * arcs));
            double halfL = arcs * rad;
            double pinLen = SnapHotLen(halfL, r.PinLenMil, grid);

            SPin p1 = src.Pins[0];
            SPin p2 = src.Pins.Count > 1 ? src.Pins[1] : src.Pins[0];

            if (!vert)
            {
                for (int i = 0; i < arcs; i++)
                {
                    double cx = -halfL + rad + i * 2 * rad;
                    AddArc(dst, 1, cx, 0, rad, 0, 180);
                }
                dst.Pins.Add(MakePin(p1, 1, -halfL, 0, 2, pinLen, false, r.ShowPinNum));
                dst.Pins.Add(MakePin(p2, 1, halfL, 0, 0, pinLen, false, r.ShowPinNum));
            }
            else
            {
                for (int i = 0; i < arcs; i++)
                {
                    double cy = halfL - rad - i * 2 * rad;
                    AddArc(dst, 1, 0, cy, rad, 270, 90);
                }
                dst.Pins.Add(MakePin(p1, 1, 0, halfL, 1, pinLen, false, r.ShowPinNum));
                dst.Pins.Add(MakePin(p2, 1, 0, -halfL, 3, pinLen, false, r.ShowPinNum));
            }
        }

        static void BuildDiode(Part dst, Part src, GostRule r, int grid)
        {
            bool vert = r.Orient == "V";
            double halfL = Math.Max(100, r.LengthMil) / 2.0;
            double halfW = Math.Max(100, r.WidthMil) / 2.0;
            double pinLen = SnapHotLen(halfL, r.PinLenMil, grid);
            int fill = r.FillBody ? 2 : 0;
            string text = ((src.Title ?? "") + " " + (src.Desc ?? "")).ToLowerInvariant();
            bool isZener = Regex.IsMatch(text, @"\b(zener|стабилитрон|tvs)\b");
            bool isSchottky = Regex.IsMatch(text, @"\b(schottky|шоттки)\b");
            bool isLed = Regex.IsMatch(text, @"\b(led|светодиод)\b");

            SPin anode = src.Pins[0], cathode = src.Pins.Count > 1 ? src.Pins[1] : src.Pins[0];
            if (src.Pins.Count >= 2)
            {
                string n0 = (src.Pins[0].Name ?? "").Trim().ToUpperInvariant();
                string n1 = (src.Pins[1].Name ?? "").Trim().ToUpperInvariant();
                if (n0 == "K" || n0 == "C" || n1 == "A") { anode = src.Pins[1]; cathode = src.Pins[0]; }
            }

            if (!vert)
            {
                AddPoly(dst, 1, fill, new PointD(-halfL, -halfW), new PointD(-halfL, halfW), new PointD(halfL, 0));
                AddLine(dst, 1, -halfL, 0, halfL, 0); // GOST 2.730-73 axis line through body
                AddLine(dst, 1, halfL, -halfW, halfL, halfW);
                if (isZener) AddLine(dst, 1, halfL, halfW, halfL - 40, halfW + 25);
                if (isSchottky)
                {
                    AddLine(dst, 1, halfL, halfW, halfL - 35, halfW);
                    AddLine(dst, 1, halfL, -halfW, halfL + 35, -halfW);
                }
                if (isLed)
                {
                    AddLine(dst, 1, 0, halfW + 30, 50, halfW + 80);
                    AddLine(dst, 1, 50, halfW + 80, 25, halfW + 75);
                    AddLine(dst, 1, 50, halfW + 80, 45, halfW + 55);
                    AddLine(dst, 1, 50, halfW + 20, 100, halfW + 70);
                    AddLine(dst, 1, 100, halfW + 70, 75, halfW + 65);
                    AddLine(dst, 1, 100, halfW + 70, 95, halfW + 45);
                }
                dst.Pins.Add(MakePin(anode, 1, -halfL, 0, 2, pinLen, false, r.ShowPinNum));
                dst.Pins.Add(MakePin(cathode, 1, halfL, 0, 0, pinLen, false, r.ShowPinNum));
            }
            else
            {
                AddPoly(dst, 1, fill, new PointD(-halfW, -halfL), new PointD(halfW, -halfL), new PointD(0, halfL));
                AddLine(dst, 1, 0, -halfL, 0, halfL);
                AddLine(dst, 1, -halfW, halfL, halfW, halfL);
                if (isZener) AddLine(dst, 1, halfW, halfL, halfW + 25, halfL - 40);
                dst.Pins.Add(MakePin(anode, 1, 0, -halfL, 3, pinLen, false, r.ShowPinNum));
                dst.Pins.Add(MakePin(cathode, 1, 0, halfL, 1, pinLen, false, r.ShowPinNum));
            }
        }

        static SPin FindPin(Part src, string[] names, int fallbackIdx)
        {
            foreach (string nm in names)
            {
                foreach (SPin p in src.Pins)
                    if (string.Equals((p.Name ?? "").Trim(), nm, StringComparison.OrdinalIgnoreCase)) return p;
            }
            return src.Pins[Math.Min(fallbackIdx, src.Pins.Count - 1)];
        }

        static void BuildBjt(Part dst, Part src, GostRule r, int grid)
        {
            bool isPnp = ((src.Title ?? "") + " " + (src.Desc ?? "")).ToLowerInvariant().Contains("pnp");
            if (r.DrawCircle) AddCircle(dst, 1, 0, 0, 160, 0);

            AddLine(dst, 1, -50, -90, -50, 90);        // base bar
            AddLine(dst, 1, -50, 0, -100, 0);          // base stub
            AddLine(dst, 1, -50, 35, 100, 100);        // collector
            AddLine(dst, 1, -50, -35, 100, -100);      // emitter

            // Emitter arrow
            if (!isPnp)
                AddPoly(dst, 1, 2, new PointD(100, -100), new PointD(45, -95), new PointD(65, -60));
            else
                AddPoly(dst, 1, 2, new PointD(-50, -35), new PointD(5, -40), new PointD(-15, -75));

            SPin b = FindPin(src, new string[] { "B", "BASE" }, 0);
            SPin c = FindPin(src, new string[] { "C", "COLLECTOR" }, 1);
            SPin e = FindPin(src, new string[] { "E", "EMITTER" }, 2);

            double pLen = Math.Max(grid, Math.Ceiling(r.PinLenMil / (double)grid) * grid);
            dst.Pins.Add(MakePin(b, 1, -100, 0, 2, pLen, false, r.ShowPinNum));
            dst.Pins.Add(MakePin(c, 1, 100, 100, 1, pLen, false, r.ShowPinNum));
            dst.Pins.Add(MakePin(e, 1, 100, -100, 3, pLen, false, r.ShowPinNum));
        }

        static void BuildMosfet(Part dst, Part src, GostRule r, int grid)
        {
            bool isPmos = Regex.IsMatch(((src.Title ?? "") + " " + (src.Desc ?? "")).ToLowerInvariant(), @"\b(pmos|p-ch|p-channel)\b");
            if (r.DrawCircle) AddCircle(dst, 1, 0, 0, 170, 0);

            // Gate
            AddLine(dst, 1, -70, -90, -70, 90);
            AddLine(dst, 1, -70, -70, -100, -70);
            // Channel segments
            AddLine(dst, 1, -20, 90, -20, 45);
            AddLine(dst, 1, -20, 22, -20, -22);
            AddLine(dst, 1, -20, -45, -20, -90);
            // Drain & Source bars
            AddLine(dst, 1, -20, 70, 100, 70);
            AddLine(dst, 1, 100, 70, 100, 100);
            AddLine(dst, 1, -20, 0, 100, 0);
            AddLine(dst, 1, 100, 0, 100, -100);
            AddLine(dst, 1, -20, -70, 100, -70);
            // Substrate arrow
            if (!isPmos)
                AddPoly(dst, 1, 2, new PointD(-20, 0), new PointD(25, 20), new PointD(25, -20));
            else
                AddPoly(dst, 1, 2, new PointD(35, 0), new PointD(-10, 20), new PointD(-10, -20));

            SPin g = FindPin(src, new string[] { "G", "GATE" }, 0);
            SPin d = FindPin(src, new string[] { "D", "DRAIN" }, 1);
            SPin s = FindPin(src, new string[] { "S", "SOURCE" }, 2);

            double pLen = Math.Max(grid, Math.Ceiling(r.PinLenMil / (double)grid) * grid);
            dst.Pins.Add(MakePin(g, 1, -100, -70, 2, pLen, false, r.ShowPinNum));
            // Align G y to 0 if grid requires it: shift -70 -> -100 or 0; keep -100 for exact 100-mil grid
            dst.Pins[0].Y = -100;
            AddLine(dst, 1, -100, -70, -100, -100);
            dst.Pins.Add(MakePin(d, 1, 100, 100, 1, pLen, false, r.ShowPinNum));
            dst.Pins.Add(MakePin(s, 1, 100, -100, 3, pLen, false, r.ShowPinNum));

            // If multi-pin MOSFET package (e.g. SO-8 / 5-pin DFN with multiple D/S or Kelvin/Sense pins)
            HashSet<string> used = new HashSet<string> { g.Num, d.Num, s.Num };
            int extraY = 0;
            foreach (SPin p in src.Pins)
            {
                if (used.Contains(p.Num)) continue;
                used.Add(p.Num);
                string nm = (p.Name ?? "").Trim().ToUpperInvariant();
                if (nm == "D" || nm == "DRAIN" || nm.StartsWith("D"))
                    dst.Pins.Add(MakePin(p, 1, 100, 100, 1, pLen, false, r.ShowPinNum));
                else if (nm == "S" || nm == "SOURCE" || nm.StartsWith("S") && !nm.Contains("SENSE"))
                    dst.Pins.Add(MakePin(p, 1, 100, -100, 3, pLen, false, r.ShowPinNum));
                else
                {
                    // Place extra pins (Sense, Kelvin, etc.) on the right without colliding with D (y=+100) or S (y=-100)
                    double ey = extraY == 0 ? 0 : (extraY > 0 ? extraY : extraY - grid);
                    dst.Pins.Add(MakePin(p, 1, 100, ey, 0, pLen, true, true));
                    extraY = extraY <= 0 ? grid : -extraY;
                }
            }
        }

        static void BuildCrystal(Part dst, Part src, GostRule r, int grid)
        {
            double halfL = 100;
            double pinLen = SnapHotLen(halfL, r.PinLenMil, grid);
            AddRect(dst, 1, -40, -100, 40, 100, 0);
            AddLine(dst, 1, -80, -80, -80, 80);
            AddLine(dst, 1, 80, -80, 80, 80);
            AddLine(dst, 1, -100, 0, -80, 0);
            AddLine(dst, 1, 80, 0, 100, 0);

            List<SPin> sig = new List<SPin>(), gnd = new List<SPin>();
            foreach (SPin p in src.Pins)
            {
                string nm = (p.Name ?? "").ToUpperInvariant();
                if (nm.Contains("GND") || nm.Contains("CASE")) gnd.Add(p);
                else sig.Add(p);
            }
            if (sig.Count == 0) sig.AddRange(src.Pins);
            dst.Pins.Add(MakePin(sig[0], 1, -halfL, 0, 2, pinLen, false, r.ShowPinNum));
            if (sig.Count > 1)
                dst.Pins.Add(MakePin(sig[1], 1, halfL, 0, 0, pinLen, false, r.ShowPinNum));
            for (int i = 0; i < gnd.Count; i++)
            {
                double x = (i - (gnd.Count - 1) / 2.0) * grid;
                x = Math.Round(x / grid) * grid;
                dst.Pins.Add(MakePin(gnd[i], 1, x, -100, 3, pinLen, false, r.ShowPinNum));
            }
        }

        static void BuildBoxPart(Part dst, Part src, GostRule r, int grid, bool isConnector)
        {
            if (isConnector) BuildConnector(dst, src, r, grid);
            else BuildIc(dst, src, r, grid, GostKind.Ic);
        }

        static void BuildConnector(Part dst, Part src, GostRule r, int grid)
        {
            string style = (r.ConnectorStyle ?? "plug").ToLowerInvariant();
            if (style == "box") { BuildIc(dst, src, r, grid, GostKind.Connector); return; }

            int step = Math.Max(grid, (r.PinStepMil / grid) * grid);
            int pinLen = (int)(Math.Ceiling(Math.Max(grid, r.PinLenMil) / (double)grid) * grid);
            int fill = r.FillBody ? 1 : 0;

            List<SPin> sorted = new List<SPin>(src.Pins);
            sorted.Sort(ComparePinNum);
            int rows = Math.Max(1, sorted.Count);
            int maxNameLen = 0;
            foreach (SPin p in sorted)
                if (p.Name != null && p.Name.Length > maxNameLen) maxNameLen = p.Name.Length;

            int halfW = (int)(Math.Ceiling(Math.Max(r.WidthMil, (maxNameLen * 65) + 420) / 2.0 / grid) * grid);
            int halfH = (int)(Math.Ceiling(((rows + 1) * step) / 2.0 / grid) * grid);

            if (r.DrawFrame) AddRect(dst, 1, -halfW, -halfH, halfW, halfH, fill);

            double startY = halfH - step;
            for (int i = 0; i < sorted.Count; i++)
            {
                SPin sp = sorted[i];
                double y = startY - i * step;
                // Pin on left edge; draw pin name to the right of the contact symbol so it never overlaps
                dst.Pins.Add(MakePin(sp, 1, -halfW, y, 2, pinLen, false, r.ShowPinNum));

                double cx = -halfW;
                if (style == "plug")
                {
                    // ГОСТ 2.755-87 Табл. 5: штырь (вилка) — стрелка ">"
                    AddLine(dst, 1, cx, y, cx + 90, y);
                    AddLine(dst, 1, cx + 45, y + 32, cx + 90, y);
                    AddLine(dst, 1, cx + 45, y - 32, cx + 90, y);
                }
                else if (style == "socket")
                {
                    // ГОСТ 2.755-87 Табл. 5: гнездо (розетка) — полуокружность
                    AddLine(dst, 1, cx, y, cx + 55, y);
                    AddArc(dst, 1, cx + 90, y, 35, 90, 270);
                }
                else if (style == "terminal")
                {
                    // ГОСТ 2.755-87: разборное контактное соединение (клемма/зажим) — окружность
                    AddLine(dst, 1, cx, y, cx + 25, y);
                    AddCircle(dst, 1, cx + 55, y, 30, 0);
                }

                if (r.ShowPinNames && !string.IsNullOrEmpty(sp.Name))
                    AddText(dst, 1, cx + 140, y - 35, sp.Name, 8);
            }
        }

        static void BuildIc(Part dst, Part src, GostRule r, int grid, GostKind kind)
        {
            int step = Math.Max(grid, (r.PinStepMil / grid) * grid);
            int pinLen = (int)(Math.Ceiling(Math.Max(grid, r.PinLenMil) / (double)grid) * grid);
            int fill = r.FillBody ? 1 : 0;

            if (r.PinGrouping == "keep" && src.PartCount <= 1)
            {
                // Keep original pin layout, redraw GOST rectangle around pins
                double minx = double.MaxValue, maxx = double.MinValue, miny = double.MaxValue, maxy = double.MinValue;
                foreach (SPin p in src.Pins)
                {
                    minx = Math.Min(minx, p.X); maxx = Math.Max(maxx, p.X);
                    miny = Math.Min(miny, p.Y); maxy = Math.Max(maxy, p.Y);
                    dst.Pins.Add(MakePin(p, 1, p.X, p.Y, p.Orient, pinLen, r.ShowPinNames, r.ShowPinNum));
                }
                if (minx == maxx) { minx -= 300; maxx += 300; }
                if (miny == maxy) { miny -= 200; maxy += 200; }
                AddRect(dst, 1, minx, miny - grid, maxx, maxy + grid, fill);
                return;
            }

            List<SPin> left = new List<SPin>(), right = new List<SPin>(), top = new List<SPin>(), bottom = new List<SPin>();
            if (r.PinGrouping == "dual" || kind == GostKind.Connector)
            {
                List<SPin> sorted = new List<SPin>(src.Pins);
                sorted.Sort(ComparePinNum);
                int half = (sorted.Count + 1) / 2;
                for (int i = 0; i < sorted.Count; i++)
                {
                    if (kind == GostKind.Connector && sorted.Count <= 12) left.Add(sorted[i]);
                    else if (i < half) left.Add(sorted[i]);
                    else right.Add(sorted[i]);
                }
            }
            else
            {
                // Functional grouping per GOST 2.743-91: inputs left, outputs right, VCC top, GND bottom
                List<SPin> rest = new List<SPin>();
                foreach (SPin p in src.Pins)
                {
                    string nm = (p.Name ?? "").Trim().ToUpperInvariant();
                    if (IsGndPin(nm)) bottom.Add(p);
                    else if (IsPowerPin(nm, p.Elec)) top.Add(p);
                    else if (p.Elec == 2 || p.Elec == 5 || p.Elec == 6 || p.Elec == 7 || IsOutputName(nm)) right.Add(p);
                    else if (p.Elec == 1 || p.Clock || IsInputName(nm)) left.Add(p);
                    else rest.Add(p);
                }
                foreach (SPin p in rest)
                {
                    if (left.Count <= right.Count) left.Add(p);
                    else right.Add(p);
                }
                left.Sort(ComparePinNum);
                right.Sort(ComparePinNum);
                top.Sort(ComparePinNum);
                bottom.Sort(ComparePinNum);
            }

            int maxNameLen = 0;
            foreach (SPin p in src.Pins)
                if (p.Name != null && p.Name.Length > maxNameLen) maxNameLen = p.Name.Length;

            int sideRows = Math.Max(1, Math.Max(left.Count, right.Count));
            int tbCols = Math.Max(top.Count, bottom.Count);
            int needW = Math.Max(r.WidthMil, Math.Max((tbCols + 2) * step, (maxNameLen * 65) + 300));
            int halfW = (int)(Math.Ceiling((needW / 2.0) / grid) * grid);
            int extraTop = (kind == GostKind.Ic && r.ShowExtraField) ? step : 0;
            int bodyH = Math.Max(2 * grid, (sideRows + 1) * step + extraTop);
            int halfH = (int)(Math.Ceiling((bodyH / 2.0) / grid) * grid);

            if (r.DrawFrame) AddRect(dst, 1, -halfW, -halfH, halfW, halfH, fill);

            if (kind == GostKind.Ic && r.ShowExtraField)
            {
                string tag = IsAnalogIc(src) ? "DA" : "DD";
                AddText(dst, 1, -30, halfH - 90, tag, 9);
            }

            double startY = halfH - step - extraTop;
            for (int i = 0; i < left.Count; i++)
            {
                SPin sp = left[i];
                double y = startY - i * step;
                SPin np = MakePin(sp, 1, -halfW, y, 2, pinLen, r.ShowPinNames, r.ShowPinNum);
                if (!r.ShowPinTypeMarks) { np.Dot = false; np.Clock = false; }
                dst.Pins.Add(np);
            }
            for (int i = 0; i < right.Count; i++)
            {
                SPin sp = right[i];
                double y = startY - i * step;
                SPin np = MakePin(sp, 1, halfW, y, 0, pinLen, r.ShowPinNames, r.ShowPinNum);
                if (!r.ShowPinTypeMarks) { np.Dot = false; np.Clock = false; }
                dst.Pins.Add(np);
            }
            for (int i = 0; i < top.Count; i++)
            {
                double x = Math.Round(((i - (top.Count - 1) / 2.0) * step) / grid) * grid;
                dst.Pins.Add(MakePin(top[i], 1, x, halfH, 1, pinLen, r.ShowPinNames, r.ShowPinNum));
            }
            for (int i = 0; i < bottom.Count; i++)
            {
                double x = Math.Round(((i - (bottom.Count - 1) / 2.0) * step) / grid) * grid;
                dst.Pins.Add(MakePin(bottom[i], 1, x, -halfH, 3, pinLen, r.ShowPinNames, r.ShowPinNum));
            }
        }

        static bool IsGndPin(string nm)
        {
            return Regex.IsMatch(nm, @"^(GND|AGND|DGND|PGND|VSS|VEE|EP|TAB|THERMAL|GND\d*)$");
        }

        static bool IsPowerPin(string nm, int elec)
        {
            if (Regex.IsMatch(nm, @"^(VCC|VDD|AVCC|AVDD|DVDD|VBAT|VIN|V\+|3V3|5V|\+5V|\+3V3|VBUS|VPP)$")) return true;
            return elec == 4 && !IsGndPin(nm);
        }

        static bool IsInputName(string nm)
        {
            return Regex.IsMatch(nm, @"^(IN|IN\+|IN-|CLK|SCK|SCL|SDA|CS|CE|EN|RST|RESET|RX|RXD|MOSI|ADJ|FB|A\d+)$");
        }

        static bool IsOutputName(string nm)
        {
            return Regex.IsMatch(nm, @"^(OUT|VOUT|TX|TXD|MISO|SW|DRV|Q\d+|Y\d+)$");
        }

        static int ComparePinNum(SPin a, SPin b)
        {
            int na, nb;
            bool ia = int.TryParse(a.Num, out na);
            bool ib = int.TryParse(b.Num, out nb);
            if (ia && ib) return na.CompareTo(nb);
            return string.Compare(a.Num, b.Num, StringComparison.OrdinalIgnoreCase);
        }
    }
}
