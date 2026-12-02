using System.Windows;
using MultiStation.Platform.Security;
using MultiStation.Ui.Desktop.Localization;

namespace MultiStation.Ui.Desktop;

public partial class LoginWindow : Window
{
    private int _failedAttempts;

    public LoginWindow()
    {
        InitializeComponent();

        var license = LicenseService.Evaluate();
        TxtLicense.Text = $"{license.StateText} · {license.Message}";
        TxtUser.Focus();
    }

    private void OnLogin(object sender, RoutedEventArgs e)
    {
        if (_failedAttempts >= 5)
        {
            TxtError.Text = Loc.T("连续失败次数过多，请重启软件后重试。");
            return;
        }

        var session = AuthService.Authenticate(TxtUser.Text, TxtPassword.Password);
        if (session is null)
        {
            _failedAttempts++;
            TxtError.Text = Loc.F("用户名或密码错误（已失败 {0} 次）。", _failedAttempts);
            TxtPassword.Clear();
            TxtPassword.Focus();
            return;
        }

        SessionContext.Current = session;
        DialogResult = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
