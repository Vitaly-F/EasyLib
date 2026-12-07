// "Настройка ГОСТ" dialog: customize ESKD symbol rules per component type with live preview.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace EasyLib
{
    class GostStepper : BgPanel
    {
        readonly FlatButton btnMinus, btnPlus;
        readonly TextBox tbVal;
        readonly Panel tbWrap;
        readonly string suffix;
        double val, min, max, step;
        bool updatingText;
        public event EventHandler ValueChanged;

        public double Value
        {
            get { return val; }
            set
            {
                double c = Math.Max(min, Math.Min(max, Math.Round(value, 2)));
                if (Math.Abs(c - val) > 1e-4) { val = c; UpdateText(); }
            }
        }

        public int MilValue
        {
            get { return (int)Math.Round(val * 40.0); }
            set { Value = value / 40.0; }
        }

        public GostStepper(double min, double max, double step, string suffix)
        {
            this.min = min; this.max = max; this.step = step; this.val = min; this.suffix = suffix ?? "";
            Height = Ui.D(30);
            Width = Ui.D(148);
            Surface();
            btnMinus = new FlatButton("−", ButtonKind.Secondary, null) { Size = new Size(Ui.D(30), Ui.D(28)) };
            btnPlus = new FlatButton("+", ButtonKind.Secondary, null) { Size = new Size(Ui.D(30), Ui.D(28)) };

            tbWrap = new Panel { BackColor = Theme.Current.InputBg, Padding = new Padding(Ui.D(4), Ui.D(5), Ui.D(4), Ui.D(4)) };
            tbWrap.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.Current.Border))
                    e.Graphics.DrawRectangle(p, 0, 0, tbWrap.Width - 1, tbWrap.Height - 1);
            };
            tbVal = new TextBox
            {
                Dock = DockStyle.Fill, BorderStyle = BorderStyle.None,
                BackColor = Theme.Current.InputBg, ForeColor = Theme.Current.Text,
                Font = Ui.Font(9f), TextAlign = HorizontalAlignment.Center
            };
            tbVal.GotFocus += delegate
            {
                updatingText = true;
                tbVal.Text = val.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                tbVal.SelectAll();
                updatingText = false;
            };
            tbVal.Leave += delegate { CommitText(); };
            tbVal.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; CommitText(); }
            };
            tbWrap.Controls.Add(tbVal);

            UpdateText();
            btnMinus.Click += delegate { SetVal(val - step); };
            btnPlus.Click += delegate { SetVal(val + step); };
            Controls.AddRange(new Control[] { btnMinus, tbWrap, btnPlus });
            Resize += delegate { LayoutStepper(); };
            LayoutStepper();
        }

        void CommitText()
        {
            if (updatingText) return;
            string raw = (tbVal.Text ?? "").Replace(suffix.Trim(), "").Replace(',', '.').Trim();
            double parsed;
            if (double.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out parsed))
                SetVal(parsed);
            UpdateText();
        }

        void UpdateText()
        {
            updatingText = true;
            tbVal.Text = val.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + suffix;
            updatingText = false;
        }

        void LayoutStepper()
        {
            btnMinus.Location = new Point(0, 1);
            btnPlus.Location = new Point(Width - btnPlus.Width, 1);
            tbWrap.SetBounds(btnMinus.Right + 3, 1, Math.Max(10, btnPlus.Left - btnMinus.Right - 6), Height - 2);
        }

        void SetVal(double v)
        {
            double c = Math.Max(min, Math.Min(max, Math.Round(v, 2)));
            if (Math.Abs(c - val) < 1e-4) return;
            val = c;
            UpdateText();
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }
    }

    class GostForm : Form
    {
        static readonly GostKind[] Kinds = new GostKind[]
        {
            GostKind.Resistor, GostKind.Capacitor, GostKind.CapacitorPol,
            GostKind.Inductor, GostKind.Diode, GostKind.TransistorBjt,
            GostKind.TransistorMosfet, GostKind.Connector, GostKind.Crystal, GostKind.Ic
        };

        class PropRow
        {
            public TextLine Label;
            public Control Editor;
            public Control FullRow; // for Toggle rows
        }

        readonly GostConfig working;
        readonly ListBox kindList;
        readonly PreviewBox preview;
        readonly TextLine lblPreviewInfo;
        readonly BgPanel propHost;
        readonly TextBox tbSuffix, tbDesignator;
        readonly DropButton dbOrient, dbPolar, dbGrouping, dbConnStyle;
        readonly GostStepper stLen, stWid, stPinLen, stPinStep, stArcs;
        readonly Toggle tgPinNum, tgPinNames, tgFill, tgCircle, tgFrame, tgAnalog, tgExtra, tgMarks;
        readonly PropRow rDes, rOrient, rLen, rWid, rPinLen, rPinStep, rArcs, rPolar, rGrouping, rConnStyle;
        readonly PropRow rPinNum, rPinNames, rFill, rCircle, rFrame, rAnalog, rExtra, rMarks;
        readonly List<PropRow> allRows = new List<PropRow>();
        bool loadingUi;

        public GostConfig Config { get { return working; } }

        public GostForm(GostConfig current)
        {
            working = CloneConfig(current ?? GostConfig.Load());
            Text = "Настройка ГОСТ (ЕСКД) по типам компонентов";
            Font = Ui.Font(9f);
            Ui.ApplyIcon(this);
            BackColor = Theme.Current.Bg;
            ForeColor = Theme.Current.Text;
            Native.StyleTitleBar(this, Theme.Current);
            ClientSize = new Size(Ui.D(960), Ui.D(600));
            MinimumSize = new Size(Ui.D(820), Ui.D(520));
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };

            // Top: global settings
            BgPanel top = new BgPanel { Dock = DockStyle.Top, Height = Ui.D(52), Padding = new Padding(Ui.D(16), Ui.D(10), Ui.D(16), Ui.D(4)) };
            TextLine lblSuf = new TextLine("Суффикс имени символа:") { Dim = true };
            lblSuf.SetBounds(Ui.D(16), Ui.D(12), Ui.D(175), Ui.D(28));
            Panel sufBox = MakeInputBox(out tbSuffix, working.NameSuffix ?? "", Ui.D(110));
            sufBox.Location = new Point(Ui.D(194), Ui.D(11));
            tbSuffix.TextChanged += delegate { if (!loadingUi) { working.NameSuffix = tbSuffix.Text.Trim(); RefreshPreview(); } };
            TextLine lblSufHint = new TextLine("добавляется к имени в SchLib (например _GOST или пусто)") { Dim = true, FontSize = 8.5f };
            lblSufHint.SetBounds(Ui.D(316), Ui.D(12), Ui.D(420), Ui.D(28));
            top.Controls.AddRange(new Control[] { lblSuf, sufBox, lblSufHint });

            // Bottom buttons
            BgPanel bottom = new BgPanel { Dock = DockStyle.Bottom, Height = Ui.D(58), Padding = new Padding(Ui.D(16), Ui.D(8), Ui.D(16), Ui.D(12)) };
            FlatButton btnReset = new FlatButton("Сбросить на актуальный ГОСТ", ButtonKind.Ghost, null) { Height = Ui.D(34) }.AutoWidth();
            btnReset.Click += delegate
            {
                GostConfig def = GostConfig.CreateDefaults();
                CopyConfig(def, working);
                tbSuffix.Text = working.NameSuffix;
                LoadRuleIntoUi();
                RefreshPreview();
            };
            FlatButton btnCancel = new FlatButton("Отмена", ButtonKind.Ghost, null) { Height = Ui.D(34) }.AutoWidth();
            btnCancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            FlatButton btnSave = new FlatButton("Сохранить", ButtonKind.Primary, null) { Height = Ui.D(34) }.AutoWidth();
            btnSave.Click += delegate { working.Save(); DialogResult = DialogResult.OK; Close(); };
            bottom.Controls.AddRange(new Control[] { btnReset, btnCancel, btnSave });
            bottom.Resize += delegate
            {
                int y = (bottom.Height - btnSave.Height) / 2;
                btnReset.Location = new Point(Ui.D(16), y);
                btnSave.Location = new Point(bottom.Width - btnSave.Width - Ui.D(16), y);
                btnCancel.Location = new Point(btnSave.Left - btnCancel.Width - Ui.D(8), y);
            };

            // Centre 3-column layout
            TableLayoutPanel main = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1,
                Padding = new Padding(Ui.D(16), Ui.D(4), Ui.D(16), Ui.D(4)), BackColor = Color.Transparent
            };
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Ui.D(245)));
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            // Left: owner-drawn component list
            Card leftCard = new Card { Dock = DockStyle.Fill, Padding = new Padding(Ui.D(6)), Margin = new Padding(0, 0, Ui.D(10), 0) };
            kindList = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.Current.Surface,
                ForeColor = Theme.Current.Text,
                Font = Ui.Font(9f),
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = Ui.D(32),
                IntegralHeight = false
            };
            kindList.DrawItem += DrawKindItem;
            foreach (GostKind k in Kinds) kindList.Items.Add(GostConfig.KindLabel(k));
            kindList.SelectedIndexChanged += delegate { kindList.Invalidate(); LoadRuleIntoUi(); RefreshPreview(); };
            leftCard.Controls.Add(kindList);
            main.Controls.Add(leftCard, 0, 0);

            // Middle: clean themed properties (only relevant rows shown!)
            Card midCard = new Card { Dock = DockStyle.Fill, Padding = new Padding(Ui.D(16)), Margin = new Padding(0, 0, Ui.D(10), 0) };
            propHost = new BgPanel { Dock = DockStyle.Fill }.Surface();
            propHost.Resize += delegate { LayoutRows(); };

            Panel desBox = MakeInputBox(out tbDesignator, "", Ui.D(100));
            tbDesignator.TextChanged += delegate { SaveUiToRule(); };
            rDes = AddPropRow("Обозначение (Prefix)", desBox);

            dbOrient = new DropButton("Горизонтально (H)", "Вертикально (V)") { Height = Ui.D(30), Width = Ui.D(165) };
            dbOrient.SelectedChanged += delegate { SaveUiToRule(); };
            rOrient = AddPropRow("Ориентация", dbOrient);

            stLen = new GostStepper(0.5, 25.0, 0.5, " мм");
            stLen.ValueChanged += delegate { SaveUiToRule(); };
            rLen = AddPropRow("Длина тела (мм)", stLen);

            stWid = new GostStepper(1.0, 50.0, 0.5, " мм");
            stWid.ValueChanged += delegate { SaveUiToRule(); };
            rWid = AddPropRow("Ширина тела (мм)", stWid);

            stPinLen = new GostStepper(2.5, 10.0, 2.5, " мм");
            stPinLen.ValueChanged += delegate { SaveUiToRule(); };
            rPinLen = AddPropRow("Длина выводов (мм)", stPinLen);

            stPinStep = new GostStepper(2.5, 10.0, 2.5, " мм");
            stPinStep.ValueChanged += delegate { SaveUiToRule(); };
            rPinStep = AddPropRow("Шаг выводов (мм)", stPinStep);

            stArcs = new GostStepper(2, 6, 1, "");
            stArcs.ValueChanged += delegate { SaveUiToRule(); };
            rArcs = AddPropRow("Число полуокружностей", stArcs);

            dbPolar = new DropButton("Знак + (plus)", "Заливка (filled)", "Оба (both)") { Height = Ui.D(30), Width = Ui.D(165) };
            dbPolar.SelectedChanged += delegate { SaveUiToRule(); };
            rPolar = AddPropRow("Полярность", dbPolar);

            dbGrouping = new DropButton("По функциям (ГОСТ)", "2 стороны (dual)", "Как в исходнике (keep)") { Height = Ui.D(30), Width = Ui.D(185) };
            dbGrouping.SelectedChanged += delegate { SaveUiToRule(); };
            rGrouping = AddPropRow("Группировка пинов", dbGrouping);

            dbConnStyle = new DropButton("Вилка (стрелки >)", "Розетка (вилочки <)", "Клеммник (кружки ○)", "Прямоугольник") { Height = Ui.D(30), Width = Ui.D(185) };
            dbConnStyle.SelectedChanged += delegate { SaveUiToRule(); };
            rConnStyle = AddPropRow("Вид контактов", dbConnStyle);

            tgPinNum = new Toggle("Показывать номера выводов"); tgPinNum.CheckedChanged += delegate { SaveUiToRule(); };
            rPinNum = AddToggleRow(tgPinNum);
            tgPinNames = new Toggle("Показывать имена выводов"); tgPinNames.CheckedChanged += delegate { SaveUiToRule(); };
            rPinNames = AddToggleRow(tgPinNames);
            tgFill = new Toggle("Заливка корпуса (Fill)"); tgFill.CheckedChanged += delegate { SaveUiToRule(); };
            rFill = AddToggleRow(tgFill);
            tgCircle = new Toggle("Окружность корпуса по ГОСТ"); tgCircle.CheckedChanged += delegate { SaveUiToRule(); };
            rCircle = AddToggleRow(tgCircle);
            tgFrame = new Toggle("Рамка корпуса (прямоугольник)"); tgFrame.CheckedChanged += delegate { SaveUiToRule(); };
            rFrame = AddToggleRow(tgFrame);
            tgAnalog = new Toggle("Автопрефикс DD? / DA?"); tgAnalog.CheckedChanged += delegate { SaveUiToRule(); };
            rAnalog = AddToggleRow(tgAnalog);
            tgExtra = new Toggle("Поле типа (DD/DA) сверху УГО"); tgExtra.CheckedChanged += delegate { SaveUiToRule(); };
            rExtra = AddToggleRow(tgExtra);
            tgMarks = new Toggle("Метки инверсии и тактирования"); tgMarks.CheckedChanged += delegate { SaveUiToRule(); };
            rMarks = AddToggleRow(tgMarks);

            midCard.Controls.Add(propHost);
            main.Controls.Add(midCard, 1, 0);

            // Right: live preview
            Card rightCard = new Card { Dock = DockStyle.Fill, Padding = new Padding(Ui.D(8)) };
            preview = new PreviewBox(false, "ПРЕДПРОСМОТР ГОСТ") { Dock = DockStyle.Fill };
            lblPreviewInfo = new TextLine("") { Dock = DockStyle.Bottom, Height = Ui.D(24), Dim = true, FontSize = 8.5f, Align = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter };
            rightCard.Controls.Add(preview);
            rightCard.Controls.Add(lblPreviewInfo);
            main.Controls.Add(rightCard, 2, 0);

            Controls.Add(main);
            Controls.Add(top);
            Controls.Add(bottom);

            kindList.SelectedIndex = 0;
        }

        Panel MakeInputBox(out TextBox tb, string initial, int width)
        {
            Panel wrap = new Panel { Size = new Size(width, Ui.D(30)), BackColor = Theme.Current.InputBg, Padding = new Padding(Ui.D(8), Ui.D(5), Ui.D(8), Ui.D(4)) };
            wrap.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen p = new Pen(Theme.Current.Border))
                    e.Graphics.DrawRectangle(p, 0, 0, wrap.Width - 1, wrap.Height - 1);
            };
            tb = new TextBox
            {
                Text = initial, Dock = DockStyle.Fill, BorderStyle = BorderStyle.None,
                BackColor = Theme.Current.InputBg, ForeColor = Theme.Current.Text, Font = Ui.Font(9f)
            };
            wrap.Controls.Add(tb);
            return wrap;
        }

        PropRow AddPropRow(string label, Control editor)
        {
            TextLine lbl = new TextLine(label) { Dim = true };
            propHost.Controls.Add(lbl);
            propHost.Controls.Add(editor);
            PropRow r = new PropRow { Label = lbl, Editor = editor };
            allRows.Add(r);
            return r;
        }

        PropRow AddToggleRow(Toggle t)
        {
            propHost.Controls.Add(t);
            PropRow r = new PropRow { FullRow = t };
            allRows.Add(r);
            return r;
        }

        void DrawKindItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) != 0;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Brush bg = new SolidBrush(Theme.Current.Surface)) g.FillRectangle(bg, e.Bounds);
            if (sel)
            {
                Rectangle r = new Rectangle(e.Bounds.X + 2, e.Bounds.Y + 2, e.Bounds.Width - 4, e.Bounds.Height - 4);
                using (GraphicsPath path = RoundedRect(r, Ui.D(6)))
                using (Brush sb = new SolidBrush(Theme.Current.Selection))
                    g.FillPath(sb, path);
            }
            string txt = kindList.Items[e.Index].ToString();
            Color fg = sel ? Theme.Current.Text : Theme.Current.TextDim;
            TextRenderer.DrawText(g, txt, kindList.Font,
                new Rectangle(e.Bounds.X + Ui.D(10), e.Bounds.Y, e.Bounds.Width - Ui.D(16), e.Bounds.Height),
                fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        static GraphicsPath RoundedRect(Rectangle r, int rad)
        {
            int d = rad * 2;
            GraphicsPath p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        GostKind SelectedKind
        {
            get
            {
                int i = kindList.SelectedIndex;
                return i >= 0 && i < Kinds.Length ? Kinds[i] : GostKind.Resistor;
            }
        }

        void SetRowVisible(PropRow r, bool vis)
        {
            if (r.FullRow != null) r.FullRow.Visible = vis;
            if (r.Label != null) r.Label.Visible = vis;
            if (r.Editor != null) r.Editor.Visible = vis;
        }

        void LayoutRows()
        {
            int y = Ui.D(4);
            int w = propHost.ClientSize.Width;
            foreach (PropRow r in allRows)
            {
                if (r.FullRow != null)
                {
                    if (!r.FullRow.Visible) continue;
                    r.FullRow.SetBounds(0, y, w, Ui.D(30));
                    y += Ui.D(34);
                }
                else
                {
                    if (!r.Editor.Visible) continue;
                    int ew = r.Editor.Width;
                    r.Editor.Location = new Point(Math.Max(Ui.D(150), w - ew), y);
                    r.Label.SetBounds(0, y, Math.Max(60, r.Editor.Left - Ui.D(8)), Ui.D(30));
                    y += Ui.D(36);
                }
            }
        }

        void LoadRuleIntoUi()
        {
            loadingUi = true;
            try
            {
                GostKind k = SelectedKind;
                GostRule r = working.RuleFor(k);
                tbDesignator.Text = r.Designator ?? "";
                dbOrient.Selected = r.Orient == "V" ? 1 : 0;
                stLen.MilValue = r.LengthMil;
                stWid.MilValue = r.WidthMil;
                stPinLen.MilValue = r.PinLenMil;
                stPinStep.MilValue = r.PinStepMil;
                stArcs.Value = r.ArcCount;
                dbPolar.Selected = r.PolarStyle == "filled" ? 1 : r.PolarStyle == "both" ? 2 : 0;
                dbGrouping.Selected = r.PinGrouping == "dual" ? 1 : r.PinGrouping == "keep" ? 2 : 0;
                dbConnStyle.Selected = r.ConnectorStyle == "socket" ? 1 : r.ConnectorStyle == "terminal" ? 2 : r.ConnectorStyle == "box" ? 3 : 0;
                tgPinNum.Checked = r.ShowPinNum;
                tgPinNames.Checked = r.ShowPinNames;
                tgFill.Checked = r.FillBody;
                tgCircle.Checked = r.DrawCircle;
                tgFrame.Checked = r.DrawFrame;
                tgAnalog.Checked = r.AutoAnalogPrefix;
                tgExtra.Checked = r.ShowExtraField;
                tgMarks.Checked = r.ShowPinTypeMarks;

                bool twoPin = k == GostKind.Resistor || k == GostKind.Capacitor || k == GostKind.CapacitorPol || k == GostKind.Inductor || k == GostKind.Diode;
                bool isIc = k == GostKind.Ic;
                bool isBox = isIc || k == GostKind.Connector;
                bool isVt = k == GostKind.TransistorBjt || k == GostKind.TransistorMosfet;

                SetRowVisible(rDes, true);
                SetRowVisible(rOrient, twoPin);
                SetRowVisible(rLen, k == GostKind.Resistor || k == GostKind.Capacitor || k == GostKind.CapacitorPol || k == GostKind.Inductor || k == GostKind.Diode);
                SetRowVisible(rWid, twoPin || isBox);
                SetRowVisible(rPinLen, true);
                SetRowVisible(rPinStep, isBox);
                SetRowVisible(rArcs, k == GostKind.Inductor);
                SetRowVisible(rPolar, k == GostKind.CapacitorPol);
                SetRowVisible(rGrouping, isIc);
                SetRowVisible(rConnStyle, k == GostKind.Connector);
                SetRowVisible(rPinNum, true);
                SetRowVisible(rPinNames, isBox);
                SetRowVisible(rFill, k == GostKind.Resistor || k == GostKind.Diode || isBox);
                SetRowVisible(rCircle, isVt);
                SetRowVisible(rFrame, k == GostKind.Connector);
                SetRowVisible(rAnalog, isIc);
                SetRowVisible(rExtra, isIc);
                SetRowVisible(rMarks, isIc);
                LayoutRows();
            }
            finally { loadingUi = false; }
        }

        void SaveUiToRule()
        {
            if (loadingUi) return;
            GostKind k = SelectedKind;
            GostRule r = working.RuleFor(k);
            r.Designator = tbDesignator.Text.Trim();
            r.Orient = dbOrient.Selected == 1 ? "V" : "H";
            r.LengthMil = stLen.MilValue;
            r.WidthMil = stWid.MilValue;
            r.PinLenMil = stPinLen.MilValue;
            r.PinStepMil = stPinStep.MilValue;
            r.ArcCount = (int)stArcs.Value;
            r.PolarStyle = dbPolar.Selected == 1 ? "filled" : dbPolar.Selected == 2 ? "both" : "plus";
            r.PinGrouping = dbGrouping.Selected == 1 ? "dual" : dbGrouping.Selected == 2 ? "keep" : "functional";
            r.ConnectorStyle = dbConnStyle.Selected == 1 ? "socket" : dbConnStyle.Selected == 2 ? "terminal" : dbConnStyle.Selected == 3 ? "box" : "plug";
            r.ShowPinNum = tgPinNum.Checked;
            r.ShowPinNames = tgPinNames.Checked;
            r.FillBody = tgFill.Checked;
            r.DrawCircle = tgCircle.Checked;
            r.DrawFrame = tgFrame.Checked;
            r.AutoAnalogPrefix = tgAnalog.Checked;
            r.ShowExtraField = tgExtra.Checked;
            r.ShowPinTypeMarks = tgMarks.Checked;
            RefreshPreview();
        }

        void RefreshPreview()
        {
            Part sample = MakeSample(SelectedKind);
            Part converted = Gost.Convert(sample, working, SelectedKind);
            preview.SetPart(converted);
            lblPreviewInfo.Text = "Обозначение: " + converted.Prefix + "   ·   Имя: " + converted.Title;
        }

        static Part MakeSample(GostKind k)
        {
            Part p = new Part { Title = "Sample" };
            switch (k)
            {
                case GostKind.Resistor:
                    p.Prefix = "R?"; p.Title = "10k 0603";
                    p.Pins.Add(new SPin { Num = "1", Name = "1" });
                    p.Pins.Add(new SPin { Num = "2", Name = "2" });
                    break;
                case GostKind.Capacitor:
                    p.Prefix = "C?"; p.Title = "100nF";
                    p.Pins.Add(new SPin { Num = "1", Name = "1" });
                    p.Pins.Add(new SPin { Num = "2", Name = "2" });
                    break;
                case GostKind.CapacitorPol:
                    p.Prefix = "C?"; p.Title = "10uF Tantalum";
                    p.Pins.Add(new SPin { Num = "1", Name = "+" });
                    p.Pins.Add(new SPin { Num = "2", Name = "-" });
                    break;
                case GostKind.Inductor:
                    p.Prefix = "L?"; p.Title = "10uH";
                    p.Pins.Add(new SPin { Num = "1", Name = "1" });
                    p.Pins.Add(new SPin { Num = "2", Name = "2" });
                    break;
                case GostKind.Diode:
                    p.Prefix = "D?"; p.Title = "1N4148";
                    p.Pins.Add(new SPin { Num = "1", Name = "A" });
                    p.Pins.Add(new SPin { Num = "2", Name = "K" });
                    break;
                case GostKind.TransistorBjt:
                    p.Prefix = "Q?"; p.Title = "BC847 NPN";
                    p.Pins.Add(new SPin { Num = "1", Name = "B" });
                    p.Pins.Add(new SPin { Num = "2", Name = "E" });
                    p.Pins.Add(new SPin { Num = "3", Name = "C" });
                    break;
                case GostKind.TransistorMosfet:
                    p.Prefix = "Q?"; p.Title = "AO3400 NMOS";
                    p.Pins.Add(new SPin { Num = "1", Name = "G" });
                    p.Pins.Add(new SPin { Num = "2", Name = "S" });
                    p.Pins.Add(new SPin { Num = "3", Name = "D" });
                    break;
                case GostKind.Connector:
                    p.Prefix = "J?"; p.Title = "HDR-1x4";
                    for (int i = 1; i <= 4; i++) p.Pins.Add(new SPin { Num = i.ToString(), Name = "P" + i });
                    break;
                case GostKind.Crystal:
                    p.Prefix = "Y?"; p.Title = "8MHz Crystal";
                    p.Pins.Add(new SPin { Num = "1", Name = "X1" });
                    p.Pins.Add(new SPin { Num = "2", Name = "X2" });
                    p.Pins.Add(new SPin { Num = "3", Name = "GND" });
                    break;
                default:
                    p.Prefix = "U?"; p.Title = "74HC165";
                    p.Pins.Add(new SPin { Num = "1", Name = "SH/LD", Elec = 1, Dot = true });
                    p.Pins.Add(new SPin { Num = "2", Name = "CLK", Elec = 1, Clock = true });
                    p.Pins.Add(new SPin { Num = "10", Name = "SER", Elec = 1 });
                    p.Pins.Add(new SPin { Num = "9", Name = "QH", Elec = 2 });
                    p.Pins.Add(new SPin { Num = "7", Name = "~QH", Elec = 2, Dot = true });
                    p.Pins.Add(new SPin { Num = "16", Name = "VCC", Elec = 4 });
                    p.Pins.Add(new SPin { Num = "8", Name = "GND", Elec = 4 });
                    break;
            }
            return p;
        }

        static GostConfig CloneConfig(GostConfig src)
        {
            GostConfig c = new GostConfig { Version = src.Version, NameSuffix = src.NameSuffix, GridMil = src.GridMil };
            CopyConfig(src, c);
            return c;
        }

        static void CopyConfig(GostConfig src, GostConfig dst)
        {
            dst.Version = src.Version;
            dst.NameSuffix = src.NameSuffix;
            dst.GridMil = src.GridMil;
            dst.Resistor = src.Resistor.Clone();
            dst.Capacitor = src.Capacitor.Clone();
            dst.CapacitorPol = src.CapacitorPol.Clone();
            dst.Inductor = src.Inductor.Clone();
            dst.Diode = src.Diode.Clone();
            dst.TransistorBjt = src.TransistorBjt.Clone();
            dst.TransistorMosfet = src.TransistorMosfet.Clone();
            dst.Connector = src.Connector.Clone();
            dst.Crystal = src.Crystal.Clone();
            dst.Ic = src.Ic.Clone();
        }
    }
}
