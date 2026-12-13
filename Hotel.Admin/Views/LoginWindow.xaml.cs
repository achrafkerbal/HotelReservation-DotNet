using System.Windows;
using Hotel.Admin.Services;

namespace Hotel.Admin.Views;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
        PasswordBox.Focus();
    }

    private void Login_Click(object sender, RoutedEventArgs e)
    {
        ErrorText.Text = "";

        if (string.IsNullOrWhiteSpace(EmailBox.Text) || string.IsNullOrEmpty(PasswordBox.Password))
        {
            ErrorText.Text = "Veuillez saisir l'email et le mot de passe.";
            return;
        }

        if (!AuthService.Login(EmailBox.Text.Trim(), PasswordBox.Password))
        {
            ErrorText.Text = "Email ou mot de passe incorrect.";
            return;
        }

        new MainWindow().Show();
        Close();
    }
}
