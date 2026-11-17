using System;
using System.Windows;
using System.Windows.Input;
using DormClient.Models;
using DormClient.Services;

namespace DormClient.Views
{
    public partial class LoginWindow : Window
    {
        private readonly User _form = new User();

        public LoginWindow()
        {
            InitializeComponent();
            DataContext = _form; // поле "Логін" прив'язане до User.Login
        }

        private void Login_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!DataService.Instance.Login(_form.Login, PasswordBox.Password))
                {
                    MessageBox.Show("Невірний логін або пароль", "Помилка входу",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                new MainWindow().Show();
                Close();
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(ex.Message, "Увага", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (ConnectionException ex)
            {
                MessageBox.Show(ex.Message, "Немає з'єднання з сервером", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не вдалося увійти: " + ex.Message, "Помилка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void PasswordBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) Login_Click(sender, e);
        }

        private void Register_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new RegisterWindow { Owner = this };
            if (dlg.ShowDialog() == true)
            {
                _form.Login = dlg.NewUser.Login;
                PasswordBox.Clear();
                PasswordBox.Focus();
            }
        }
    }
}
