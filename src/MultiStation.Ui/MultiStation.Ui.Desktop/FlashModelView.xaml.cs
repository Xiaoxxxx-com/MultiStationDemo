using System.Globalization;
using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using MultiStation.Instruments.Drivers.Itech;
using MultiStation.Instruments.Logging;
using MultiStation.Platform.Core.Production;
using MultiStation.Platform.Security;
using MultiStation.Ui.Desktop.Localization;
using Path = System.Windows.Shapes.Path;

namespace MultiStation.Ui.Desktop;

/// <summary>
/// ECU 烧录机种 UI 视图：与通用测试界面独立，加载烧录测试序列并显示烧录日志。
/// </summary>
public partial class FlashModelView : UserControl, IModelView
{
    private readonly List<ModelProfile> _recipes;
    private SingleStationTestController _controller;
    private UdsStepExecutor? _udsExecutor;
    private IReadOnlyList<TestSequenceRow> _sequenceRows = [];
    private ModelProfile _model;
    private bool _isExternalSequence;
    private bool _requiresSupplierSerial;
    private string _recipe = string.Empty;
    private string? _reportDirectory;
    private string _reportFileName = "{Model}_{ShellCode}_{Verdict}.csv";
    private string? _configurationError;
    private Task? _shutdownTask;
    private bool _closing;
    private bool _wasRunning;
    private bool _sessionEndPending;
    private DateTime _unitStartedAt;
    private int _halTotal;
    private int _halRound;
    private bool _useCarrierId = true;
    private bool _useShellCode = true;
    private bool _loadingRecipe;
    private Task? _shellCodeSwitchTask;
    private Task _releaseTask = Task.CompletedTask;
    private bool _clearingShellCode;
    private bool _shellCodeBlocked;
    private DateTime _shellCodeAlarmAt;
    private readonly ProductTestStats _stats = ProductTestStats.Load();
    private readonly DispatcherTimer _elapsedTimer;
    private int _countedPass;
    private int _countedNg;
    private UdsSlaveSimulation? _slaveSimulation;

    /// <summary>配方切换后通知外壳同步机种名与标题。</summary>
    public event EventHandler<ModelProfile>? RecipeChanged;

    /// <summary>当前生效的配方（烧录序列、电源与报告参数都来自它）。</summary>
    public ModelProfile ActiveRecipe => _model;

    public FlashModelView(ModelProfile model)
    {
        InitializeComponent();
        Loc.LocalizeGridHeaders(StepGrid);

        _model = model;
        _recipes = LoadRecipes();
        var runOptions = TestRunOptions.Load();
        ApplyStepColumnVisibility(runOptions);

        // 配方下拉：所有带烧录序列的 ECU 烧录机种（NP12 / NP13 等）
        CmbRecipe.ItemsSource = _recipes;
        CmbRecipe.Visibility = _recipes.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        var initialRecipe = _recipes.FirstOrDefault(profile => profile.Name == runOptions.RecipeName)
            ?? _recipes.FirstOrDefault(profile => profile.Name == model.Name)
            ?? (_recipes.Count > 0 ? _recipes[0] : null)
            ?? model;
        _loadingRecipe = true;
        CmbRecipe.SelectedItem = _recipes.Contains(initialRecipe) ? initialRecipe : null;
        _loadingRecipe = false;

        var preferences = BasicInfoPreferences.Load();
        _useCarrierId = preferences.UseCarrierId;
        _useShellCode = preferences.UseShellCode;

        ChkStopOnNg.IsChecked = runOptions.StopOnNg;
        ChkLogRawFrames.IsChecked = runOptions.LogRawFrames;
        RawFrameLogger.Enabled = runOptions.LogRawFrames;
        ChkStopOnNg.Checked += OnStopOnNgChanged;
        ChkStopOnNg.Unchecked += OnStopOnNgChanged;
        ChkLogRawFrames.Checked += OnLogRawFramesChanged;
        ChkLogRawFrames.Unchecked += OnLogRawFramesChanged;

        _controller = LoadRecipe(initialRecipe);

        // 基础信息里的耗时每 200ms 刷新一次，暂停期间不增长
        _elapsedTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
        _elapsedTimer.Tick += (_, _) => RefreshElapsed();
        _elapsedTimer.Start();

        if (_isExternalSequence)
        {
            ApplyBasicInfo(BasicUnitInfo.Initial(DateTime.Now, _recipe, SessionContext.DisplayName));
            RefreshBasicInfoState();
        }
    }

    /// <summary>可选配方：带烧录序列的 ECU 烧录机种。</summary>
    private static List<ModelProfile> LoadRecipes() =>
        [.. new ModelProfileStore().Load()
            .Where(profile => profile.Kind == ModelKind.Flash
                && !string.IsNullOrWhiteSpace(profile.FlashSequencePath))];

    /// <summary>按配方重建序列、执行器与测试控制器；首次加载与切换配方共用。</summary>
    private SingleStationTestController LoadRecipe(ModelProfile recipe)
    {
        _model = recipe;
        _recipe = recipe.Name;
        _reportDirectory = recipe.ReportDirectory;
        _reportFileName = recipe.ReportFileNamePattern;
        _isExternalSequence = !string.IsNullOrWhiteSpace(recipe.FlashSequencePath);
        _configurationError = null;

        TxtModelTitle.Text = recipe.Name;
        TxtModelName.Text = Loc.F("配方：{0}", recipe.Name);

        FlashSequenceDefinition sequence;
        UdsStepExecutor? executor = null;
        if (!_isExternalSequence)
        {
            sequence = new FlashSequenceDefinition(FlashSequenceData.Rows);
        }
        else
        {
            try
            {
                sequence = FlashSequenceLoader.Load(recipe);
                executor = new UdsStepExecutor(recipe);
            }
            catch (Exception ex)
            {
                sequence = new FlashSequenceDefinition([]);
                _configurationError = Loc.F("烧录配置加载失败：{0}", ex.Message);
            }
        }

        _udsExecutor = executor;
        _releaseTask = Task.CompletedTask;
        TxtModelInfo.Text = BuildModelInfo();
        _sequenceRows = sequence.Rows;
        _requiresSupplierSerial = sequence.RequiresSupplierSerial;
        // NP12/NP13 不显示顶部的机种/CAN 信息卡片
        PnlModelInfo.Visibility = _isExternalSequence ? Visibility.Collapsed : Visibility.Visible;
        TxtControlTitle.Text = _isExternalSequence ? Loc.T("测试控制") : Loc.T("控制与状态");
        TxtLogTitle.Text = _isExternalSequence ? Loc.T("运行日志") : Loc.T("烧录日志");
        BtnFlashStart.Content = _isExternalSequence ? Loc.T("开始测试") : Loc.T("开始烧录");
        if (_isExternalSequence)
        {
            UseQuadrantLayout();
        }
        else
        {
            PnlControlCard.Visibility = Visibility.Visible;
        }

        _controller = new SingleStationTestController(sequence.Rows, _udsExecutor, recipe.BatSuccessExitCodes)
        {
            StopOnNg = ChkStopOnNg.IsChecked == true,
        };
        StepGrid.ItemsSource = _controller.Steps;
        FlashLogList.ItemsSource = _controller.Logs;
        _controller.Changed += UpdateControls;

        // 新执行器的计数从 0 开始，累计基线同步归零
        _countedPass = 0;
        _countedNg = 0;
        _wasRunning = false;
        _sessionEndPending = false;
        _halTotal = 0;
        _halRound = 0;
        UpdateControls();
        return _controller;
    }

