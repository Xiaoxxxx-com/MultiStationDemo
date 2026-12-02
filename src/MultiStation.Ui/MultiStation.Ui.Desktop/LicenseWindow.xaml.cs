using System.Windows;
using MultiStation.Platform.Security;
using MultiStation.Ui.Desktop.Localization;

namespace MultiStation.Ui.Desktop;

public partial class LicenseWindow : Window
{
    public LicenseWindow(LicenseInfo license)
    {
        InitializeComponent();

        TxtDetail.Text = $"{license.StateText}：{license.Message}"
            + (license.ExpiresAt is null
                ? string.Empty
                : "\n" + Loc.F("到期时间：{0:yyyy-MM-dd HH:mm}", license.ExpiresAt));

        if (license.State == LicenseState.Tampered)
        {
            TxtHint.Text = Loc.T("检测到系统时间异常。请校准系统时间后重启软件；若仍锁定，请联系供应商。");
        }
        else
        {
            TxtHint.Text = Loc.F(
                "请联系管理员续期：编辑 {0}\\license.json 中的 expiresAt 后重启软件。",
                LicenseService.SecurityDirectory);
        }
    }

    private void OnExit(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
