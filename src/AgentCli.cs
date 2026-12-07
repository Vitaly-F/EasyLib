// Structured CLI for AI agents and automation (--json, --help, --config, --inspect, unified --add).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace EasyLib
{
    static class AgentCli
    {
        [DllImport("kernel32.dll")]
        static extern bool AttachConsole(int dwProcessId);

        public static void InitConsole()
        {
            try
            {
                if (!Console.IsOutputRedirected && !Console.IsErrorRedirected)
                    AttachConsole(-1);
            }
            catch { }
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
        }

        public static bool HasFlag(string[] args, string flag)
        {
            for (int i = 0; i < args.Length; i++)
                if (args[i] == flag) return true;
            return false;
        }

        public static string[] StripFlag(string[] args, string flag)
        {
            List<string> r = new List<string>();
            for (int i = 0; i < args.Length; i++)
                if (args[i] != flag) r.Add(args[i]);
            return r.ToArray();
        }

        public static string ResolveLibDir(string explicitLib)
        {
            if (!string.IsNullOrEmpty(explicitLib)) return explicitLib;
            Settings s = Settings.Load();
            return !string.IsNullOrEmpty(s.LibDir) ? s.LibDir : Settings.DefaultLibDir;
        }

        public static void WriteJson(object obj)
        {
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            Console.WriteLine(js.Serialize(obj));
        }

        public static int Fail(string message, bool json, Exception ex)
        {
            if (json)
            {
                Dictionary<string, object> err = new Dictionary<string, object>();
                err["ok"] = false;
                err["error"] = message;
                if (ex != null) err["type"] = ex.GetType().Name;
                WriteJson(err);
            }
            else
            {
                Console.Error.WriteLine(ex != null ? ex.ToString() : message);
            }
            return 1;
        }

        public static Part LoadJsonPart(string path)
        {
            object j = JsonUtil.Parse(File.ReadAllText(path, Encoding.UTF8));
            Dictionary<string, object> res = Get.D(j, "result") ?? (Dictionary<string, object>)j;
            if (res == null) throw new Exception("no CAD data: " + path);
            return Converter.Convert(res);
        }

        public static Part ResolvePart(string idOrFile, out string resolvedFrom)
        {
            if (File.Exists(idOrFile))
            {
                resolvedFrom = "file";
                return LoadJsonPart(idOrFile);
            }
            if (idOrFile.StartsWith("kicad:", StringComparison.OrdinalIgnoreCase))
            {
                resolvedFrom = "kicad";
                KiCadLib.EnsureIndex(delegate(string m) { Console.Error.WriteLine(m); });
                return KiCadLib.Load(new SearchItem { Source = "kicad", Uuid = idOrFile });
            }
            if (Regex.IsMatch(idOrFile, "^C\\d+$", RegexOptions.IgnoreCase))
            {
                resolvedFrom = "lcsc";
                Dictionary<string, object> res = EasyEda.Component(idOrFile.ToUpperInvariant());
                if (res == null) throw new Exception("no CAD data: " + idOrFile);
                return Converter.Convert(res);
            }
            if (Regex.IsMatch(idOrFile, "^[0-9a-fA-F]{16,40}$"))
            {
                resolvedFrom = "easyeda_uuid";
                Dictionary<string, object> res = EasyEda.ComponentByUuid(idOrFile, "");
                if (res == null) throw new Exception("no CAD data: " + idOrFile);
                return Converter.Convert(res);
            }
            throw new Exception("Unknown part identifier: " + idOrFile +
                ". Expected LCSC ID (e.g. C6186), EasyEDA UUID, KiCad key (kicad:Lib:Name), or path to raw .json file.");
        }

        static double Mm(double mil) { return Math.Round(mil * 0.0254, 4); }

        public static int Help(bool json)
        {
            string ver = Assembly.GetExecutingAssembly().GetName().Version.ToString();
            if (json)
            {
                Dictionary<string, object> doc = new Dictionary<string, object>();
                doc["ok"] = true;
                doc["name"] = "EasyLib";
                doc["version"] = ver;
                doc["globalFlags"] = new string[] { "--json", "--gost", "--gost-kind <kind>" };
                doc["idFormats"] = new string[] {
                    "LCSC ID (e.g. C6186)",
                    "EasyEDA UUID (32-char hex from --search)",
                    "KiCad key (kicad:<Library>:<Symbol>, from --search --source kicad)",
                    "Path to raw EasyEDA .json file"
                };
                Dictionary<string, string> cmds = new Dictionary<string, string>();
                cmds["--help"] = "Show CLI reference";
                cmds["--config"] = "Show active library paths and settings";
                cmds["--search <query> [--source all|lcsc|user|kicad] [--exact] [--page N] [--limit N]"] = "Search components across libraries";
                cmds["--inspect <id|file> [--shops] [--png <base>] [--gost] [--gost-kind <k>]"] = "Inspect symbol pins, footprint pads, dimensions, BOM params, and optional shop stock/previews";
                cmds["--add <id|file>... [--lib <dir>] [--no3d] [--gost] [--gost-kind <k>]"] = "Add one or more parts (with 3D STEP by default) to EasyLib.SchLib and EasyLib.PcbLib";
                cmds["--import <files...> [--lib <dir>] [--no3d] [--png <dir>] [--gost]"] = "Import downloaded archives/files (SnapEDA, Ultra Librarian, CSE, Altium, KiCad)";
                cmds["--gost-config [show|reset|set <Kind.Prop=Val>...]"] = "View, customize, or reset GOST (ESKD) symbol settings per component type";
                cmds["--shops <mpn> [lcsc]"] = "Check stock and price on LCSC, ChipDip, and Promelec";
                cmds["--lib-info [<dir>]"] = "List symbols, footprints, 3D models, sizes, and integrity warnings in the library";
                cmds["--lib-delete [<dir>] [--sym <name>...] [--fp <name>...]"] = "Delete symbols and/or footprints (creates backup first)";
                cmds["--lib-strip3d [<dir>] --fp <name>..."] = "Remove 3D models from specified footprints";
                cmds["--lib-prune [<dir>]"] = "Remove unused 3D models from PcbLib";
                cmds["--repair [<dir>]"] = "Repair SchLib/PcbLib container structure";
                cmds["--preview <id|file> <out_base> [--mil] [--light]"] = "Render symbol, footprint, and dimension PNGs";
                doc["commands"] = cmds;
                WriteJson(doc);
                return 0;
            }
            Console.WriteLine("EasyLib " + ver + " — Altium Designer component library CLI");
            Console.WriteLine("Add --json to any command for structured JSON output.");
            Console.WriteLine();
            Console.WriteLine("Commands:");
            Console.WriteLine("  --help                                      Show this help");
            Console.WriteLine("  --config                                    Show active paths and settings");
            Console.WriteLine("  --search <query> [--source all|lcsc|user|kicad] [--exact] [--page N] [--limit N]");
            Console.WriteLine("  --inspect <id|file> [--shops] [--png <base>] [--gost] [--gost-kind <k>]");
            Console.WriteLine("  --add <id|file>... [--lib <dir>] [--no3d] [--gost] [--gost-kind <k>]");
            Console.WriteLine("  --import <files...> [--lib <dir>] [--no3d] [--png <dir>] [--gost]");
            Console.WriteLine("  --gost-config [show|reset|set <Kind.Prop=Val>...]");
            Console.WriteLine("  --shops <mpn> [lcsc]                        Check LCSC, ChipDip, Promelec");
            Console.WriteLine("  --lib-info [<dir>]                          Inspect EasyLib.SchLib / EasyLib.PcbLib");
            Console.WriteLine("  --lib-delete [<dir>] [--sym S...] [--fp F...]");
            Console.WriteLine("  --lib-strip3d [<dir>] --fp F...");
            Console.WriteLine("  --lib-prune [<dir>]");
            Console.WriteLine("  --repair [<dir>]");
            Console.WriteLine("  --preview <raw.json> <out_base> [--mil] [--light]");
            return 0;
        }

        public static int Config(bool json)
        {
            Settings s = Settings.Load();
            string lib = ResolveLibDir(null);
            string ver = Assembly.GetExecutingAssembly().GetName().Version.ToString();
            if (json)
            {
                Dictionary<string, object> d = new Dictionary<string, object>();
                d["ok"] = true;
                d["version"] = ver;
                d["libDir"] = lib;
                d["defaultLibDir"] = Settings.DefaultLibDir;
                d["schLibPath"] = Path.Combine(lib, "EasyLib.SchLib");
                d["pcbLibPath"] = Path.Combine(lib, "EasyLib.PcbLib");
                d["schLibExists"] = File.Exists(Path.Combine(lib, "EasyLib.SchLib"));
                d["pcbLibExists"] = File.Exists(Path.Combine(lib, "EasyLib.PcbLib"));
                d["source"] = s.Source;
                d["with3d"] = s.With3D;
                d["dimUnit"] = s.DimUnit;
                d["shops"] = s.Shops;
                d["cacheDir"] = EasyEda.CacheDir;
                WriteJson(d);
                return 0;
            }
            Console.WriteLine("Version:    " + ver);
            Console.WriteLine("LibDir:     " + lib);
            Console.WriteLine("SchLib:     " + Path.Combine(lib, "EasyLib.SchLib"));
            Console.WriteLine("PcbLib:     " + Path.Combine(lib, "EasyLib.PcbLib"));
            Console.WriteLine("Source:     " + s.Source);
            Console.WriteLine("With3D:     " + s.With3D);
            Console.WriteLine("DimUnit:    " + s.DimUnit);
            Console.WriteLine("Shops:      " + s.Shops);
            Console.WriteLine("CacheDir:   " + EasyEda.CacheDir);
            return 0;
        }

        public static int Search(string[] args, bool json)
        {
            string query = args[1];
            string source = "all";
            bool exact = false;
            int page = 1;
            int limit = 0;
            bool loadFirst = false;
            for (int i = 2; i < args.Length; i++)
            {
                if (args[i] == "--source" && i + 1 < args.Length) source = args[++i];
                else if (args[i] == "--exact") exact = true;
                else if (args[i] == "--page" && i + 1 < args.Length) page = int.Parse(args[++i]);
                else if (args[i] == "--limit" && i + 1 < args.Length) limit = int.Parse(args[++i]);
                else if (args[i] == "--load") loadFirst = true;
            }
            SearchResult r = MainForm.SearchAll(query, page, source, exact, delegate(string m) { Console.Error.WriteLine(m); });
            int count = r.Items.Count;
            if (limit > 0 && limit < count) count = limit;

            if (json)
            {
                List<Dictionary<string, object>> items = new List<Dictionary<string, object>>();
                for (int i = 0; i < count; i++)
                {
                    SearchItem it = r.Items[i];
                    Dictionary<string, object> row = new Dictionary<string, object>();
                    row["index"] = i;
                    row["id"] = it.Lcsc != "" ? it.Lcsc : it.Uuid;
                    row["source"] = it.Source;
                    row["lcsc"] = it.Lcsc;
                    row["uuid"] = it.Uuid;
                    row["title"] = it.Title;
                    row["mpn"] = it.Mpn;
                    row["manufacturer"] = it.Manufacturer;
                    row["package"] = it.Package;
                    row["value"] = it.Value;
                    row["class"] = it.Class;
                    row["author"] = it.Author;
                    row["stock"] = it.Stock;
                    row["price"] = it.Price;
                    row["minQty"] = it.MinQty;
                    row["score"] = it.Score;
                    row["direct"] = it.Direct;
                    row["noCad"] = it.NoCad;
                    items.Add(row);
                }
                Dictionary<string, object> outObj = new Dictionary<string, object>();
                outObj["ok"] = true;
                outObj["query"] = query;
                outObj["source"] = source;
                outObj["exact"] = exact;
                outObj["page"] = page;
                outObj["totalPages"] = r.TotalPages;
                outObj["totalReturned"] = r.Items.Count;
                outObj["items"] = items;
                WriteJson(outObj);
                return 0;
            }

            Console.WriteLine("pages=" + r.TotalPages + " items=" + r.Items.Count);
            for (int i = 0; i < count; i++)
            {
                SearchItem it = r.Items[i];
                Console.WriteLine(it.Source + "\t" + (it.Lcsc == "" ? "-" : it.Lcsc) + "\t" + it.Mpn + "\t" + it.Manufacturer + "\t" + it.Class +
                                  "\tscore=" + it.Score + (it.Direct ? "\tdirect" : "") + (it.NoCad ? "\tnocad" : "") + (it.Uuid != "" ? "\tuuid=" + it.Uuid : ""));
            }
            if (loadFirst && r.Items.Count > 0)
            {
                SearchItem it = r.Items[0];
                Dictionary<string, object> res = EasyEda.Component(it);
                Console.WriteLine("loaded: " + (res == null ? "null" : Converter.Convert(res).Title));
            }
            return 0;
        }

        public static int Inspect(string[] args, bool json)
        {
            if (args.Length < 2) return Fail("usage: --inspect <id|file> [--shops] [--png <base>] [--gost] [--gost-kind <k>]", json, null);
            string idOrFile = args[1];
            bool withShops = false;
            bool useGost = false;
            GostKind gostKind = GostKind.Auto;
            string pngBase = null;
            for (int i = 2; i < args.Length; i++)
            {
                if (args[i] == "--shops") withShops = true;
                else if (args[i] == "--gost") useGost = true;
                else if (args[i] == "--gost-kind" && i + 1 < args.Length) { useGost = true; gostKind = GostConfig.ParseKind(args[++i]); }
                else if (args[i] == "--png" && i + 1 < args.Length) pngBase = args[++i];
            }

            string resolvedFrom;
            Part raw = ResolvePart(idOrFile, out resolvedFrom);
            GostKind detectedKind = Gost.DetectKind(raw);
            Part p = useGost ? Gost.Convert(raw, GostConfig.Load(), gostKind) : raw;
            FpAnalysis an = FpAnalysis.Analyze(p);

            List<string> previews = new List<string>();
            if (!string.IsNullOrEmpty(pngBase))
            {
                string dir = Path.GetDirectoryName(pngBase);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                if (!p.NoSymbol)
                {
                    string symPng = pngBase + ".sym.png";
                    using (Bitmap b = Preview.Symbol(p, 500, 400, Theme.Current.Preview)) b.Save(symPng, ImageFormat.Png);
                    previews.Add(symPng);
                }
                string fpPng = pngBase + ".fp.png";
                using (Bitmap b = Preview.Footprint(p, 500, 400, Theme.Current.Preview)) b.Save(fpPng, ImageFormat.Png);
                previews.Add(fpPng);

                DimView v = new DimView();
                v.Size = new Size(1000, 650);
                v.Mm = true;
                v.SetPart(p);
                string dimsPng = pngBase + ".dims.png";
                using (Bitmap b = new Bitmap(v.Width, v.Height))
                {
                    using (Graphics g = Graphics.FromImage(b)) v.RenderTo(g);
                    b.Save(dimsPng, ImageFormat.Png);
                }
                previews.Add(dimsPng);
            }

            List<Dictionary<string, object>> shopRows = null;
            if (withShops)
            {
                string mpn = p.Params.ContainsKey("Manufacturer Part") ? p.Params["Manufacturer Part"] : p.Title;
                shopRows = new List<Dictionary<string, object>>();
                foreach (string sid in Shops.Ids)
                {
                    ShopResult sr = Shops.Lookup(sid, mpn, p.Lcsc);
                    shopRows.Add(ShopToDict(sid, sr));
                }
            }

            if (!json)
            {
                Console.WriteLine("Title:      " + p.Title + " (" + p.Prefix + ")");
                Console.WriteLine("Source:     " + p.Source + " [" + resolvedFrom + "]");
                if (p.Lcsc != "") Console.WriteLine("LCSC:       " + p.Lcsc);
                if (p.Uuid != "") Console.WriteLine("UUID:       " + p.Uuid);
                if (p.Footprint != "") Console.WriteLine("Footprint:  " + p.Footprint);
                if (p.Desc != "") Console.WriteLine("Desc:       " + p.Desc);
                Console.WriteLine("Units:      " + p.PartCount + ", Pins: " + p.Pins.Count + ", Pads: " + p.Pads.Count +
                                  ", 3D: " + (p.ModelUuid != "" || p.KiModel != null || p.StepData != null ? "yes" : "no"));
                if (an != null && an.HasPads)
                {
                    Console.WriteLine("Pads:       smd=" + an.Smd + " th=" + an.Th + " npth=" + an.Npth +
                                      (an.Pitch > 0 ? " pitch=" + Fmt.Mm(an.Pitch * 0.0254) : "") +
                                      " extent=" + Fmt.Mm((an.PMaxX - an.PMinX) * 0.0254) + " x " + Fmt.Mm((an.PMaxY - an.PMinY) * 0.0254));
                    foreach (CheckRow cr in an.Name)
                        Console.WriteLine("NameCheck:  [" + (cr.State == 1 ? "OK" : cr.State == 2 ? "WARN" : "-") + "] " + cr.Label + " = " + cr.Value);
                }
                if (shopRows != null)
                {
                    foreach (Dictionary<string, object> sr in shopRows)
                        Console.WriteLine("Shop " + sr["name"] + ": " + sr["text"]);
                }
                return 0;
            }

            Dictionary<string, object> partObj = new Dictionary<string, object>();
            partObj["title"] = p.Title;
            partObj["prefix"] = p.Prefix;
            partObj["desc"] = p.Desc;
            partObj["footprint"] = p.Footprint;
            partObj["footprintDesc"] = p.FootprintDesc;
            partObj["lcsc"] = p.Lcsc;
            partObj["uuid"] = p.Uuid;
            partObj["source"] = p.Source;
            partObj["resolvedFrom"] = resolvedFrom;
            partObj["official"] = p.Official;
            partObj["author"] = p.Author;
            partObj["partCount"] = p.PartCount;
            partObj["noSymbol"] = p.NoSymbol;
            partObj["has3d"] = (p.ModelUuid != "" || p.KiModel != null || p.StepData != null);
            partObj["gost"] = useGost;
            partObj["gostKind"] = (gostKind == GostKind.Auto ? detectedKind : gostKind).ToString();
            partObj["gostWarning"] = useGost ? Gost.Diagnose(raw, p, gostKind == GostKind.Auto ? detectedKind : gostKind) : "";
            partObj["modelUuid"] = p.ModelUuid;
            partObj["modelTitle"] = p.ModelTitle;
            partObj["params"] = p.Params;
            partObj["info"] = p.Info;

            List<Dictionary<string, object>> pins = new List<Dictionary<string, object>>();
            foreach (SPin pin in p.Pins)
            {
                Dictionary<string, object> po = new Dictionary<string, object>();
                po["unit"] = pin.Unit;
                po["num"] = pin.Num;
                po["name"] = pin.Name;
                po["elec"] = pin.Elec;
                po["hidden"] = pin.Hidden;
                pins.Add(po);
            }

            Dictionary<string, object> anObj = new Dictionary<string, object>();
            if (an != null)
            {
                anObj["hasPads"] = an.HasPads;
                anObj["smd"] = an.Smd;
                anObj["th"] = an.Th;
                anObj["npth"] = an.Npth;
                anObj["pitchMm"] = an.Pitch > 0 ? Mm(an.Pitch) : 0;
                anObj["rowSpanMm"] = an.RowSpan > 0 ? Mm(an.RowSpan) : 0;
                anObj["colSpanMm"] = an.ColSpan > 0 ? Mm(an.ColSpan) : 0;
                if (an.HasPads)
                {
                    Dictionary<string, object> ext = new Dictionary<string, object>();
                    ext["wMm"] = Mm(an.PMaxX - an.PMinX);
                    ext["hMm"] = Mm(an.PMaxY - an.PMinY);
                    anObj["padExtent"] = ext;
                }
                anObj["hasBody"] = an.HasBody;
                if (an.HasBody)
                {
                    Dictionary<string, object> body = new Dictionary<string, object>();
                    body["label"] = an.BodyLabel;
                    body["wMm"] = Mm(an.BMaxX - an.BMinX);
                    body["hMm"] = Mm(an.BMaxY - an.BMinY);
                    anObj["body"] = body;
                }
                List<Dictionary<string, object>> groups = new List<Dictionary<string, object>>();
                foreach (PadGroup pg in an.Groups)
                {
                    Dictionary<string, object> go = new Dictionary<string, object>();
                    go["wMm"] = Mm(pg.W);
                    go["hMm"] = Mm(pg.H);
                    go["count"] = pg.Count;
                    go["firstPad"] = pg.First != null ? pg.First.Name : "";
                    groups.Add(go);
                }
                anObj["padGroups"] = groups;
                List<Dictionary<string, object>> checks = new List<Dictionary<string, object>>();
                foreach (CheckRow cr in an.Name)
                {
                    Dictionary<string, object> co = new Dictionary<string, object>();
                    co["state"] = cr.State == 1 ? "ok" : cr.State == 2 ? "warn" : "info";
                    co["label"] = cr.Label;
                    co["value"] = cr.Value;
                    checks.Add(co);
                }
                anObj["nameChecks"] = checks;
            }

            Dictionary<string, object> outObj = new Dictionary<string, object>();
            outObj["ok"] = true;
            outObj["part"] = partObj;
            outObj["pins"] = pins;
            outObj["padCount"] = p.Pads.Count;
            outObj["analysis"] = anObj;
            if (shopRows != null) outObj["shops"] = shopRows;
            if (previews.Count > 0) outObj["previews"] = previews;
            WriteJson(outObj);
            return 0;
        }

        public static int Add(string[] args, bool json)
        {
            string explicitLib = null;
            bool with3D = true;
            bool useGost = false;
            GostKind gostKind = GostKind.Auto;
            List<string> inputs = new List<string>();
            for (int i = 1; i < args.Length; i++)
            {
                if (args[i] == "--lib" && i + 1 < args.Length) explicitLib = args[++i];
                else if (args[i] == "--no3d") with3D = false;
                else if (args[i] == "--gost") useGost = true;
                else if (args[i] == "--gost-kind" && i + 1 < args.Length) { useGost = true; gostKind = GostConfig.ParseKind(args[++i]); }
                else inputs.Add(args[i]);
            }
            if (inputs.Count == 0) return Fail("usage: --add <id|file>... [--lib <dir>] [--no3d] [--gost] [--gost-kind <k>]", json, null);

            GostConfig gostCfg = useGost ? GostConfig.Load() : null;
            string lib = ResolveLibDir(explicitLib);
            string schPath = Path.Combine(lib, "EasyLib.SchLib");
            string pcbPath = Path.Combine(lib, "EasyLib.PcbLib");
            List<Dictionary<string, object>> results = new List<Dictionary<string, object>>();

            foreach (string input in inputs)
            {
                string resolvedFrom;
                Part raw = ResolvePart(input, out resolvedFrom);
                GostKind detectedKind = Gost.DetectKind(raw);
                GostKind effKind = gostKind == GostKind.Auto ? detectedKind : gostKind;
                Part p = useGost ? Gost.Convert(raw, gostCfg, gostKind) : raw;
                string gostWarn = useGost ? Gost.Diagnose(raw, p, effKind) : "";
                string note = "";
                LibResult r;
                string stepFile = p.Lcsc != "" ? Environment.GetEnvironmentVariable("EASYLIB_STEP_" + p.Lcsc) : null;
                if (stepFile != null && with3D)
                {
                    byte[] step = File.ReadAllBytes(stepFile);
                    ModelPlacement mp = Step.Compute(p, step);
                    string stepName = (p.ModelTitle != "" ? p.ModelTitle : p.Lcsc) + ".step";
                    r = AltiumLib.Add(p, schPath, pcbPath, step, stepName, mp);
                }
                else
                {
                    r = PartAdder.Add(p, schPath, pcbPath, with3D, out note);
                }

                if (json)
                {
                    Dictionary<string, object> row = new Dictionary<string, object>();
                    row["input"] = input;
                    row["resolvedFrom"] = resolvedFrom;
                    row["title"] = p.Title;
                    row["lcsc"] = p.Lcsc;
                    row["libRef"] = r.LibRef;
                    row["footprint"] = r.Footprint;
                    row["symbolExisted"] = r.SymbolExisted;
                    row["footprintExisted"] = r.FootprintExisted;
                    row["modelAdded"] = r.ModelAdded;
                    row["noFootprint"] = r.NoFootprint;
                    row["repaired"] = r.Repaired;
                    row["gost"] = useGost;
                    row["gostKind"] = effKind.ToString();
                    row["gostWarning"] = gostWarn;
                    row["note"] = note.Trim();
                    results.Add(row);
                }
                else
                {
                    string label = p.Lcsc != "" ? p.Lcsc : p.Title;
                    Console.WriteLine(label + ": " + r.LibRef + (r.SymbolExisted ? " (exists)" : "") + " / " + r.Footprint +
                                      (r.FootprintExisted ? " (exists)" : "") + (r.ModelAdded ? " +3D" : "") + note);
                }
            }

            if (json)
            {
                Dictionary<string, object> outObj = new Dictionary<string, object>();
                outObj["ok"] = true;
                outObj["libDir"] = lib;
                outObj["schLibPath"] = schPath;
                outObj["pcbLibPath"] = pcbPath;
                outObj["added"] = results;
                WriteJson(outObj);
            }
            return 0;
        }

        public static int Import(string[] args, bool json)
        {
            string explicitLib = null, png = null;
            bool with3D = true;
            bool useGost = false;
            List<string> files = new List<string>();
            for (int i = 1; i < args.Length; i++)
            {
                if (args[i] == "--lib" && i + 1 < args.Length) explicitLib = args[++i];
                else if (args[i] == "--png" && i + 1 < args.Length) png = args[++i];
                else if (args[i] == "--no3d") with3D = false;
                else if (args[i] == "--gost") useGost = true;
                else files.Add(args[i]);
            }
            if (files.Count == 0) return Fail("usage: --import <files...> [--lib <dir>] [--no3d] [--png <dir>] [--gost]", json, null);

            GostConfig gostCfg = useGost ? GostConfig.Load() : null;
            string lib = ResolveLibDir(explicitLib);
            string schPath = Path.Combine(lib, "EasyLib.SchLib");
            string pcbPath = Path.Combine(lib, "EasyLib.PcbLib");
            ImportResult res = KiImport.FromPaths(files);

            List<string> altiumDone = new List<string>();
            if (res.Altium.Count > 0)
                AltiumImport.Apply(res.Altium, schPath, pcbPath, altiumDone);

            List<Dictionary<string, object>> partsOut = new List<Dictionary<string, object>>();
            if (!json)
            {
                foreach (string n in res.Notes) Console.WriteLine("note: " + n);
                foreach (string dn in altiumDone) Console.WriteLine("altium: " + dn);
                Console.WriteLine("vendor: " + (res.Vendor == "" ? "-" : res.Vendor) + ", parts: " + res.Parts.Count);
            }

            foreach (Part rawP in res.Parts)
            {
                Part p = useGost ? Gost.Convert(rawP, gostCfg, GostKind.Auto) : rawP;
                string note;
                LibResult r = PartAdder.Add(p, schPath, pcbPath, with3D, out note);
                if (png != null)
                {
                    Directory.CreateDirectory(png);
                    string b = Path.Combine(png, Regex.Replace(p.Title, "[^A-Za-z0-9_.-]", "_"));
                    if (!p.NoSymbol) using (Bitmap bm = Preview.Symbol(p, 500, 400)) bm.Save(b + ".sym.png");
                    using (Bitmap bm = Preview.Footprint(p, 500, 400)) bm.Save(b + ".fp.png");
                }
                if (json)
                {
                    Dictionary<string, object> row = new Dictionary<string, object>();
                    row["title"] = p.Title;
                    row["noSymbol"] = p.NoSymbol;
                    row["units"] = p.PartCount;
                    row["pins"] = p.Pins.Count;
                    row["pads"] = p.Pads.Count;
                    row["libRef"] = r.LibRef;
                    row["footprint"] = r.Footprint;
                    row["symbolExisted"] = r.SymbolExisted;
                    row["footprintExisted"] = r.FootprintExisted;
                    row["modelAdded"] = r.ModelAdded;
                    row["note"] = note.Trim();
                    partsOut.Add(row);
                }
                else
                {
                    Console.WriteLine((p.NoSymbol ? "[fp] " : "") + p.Title + ": units=" + p.PartCount + " pins=" + p.Pins.Count + " pads=" + p.Pads.Count +
                                      " -> " + r.LibRef + " / " + r.Footprint + (r.ModelAdded ? " +3D" : "") + note);
                }
            }

            if (json)
            {
                Dictionary<string, object> outObj = new Dictionary<string, object>();
                outObj["ok"] = true;
                outObj["libDir"] = lib;
                outObj["vendor"] = res.Vendor;
                outObj["notes"] = res.Notes;
                outObj["altium"] = altiumDone;
                outObj["parts"] = partsOut;
                WriteJson(outObj);
            }
            return 0;
        }

        static Dictionary<string, object> ShopToDict(string id, ShopResult r)
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["id"] = id;
            d["name"] = Shops.Name(id);
            d["state"] = r.State == 1 ? "found" : r.State == 2 ? "not_found" : r.State == 3 ? "error" : "loading";
            d["text"] = r.Text;
            d["similar"] = r.Similar;
            d["error"] = r.Error;
            d["searchUrl"] = r.SearchUrl;
            if (r.Offer != null)
            {
                Dictionary<string, object> o = new Dictionary<string, object>();
                o["title"] = r.Offer.Title;
                o["maker"] = r.Offer.Maker;
                o["stock"] = r.Offer.Stock;
                o["onOrder"] = r.Offer.OnOrder;
                o["price"] = r.Offer.Price;
                o["term"] = r.Offer.Term;
                o["url"] = r.Offer.Url;
                d["offer"] = o;
            }
            return d;
        }

        public static int ShopsCmd(string[] args, bool json)
        {
            string mpn = args[1];
            string lcsc = args.Length > 2 ? args[2] : "";
            List<Dictionary<string, object>> rows = new List<Dictionary<string, object>>();
            foreach (string id in Shops.Ids)
            {
                ShopResult r = Shops.Lookup(id, mpn, lcsc);
                if (json) rows.Add(ShopToDict(id, r));
                else Console.WriteLine(Shops.Name(id) + ": " + r.Text + (r.State == 1 ? "  [" + r.Offer.Title + " | " + r.Offer.Maker + " | " + r.Offer.Url + "]" : ""));
            }
            if (json)
            {
                Dictionary<string, object> outObj = new Dictionary<string, object>();
                outObj["ok"] = true;
                outObj["mpn"] = mpn;
                outObj["lcsc"] = lcsc;
                outObj["shops"] = rows;
                WriteJson(outObj);
            }
            return 0;
        }

        public static int LibInfo(string[] args, bool json)
        {
            string dir = ResolveLibDir(args.Length > 1 ? args[1] : null);
            LibReport r = LibMaint.Analyze(dir);
            if (!json)
            {
                if (r.Error != "") Console.WriteLine("error: " + r.Error);
                Console.WriteLine("SchLib " + r.SchFileBytes + " bytes, " + r.Symbols + " symbols; PcbLib " + r.PcbFileBytes + " bytes, " + r.Footprints +
                                  " footprints, " + r.ModelCount + " models (" + r.ModelBytes + " bytes), unused models " + r.UnusedModels +
                                  ", footprints without symbol " + r.FootprintsWithoutSymbol);
                foreach (LibPart lp in r.Parts)
                    Console.WriteLine((lp.Symbol == "" ? "-" : lp.Symbol) + "\t" + (lp.Footprint == "" ? "-" : lp.Footprint) + "\t" + lp.Total + "\t3D=" + lp.Models +
                                      (lp.FootprintMissing ? "\tMISSING-FP" : "") + (lp.SharedFootprint > 0 ? "\tshared" : ""));
                return 0;
            }

            List<Dictionary<string, object>> parts = new List<Dictionary<string, object>>();
            foreach (LibPart lp in r.Parts)
            {
                Dictionary<string, object> po = new Dictionary<string, object>();
                po["symbol"] = lp.Symbol;
                po["footprint"] = lp.Footprint;
                po["description"] = lp.Description;
                po["footprintMissing"] = lp.FootprintMissing;
                po["symbolBytes"] = lp.SymbolBytes;
                po["footprintBytes"] = lp.FootprintBytes;
                po["modelBytes"] = lp.ModelBytes;
                po["totalBytes"] = lp.Total;
                po["models"] = lp.Models;
                po["sharedFootprint"] = lp.SharedFootprint;
                po["sharedModel"] = lp.SharedModel;
                parts.Add(po);
            }
            Dictionary<string, object> outObj = new Dictionary<string, object>();
            outObj["ok"] = r.Error == "";
            outObj["error"] = r.Error;
            outObj["libDir"] = dir;
            outObj["schLibPath"] = LibMaint.SchPath(dir);
            outObj["pcbLibPath"] = LibMaint.PcbPath(dir);
            outObj["schFileBytes"] = r.SchFileBytes;
            outObj["pcbFileBytes"] = r.PcbFileBytes;
            outObj["symbols"] = r.Symbols;
            outObj["footprints"] = r.Footprints;
            outObj["modelCount"] = r.ModelCount;
            outObj["modelBytes"] = r.ModelBytes;
            outObj["unusedModels"] = r.UnusedModels;
            outObj["unusedModelBytes"] = r.UnusedModelBytes;
            outObj["footprintsWithoutSymbol"] = r.FootprintsWithoutSymbol;
            outObj["parts"] = parts;
            WriteJson(outObj);
            return 0;
        }

        public static int LibModify(string[] args, bool json)
        {
            string cmd = args[0];
            string explicitDir = null;
            List<string> syms = new List<string>(), fps = new List<string>();
            for (int i = 1; i < args.Length; i++)
            {
                if (args[i] == "--sym" && i + 1 < args.Length) syms.Add(args[++i]);
                else if (args[i] == "--fp" && i + 1 < args.Length) fps.Add(args[++i]);
                else if (explicitDir == null && !args[i].StartsWith("--")) explicitDir = args[i];
            }
            string dir = ResolveLibDir(explicitDir);
            LibMaint.Result r = cmd == "--lib-delete" ? LibMaint.Delete(dir, syms, fps)
                              : cmd == "--lib-strip3d" ? LibMaint.Strip3D(dir, fps) : LibMaint.PruneModels(dir);
            if (!json)
            {
                Console.WriteLine("symbols " + r.Symbols + ", footprints " + r.Footprints + ", stripped " + r.Stripped + ", models " + r.Models +
                                  ", " + r.BytesBefore + " -> " + r.BytesAfter + " bytes, backup " + r.Backup);
                return 0;
            }
            Dictionary<string, object> outObj = new Dictionary<string, object>();
            outObj["ok"] = true;
            outObj["libDir"] = dir;
            outObj["symbolsDeleted"] = r.Symbols;
            outObj["footprintsDeleted"] = r.Footprints;
            outObj["stripped3d"] = r.Stripped;
            outObj["modelsPruned"] = r.Models;
            outObj["bytesBefore"] = r.BytesBefore;
            outObj["bytesAfter"] = r.BytesAfter;
            outObj["backup"] = r.Backup;
            WriteJson(outObj);
            return 0;
        }

        public static int Repair(string[] args, bool json)
        {
            string dir = ResolveLibDir(args.Length > 1 ? args[1] : null);
            int a = AltiumLib.RepairSchLib(Path.Combine(dir, "EasyLib.SchLib"));
            int b = AltiumLib.RepairPcbLib(Path.Combine(dir, "EasyLib.PcbLib"));
            if (!json)
            {
                Console.WriteLine("repaired: SchLib " + a + ", PcbLib " + b);
                return 0;
            }
            Dictionary<string, object> outObj = new Dictionary<string, object>();
            outObj["ok"] = true;
            outObj["libDir"] = dir;
            outObj["schLibRepaired"] = a;
            outObj["pcbLibRepaired"] = b;
            WriteJson(outObj);
            return 0;
        }

        public static int GostConfigCmd(string[] args, bool json)
        {
            string action = args.Length > 1 ? args[1].ToLowerInvariant() : "show";
            GostConfig cfg;
            if (action == "reset")
            {
                cfg = GostConfig.Reset();
            }
            else if (action == "set")
            {
                if (args.Length < 3) return Fail("usage: --gost-config set <Kind.Prop=Val>...", json, null);
                cfg = GostConfig.Load();
                for (int i = 2; i < args.Length; i++)
                {
                    int eq = args[i].IndexOf('=');
                    if (eq <= 0) return Fail("Expected Key=Value, got: " + args[i], json, null);
                    cfg.ApplyPatch(args[i].Substring(0, eq), args[i].Substring(eq + 1));
                }
                cfg.Save();
            }
            else
            {
                cfg = GostConfig.Load();
            }

            if (!json)
            {
                Console.WriteLine("GOST config: " + GostConfig.FilePath);
                Console.WriteLine("NameSuffix=" + cfg.NameSuffix + ", GridMil=" + cfg.GridMil);
                Console.WriteLine("Resistor:  " + cfg.Resistor.Designator + " " + cfg.Resistor.Orient + " " + cfg.Resistor.LengthMil + "x" + cfg.Resistor.WidthMil);
                Console.WriteLine("Capacitor: " + cfg.Capacitor.Designator + " " + cfg.Capacitor.Orient + " " + cfg.Capacitor.LengthMil + "x" + cfg.Capacitor.WidthMil);
                Console.WriteLine("Ic:        " + cfg.Ic.Designator + " grouping=" + cfg.Ic.PinGrouping + " step=" + cfg.Ic.PinStepMil);
                return 0;
            }

            Dictionary<string, object> outObj = new Dictionary<string, object>();
            outObj["ok"] = true;
            outObj["action"] = action;
            outObj["filePath"] = GostConfig.FilePath;
            outObj["config"] = cfg;
            WriteJson(outObj);
            return 0;
        }
    }
}
