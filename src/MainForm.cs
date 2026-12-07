using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace AutoClicker
{
    internal sealed class MainForm : Form
    {
        private const int WM_HOTKEY = 0x0312;

        private const int HotkeyStart = 0xA001;
        private const int HotkeyStop = 0xA002;
        private const int HotkeyPick = 0xA003;

        private const uint ModNoRepeat = 0x4000;
        private const uint VkF6 = 0x75;
        private const uint VkF7 = 0x76;
        private const uint VkF8 = 0x77;

        private static readonly Color BackgroundColor = Color.FromArgb(245, 247, 251);
        private static readonly Color InkColor = Color.FromArgb(15, 23, 42);
        private static readonly Color MutedColor = Color.FromArgb(100, 116, 139);
        private static readonly Color AccentColor = Color.FromArgb(37, 99, 235);
        private static readonly Color SuccessColor = Color.FromArgb(5, 150, 105);
        private static readonly Color WarningColor = Color.FromArgb(217, 119, 6);
        private static readonly Color ErrorColor = Color.FromArgb(220, 38, 38);

        private readonly ClickEngine _engine = new ClickEngine();

        private TextBox _txtX;
        private TextBox _txtY;
        private NumericUpDown _numInterval;
        private NumericUpDown _numCount;
        private ComboBox _cmbButton;
        private CheckBox _chkRestore;
        private CheckBox _chkTopMost;
        private Button _btnPick;
        private Button _btnStart;
        private Button _btnStop;
        private Label _lblStatus;
        private Label _lblCount;
        private Label _lblHint;
        private Label _lblCursor;
        private Label _lblHotkeys;
        private ProgressBar _progress;
        private Timer _uiTimer;
        private Timer _pickTimer;
        private int _pickSeconds;
        private AppSettings _settings;

        public MainForm()
        {
            InitializeWindow();
            BuildUi();

            _settings = AppSettings.Load();
            ApplySettings(_settings);
            SetStatus("设置好坐标与点击次数后，点击“开始连点”", InkColor);

            _engine.Finished += EngineFinished;

            _uiTimer = new Timer();
            _uiTimer.Interval = 120;
            _uiTimer.Tick += UiTimerTick;
            _uiTimer.Start();

            _pickTimer = new Timer();
            _pickTimer.Interval = 1000;
            _pickTimer.Tick += PickTimerTick;
        }

        private void InitializeWindow()
        {
            Text = "鼠标连点器";
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            BackColor = BackgroundColor;
            ForeColor = InkColor;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(520, 520);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;

            try
            {
                Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
            }

            FormClosing += MainFormClosing;
        }

        private void BuildUi()
        {
            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.ColumnCount = 1;
            root.RowCount = 8;
            root.Padding = new Padding(16, 12, 16, 10);
            root.BackColor = BackgroundColor;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 92F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 132F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));

            root.Controls.Add(BuildHeader(), 0, 0);
            root.Controls.Add(BuildPositionGroup(), 0, 1);
            root.Controls.Add(BuildParameterGroup(), 0, 2);
            root.Controls.Add(BuildOptionsGroup(), 0, 3);
            root.Controls.Add(BuildButtons(), 0, 5);
            root.Controls.Add(BuildStatusPanel(), 0, 6);
            root.Controls.Add(BuildFooter(), 0, 7);

            Controls.Add(root);
        }

        private Control BuildHeader()
        {
            TableLayoutPanel panel = new TableLayoutPanel();
            panel.Dock = DockStyle.Fill;
            panel.ColumnCount = 1;
            panel.RowCount = 2;
            panel.Margin = new Padding(0);
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F));

            Label title = new Label();
            title.Text = "鼠标连点器";
            title.Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold, GraphicsUnit.Point);
            title.ForeColor = InkColor;
            title.Dock = DockStyle.Fill;
            title.TextAlign = ContentAlignment.BottomLeft;
            title.Margin = new Padding(0);

            _lblHotkeys = new Label();
            _lblHotkeys.Text = "F6 开始 · F7 停止 · F8 拾取鼠标位置";
            _lblHotkeys.Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Regular, GraphicsUnit.Point);
            _lblHotkeys.ForeColor = MutedColor;
            _lblHotkeys.Dock = DockStyle.Fill;
            _lblHotkeys.TextAlign = ContentAlignment.TopLeft;
            _lblHotkeys.Margin = new Padding(0);

            panel.Controls.Add(title, 0, 0);
            panel.Controls.Add(_lblHotkeys, 0, 1);
            return panel;
        }

        private Control BuildPositionGroup()
        {
            GroupBox group = new GroupBox();
            group.Text = "点击位置";
            group.Dock = DockStyle.Fill;
            group.Margin = new Padding(0, 0, 0, 8);
            group.ForeColor = InkColor;
            group.Padding = new Padding(10, 4, 10, 6);

            TableLayoutPanel table = new TableLayoutPanel();
            table.Dock = DockStyle.Fill;
            table.ColumnCount = 6;
            table.RowCount = 2;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 54F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 54F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 116F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            Label lblX = MakeRowLabel("X 坐标");
            Label lblY = MakeRowLabel("Y 坐标");

            _txtX = MakeCoordinateBox();
            _txtX.Name = "txtX";
            _txtY = MakeCoordinateBox();
            _txtY.Name = "txtY";

            _btnPick = new Button();
            _btnPick.Name = "btnPick";
            _btnPick.Text = "拾取坐标";
            _btnPick.Dock = DockStyle.Fill;
            _btnPick.Margin = new Padding(4, 2, 0, 2);
            _btnPick.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
            _btnPick.BackColor = Color.FromArgb(226, 232, 240);
            _btnPick.ForeColor = InkColor;
            _btnPick.FlatStyle = FlatStyle.Flat;
            _btnPick.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            _btnPick.FlatAppearance.BorderSize = 1;
            _btnPick.UseVisualStyleBackColor = false;
            _btnPick.Cursor = Cursors.Hand;
            _btnPick.Click += PickClick;

            _lblHint = new Label();
            _lblHint.Name = "lblHint";
            _lblHint.Text = "提示：把鼠标放到目标位置，3 秒后自动记录";
            _lblHint.ForeColor = MutedColor;
            _lblHint.Dock = DockStyle.Fill;
            _lblHint.TextAlign = ContentAlignment.MiddleLeft;
            _lblHint.AutoEllipsis = true;
            _lblHint.Margin = new Padding(0, 0, 4, 0);

            table.Controls.Add(lblX, 0, 0);
            table.Controls.Add(_txtX, 1, 0);
            table.Controls.Add(lblY, 2, 0);
            table.Controls.Add(_txtY, 3, 0);
            table.Controls.Add(_btnPick, 4, 0);
            table.Controls.Add(_lblHint, 0, 1);
            table.SetColumnSpan(_lblHint, 6);

            group.Controls.Add(table);
            return group;
        }

        private Control BuildParameterGroup()
        {
            GroupBox group = new GroupBox();
            group.Text = "点击参数";
            group.Dock = DockStyle.Fill;
            group.Margin = new Padding(0, 0, 0, 10);
            group.ForeColor = InkColor;
            group.Padding = new Padding(10, 4, 10, 6);

            TableLayoutPanel table = new TableLayoutPanel();
            table.Dock = DockStyle.Fill;
            table.ColumnCount = 3;
            table.RowCount = 3;
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 78F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 33.33F));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 33.34F));

            _numInterval = new NumericUpDown();
            _numInterval.Name = "numInterval";
            _numInterval.Minimum = 1M;
            _numInterval.Maximum = 3600000M;
            _numInterval.Value = 100M;
            _numInterval.ThousandsSeparator = true;
            _numInterval.Dock = DockStyle.Fill;
            _numInterval.Margin = new Padding(0, 4, 8, 4);

            _numCount = new NumericUpDown();
            _numCount.Name = "numCount";
            _numCount.Minimum = 0M;
            _numCount.Maximum = 1000000000M;
            _numCount.Value = 0M;
            _numCount.ThousandsSeparator = true;
            _numCount.Dock = DockStyle.Fill;
            _numCount.Margin = new Padding(0, 4, 8, 4);

            _cmbButton = new ComboBox();
            _cmbButton.Name = "cmbButton";
            _cmbButton.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbButton.Items.Add("左键");
            _cmbButton.Items.Add("右键");
            _cmbButton.Items.Add("中键");
            _cmbButton.SelectedIndex = 0;
            _cmbButton.Dock = DockStyle.Fill;
            _cmbButton.Margin = new Padding(0, 4, 8, 4);

            table.Controls.Add(MakeRowLabel("点击间隔"), 0, 0);
            table.Controls.Add(_numInterval, 1, 0);
            table.Controls.Add(MakeUnitLabel("毫秒（1 秒 = 1000 毫秒）"), 2, 0);

            table.Controls.Add(MakeRowLabel("点击次数"), 0, 1);
            table.Controls.Add(_numCount, 1, 1);
            table.Controls.Add(MakeUnitLabel("次（填 0 表示一直点击，直到按 F7）"), 2, 1);

            table.Controls.Add(MakeRowLabel("鼠标按键"), 0, 2);
            table.Controls.Add(_cmbButton, 1, 2);
            table.Controls.Add(MakeUnitLabel(""), 2, 2);

            group.Controls.Add(table);
            return group;
        }

        private Control BuildOptionsGroup()
        {
            GroupBox group = new GroupBox();
            group.Text = "选项";
            group.Dock = DockStyle.Fill;
            group.Margin = new Padding(0, 0, 0, 8);
            group.ForeColor = InkColor;
            group.Padding = new Padding(10, 4, 10, 4);

            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.FlowDirection = FlowDirection.LeftToRight;
            flow.WrapContents = false;
            flow.Padding = new Padding(4, 2, 0, 0);

            _chkRestore = new CheckBox();
            _chkRestore.Text = "结束后恢复鼠标位置";
            _chkRestore.Checked = true;
            _chkRestore.AutoSize = true;
            _chkRestore.ForeColor = InkColor;
            _chkRestore.Margin = new Padding(0, 2, 24, 0);

            _chkTopMost = new CheckBox();
            _chkTopMost.Text = "窗口置顶";
            _chkTopMost.AutoSize = true;
            _chkTopMost.ForeColor = InkColor;
            _chkTopMost.Margin = new Padding(0, 2, 0, 0);
            _chkTopMost.CheckedChanged += delegate { TopMost = _chkTopMost.Checked; };

            flow.Controls.Add(_chkRestore);
            flow.Controls.Add(_chkTopMost);

            group.Controls.Add(flow);
            return group;
        }

        private Control BuildButtons()
        {
            TableLayoutPanel table = new TableLayoutPanel();
            table.Dock = DockStyle.Fill;
            table.ColumnCount = 2;
            table.RowCount = 1;
            table.Margin = new Padding(0, 4, 0, 8);
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44F));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _btnStart = new Button();
            _btnStart.Name = "btnStart";
            _btnStart.Text = "开始连点  (F6)";
            _btnStart.Dock = DockStyle.Fill;
            _btnStart.Margin = new Padding(0, 0, 8, 0);
            _btnStart.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold, GraphicsUnit.Point);
            _btnStart.BackColor = AccentColor;
            _btnStart.ForeColor = Color.White;
            _btnStart.FlatStyle = FlatStyle.Flat;
            _btnStart.FlatAppearance.BorderSize = 0;
            _btnStart.UseVisualStyleBackColor = false;
            _btnStart.Cursor = Cursors.Hand;
            _btnStart.Click += StartClick;

            _btnStop = new Button();
            _btnStop.Name = "btnStop";
            _btnStop.Text = "停止  (F7)";
            _btnStop.Dock = DockStyle.Fill;
            _btnStop.Margin = new Padding(0);
            _btnStop.Font = new Font("Microsoft YaHei UI", 11F, FontStyle.Bold, GraphicsUnit.Point);
            _btnStop.BackColor = Color.FromArgb(226, 232, 240);
            _btnStop.ForeColor = Color.FromArgb(51, 65, 85);
            _btnStop.FlatStyle = FlatStyle.Flat;
            _btnStop.FlatAppearance.BorderSize = 0;
            _btnStop.UseVisualStyleBackColor = false;
            _btnStop.Enabled = false;
            _btnStop.Cursor = Cursors.Hand;
            _btnStop.Click += StopClick;

            table.Controls.Add(_btnStart, 0, 0);
            table.Controls.Add(_btnStop, 1, 0);
            return table;
        }

        private Control BuildStatusPanel()
        {
            TableLayoutPanel table = new TableLayoutPanel();
            table.Dock = DockStyle.Fill;
            table.ColumnCount = 2;
            table.RowCount = 2;
            table.Margin = new Padding(0, 0, 0, 4);
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            _lblStatus = new Label();
            _lblStatus.Name = "lblStatus";
            _lblStatus.Text = "就绪";
            _lblStatus.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold, GraphicsUnit.Point);
            _lblStatus.ForeColor = InkColor;
            _lblStatus.Dock = DockStyle.Fill;
            _lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            _lblStatus.AutoEllipsis = true;
            _lblStatus.Margin = new Padding(0);

            _lblCount = new Label();
            _lblCount.Name = "lblCount";
            _lblCount.Text = "已点击 0 次";
            _lblCount.ForeColor = MutedColor;
            _lblCount.Dock = DockStyle.Fill;
            _lblCount.TextAlign = ContentAlignment.MiddleRight;
            _lblCount.AutoSize = true;
            _lblCount.Margin = new Padding(0);

            _progress = new ProgressBar();
            _progress.Dock = DockStyle.Fill;
            _progress.Minimum = 0;
            _progress.Maximum = 100;
            _progress.Value = 0;
            _progress.Margin = new Padding(0, 4, 0, 2);
            _progress.Style = ProgressBarStyle.Continuous;

            table.Controls.Add(_lblStatus, 0, 0);
            table.Controls.Add(_lblCount, 1, 0);
            table.Controls.Add(_progress, 0, 1);
            table.SetColumnSpan(_progress, 2);
            return table;
        }

        private Control BuildFooter()
        {
            TableLayoutPanel table = new TableLayoutPanel();
            table.Dock = DockStyle.Fill;
            table.ColumnCount = 2;
            table.RowCount = 1;
            table.Margin = new Padding(0);
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            Label footer = new Label();
            footer.Text = "设置自动保存到程序目录的 settings.ini";
            footer.Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Regular, GraphicsUnit.Point);
            footer.ForeColor = Color.FromArgb(148, 163, 184);
            footer.Dock = DockStyle.Fill;
            footer.TextAlign = ContentAlignment.MiddleLeft;
            footer.Margin = new Padding(0);

            _lblCursor = new Label();
            _lblCursor.Name = "lblCursor";
            _lblCursor.Text = "当前鼠标：0, 0";
            _lblCursor.Font = new Font("Microsoft YaHei UI", 8F, FontStyle.Regular, GraphicsUnit.Point);
            _lblCursor.ForeColor = Color.FromArgb(148, 163, 184);
            _lblCursor.Dock = DockStyle.Fill;
            _lblCursor.TextAlign = ContentAlignment.MiddleRight;
            _lblCursor.AutoSize = true;
            _lblCursor.Margin = new Padding(0);

            table.Controls.Add(footer, 0, 0);
            table.Controls.Add(_lblCursor, 1, 0);
            return table;
        }

        private static Label MakeRowLabel(string text)
        {
            Label label = new Label();
            label.Text = text;
            label.ForeColor = InkColor;
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Margin = new Padding(0);
            return label;
        }

        private static Label MakeUnitLabel(string text)
        {
            Label label = new Label();
            label.Text = text;
            label.ForeColor = MutedColor;
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.AutoEllipsis = true;
            label.Margin = new Padding(0);
            return label;
        }

        private static TextBox MakeCoordinateBox()
        {
            TextBox box = new TextBox();
            box.Text = "0";
            box.TextAlign = HorizontalAlignment.Center;
            box.BorderStyle = BorderStyle.FixedSingle;
            box.Dock = DockStyle.Fill;
            box.Margin = new Padding(0, 4, 12, 4);
            box.Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Regular, GraphicsUnit.Point);
            return box;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);

            Native.UnregisterHotKey(Handle, HotkeyStart);
            Native.UnregisterHotKey(Handle, HotkeyStop);
            Native.UnregisterHotKey(Handle, HotkeyPick);

            bool ok = Native.RegisterHotKey(Handle, HotkeyStart, ModNoRepeat, VkF6);
            ok = Native.RegisterHotKey(Handle, HotkeyStop, ModNoRepeat, VkF7) && ok;
            ok = Native.RegisterHotKey(Handle, HotkeyPick, ModNoRepeat, VkF8) && ok;

            if (!ok && _lblHotkeys != null)
            {
                _lblHotkeys.Text = "提示：F6 / F7 / F8 全局热键被其他程序占用，请使用窗口按钮";
                _lblHotkeys.ForeColor = WarningColor;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HotkeyStart)
                {
                    StartClick(null, EventArgs.Empty);
                }
                else if (id == HotkeyStop)
                {
                    StopClick(null, EventArgs.Empty);
                }
                else if (id == HotkeyPick)
                {
                    CaptureCurrentPosition();
                }
            }

            base.WndProc(ref m);
        }

        private void PickClick(object sender, EventArgs e)
        {
            if (_engine.IsRunning)
            {
                return;
            }

            _pickSeconds = 3;
            _btnPick.Enabled = false;
            _lblHint.ForeColor = AccentColor;
            _lblHint.Text = "3 秒后记录鼠标位置…";
            _pickTimer.Start();
        }

        private void PickTimerTick(object sender, EventArgs e)
        {
            _pickSeconds--;
            if (_pickSeconds > 0)
            {
                _lblHint.Text = string.Format("{0} 秒后记录鼠标位置…", _pickSeconds);
                return;
            }

            _pickTimer.Stop();
            CaptureCurrentPosition();
        }

        private void CaptureCurrentPosition()
        {
            if (_engine.IsRunning)
            {
                return;
            }

            _pickTimer.Stop();
            _btnPick.Enabled = true;

            Native.POINT point;
            if (!Native.GetCursorPos(out point))
            {
                SetStatus("无法读取鼠标位置", ErrorColor);
                return;
            }

            _txtX.Text = point.X.ToString(CultureInfo.InvariantCulture);
            _txtY.Text = point.Y.ToString(CultureInfo.InvariantCulture);
            _lblHint.ForeColor = MutedColor;
            _lblHint.Text = string.Format("已记录：({0}, {1})，按 F8 可重新拾取", point.X, point.Y);
            SetStatus("坐标已更新", SuccessColor);
            SaveCurrentSettings();
        }

        private void StartClick(object sender, EventArgs e)
        {
            if (_engine.IsRunning)
            {
                return;
            }

            int x;
            int y;
            if (!TryParseCoordinate(_txtX.Text, out x))
            {
                SetStatus("X 坐标无效，请输入整数", ErrorColor);
                _txtX.Focus();
                _txtX.SelectAll();
                return;
            }
            if (!TryParseCoordinate(_txtY.Text, out y))
            {
                SetStatus("Y 坐标无效，请输入整数", ErrorColor);
                _txtY.Focus();
                _txtY.SelectAll();
                return;
            }

            int interval = (int)_numInterval.Value;
            int count = (int)_numCount.Value;
            ClickButton button = (ClickButton)_cmbButton.SelectedIndex;
            bool restore = _chkRestore.Checked;

            SaveCurrentSettings();
            ResetProgress(count);
            SetRunningUi(true);
            _lblCount.Text = "已点击 0 次";

            bool started = _engine.Start(x, y, interval, count, button, restore);
            if (!started)
            {
                SetRunningUi(false);
                SetStatus("启动失败：已有任务正在运行", ErrorColor);
                return;
            }

            if (count > 0)
            {
                SetStatus(string.Format("正在连点 ({0}, {1})，共 {2} 次，按 F7 停止", x, y, count), AccentColor);
            }
            else
            {
                SetStatus(string.Format("正在无限连点 ({0}, {1})，按 F7 停止", x, y), AccentColor);
            }
        }

        private void StopClick(object sender, EventArgs e)
        {
            if (!_engine.IsRunning)
            {
                return;
            }

            _btnStop.Enabled = false;
            SetStatus("正在停止…", WarningColor);
            _engine.Stop();
        }

        private void EngineFinished(ClickResult result, int clicks)
        {
            if (IsDisposed)
            {
                return;
            }

            try
            {
                BeginInvoke(new Action<ClickResult, int>(HandleFinished), result, clicks);
            }
            catch (InvalidOperationException)
            {
            }
        }

        private void HandleFinished(ClickResult result, int clicks)
        {
            SetRunningUi(false);
            _progress.Style = ProgressBarStyle.Continuous;
            _lblCount.Text = string.Format("共点击 {0} 次", clicks);

            if (result == ClickResult.Completed)
            {
                _progress.Value = _progress.Maximum;
                SetStatus(string.Format("已完成 {0} 次点击", clicks), SuccessColor);
            }
            else if (result == ClickResult.Stopped)
            {
                _progress.Value = Math.Min(clicks, _progress.Maximum);
                SetStatus(string.Format("已停止，共点击 {0} 次", clicks), WarningColor);
            }
            else
            {
                SetStatus("点击失败：" + (_engine.LastError ?? "未知错误"), ErrorColor);
            }
        }

        private void ResetProgress(int count)
        {
            _progress.Style = ProgressBarStyle.Continuous;
            _progress.MarqueeAnimationSpeed = 0;
            if (count > 0)
            {
                _progress.Minimum = 0;
                _progress.Maximum = count;
                _progress.Value = 0;
            }
            else
            {
                _progress.Minimum = 0;
                _progress.Maximum = 100;
                _progress.Value = 0;
                _progress.Style = ProgressBarStyle.Marquee;
                _progress.MarqueeAnimationSpeed = 25;
            }
        }

        private void UiTimerTick(object sender, EventArgs e)
        {
            if (_engine.IsRunning)
            {
                int clicks = _engine.ClicksDone;
                _lblCount.Text = string.Format("已点击 {0} 次", clicks);
                if (_progress.Style == ProgressBarStyle.Continuous && _progress.Maximum > 0)
                {
                    _progress.Value = Math.Min(clicks, _progress.Maximum);
                }
            }

            Native.POINT point;
            if (Native.GetCursorPos(out point))
            {
                _lblCursor.Text = string.Format("当前鼠标：{0}, {1}", point.X, point.Y);
            }
        }

        private void SetRunningUi(bool running)
        {
            _btnStart.Enabled = !running;
            _btnStop.Enabled = running;
            _txtX.Enabled = !running;
            _txtY.Enabled = !running;
            _numInterval.Enabled = !running;
            _numCount.Enabled = !running;
            _cmbButton.Enabled = !running;
            _btnPick.Enabled = !running;
            _chkRestore.Enabled = !running;
            _btnStart.BackColor = running ? Color.FromArgb(148, 163, 184) : AccentColor;

            if (running)
            {
                _pickTimer.Stop();
            }
        }

        private void SetStatus(string text, Color color)
        {
            _lblStatus.Text = text;
            _lblStatus.ForeColor = color;
        }

        private void ApplySettings(AppSettings settings)
        {
            _txtX.Text = settings.X.ToString(CultureInfo.InvariantCulture);
            _txtY.Text = settings.Y.ToString(CultureInfo.InvariantCulture);
            _numInterval.Value = Clamp(settings.IntervalMs, (int)_numInterval.Minimum, (int)_numInterval.Maximum);
            _numCount.Value = Clamp(settings.ClickCount, (int)_numCount.Minimum, (int)_numCount.Maximum);

            if (settings.Button == "right")
            {
                _cmbButton.SelectedIndex = 1;
            }
            else if (settings.Button == "middle")
            {
                _cmbButton.SelectedIndex = 2;
            }
            else
            {
                _cmbButton.SelectedIndex = 0;
            }

            _chkRestore.Checked = settings.RestoreCursor;
            _chkTopMost.Checked = settings.TopMost;
            TopMost = settings.TopMost;
        }

        private void SaveCurrentSettings()
        {
            int x;
            int y;
            TryParseCoordinate(_txtX.Text, out x);
            TryParseCoordinate(_txtY.Text, out y);

            _settings.X = x;
            _settings.Y = y;
            _settings.IntervalMs = (int)_numInterval.Value;
            _settings.ClickCount = (int)_numCount.Value;
            if (_cmbButton.SelectedIndex == 1)
            {
                _settings.Button = "right";
            }
            else if (_cmbButton.SelectedIndex == 2)
            {
                _settings.Button = "middle";
            }
            else
            {
                _settings.Button = "left";
            }
            _settings.RestoreCursor = _chkRestore.Checked;
            _settings.TopMost = _chkTopMost.Checked;
            _settings.Save();
        }

        private void MainFormClosing(object sender, FormClosingEventArgs e)
        {
            _uiTimer.Stop();
            _pickTimer.Stop();

            if (_engine.IsRunning)
            {
                _engine.Stop();
            }

            SaveCurrentSettings();

            if (Handle != IntPtr.Zero)
            {
                Native.UnregisterHotKey(Handle, HotkeyStart);
                Native.UnregisterHotKey(Handle, HotkeyStop);
                Native.UnregisterHotKey(Handle, HotkeyPick);
            }
        }

        private static bool TryParseCoordinate(string text, out int value)
        {
            return int.TryParse((text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static decimal Clamp(int value, int min, int max)
        {
            if (value < min)
            {
                return min;
            }
            if (value > max)
            {
                return max;
            }
            return value;
        }
    }
}
