using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using MultiStation.Platform.Core.Production;
using MultiStation.Ui.Desktop.Localization;

namespace MultiStation.Ui.Desktop;

/// <summary>
/// 机种切换与维护：左侧机种列表，右侧编辑该机种的 ECU 烧录参数，
/// 下方维护壳体码规则（扫码后按规则自动切换到对应配方）。
/// 点击“切换使用”后主界面当前机种随之变化。
/// </summary>
public partial class ModelSwitchWindow : Window
{
    private readonly ModelProfileStore _store;
    private readonly List<ModelProfile> _models;
    private readonly ObservableCollection<ShellCodeRuleRow> _ruleRows = [];
    private bool _loading;

    public ModelSwitchWindow(ModelProfileStore store, ModelProfile? current)
    {
        InitializeComponent();
        _store = store;
        // 配方（NP12/NP13）也列出来，便于直接维护诊断参数；但不能作为机种切换
        _models = [.. store.Load()];

        var index = current is null ? 0 : _models.FindIndex(m => m.Name == current.Name);
        RefreshList(index < 0 ? null : _models[index].Name);

        var runOptions = TestRunOptions.Load();
        ChkSimulateSlave.IsChecked = runOptions.SimulateSlave;
        ChkShellCodePokaYoke.IsChecked = runOptions.ShellCodePokaYoke;

        RuleList.ItemsSource = _ruleRows;
        LoadShellRulesToEditor();
    }

    /// <summary>模拟从机开关属于运行选项，保存在 test-run.json，开始测试时生效。</summary>
    private void OnSimulateSlaveChanged(object sender, RoutedEventArgs e) =>
        (TestRunOptions.Load() with { SimulateSlave = ChkSimulateSlave.IsChecked == true }).Save();

    /// <summary>壳体码防错开关属于运行选项，保存在 test-run.json，开始测试时生效。</summary>
    private void OnShellCodePokaYokeChanged(object sender, RoutedEventArgs e) =>
        (TestRunOptions.Load() with { ShellCodePokaYoke = ChkShellCodePokaYoke.IsChecked == true }).Save();

    /// <summary>点击“切换使用”后返回选中的机种。</summary>
    public ModelProfile? SelectedModel { get; private set; }

