namespace G15Backlight.UI;

public sealed partial class MainForm
{
    private Label _deviceStatusLabel = null!;
    private Label _operationStatusLabel = null!;
    private Label _brightnessValueLabel = null!;
    private Label _hotkeyStatusLabel = null!;
    private CheckBox _enabledCheckBox = null!;
    private RadioButton _uniformModeRadio = null!;
    private RadioButton _perZoneModeRadio = null!;
    private Button _uniformColorButton = null!;
    private Button[] _zoneColorButtons = [];
    private TrackBar _brightnessTrackBar = null!;
    private Button _applyButton = null!;

    private void InitializeComponent()
    {
        SuspendLayout();

        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(620, 660);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = true;
        StartPosition = FormStartPosition.CenterScreen;
        Text = "G15 键盘背光";

        var root = new TableLayoutPanel
        {
            ColumnCount = 1,
            Dock = DockStyle.Fill,
            Padding = new Padding(22, 18, 22, 18),
            RowCount = 10
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var titleLabel = new Label
        {
            AutoSize = true,
            Font = new Font(Font.FontFamily, 18F, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 10),
            Text = "G15 键盘背光"
        };
        root.Controls.Add(titleLabel, 0, 0);

        _deviceStatusLabel = new Label
        {
            AutoSize = true,
            ForeColor = Color.DimGray,
            Margin = new Padding(0, 0, 0, 14),
            Text = "正在检测键盘灯控制器…"
        };
        root.Controls.Add(_deviceStatusLabel, 0, 1);

        _enabledCheckBox = new CheckBox
        {
            AutoSize = true,
            Checked = true,
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 12),
            Text = "开启背光"
        };
        root.Controls.Add(_enabledCheckBox, 0, 2);

        var modeGroup = new GroupBox
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 10),
            Padding = new Padding(12, 8, 12, 10),
            Text = "颜色模式"
        };
        var modePanel = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };
        _uniformModeRadio = new RadioButton
        {
            AutoSize = true,
            Checked = true,
            Margin = new Padding(0, 4, 28, 4),
            Text = "整体颜色"
        };
        _perZoneModeRadio = new RadioButton
        {
            AutoSize = true,
            Margin = new Padding(0, 4, 0, 4),
            Text = "四区颜色"
        };
        _uniformModeRadio.CheckedChanged += (_, _) => UpdateModeControls();
        _perZoneModeRadio.CheckedChanged += (_, _) => UpdateModeControls();
        modePanel.Controls.Add(_uniformModeRadio);
        modePanel.Controls.Add(_perZoneModeRadio);
        modeGroup.Controls.Add(modePanel);
        root.Controls.Add(modeGroup, 0, 3);

        var uniformGroup = new GroupBox
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 10),
            Padding = new Padding(12, 8, 12, 10),
            Text = "整体颜色"
        };
        _uniformColorButton = CreateColorButton("选择整体颜色");
        _uniformColorButton.Click += (_, _) => ChooseColor(_uniformColorButton);
        uniformGroup.Controls.Add(_uniformColorButton);
        root.Controls.Add(uniformGroup, 0, 4);

        var zonesGroup = new GroupBox
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 10),
            Padding = new Padding(12, 8, 12, 10),
            Text = "四区颜色（从左到右）"
        };
        var zonesTable = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 4,
            Dock = DockStyle.Fill,
            RowCount = 1
        };
        for (var index = 0; index < 4; index++)
        {
            zonesTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        }

        string[] zoneNames = ["左侧", "中左", "中右", "右侧"];
        _zoneColorButtons = new Button[4];
        for (var index = 0; index < _zoneColorButtons.Length; index++)
        {
            var zonePanel = new TableLayoutPanel
            {
                AutoSize = true,
                ColumnCount = 1,
                Dock = DockStyle.Fill,
                Margin = new Padding(index == 0 ? 0 : 4, 0, index == 3 ? 0 : 4, 0),
                RowCount = 2
            };
            zonePanel.Controls.Add(new Label
            {
                AutoSize = true,
                Anchor = AnchorStyles.None,
                Margin = new Padding(0, 0, 0, 4),
                Text = zoneNames[index]
            }, 0, 0);
            var button = CreateColorButton($"选择{zoneNames[index]}颜色");
            var capturedIndex = index;
            button.Click += (_, _) => ChooseColor(_zoneColorButtons[capturedIndex]);
            _zoneColorButtons[index] = button;
            zonePanel.Controls.Add(button, 0, 1);
            zonesTable.Controls.Add(zonePanel, index, 0);
        }

        zonesGroup.Controls.Add(zonesTable);
        root.Controls.Add(zonesGroup, 0, 5);

        var brightnessGroup = new GroupBox
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 12),
            Padding = new Padding(12, 8, 12, 8),
            Text = "亮度"
        };
        var brightnessLayout = new TableLayoutPanel
        {
            AutoSize = true,
            ColumnCount = 2,
            Dock = DockStyle.Fill,
            RowCount = 1
        };
        brightnessLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        brightnessLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 58F));
        _brightnessTrackBar = new TrackBar
        {
            Dock = DockStyle.Fill,
            LargeChange = 10,
            Maximum = 100,
            Minimum = 0,
            SmallChange = 1,
            TickFrequency = 10,
            Value = 30
        };
        _brightnessTrackBar.ValueChanged += (_, _) =>
            _brightnessValueLabel.Text = $"{_brightnessTrackBar.Value}%";
        _brightnessValueLabel = new Label
        {
            Anchor = AnchorStyles.Left,
            AutoSize = true,
            Text = "30%"
        };
        brightnessLayout.Controls.Add(_brightnessTrackBar, 0, 0);
        brightnessLayout.Controls.Add(_brightnessValueLabel, 1, 0);
        brightnessGroup.Controls.Add(brightnessLayout);
        root.Controls.Add(brightnessGroup, 0, 6);

        _applyButton = new Button
        {
            Anchor = AnchorStyles.Right,
            AutoSize = true,
            Enabled = false,
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, 10),
            Padding = new Padding(24, 6, 24, 6),
            Text = "应用"
        };
        _applyButton.Click += OnApplyClicked;
        root.Controls.Add(_applyButton, 0, 7);

        _hotkeyStatusLabel = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            ForeColor = Color.DimGray,
            Margin = new Padding(0, 0, 0, 10),
            Text = "正在注册背光快捷键…"
        };
        root.Controls.Add(_hotkeyStatusLabel, 0, 8);

        _operationStatusLabel = new Label
        {
            AutoEllipsis = true,
            Dock = DockStyle.Fill,
            ForeColor = Color.DimGray,
            Text = "修改后的设置需点击“应用”；已保存设置会在启动或唤醒后自动恢复。",
            TextAlign = ContentAlignment.TopLeft
        };
        root.Controls.Add(_operationStatusLabel, 0, 9);

        Controls.Add(root);
        AcceptButton = _applyButton;
        ResumeLayout(performLayout: true);
    }

    private static Button CreateColorButton(string accessibleName) => new()
    {
        AccessibleName = accessibleName,
        Anchor = AnchorStyles.None,
        FlatStyle = FlatStyle.Flat,
        Height = 40,
        Margin = new Padding(0),
        Text = "#0078FF",
        UseVisualStyleBackColor = false,
        Width = 112
    };
}