    /// <summary>顶部配方/固件信息：语言切换后重新拼接。</summary>
    private string BuildModelInfo()
    {
        var firmware = string.IsNullOrWhiteSpace(_model.FirmwarePath) ? Loc.T("未指定") : _model.FirmwarePath;
        var info = Loc.F("固件：{0}", firmware) + "\n"
            + Loc.F(
                "CAN {0} {1}:{2}（{3}）· 波特率 {4} / 数据 {5}",
                _model.CanDeviceModel,
                _model.CanDeviceIndex,
                _model.CanChannelIndex,
                _model.CanMode,
                _model.BaudRate,
                _model.DataBaudRate);

        if (!_isExternalSequence)
        {
            info += Loc.F(" · 请求 0x{0:X3} / 响应 0x{1:X3}", _model.RequestId, _model.ResponseId)
                + "\n"
                + Loc.F("烧录地址 0x{0:X8}", _model.MemoryAddress);
        }
        else
        {
            info += "\n"
                + Loc.F(
                    "主 ECU：请求 0x{0:X8} / 响应 0x{1:X8}（{2}）",
                    _model.RequestId,
                    _model.ResponseId,
                    FrameType(_model.RequestId))
                + "\n"
                + Loc.F(
                    "CCU：请求 0x{0:X3} / 响应 0x{1:X3}（{2}）",
                    _model.CcuRequestId,
                    _model.CcuResponseId,
                    FrameType(_model.CcuRequestId))
                + "\n"
                + Loc.F("序列：{0}", _model.FlashSequencePath ?? string.Empty);
        }

        return info;
    }

    /// <summary>语言切换：静态文案由绑定刷新，这里补刷代码设置的标题、状态与统计。</summary>
    public void RefreshLocalization()
    {
        Loc.LocalizeGridHeaders(StepGrid);
        TxtModelName.Text = Loc.F("配方：{0}", _recipe);
        TxtModelInfo.Text = BuildModelInfo();
        TxtControlTitle.Text = _isExternalSequence ? Loc.T("测试控制") : Loc.T("控制与状态");
        TxtLogTitle.Text = _isExternalSequence ? Loc.T("运行日志") : Loc.T("烧录日志");
        BtnFlashStart.Content = _isExternalSequence ? Loc.T("开始测试") : Loc.T("开始烧录");
        RefreshBasicInfoState();
        UpdateProductTotals();
        UpdateControls();
    }