    private void OnModelSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        LoadForm(ModelList.SelectedIndex);
    }

    private void LoadForm(int index)
    {
        if (index < 0 || index >= _models.Count)
        {
            return;
        }

        var model = _models[index];
        var isFlash = model.Kind == ModelKind.Flash;
        var isRecipe = model.RecipeOnly;
        // 配方容器机种（NP系列控制器程序烧录 / ECU 烧录）本身没有烧录序列，诊断参数由配方决定
        var isContainer = isFlash && !isRecipe && string.IsNullOrWhiteSpace(model.FlashSequencePath);
        _loading = true;
        TxtKind.Text = isRecipe
            ? Loc.T("烧录配方")
            : isFlash ? Loc.T("ECU 烧录机种") : Loc.T("通用测试机种");
        TxtKindHint.Text = isRecipe
            ? Loc.T("配方由主界面「配方」下拉或壳体码自动切换；这里修改的诊断参数在下次开始测试时生效。")
            : isContainer
                ? Loc.T("该机种是配方容器，不直接执行烧录；诊断间隔/重试、报告目录请在 NP12、NP13 配方中设置。")
                : Loc.T("通用测试机种使用测试线主界面，不参与 ECU 烧录；烧录参数请切换到「ECU 烧录」机种维护。");
        TxtKindHint.Visibility = isRecipe || isContainer || !isFlash ? Visibility.Visible : Visibility.Collapsed;
        FlashParamGrid.Visibility = isFlash ? Visibility.Visible : Visibility.Collapsed;
        BtnApplyModel.IsEnabled = !isRecipe;
        BtnDeleteModel.IsEnabled = !isRecipe;
        TxtUdsInterval.IsEnabled = !isContainer;
        TxtUdsRetry.IsEnabled = !isContainer;
        TxtReportDirectory.IsEnabled = !isContainer;
        TxtReportFileName.IsEnabled = !isContainer;
        BtnBrowseReport.IsEnabled = !isContainer;
        TxtName.IsEnabled = !isFlash;
        TxtName.Text = model.Name;
        TxtDeviceIndex.Text = model.CanDeviceIndex.ToString(CultureInfo.InvariantCulture);
        CmbDeviceModel.SelectedIndex =
            model.CanDeviceModel.Equals("200U", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        TxtReportDirectory.Text = model.ReportDirectory ?? string.Empty;
        TxtReportFileName.Text = string.IsNullOrWhiteSpace(model.ReportFileNamePattern)
            ? FlashReport.DefaultFileNamePattern
            : model.ReportFileNamePattern;
        TxtBatSuccessCodes.Text = string.IsNullOrWhiteSpace(model.BatSuccessExitCodes)
            ? "0"
            : model.BatSuccessExitCodes;
        TxtUdsInterval.Text = model.UdsRequestIntervalMs.ToString(CultureInfo.InvariantCulture);
        TxtUdsRetry.Text = model.UdsRetryCount.ToString(CultureInfo.InvariantCulture);
        ChkHalTest.IsChecked = model.HalTestEnabled;
        TxtHalCount.Text = Math.Max(1, model.HalTestCount).ToString(CultureInfo.InvariantCulture);
        TxtRemark.Text = model.Remark ?? string.Empty;
        TxtError.Text = string.Empty;
        _loading = false;
    }

    private void RefreshList(string? selectName)
    {
        _loading = true;
        var names = _models
            .Select(m => m.RecipeOnly ? Loc.F("{0}（配方）", m.Name) : m.Name)
            .ToList();
        ModelList.ItemsSource = names;
        var index = selectName is null ? 0 : _models.FindIndex(m => m.Name == selectName);
        ModelList.SelectedIndex = index >= 0 && index < names.Count ? index : 0;
        _loading = false;
        LoadForm(ModelList.SelectedIndex);
    }

    private bool SaveCurrent(bool showMessage)
    {
        var index = ModelList.SelectedIndex;
        if (index < 0 || index >= _models.Count)
        {
            return false;
        }

        try
        {
            var model = CollectForm(index);
            var shellRules = CollectShellRules();
            _models[index] = model;
            _store.Save(_models);
            try
            {
                shellRules.Save();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                TxtError.Foreground = System.Windows.Media.Brushes.Firebrick;
                TxtError.Text = Loc.F("壳体码规则保存失败：{0}", ex.Message);
                return false;
            }

            RefreshList(model.Name);
            if (showMessage)
            {
                TxtError.Text = Loc.T("已保存");
                TxtError.Foreground = System.Windows.Media.Brushes.SeaGreen;
            }

            return true;
        }
        catch (FormatException ex)
        {
            TxtError.Foreground = System.Windows.Media.Brushes.Firebrick;
            TxtError.Text = ex.Message;
            return false;
        }
    }

    private ModelProfile CollectForm(int index)
    {
        var existing = _models[index];
        // ECU 烧录机种为内置机种，名称与类型固定；通用机种名称可编辑
        var name = existing.Kind == ModelKind.Flash ? existing.Name : TxtName.Text.Trim();
        if (name.Length == 0)
        {
            throw new FormatException(Loc.T("机种名称不能为空"));
        }

        var deviceIndex = (int)ParseNumber(TxtDeviceIndex.Text, Loc.T("CAN 设备序号"), 99);
        var udsInterval = ParseNumber(TxtUdsInterval.Text, Loc.T("诊断间隔"), 60_000);
        var udsRetry = ParseNumber(TxtUdsRetry.Text, Loc.T("诊断重试次数"), 100);
        var halEnabled = existing.Kind == ModelKind.Flash && ChkHalTest.IsChecked == true;
        var halCount = (int)ParseNumber(TxtHalCount.Text, Loc.T("HAL 连续测试次数"), 10_000);
        if (halEnabled && halCount < 1)
        {
            throw new FormatException(Loc.T("HAL 连续测试次数至少为 1"));
        }

        return new ModelProfile
        {
            Kind = existing.Kind,
            Name = name,
            // 配方标记必须保留，否则保存配方参数后配方会变成可切换机种
            RecipeOnly = existing.RecipeOnly,
            FirmwarePath = existing.FirmwarePath,
            CanDeviceIndex = deviceIndex,
            CanDeviceModel = CmbDeviceModel.SelectedIndex == 1 ? "200U" : "400U",
            CanChannelIndex = existing.CanChannelIndex,
            CanMode = existing.CanMode,
            BaudRate = existing.BaudRate,
            DataBaudRate = existing.DataBaudRate,
            RequestId = existing.RequestId,
            ResponseId = existing.ResponseId,
            UdsRequestIntervalMs = (int)udsInterval,
            UdsRetryCount = (int)udsRetry,
            CcuRequestId = existing.CcuRequestId,
            CcuResponseId = existing.CcuResponseId,
            FlashSequencePath = existing.FlashSequencePath,
            FactoryDataPath = existing.FactoryDataPath,
            FlashBatchPath = existing.FlashBatchPath,
            PowerSupplyPort = existing.PowerSupplyPort,
            PowerVoltage = existing.PowerVoltage,
            PowerCurrentLimit = existing.PowerCurrentLimit,
            PowerSerialSettings = existing.PowerSerialSettings,
            PowerChannel = existing.PowerChannel,
            BatSuccessExitCodes = string.IsNullOrWhiteSpace(TxtBatSuccessCodes.Text)
                ? "0"
                : TxtBatSuccessCodes.Text.Trim(),
            HalTestEnabled = halEnabled,
            HalTestCount = Math.Max(1, halCount),
            ReportDirectory = string.IsNullOrWhiteSpace(TxtReportDirectory.Text)
                ? null
                : TxtReportDirectory.Text.Trim(),
            ReportFileNamePattern = string.IsNullOrWhiteSpace(TxtReportFileName.Text)
                ? FlashReport.DefaultFileNamePattern
                : TxtReportFileName.Text.Trim(),
            MemoryAddress = existing.MemoryAddress,
            SecurityLevel = existing.SecurityLevel,
            Fingerprint = existing.Fingerprint,
            EraseMemory = existing.EraseMemory,
            Remark = string.IsNullOrWhiteSpace(TxtRemark.Text) ? null : TxtRemark.Text.Trim(),
        };
    }

    /// <summary>把配置文件中的壳体码规则读进编辑区。</summary>
    private void LoadShellRulesToEditor()
    {
        var rules = ShellCodeRules.Load();
        TxtRuleStart.Text = rules.SegmentStart.ToString(CultureInfo.InvariantCulture);
        TxtRuleLength.Text = rules.SegmentLength.ToString(CultureInfo.InvariantCulture);
        _ruleRows.Clear();
        foreach (var rule in rules.Rules)
        {
            _ruleRows.Add(new ShellCodeRuleRow { Segment = rule.Segment, RecipeName = rule.RecipeName });
        }
    }

    /// <summary>从编辑区收集壳体码规则；标识内容长度必须与标识长度一致，否则无法命中。</summary>
    private ShellCodeRules CollectShellRules()
    {
        var start = (int)ParseNumber(TxtRuleStart.Text, Loc.T("壳体码起始位"), 9999);
        var length = (int)ParseNumber(TxtRuleLength.Text, Loc.T("壳体码标识长度"), 9999);
        if (start < 1)
        {
            throw new FormatException(Loc.T("壳体码起始位至少为 1"));
        }

        if (length < 1)
        {
            throw new FormatException(Loc.T("壳体码标识长度至少为 1"));
        }

        var rules = new List<ShellCodeRule>();
        foreach (var row in _ruleRows)
        {
            var segment = row.Segment.Trim();
            var recipeName = row.RecipeName.Trim();
            if (segment.Length == 0 && recipeName.Length == 0)
            {
                continue;
            }

            if (segment.Length == 0 || recipeName.Length == 0)
            {
                throw new FormatException(Loc.T("壳体码规则的标识内容与对应机种都不能为空"));
            }

            if (segment.Length != length)
            {
                throw new FormatException(Loc.F("壳体码标识内容长度必须为 {0}：{1}", length, segment));
            }

            rules.Add(new ShellCodeRule { Segment = segment, RecipeName = recipeName });
        }

        return new ShellCodeRules { SegmentStart = start, SegmentLength = length, Rules = rules };
    }

    private void OnAddShellRule(object sender, RoutedEventArgs e) => _ruleRows.Add(new ShellCodeRuleRow());

    private void OnDeleteShellRule(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).Tag is ShellCodeRuleRow row)
        {
            _ruleRows.Remove(row);
        }
    }

    private static uint ParseNumber(string text, string field, uint max)
    {
        var value = text.Trim();
        if (value.Length == 0)
        {
            throw new FormatException(Loc.F("{0}不能为空", field));
        }

        uint parsed;
        try
        {
            parsed = value.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? uint.Parse(value[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture)
                : uint.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            throw new FormatException(Loc.F("{0}格式不正确（可填十进制或 0x 开头十六进制）", field));
        }

        if (parsed > max)
        {
            throw new FormatException(Loc.F("{0}超出允许范围（最大 {1}）", field, max));
        }

        return parsed;
    }

    private static double ParseDouble(string text, string field, double min, double max, double empty = 0)
    {
        var value = text.Trim();
        if (value.Length == 0)
        {
            return empty;
        }

        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            || parsed < min || parsed > max)
        {
            throw new FormatException(Loc.F("{0}格式不正确（范围 {1}～{2}）", field, min, max));
        }

        return parsed;
    }

    private void OnAddModel(object sender, RoutedEventArgs e)
    {
        var model = new ModelProfile { Name = Loc.F("新机种{0}", _models.Count + 1) };
        // 配方固定排在列表末尾，新建机种插到配方之前
        var insertAt = _models.FindIndex(m => m.RecipeOnly);
        _models.Insert(insertAt < 0 ? _models.Count : insertAt, model);
        _store.Save(_models);
        RefreshList(model.Name);
        TxtName.Focus();
        TxtName.SelectAll();
    }

    private void OnDeleteModel(object sender, RoutedEventArgs e)
    {
        var index = ModelList.SelectedIndex;
        if (index < 0)
        {
            return;
        }

        var selected = _models[index];
        if (selected.RecipeOnly)
        {
            TxtError.Foreground = System.Windows.Media.Brushes.Firebrick;
            TxtError.Text = Loc.T("烧录配方由脚本约定，不可删除");
            return;
        }

        if (selected.Kind == ModelKind.Flash)
        {
            TxtError.Foreground = System.Windows.Media.Brushes.Firebrick;
            TxtError.Text = Loc.T("ECU 烧录机种为内置机种，不可删除");
            return;
        }

        if (_models.Count(model => model.Kind == ModelKind.Test) <= 1)
        {
            TxtError.Foreground = System.Windows.Media.Brushes.Firebrick;
            TxtError.Text = Loc.T("至少保留一个通用测试机种");
            return;
        }

        _models.RemoveAt(index);
        _store.Save(_models);
        RefreshList(null);
    }

    private void OnSave(object sender, RoutedEventArgs e) => SaveCurrent(showMessage: true);

    private void OnApply(object sender, RoutedEventArgs e)
    {
        var index = ModelList.SelectedIndex;
        if (index >= 0 && index < _models.Count && _models[index].RecipeOnly)
        {
            TxtError.Foreground = System.Windows.Media.Brushes.Firebrick;
            TxtError.Text = Loc.T("配方不能作为机种切换，请在主界面「配方」下拉中选择");
            return;
        }

        if (!SaveCurrent(showMessage: false))
        {
            return;
        }

        SelectedModel = _models[ModelList.SelectedIndex];
        _store.SaveSelected(SelectedModel.Name);
        DialogResult = true;
    }

    private void OnBrowseReportDirectory(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = Loc.T("选择烧录报告目录") };
        if (dialog.ShowDialog(this) == true)
        {
            TxtReportDirectory.Text = dialog.FolderName;
        }
    }

    private void OnClose(object sender, RoutedEventArgs e) => DialogResult = false;
}

/// <summary>壳体码规则编辑行：与编辑区的文本框双向绑定。</summary>
public sealed class ShellCodeRuleRow
{
    public string Segment { get; set; } = string.Empty;

    public string RecipeName { get; set; } = string.Empty;
}
