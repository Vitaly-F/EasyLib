// GOST (ESKD) symbol customization config, persisted to %APPDATA%\EasyLib\gost.json.
// Defaults follow up-to-date ESKD standards (GOST 2.728-74, 2.730-73, 2.743-91, 2.710-81).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace EasyLib
{
    enum GostKind
    {
        Auto,
        Resistor,
        Capacitor,
        CapacitorPol,
        Inductor,
        Diode,
        TransistorBjt,
        TransistorMosfet,
        Connector,
        Crystal,
        Ic
    }

    class GostRule
    {
        public string Designator = "U?";
        public string Orient = "H";             // H = horizontal, V = vertical
        public int LengthMil = 400;             // body length along primary axis (mil)
        public int WidthMil = 160;              // body width / height (mil)
        public int PinLenMil = 100;             // pin length (mil)
        public int PinStepMil = 200;            // pin pitch for multi-pin parts (100 or 200 mil)
        public bool ShowPinNum = false;
        public bool ShowPinNames = true;
        public bool FillBody = false;
        public bool DrawCircle = true;          // transistors: outer circle per GOST 2.730-73
        public bool DrawFrame = true;           // connectors: outer rectangle frame
        public string PolarStyle = "plus";      // polarized cap: plus | filled | both
        public int ArcCount = 4;                // inductor: 3 or 4 half-arcs
        public string ConnectorStyle = "plug";  // connector: plug | socket | terminal | box
        public string PinGrouping = "functional"; // Ic: functional | dual | keep
        public bool AutoAnalogPrefix = true;    // Ic: DA? for analog, DD? for digital
        public bool ShowExtraField = true;      // Ic: type/qualifier label inside top of UGO
        public bool ShowPinTypeMarks = true;    // Ic: Dot / Clock marks

        public GostRule Clone()
        {
            return (GostRule)MemberwiseClone();
        }
    }

    class GostConfig
    {
        public int Version = 1;
        public string NameSuffix = "_GOST";     // appended to LibRef (e.g. "_GOST" or "")
        public int GridMil = 100;               // Altium schematic snap grid

        public GostRule Resistor = new GostRule();
        public GostRule Capacitor = new GostRule();
        public GostRule CapacitorPol = new GostRule();
        public GostRule Inductor = new GostRule();
        public GostRule Diode = new GostRule();
        public GostRule TransistorBjt = new GostRule();
        public GostRule TransistorMosfet = new GostRule();
        public GostRule Connector = new GostRule();
        public GostRule Crystal = new GostRule();
        public GostRule Ic = new GostRule();

        public static GostConfig CreateDefaults()
        {
            GostConfig c = new GostConfig();

            // GOST 2.728-74: Resistor 10x4 mm (400x160 mil), horizontal, no pin numbers
            c.Resistor = new GostRule
            {
                Designator = "R?",
                Orient = "H",
                LengthMil = 400,
                WidthMil = 160,
                PinLenMil = 100,
                ShowPinNum = false,
                ShowPinNames = false,
                FillBody = false
            };

            // GOST 2.728-74: Non-polarized capacitor, 8 mm plates (300 mil), 1.5 mm gap (60 mil)
            c.Capacitor = new GostRule
            {
                Designator = "C?",
                Orient = "H",
                LengthMil = 60,
                WidthMil = 300,
                PinLenMil = 200,
                ShowPinNum = false,
                ShowPinNames = false,
                FillBody = false
            };

            // GOST 2.728-74: Polarized capacitor with "+" sign
            c.CapacitorPol = new GostRule
            {
                Designator = "C?",
                Orient = "H",
                LengthMil = 60,
                WidthMil = 300,
                PinLenMil = 200,
                ShowPinNum = false,
                ShowPinNames = false,
                FillBody = false,
                PolarStyle = "plus"
            };

            // GOST 2.723-68: Inductor, 4 half-arcs (100 mil diameter each = 400 mil total)
            c.Inductor = new GostRule
            {
                Designator = "L?",
                Orient = "H",
                LengthMil = 400,
                WidthMil = 100,
                PinLenMil = 100,
                ArcCount = 4,
                ShowPinNum = false,
                ShowPinNames = false
            };

            // GOST 2.730-73: Diode (unfilled triangle by default)
            c.Diode = new GostRule
            {
                Designator = "VD?",
                Orient = "H",
                LengthMil = 200,
                WidthMil = 200,
                PinLenMil = 100,
                ShowPinNum = false,
                ShowPinNames = false,
                FillBody = false
            };

            // GOST 2.730-73: BJT with circle
            c.TransistorBjt = new GostRule
            {
                Designator = "VT?",
                LengthMil = 300,
                WidthMil = 300,
                PinLenMil = 100,
                DrawCircle = true,
                ShowPinNum = false,
                ShowPinNames = false
            };

            // GOST 2.730-73: MOSFET with circle
            c.TransistorMosfet = new GostRule
            {
                Designator = "VT?",
                LengthMil = 300,
                WidthMil = 300,
                PinLenMil = 100,
                DrawCircle = true,
                ShowPinNum = false,
                ShowPinNames = false
            };

            // GOST 2.755-87: Connector
            c.Connector = new GostRule
            {
                Designator = "X?",
                WidthMil = 600,
                PinLenMil = 200,
                PinStepMil = 200,
                ShowPinNum = true,
                ShowPinNames = true,
                FillBody = false
            };

            // GOST 2.734-68: Quartz crystal resonator
            c.Crystal = new GostRule
            {
                Designator = "ZQ?",
                Orient = "H",
                LengthMil = 200,
                WidthMil = 240,
                PinLenMil = 100,
                ShowPinNum = false,
                ShowPinNames = false
            };

            // GOST 2.743-91: Integrated circuits (functional pin grouping, 200 mil step, DD?/DA?)
            c.Ic = new GostRule
            {
                Designator = "DD?",
                WidthMil = 800,
                PinLenMil = 200,
                PinStepMil = 200,
                PinGrouping = "functional",
                AutoAnalogPrefix = true,
                ShowExtraField = true,
                ShowPinTypeMarks = true,
                ShowPinNum = true,
                ShowPinNames = true,
                FillBody = false
            };

            return c;
        }

        public GostRule RuleFor(GostKind k)
        {
            switch (k)
            {
                case GostKind.Resistor: return Resistor;
                case GostKind.Capacitor: return Capacitor;
                case GostKind.CapacitorPol: return CapacitorPol;
                case GostKind.Inductor: return Inductor;
                case GostKind.Diode: return Diode;
                case GostKind.TransistorBjt: return TransistorBjt;
                case GostKind.TransistorMosfet: return TransistorMosfet;
                case GostKind.Connector: return Connector;
                case GostKind.Crystal: return Crystal;
                default: return Ic;
            }
        }

        public static string KindLabel(GostKind k)
        {
            switch (k)
            {
                case GostKind.Resistor: return "Резисторы (R)";
                case GostKind.Capacitor: return "Конденсаторы (C)";
                case GostKind.CapacitorPol: return "Конденсаторы полярные (C+)";
                case GostKind.Inductor: return "Катушки / дроссели (L)";
                case GostKind.Diode: return "Диоды / стабилитроны / LED (VD)";
                case GostKind.TransistorBjt: return "Транзисторы биполярные (VT)";
                case GostKind.TransistorMosfet: return "Транзисторы MOSFET (VT)";
                case GostKind.Connector: return "Разъёмы / клеммы (X)";
                case GostKind.Crystal: return "Кварцевые резонаторы (ZQ)";
                case GostKind.Ic: return "Микросхемы (DD / DA)";
                default: return "Авто";
            }
        }

        public static GostKind ParseKind(string s)
        {
            if (string.IsNullOrEmpty(s)) return GostKind.Auto;
            s = s.Trim().ToLowerInvariant();
            switch (s)
            {
                case "auto": return GostKind.Auto;
                case "r": case "res": case "resistor": return GostKind.Resistor;
                case "c": case "cap": case "capacitor": return GostKind.Capacitor;
                case "c+": case "cpol": case "cap_pol": case "capacitorpol": return GostKind.CapacitorPol;
                case "l": case "ind": case "inductor": return GostKind.Inductor;
                case "d": case "vd": case "diode": return GostKind.Diode;
                case "bjt": case "transistorbjt": return GostKind.TransistorBjt;
                case "mosfet": case "fet": case "vt": case "transistormosfet": return GostKind.TransistorMosfet;
                case "x": case "conn": case "connector": return GostKind.Connector;
                case "zq": case "xtal": case "crystal": return GostKind.Crystal;
                case "dd": case "da": case "u": case "ic": return GostKind.Ic;
                default: throw new Exception("Unknown GOST component kind: " + s);
            }
        }

        public static string FilePath
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EasyLib");
                Directory.CreateDirectory(d);
                return Path.Combine(d, "gost.json");
            }
        }

        public static GostConfig Load()
        {
            GostConfig cfg = CreateDefaults();
            try
            {
                string p = FilePath;
                if (!File.Exists(p)) return cfg;
                string raw = File.ReadAllText(p, Encoding.UTF8);
                JavaScriptSerializer js = new JavaScriptSerializer();
                GostConfig loaded = js.Deserialize<GostConfig>(raw);
                if (loaded != null)
                {
                    if (loaded.Resistor == null) loaded.Resistor = cfg.Resistor;
                    if (loaded.Capacitor == null) loaded.Capacitor = cfg.Capacitor;
                    if (loaded.CapacitorPol == null) loaded.CapacitorPol = cfg.CapacitorPol;
                    if (loaded.Inductor == null) loaded.Inductor = cfg.Inductor;
                    if (loaded.Diode == null) loaded.Diode = cfg.Diode;
                    if (loaded.TransistorBjt == null) loaded.TransistorBjt = cfg.TransistorBjt;
                    if (loaded.TransistorMosfet == null) loaded.TransistorMosfet = cfg.TransistorMosfet;
                    if (loaded.Connector == null) loaded.Connector = cfg.Connector;
                    if (loaded.Crystal == null) loaded.Crystal = cfg.Crystal;
                    if (loaded.Ic == null) loaded.Ic = cfg.Ic;
                    if (loaded.GridMil <= 0) loaded.GridMil = 100;
                    return loaded;
                }
            }
            catch { }
            return cfg;
        }

        public void Save()
        {
            try
            {
                JavaScriptSerializer js = new JavaScriptSerializer();
                File.WriteAllText(FilePath, js.Serialize(this), Encoding.UTF8);
            }
            catch { }
        }

        public static GostConfig Reset()
        {
            GostConfig cfg = CreateDefaults();
            cfg.Save();
            return cfg;
        }

        public void ApplyPatch(string key, string value)
        {
            string k = key.Trim();
            string v = value.Trim();
            if (string.Equals(k, "NameSuffix", StringComparison.OrdinalIgnoreCase)) { NameSuffix = v; return; }
            if (string.Equals(k, "GridMil", StringComparison.OrdinalIgnoreCase)) { GridMil = int.Parse(v); return; }

            int dot = k.IndexOf('.');
            if (dot <= 0) throw new Exception("Expected <Kind>.<Property>=<Value> or NameSuffix/GridMil, got: " + key);
            GostKind kind = ParseKind(k.Substring(0, dot));
            if (kind == GostKind.Auto) throw new Exception("Specify a concrete kind (e.g. Resistor.Orient=V)");
            GostRule r = RuleFor(kind);
            string prop = k.Substring(dot + 1).ToLowerInvariant();
            switch (prop)
            {
                case "designator": r.Designator = v; break;
                case "orient": r.Orient = v.ToUpperInvariant() == "V" ? "V" : "H"; break;
                case "lengthmil": r.LengthMil = int.Parse(v); break;
                case "widthmil": r.WidthMil = int.Parse(v); break;
                case "pinlenmil": r.PinLenMil = int.Parse(v); break;
                case "pinstepmil": r.PinStepMil = int.Parse(v); break;
                case "showpinnum": r.ShowPinNum = ParseBool(v); break;
                case "showpinnames": r.ShowPinNames = ParseBool(v); break;
                case "fillbody": r.FillBody = ParseBool(v); break;
                case "drawcircle": r.DrawCircle = ParseBool(v); break;
                case "drawframe": r.DrawFrame = ParseBool(v); break;
                case "polarstyle": r.PolarStyle = v.ToLowerInvariant(); break;
                case "arccount": r.ArcCount = Math.Max(2, Math.Min(6, int.Parse(v))); break;
                case "connectorstyle": r.ConnectorStyle = v.ToLowerInvariant(); break;
                case "pingrouping": r.PinGrouping = v.ToLowerInvariant(); break;
                case "autoanalogprefix": r.AutoAnalogPrefix = ParseBool(v); break;
                case "showextrafield": r.ShowExtraField = ParseBool(v); break;
                case "showpintypemarks": r.ShowPinTypeMarks = ParseBool(v); break;
                default: throw new Exception("Unknown property: " + k);
            }
        }

        static bool ParseBool(string v)
        {
            v = v.ToLowerInvariant();
            return v == "1" || v == "true" || v == "yes" || v == "on";
        }
    }
}