    /// <summary>切换配方：运行中禁止；空闲时先释放旧执行器，再按新配方重建。</summary>
    private async void OnRecipeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingRecipe
            || CmbRecipe.SelectedItem is not ModelProfile recipe
            || recipe.Name == _model.Name)
        {
            return;
        }

        if (_controller.IsRunning || _controller.IsCleaningUp)
        {
            SelectRecipeInCombo(_model);
            MessageBox.Show(
                Window.GetWindow(this)!,
                Loc.T("测试运行中不能切换配方，请先停止当前测试。"),
                Loc.T("配方切换"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        if (!RequirePermission(PermissionKind.Configure))
        {
            SelectRecipeInCombo(_model);
            return;
        }

        await ApplyRecipeAsync(recipe);
    }

    private async Task ApplyRecipeAsync(ModelProfile recipe)
    {
        var previous = _controller;
        // 切换前先把旧配方的完成数累计到统计区
        AccumulateProductTotals();
        previous.Changed -= UpdateControls;
        await previous.ShutdownAsync();
        previous.Dispose();
        await StopSlaveSimulationAsync();

        _udsExecutor = null;
        LoadRecipe(recipe);
        (TestRunOptions.Load() with { RecipeName = recipe.Name }).Save();
        RecipeChanged?.Invoke(this, recipe);
    }

    private void SelectRecipeInCombo(ModelProfile recipe)
    {
        _loadingRecipe = true;
        CmbRecipe.SelectedItem = _recipes.FirstOrDefault(profile => profile.Name == recipe.Name);
        _loadingRecipe = false;
    }

    private static string FrameType(int requestId) =>
        Loc.T(requestId > 0x7FF ? "29 位扩展帧" : "11 位标准帧");

    /// <summary>NP12/NP13 四板块布局：基础信息、测试控制、测试结果、运行日志各占独立面板。</summary>
    private void UseQuadrantLayout()
    {
        PnlBasicInfoCard.Visibility = Visibility.Visible;
        PnlTestResultCard.Visibility = Visibility.Visible;
        PnlControlCard.Visibility = Visibility.Visible;

        // 测试控制移入右上板块，按钮改为竖向排列。
        Grid.SetRow(PnlControlCard, 0);
        Grid.SetColumn(PnlControlCard, 4);
        Grid.SetColumnSpan(PnlControlCard, 1);

        PnlControlButtons.Orientation = Orientation.Vertical;
        foreach (var button in new[] { BtnFlashStart, BtnFlashPause, BtnFlashStop, BtnFlashNext })
        {
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.Margin = new Thickness(0, 0, 0, 8);
        }

        // 竖向排列时勾选框改为左对齐，避免被拉伸
        ChkStopOnNg.HorizontalAlignment = HorizontalAlignment.Left;
        ChkStopOnNg.Margin = new Thickness(0, 2, 0, 0);
        ChkLogRawFrames.HorizontalAlignment = HorizontalAlignment.Left;
        ChkLogRawFrames.Margin = new Thickness(0, 6, 0, 0);

        Grid.SetRow(TxtFlashStatus, 2);
        TxtFlashStatus.HorizontalAlignment = HorizontalAlignment.Left;
        TxtFlashStatus.Margin = new Thickness(2, 8, 2, 0);

        // 运行日志位于右下板块。
        Grid.SetRow(PnlLogCard, 2);
        Grid.SetRowSpan(PnlLogCard, 1);

        foreach (var card in new[] { PnlBasicInfoCard, PnlTestResultCard, PnlStepCard, PnlControlCard, PnlLogCard })
        {
            card.CornerRadius = new CornerRadius(0);
        }
    }

    /// <summary>新件开始只刷新 CarrierID 和配方信息；F18C 使用的 SN 始终保留人工输入。</summary>
    private void StartNewUnitInfo()
    {
        if (!_isExternalSequence)
        {
            return;
        }

        _unitStartedAt = DateTime.Now;
        var generated = BasicUnitInfo.ForNewUnit(DateTime.Now, _recipe, SessionContext.DisplayName);
        ApplyBasicInfo(generated with
        {
            Sn = TxtInfoSn.Text.Trim(),
            CarrierId = _useCarrierId
                ? KeepManual(TxtInfoCarrier.Text, generated.CarrierId)
                : TxtInfoCarrier.Text,
        });
    }

    private static string KeepManual(string current, string generated) =>
        string.IsNullOrWhiteSpace(current) || current.Trim() == "-" ? generated : current.Trim();

    private async void OnSelectBasicInfo(object sender, RoutedEventArgs e)
    {
        var dialog = new BasicInfoWindow(
            useSn: true,
            _useCarrierId,
            _useShellCode,
            TxtInfoSn.Text,
            TxtInfoCarrier.Text,
            TxtInfoShellCode.Text)
        {
            Owner = Window.GetWindow(this),
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        _useCarrierId = dialog.UseCarrierId;
        _useShellCode = dialog.UseShellCode;
        // NP12/NP13 的 SN 始终启用，需随每次配置一起记住 CarrierID / 壳体码
        new BasicInfoPreferences
        {
            UseSn = true,
            UseCarrierId = _useCarrierId,
            UseShellCode = _useShellCode,
        }.Save();
        ApplyBasicInfoValues(dialog.Sn, dialog.CarrierId, dialog.ShellCode);
        RefreshBasicInfoState();
        await SwitchRecipeByShellCodeAsync();
    }

    private void ApplyBasicInfoValues(string sn, string carrierId, string shellCode)
    {
        // SN / 壳体码为扫码输入，空值时保持空白，避免扫码内容接在占位符后面
        TxtInfoSn.Text = EmptyOrValue(sn);
        TxtInfoCarrier.Text = DisplayOrDash(carrierId);
        TxtInfoShellCode.Text = EmptyOrValue(shellCode);
    }

    /// <summary>报文日志头部记录程序版本与本次实际生效的诊断参数，便于确认现场跑的是哪个包。</summary>
    private void MarkRawSessionHeader() =>
        RawFrameLogger.Mark(Loc.F(
            "程序版本={0} 机种={1} 重试={2} 次 间隔={3}ms",
            typeof(FlashModelView).Assembly.GetName().Version?.ToString() ?? "-",
            _model.Name,
            _udsExecutor?.DefaultRetryCount ?? 0,
            _udsExecutor?.RequestIntervalMs ?? 0));

    /// <summary>整场测试（含 HAL 最后一轮）结束后清空 SN / 托盘码 / 壳体码，等待下一件重新扫码。</summary>
    private void ClearUnitInputsWhenFinished()
    {
        if (_controller.IsRunning)
        {
            return;
        }

        RawFrameLogger.FinishSession(_controller.Verdict);
        ApplyBasicInfoValues(string.Empty, string.Empty, string.Empty);
        _shellCodeBlocked = false;
        RefreshBasicInfoState();

        // 光标回到第一个可扫码的输入框，方便连续作业
        if (PnlInfoSn.Visibility == Visibility.Visible)
        {
            TxtInfoSn.Focus();
        }
        else if (PnlInfoShellCode.Visibility == Visibility.Visible)
        {
            TxtInfoShellCode.Focus();
        }

        _controller.Logs.Add(Loc.F("[{0:HH:mm:ss}] 测试完成，已清空 SN / 托盘码 / 壳体码，请扫描下一件", DateTime.Now));
    }

    /// <summary>SN 扫码结束（回车或 Tab）后，把光标移到壳体码输入框，方便连续扫码。</summary>
    private void OnSnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Tab)
            || PnlInfoShellCode.Visibility != Visibility.Visible)
        {
            return;
        }

        // 互锁：SN 未输入时不允许跳到壳体码，必须先完成 SN 扫码
        if (!HasScannedSn())
        {
            return;
        }

        e.Handled = true;
        TxtInfoShellCode.Focus();
        TxtInfoShellCode.SelectAll();
    }

    /// <summary>互锁：SN 被清空时同步清空壳体码，避免残留上一件的壳体码。</summary>
    private void OnSnTextChanged(object sender, TextChangedEventArgs e)
    {
        if (HasScannedSn())
        {
            _shellCodeBlocked = false;
            return;
        }

        if (_clearingShellCode || string.IsNullOrWhiteSpace(TxtInfoShellCode.Text))
        {
            return;
        }

        _clearingShellCode = true;
        try
        {
            TxtInfoShellCode.Text = string.Empty;
        }
        finally
        {
            _clearingShellCode = false;
        }

        TxtFlashStatus.Text = Loc.T("SN 已清空，壳体码已同时清除；请先扫描 SN");
    }

    /// <summary>壳体码输入完成（回车或失焦）后，按壳体码标识段自动切换配方。</summary>
    private async void OnShellCodeCommitted(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!HasScannedSn())
        {
            if (!string.IsNullOrWhiteSpace(TxtInfoShellCode.Text))
            {
                RejectShellCodeWithoutSn();
            }

            return;
        }

        if (!ValidateShellCode(showDialog: false))
        {
            return;
        }

        await SwitchRecipeByShellCodeAsync();
        await TryAutoStartAsync();
    }

    /// <summary>扫描枪逐字符输入时，壳体码达到完整长度即自动切换配方。</summary>
    private async void OnShellCodeTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_clearingShellCode)
        {
            return;
        }

        if (!HasScannedSn() && !string.IsNullOrWhiteSpace(TxtInfoShellCode.Text))
        {
            RejectShellCodeWithoutSn();
            return;
        }

        await SwitchRecipeByShellCodeAsync();
    }

    private async void OnShellCodeKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        e.Handled = true;
        if (!HasScannedSn()
            && (_shellCodeBlocked || !string.IsNullOrWhiteSpace(TxtInfoShellCode.Text)))
        {
            RejectShellCodeWithoutSn();
            ShowScanOrderAlarm();
            return;
        }

        if (!ValidateShellCode(showDialog: true))
        {
            return;
        }

        await SwitchRecipeByShellCodeAsync();
        await TryAutoStartAsync();
    }

    /// <summary>SN 与壳体码都已录入后自动开始测试；运行中、单步模式或防错拦截时不触发。</summary>
    private async Task TryAutoStartAsync()
    {
        if (_closing
            || _controller.IsRunning
            || _controller.IsCleaningUp
            || _controller.IsStepMode
            || _shellCodeBlocked
            || _configurationError is not null
            || !HasScannedSn()
            || string.IsNullOrWhiteSpace(TxtInfoShellCode.Text))
        {
            return;
        }

        _controller.Logs.Add(Loc.F("[{0:HH:mm:ss}] SN 与壳体码已就绪，自动开始测试", DateTime.Now));
        await StartRunAsync();
    }

    /// <summary>互锁：SN 为空时扫描壳体码属于顺序错误，清空壳体码并报警。</summary>
    private void RejectShellCodeWithoutSn()
    {
        _clearingShellCode = true;
        try
        {
            TxtInfoShellCode.Text = string.Empty;
        }
        finally
        {
            _clearingShellCode = false;
        }

        _shellCodeBlocked = true;
        // 扫码枪会连续送入多个字符，报警声做 1.5 秒去抖，避免连续蜂鸣
        if ((DateTime.UtcNow - _shellCodeAlarmAt).TotalMilliseconds < 1500)
        {
            return;
        }

        _shellCodeAlarmAt = DateTime.UtcNow;
        SystemSounds.Exclamation.Play();
        TxtFlashStatus.Text = Loc.T("报警：请先扫描 SN，再扫描壳体码（壳体码已清空）");
        _controller.Logs.Add(Loc.F("[{0:HH:mm:ss}] SN 未输入就扫描壳体码，已报警并清空壳体码", DateTime.Now));
    }

    /// <summary>扫码结束（回车）时弹窗提示正确顺序，并把光标移回 SN。</summary>
    private void ShowScanOrderAlarm()
    {
        _shellCodeBlocked = false;
        MessageBox.Show(
            Window.GetWindow(this)!,
            Loc.T("尚未扫描 SN，不能输入壳体码。\n请先扫描 SN，再扫描壳体码。"),
            Loc.T("扫码顺序错误"),
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        TxtInfoSn.Focus();
        TxtInfoSn.SelectAll();
    }

    /// <summary>
    /// 壳体码校验：非空但不匹配任何壳体码规则时报警并清空；
    /// 扫码过程中只在回车/失焦时校验，避免半截码误报。
    /// 「机种切换」窗口关闭启动前壳体码防错后，不再做规则校验（壳体码仅记录）。
    /// </summary>
    private bool ValidateShellCode(bool showDialog)
    {
        if (PnlInfoShellCode.Visibility != Visibility.Visible
            || !TestRunOptions.Load().ShellCodePokaYoke)
        {
            return true;
        }

        var code = TxtInfoShellCode.Text.Trim();
        if (code.Length == 0 || ShellCodeRecipeResolver.ResolveRecipeName(code) is not null)
        {
            return true;
        }

        // 回车/开始测试时清空错误码；失焦只报警，保留内容便于排查且阻止开始
        if (showDialog)
        {
            _clearingShellCode = true;
            try
            {
                TxtInfoShellCode.Text = string.Empty;
            }
            finally
            {
                _clearingShellCode = false;
            }
        }

        // 报警声做 1.5 秒去抖，避免扫码/失焦重复触发
        if (showDialog || (DateTime.UtcNow - _shellCodeAlarmAt).TotalMilliseconds >= 1500)
        {
            _shellCodeAlarmAt = DateTime.UtcNow;
            SystemSounds.Exclamation.Play();
            TxtFlashStatus.Text = showDialog
                ? Loc.T("报警：壳体码不匹配任何配方规则，已清空，请重新扫描")
                : Loc.T("报警：壳体码不匹配任何配方规则，请检查标签后重新扫描");
            _controller.Logs.Add(Loc.F(
                "[{0:HH:mm:ss}] 壳体码 {1} 不匹配任何配方规则，已报警",
                DateTime.Now,
                code));
        }

        if (showDialog)
        {
            MessageBox.Show(
                Window.GetWindow(this)!,
                Loc.F("壳体码不匹配任何配方规则：\n{0}\n\n请检查产品标签后重新扫描。", code),
                Loc.T("壳体码校验失败"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            TxtInfoShellCode.Focus();
            TxtInfoShellCode.SelectAll();
        }

        return false;
    }

    /// <summary>
    /// 启动防错：壳体码识别出的机种必须与当前机种一致。
    /// 扫码时已按壳体码自动切换机种，此处仍不一致说明机种被手工改动或切换失败，直接禁止启动。
    /// </summary>
    private bool EnsureShellCodeMatchesModel()
    {
        // 防错开关在「机种切换」窗口中设置，默认开启
        if (!TestRunOptions.Load().ShellCodePokaYoke)
        {
            return true;
        }

        if (PnlInfoShellCode.Visibility != Visibility.Visible)
        {
            return true;
        }

        var code = TxtInfoShellCode.Text.Trim();
        var detected = ShellCodeRecipeResolver.ResolveRecipeName(code);
        if (detected is null || detected.Equals(_recipe, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        SystemSounds.Exclamation.Play();
        TxtFlashStatus.Text = Loc.F("报警：壳体码属于 {0}，当前机种 {1}，已禁止启动", detected, _recipe);
        _controller.Logs.Add(Loc.F(
            "[{0:HH:mm:ss}] 防错：壳体码 {1} 对应机种 {2}，当前机种 {3}，已禁止启动",
            DateTime.Now,
            code,
            detected,
            _recipe));
        MessageBox.Show(
            Window.GetWindow(this)!,
            Loc.F(
                "壳体码与当前机种不一致，已禁止启动。\n壳体码：{0}\n对应机种：{1}\n当前机种：{2}\n\n请更换产品，或将机种切换到 {1} 后重新扫描。",
                code,
                detected,
                _recipe),
            Loc.T("壳体码防错校验失败"),
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        TxtInfoShellCode.Focus();
        TxtInfoShellCode.SelectAll();
        return false;
    }

    private bool HasScannedSn() => EmptyOrValue(TxtInfoSn.Text).Length > 0;

    /// <summary>
    /// 壳体码按规则截取标识段（默认第 11~18 位）识别产品；与当前配方不一致且设备空闲时自动切换。
    /// 自动切换由产品码驱动，属于扫码流程的一部分，因此不再额外校验配置权限。
    /// </summary>
    private Task SwitchRecipeByShellCodeAsync()
    {
        // 扫码后立即点「开始测试」时，先把进行中的切换等完，避免用旧配方启动
        if (_shellCodeSwitchTask is { IsCompleted: false })
        {
            return _shellCodeSwitchTask;
        }

        _shellCodeSwitchTask = SwitchRecipeByShellCodeCoreAsync();
        return _shellCodeSwitchTask;
    }

    private async Task SwitchRecipeByShellCodeCoreAsync()
    {
        // 初始化阶段文本框赋值也会触发 TextChanged，此时执行器尚未创建
        if (_closing || !IsLoaded)
        {
            return;
        }

        var recipeName = ShellCodeRecipeResolver.ResolveRecipeName(TxtInfoShellCode.Text);
        if (recipeName is null || recipeName.Equals(_model.Name, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (_controller.IsRunning || _controller.IsCleaningUp)
        {
            _controller.Logs.Add(Loc.F(
                "[{0:HH:mm:ss}] 壳体码识别为 {1}，但测试运行中，未自动切换配方",
                DateTime.Now,
                recipeName));
            return;
        }

        var recipe = _recipes.FirstOrDefault(
            profile => profile.Name.Equals(recipeName, StringComparison.OrdinalIgnoreCase));
        if (recipe is null)
        {
            _controller.Logs.Add(Loc.F(
                "[{0:HH:mm:ss}] 壳体码识别为 {1}，但未找到对应配方",
                DateTime.Now,
                recipeName));
            return;
        }

        SelectRecipeInCombo(recipe);
        try
        {
            await ApplyRecipeAsync(recipe);
            _controller.Logs.Add(Loc.F(
                "[{0:HH:mm:ss}] 壳体码识别为 {1}，已自动切换配方",
                DateTime.Now,
                recipeName));
        }
        catch (Exception ex)
        {
            SelectRecipeInCombo(_model);
            _controller.Logs.Add(Loc.F(
                "[{0:HH:mm:ss}] 壳体码识别为 {1}，自动切换失败：{2}",
                DateTime.Now,
                recipeName,
                ex.Message));
        }
    }

    private static string DisplayOrDash(string value) => string.IsNullOrWhiteSpace(value) ? "-" : value;

    /// <summary>扫码字段空值显示为空白；"-" 视为未输入。</summary>
    private static string EmptyOrValue(string value) =>
        string.IsNullOrWhiteSpace(value) || value.Trim() == "-" ? string.Empty : value.Trim();

    private void RefreshBasicInfoState()
    {
        PnlInfoSn.Visibility = Visibility.Visible;
        PnlInfoCarrier.Visibility = _useCarrierId ? Visibility.Visible : Visibility.Collapsed;
        PnlInfoShellCode.Visibility = _useShellCode ? Visibility.Visible : Visibility.Collapsed;

        var enabled = 1 + (_useCarrierId ? 1 : 0) + (_useShellCode ? 1 : 0);
        TxtBasicInfoState.Text = enabled == 3 ? Loc.T("全部启用") : Loc.F("启用 {0}/3", enabled);
    }

    private void ApplyBasicInfo(BasicUnitInfo info)
    {
        TxtInfoSn.Text = EmptyOrValue(info.Sn);
        TxtInfoCarrier.Text = info.CarrierId;
    }

    private async void OnStart(object sender, RoutedEventArgs e) => await StartRunAsync();

    /// <summary>开始测试：按钮点击与「两码扫完自动启动」共用同一条流程。</summary>
    private async Task StartRunAsync()
    {
        if (!RequirePermission(PermissionKind.Operate))
        {
            return;
        }

        // 等扫码触发的配方切换完成；启动时不再自动切换，交给防错校验拦截
        if (_shellCodeSwitchTask is { IsCompleted: false })
        {
            await _shellCodeSwitchTask;
        }
        // HAL 开关可能在机种切换窗口刚保存，这里按最新配置读取，无需重启
        var latest = RefreshDiagnosticSettings();
        ApplyReportSettings(latest);
        _controller.Logs.Add(Loc.F(
            "[{0:HH:mm:ss}] 诊断参数：重试 {1} 次，间隔 {2}ms（配方 {3}）",
            DateTime.Now,
            _udsExecutor?.DefaultRetryCount ?? 0,
            _udsExecutor?.RequestIntervalMs ?? 0,
            _recipe));
        _controller.Logs.Add(Loc.F(
            "[{0:HH:mm:ss}] 报告目录：{1}",
            DateTime.Now,
            AppPathResolver.ResolveDirectory(_reportDirectory)));
        // 不主动释放 CAN，只等上一台结束时的释放动作完成，避免与本次抢同一张卡
        await _releaseTask;
        var halTotal = latest?.HalTestEnabled == true ? Math.Max(1, latest.HalTestCount) : 1;
        if (!TryPrepareRun() || !await EnsureSlaveSimulationAsync())
        {
            return;
        }

        _halTotal = halTotal;
        _halRound = 1;
        if (_halTotal > 1)
        {
            _controller.Logs.Add(Loc.F(
                "[{0:HH:mm:ss}] HAL 连续测试开始：共 {1} 轮，沿用当前 SN/壳体码",
                DateTime.Now,
                _halTotal));
        }

        StartNewUnitInfo();
        _controller.Start();
    }

    /// <summary>测试结束后释放 CAN 卡（关闭通道、释放设备），不阻塞界面。</summary>
    private Task ReleaseCanAfterRunAsync() =>
        _udsExecutor is null ? Task.CompletedTask : Task.Run(() => _udsExecutor.ReleaseCanAsync());

    /// <summary>按磁盘最新配方刷新报告目录与文件名，开始测试/单步时生效。</summary>
    private void ApplyReportSettings(ModelProfile? latest)
    {
        if (latest is null)
        {
            return;
        }

        _reportDirectory = latest.ReportDirectory;
        _reportFileName = latest.ReportFileNamePattern;
    }

    /// <summary>按磁盘最新机种配置刷新诊断重试次数与请求间隔，并返回该机种配置。</summary>
    private ModelProfile? RefreshDiagnosticSettings()
    {
        var latest = new ModelProfileStore().Load()
            .FirstOrDefault(profile => profile.Name == _recipe);
        if (_udsExecutor is not null)
        {
            _udsExecutor.DefaultRetryCount = Math.Max(0, latest?.UdsRetryCount ?? _model.UdsRetryCount);
            _udsExecutor.RequestIntervalMs = Math.Max(0, latest?.UdsRequestIntervalMs ?? _model.UdsRequestIntervalMs);
        }

        return latest;
    }

    private void OnPause(object sender, RoutedEventArgs e)
    {
        if (!RequirePermission(PermissionKind.Operate))
        {
            return;
        }

        _controller.PauseOrResume();
    }

    private void OnStop(object sender, RoutedEventArgs e)
    {
        if (!RequirePermission(PermissionKind.Operate))
        {
            return;
        }

        if (_halTotal > 1)
        {
            _controller.Logs.Add(Loc.F(
                "[{0:HH:mm:ss}] HAL 连续测试已手动停止（已完成 {1}/{2} 轮）",
                DateTime.Now,
                Math.Max(0, _halRound - 1),
                _halTotal));
            _halTotal = 0;
        }

        _controller.Stop();
    }

    private async void OnNext(object sender, RoutedEventArgs e)
    {
        if (!RequirePermission(PermissionKind.Operate))
        {
            return;
        }

        if (!_controller.IsRunning)
        {
            // 等扫码触发的配方切换完成；启动时不再自动切换，交给防错校验拦截
            if (_shellCodeSwitchTask is { IsCompleted: false })
            {
                await _shellCodeSwitchTask;
            }
            // 单步启动同样按最新机种配置刷新诊断重试次数与间隔
            ApplyReportSettings(RefreshDiagnosticSettings());
            if (!TryPrepareRun() || !await EnsureSlaveSimulationAsync())
            {
                return;
            }

            StartNewUnitInfo();
        }

        _controller.NextStep();
    }

    /// <summary>切换 NG 后是否停止：运行中也可修改，立即对后续判定生效。</summary>
    private void OnStopOnNgChanged(object sender, RoutedEventArgs e)
    {
        var stopOnNg = ChkStopOnNg.IsChecked == true;
        _controller.StopOnNg = stopOnNg;
        (TestRunOptions.Load() with { StopOnNg = stopOnNg }).Save();
    }

    /// <summary>切换是否记录原始 CAN 报文：文件位于 Log\raw\yyyyMMdd\raw-{SN}.log。</summary>
    private void OnLogRawFramesChanged(object sender, RoutedEventArgs e)
    {
        var enabled = ChkLogRawFrames.IsChecked == true;
        RawFrameLogger.Enabled = enabled;
        (TestRunOptions.Load() with { LogRawFrames = enabled }).Save();
    }

    /// <summary>模拟模式开启时，用 CH2/CH3 启动主 ECU / CCU 从机；已启动则直接复用。开关在「机种切换」中设置。</summary>
    private async Task<bool> EnsureSlaveSimulationAsync()
    {
        if (!TestRunOptions.Load().SimulateSlave || _udsExecutor is null || _slaveSimulation is not null)
        {
            return true;
        }

        try
        {
            TxtFlashStatus.Text = Loc.T("正在启动 CH2/CH3 从机模拟…");
            _slaveSimulation = await UdsSlaveSimulation.StartAsync(_model, _sequenceRows);
            _controller.Logs.Add(Loc.F(
                "[{0:HH:mm:ss}] 从机模拟已启动：CH2=主 ECU（0x{1:X}），CH3=CCU（0x{2:X}）",
                DateTime.Now,
                _model.RequestId,
                _model.CcuRequestId));
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException
            or NotSupportedException or ArgumentException or FormatException)
        {
            MessageBox.Show(
                Window.GetWindow(this)!,
                Loc.F("从机模拟启动失败：{0}", ex.Message),
                Loc.T("从机模拟"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return false;
        }
    }

    private async Task StopSlaveSimulationAsync()
    {
        var simulation = _slaveSimulation;
        _slaveSimulation = null;
        if (simulation is null)
        {
            return;
        }

        try
        {
            await simulation.DisposeAsync();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            _controller.Logs.Add(Loc.F("[{0:HH:mm:ss}] 从机模拟释放失败：{1}", DateTime.Now, ex.Message));
        }
    }

    /// <summary>字段启用：勾选控制烧录流程表显示哪些列，并记住本次选择。</summary>
    private void OnToggleStepColumns(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = BtnStepColumns,
            Placement = PlacementMode.Bottom,
        };

        foreach (var column in StepGrid.Columns)
        {
            var header = column.Header?.ToString();
            if (string.IsNullOrWhiteSpace(header))
            {
                continue;
            }

            var item = new MenuItem
            {
                Header = header,
                IsCheckable = true,
                IsChecked = column.Visibility == Visibility.Visible,
                StaysOpenOnClick = true,
            };
            item.Click += (_, _) =>
            {
                column.Visibility = item.IsChecked ? Visibility.Visible : Visibility.Collapsed;
                SaveStepColumnVisibility();
            };
            menu.Items.Add(item);
        }

        menu.IsOpen = true;
    }

    /// <summary>按上次保存的选择恢复列显示状态。</summary>
    private void ApplyStepColumnVisibility(TestRunOptions options)
    {
        var hidden = options.HiddenStepColumns ?? [];
        foreach (var column in StepGrid.Columns)
        {
            // 列头已随语言切换，持久化时反查回中文原文，保证隐藏状态跨语言有效
            var header = Loc.ToSource(column.Header?.ToString());
            if (!string.IsNullOrWhiteSpace(header))
            {
                column.Visibility = hidden.Contains(header) ? Visibility.Collapsed : Visibility.Visible;
            }
        }
    }

    private void SaveStepColumnVisibility()
    {
        var hidden = StepGrid.Columns
            .Where(column => column.Visibility != Visibility.Visible)
            .Select(column => Loc.ToSource(column.Header?.ToString()))
            .Where(header => !string.IsNullOrWhiteSpace(header))
            .Select(header => header!)
            .ToList();
        (TestRunOptions.Load() with { HiddenStepColumns = hidden }).Save();
    }

    private bool TryPrepareRun()
    {
        if (_configurationError is not null)
        {
            MessageBox.Show(
                Window.GetWindow(this)!,
                _configurationError,
                Loc.T("烧录配置错误"),
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return false;
        }

        if (_controller.IsCleaningUp)
        {
            TxtFlashStatus.Text = Loc.T("正在释放 CAN，请等待释放完成后再开始下一件");
            return false;
        }

        // 壳体码必须能匹配任一壳体码规则，否则报警并阻止开始
        if (!ValidateShellCode(showDialog: true))
        {
            return false;
        }

        // 防错：壳体码识别出的机种必须与当前机种一致，否则禁止启动
        if (!EnsureShellCodeMatchesModel())
        {
            return false;
        }

        if (!_requiresSupplierSerial)
        {
            RawFrameLogger.BeginUnit(_model.Name, TxtInfoShellCode.Text);
            MarkRawSessionHeader();
            return true;
        }

        try
        {
            _udsExecutor!.SetSupplierSerialAscii(TxtInfoSn.Text);
            // CAN 报文按「型号 + 壳体码」单独成文件，结果出来后追加判定
            RawFrameLogger.BeginUnit(_model.Name, TxtInfoShellCode.Text);
            MarkRawSessionHeader();
            return true;
        }
        catch (FormatException ex)
        {
            TxtFlashStatus.Text = ex.Message;
            TxtInfoSn.Focus();
            TxtInfoSn.SelectAll();
            MessageBox.Show(
                Window.GetWindow(this)!,
                ex.Message,
                Loc.T("SN 输入错误"),
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return false;
        }
    }

    private bool RequirePermission(PermissionKind permission)
    {
        if (SessionContext.Has(permission) || PermissionBypass.IsActive)
        {
            return true;
        }

        MessageBox.Show(
            Window.GetWindow(this)!,
            Loc.F("当前账号「{0}」无此操作权限（需要 {1}）。", SessionContext.DisplayName, permission),
            Loc.T("权限不足"),
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
        return false;
    }

    /// <summary>把当前执行器新增的 PASS/NG 计入所在配方，配方切换后累计值仍保留。</summary>
    private void AccumulateProductTotals()
    {
        var pass = _controller.PassCount;
        var ng = _controller.NgCount;
        var passDelta = pass - _countedPass;
        var ngDelta = ng - _countedNg;
        if (passDelta <= 0 && ngDelta <= 0)
        {
            return;
        }

        _countedPass = pass;
        _countedNg = ng;
        _stats.Add(_recipe, Math.Max(passDelta, 0), Math.Max(ngDelta, 0));
        _stats.Save();
    }

    /// <summary>重置两产品累计统计（含磁盘文件）；当前已完成件不回填，后续只累计新完成的件。</summary>
    private void OnResetStatistics(object sender, RoutedEventArgs e)
    {
        var confirmed = MessageBox.Show(
            Window.GetWindow(this)!,
            Loc.T("确定要重置 NP12 / NP13 的累计测试数据吗？"),
            Loc.T("重置统计"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No) == MessageBoxResult.Yes;
        if (!confirmed)
        {
            return;
        }

        _stats.Reset();
        _stats.Save();
        _countedPass = _controller.PassCount;
        _countedNg = _controller.NgCount;
        UpdateProductTotals();
    }

    /// <summary>刷新产品统计区：分别显示 NP12 / NP13，并汇总两种产品的总测试数据。</summary>
    private void UpdateProductTotals()
    {
        var np12 = _stats.Get("NP12");
        var np13 = _stats.Get("NP13");
        TxtNp12Pass.Text = np12.Pass.ToString(CultureInfo.InvariantCulture);
        TxtNp12Fail.Text = np12.Ng.ToString(CultureInfo.InvariantCulture);
        TxtNp12Total.Text = np12.Total.ToString(CultureInfo.InvariantCulture);
        TxtNp12Yield.Text = YieldText(np12);
        SetPie(PieNp12Pass, PieNp12Fail, np12.Pass, np12.Ng);
        TxtNp13Pass.Text = np13.Pass.ToString(CultureInfo.InvariantCulture);
        TxtNp13Fail.Text = np13.Ng.ToString(CultureInfo.InvariantCulture);
        TxtNp13Total.Text = np13.Total.ToString(CultureInfo.InvariantCulture);
        TxtNp13Yield.Text = YieldText(np13);
        SetPie(PieNp13Pass, PieNp13Fail, np13.Pass, np13.Ng);

        var pass = np12.Pass + np13.Pass;
        var ng = np12.Ng + np13.Ng;
        var total = pass + ng;
        TxtSumTotal.Text = total == 0
            ? Loc.T("合计：暂无测试数据")
            : Loc.F("合计：Pass {0} · Fail {1} · 总数 {2} · 总良率 {3}%",
                pass,
                ng,
                total,
                (pass * 100.0 / total).ToString("F1", CultureInfo.InvariantCulture));
    }

    /// <summary>刷写良率 = PASS / (PASS + NG)；没有数据时显示 --。</summary>
    private static string YieldText(ProductTestCount count) => count.Total == 0
        ? "--"
        : (count.Pass * 100.0 / count.Total).ToString("F1", CultureInfo.InvariantCulture) + "%";

    /// <summary>按 Pass / Fail 占比绘制良率饼图：绿色为 Pass，红色为 Fail；无数据时保留灰底圆。</summary>
    private static void SetPie(Path passPath, Path failPath, int pass, int ng)
    {
        const double size = 72;
        var radius = size / 2;
        var center = new Point(radius, radius);
        var total = pass + ng;
        if (total == 0)
        {
            passPath.Data = null;
            failPath.Data = null;
            return;
        }

        // 单一比例时直接画整圆，避免 360° 圆弧退化
        if (pass == 0 || ng == 0)
        {
            passPath.Data = pass > 0 ? new EllipseGeometry(center, radius, radius) : null;
            failPath.Data = ng > 0 ? new EllipseGeometry(center, radius, radius) : null;
            return;
        }

        var passSweep = 360.0 * pass / total;
        passPath.Data = CreateSector(center, radius, -90, passSweep);
        failPath.Data = CreateSector(center, radius, -90 + passSweep, 360 - passSweep);
    }

    /// <summary>创建从圆心到圆边的扇形；-90° 为 12 点方向，角度顺时针增大。</summary>
    private static StreamGeometry CreateSector(Point center, double radius, double startAngle, double sweepAngle)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(center, isFilled: true, isClosed: true);
            context.LineTo(PointOnCircle(center, radius, startAngle), isStroked: false, isSmoothJoin: false);
            context.ArcTo(
                PointOnCircle(center, radius, startAngle + sweepAngle),
                new Size(radius, radius),
                0,
                isLargeArc: sweepAngle > 180,
                SweepDirection.Clockwise,
                isStroked: false,
                isSmoothJoin: false);
        }

        geometry.Freeze();
        return geometry;
    }

    private static Point PointOnCircle(Point center, double radius, double angleDegrees)
    {
        var radians = angleDegrees * Math.PI / 180;
        return new Point(center.X + radius * Math.Cos(radians), center.Y + radius * Math.Sin(radians));
    }

    private void UpdateControls()
    {
        var canStart = !_closing && _configurationError is null
            && !_controller.IsRunning && !_controller.IsCleaningUp;
        BtnFlashStart.IsEnabled = canStart;
        BtnFlashPause.IsEnabled = _controller.IsRunning && !_controller.IsStepMode;
        BtnFlashPause.Content = _controller.IsPaused ? Loc.T("继续") : Loc.T("暂停");
        BtnFlashStop.IsEnabled = _controller.IsRunning;
        BtnFlashNext.IsEnabled = canStart
            || (_controller.IsRunning && _controller.IsPaused && !_controller.IsOperationRunning);
        PnlBasicInfoCard.IsEnabled = canStart;

        var halText = _halTotal > 1
            ? $" · HAL {Math.Clamp(_halRound, 1, _halTotal)}/{_halTotal}"
            : string.Empty;
        TxtTestState.Text = (_controller.IsCleaningUp
            ? Loc.F("{0} · 正在释放 CAN", Loc.T(_controller.StateText))
            : Loc.T(_controller.StateText)) + halText;
        TxtProgress.Text = $"{CompletedCount()} / {_controller.Steps.Count}";
        TxtFlashStatus.Text = _configurationError
            ?? Loc.F("判定：{0} · 通过 {1} · 不良 {2}", Loc.T(_controller.Verdict), _controller.PassCount, _controller.NgCount);

        var total = _controller.PassCount + _controller.NgCount;
        TxtCurrentVerdict.Text = Loc.T(_controller.Verdict);
        TxtCurrentVerdict.Foreground = _controller.Verdict switch
        {
            "PASS" => Brushes.ForestGreen,
            "NG" => Brushes.Firebrick,
            _ => Brushes.Gray,
        };
        TxtTestPass.Text = _controller.PassCount.ToString(CultureInfo.InvariantCulture);
        TxtTestNg.Text = _controller.NgCount.ToString(CultureInfo.InvariantCulture);
        TxtTestTotal.Text = total.ToString(CultureInfo.InvariantCulture);
        TxtTestYield.Text = total == 0
            ? "--"
            : (_controller.PassCount * 100.0 / total).ToString("F1", CultureInfo.InvariantCulture) + "%";

        AccumulateProductTotals();
        UpdateProductTotals();

        if (FlashLogList.Items.Count > 0)
        {
            FlashLogList.ScrollIntoView(FlashLogList.Items[^1]);
        }

        // 烧录结束：等待 CAN 清理完成后再统一断电并生成报告
        if (_controller.IsRunning)
        {
            _sessionEndPending = false;
        }
        else if (_wasRunning)
        {
            _sessionEndPending = true;
        }

        if (_sessionEndPending && !_controller.IsCleaningUp)
        {
            _sessionEndPending = false;
            WriteReport();
            StartNextHalRoundIfNeeded();
            ClearUnitInputsWhenFinished();
            // 测试结束（含异常停止/NG 终止）释放 CAN 卡，下次测试用到时按需重新打开
            _releaseTask = ReleaseCanAfterRunAsync();
        }

        _wasRunning = _controller.IsRunning;
    }

    /// <summary>HAL 连续测试：本轮报告写完后自动开始下一轮，单轮 NG 也继续跑完。</summary>
    private void StartNextHalRoundIfNeeded()
    {
        if (_halTotal <= 1)
        {
            return;
        }

        if (_closing || _configurationError is not null || _halRound >= _halTotal)
        {
            _controller.Logs.Add(Loc.F(
                "[{0:HH:mm:ss}] HAL 连续测试结束：共完成 {1}/{2} 轮",
                DateTime.Now,
                Math.Min(_halRound, _halTotal),
                _halTotal));
            _halTotal = 0;
            return;
        }

        _halRound++;
        StartNewUnitInfo();
        _controller.Start();
        _controller.Logs.Add(Loc.F(
            "[{0:HH:mm:ss}] HAL 连续测试：开始第 {1}/{2} 轮",
            DateTime.Now,
            _halRound,
            _halTotal));
    }

    /// <summary>按机种配置的目录与文件名规则生成烧录报告。</summary>
    private void WriteReport()
    {
        var reportDirectory = AppPathResolver.ResolveDirectory(_reportDirectory);
        if (!_isExternalSequence || !FlashReport.IsEnabled(reportDirectory) || _unitStartedAt == default)
        {
            _unitStartedAt = default;
            return;
        }

        if (!_controller.Steps.Any(step => step.Result != "待执行"))
        {
            _unitStartedAt = default;
            return;
        }

        try
        {
            var info = new FlashReportInfo(
                _recipe,
                TxtInfoSn.Text.Trim(),
                TxtInfoCarrier.Text.Trim(),
                TxtInfoShellCode.Text.Trim(),
                _recipe,
                _unitStartedAt,
                DateTime.Now,
                _controller.Verdict,
                _controller.PassCount,
                _controller.NgCount,
                [.. _controller.Steps
                    .Select(step => new FlashReportStep(
                        step.Number,
                        step.Code,
                        step.Project,
                        step.Result,
                        step.Measured,
                        step.Duration,
                        step.Time,
                        step.Remark))]);
            var pattern = _reportFileName;
            if (_halTotal > 1)
            {
                // HAL 模式下每轮单独报告：文件名追加 _R01/_R02…，避免同一 SN 相互覆盖
                var extension = System.IO.Path.GetExtension(pattern);
                pattern = System.IO.Path.GetFileNameWithoutExtension(pattern)
                    + $"_R{_halRound:00}" + extension;
            }

            var path = FlashReport.Write(info, reportDirectory, pattern);
            _controller.Logs.Add(Loc.F("[{0:HH:mm:ss}] 报告已生成：{1}", DateTime.Now, path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
            or InvalidOperationException or ArgumentException or FormatException or NotSupportedException)
        {
            _controller.Logs.Add(Loc.F("[{0:HH:mm:ss}] 报告生成失败：{1}", DateTime.Now, ex.Message));
        }
        finally
        {
            _unitStartedAt = default;
        }
    }

    private int CompletedCount() =>
        _controller.Steps.Count(step => step.Result is "PASS" or "NG");

    /// <summary>切换机种/关闭窗口前停机，并等待正在执行的 UDS 取消及 CAN 释放。</summary>
    public Task ShutdownAsync()
    {
        if (_shutdownTask is null)
        {
            _closing = true;
            UpdateControls();
            _shutdownTask = ShutdownCoreAsync();
        }

        return _shutdownTask;
    }

    private async Task ShutdownCoreAsync()
    {
        _elapsedTimer.Stop();
        await _controller.ShutdownAsync();
        await StopSlaveSimulationAsync();
    }

    /// <summary>刷新基础信息里的测试耗时（暂停期间不增长，结束后停在最终值）。</summary>
    private void RefreshElapsed()
    {
        var text = _controller.ElapsedText;
        if (TxtInfoElapsed.Text != text)
        {
            TxtInfoElapsed.Text = text;
        }
    }

    /// <summary>释放资源：停止并释放测试控制器。</summary>
    public void Dispose()
    {
        if (!_closing)
        {
            _closing = true;
        }

        _elapsedTimer.Stop();

        try
        {
            _slaveSimulation?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException)
        {
            // 关闭时释放失败不影响退出
        }

        _slaveSimulation = null;
        _controller.Dispose();
        GC.SuppressFinalize(this);
    }
}
