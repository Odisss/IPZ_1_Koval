using System;
using System.Windows;
using DormClient.Models;
using DormClient.Services;

namespace DormClient.Views
{
    public partial class RegisterWindow : Window
    {
        public User NewUser { get; } = new User();

        public RegisterWindow()
        {
            InitializeComponent();
            DataContext = NewUser;
        }

        private void Register_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                DataService.Instance.Register(NewUser, PasswordBox.Password);
                MessageBox.Show("Реєстрація успішна. Тепер увійдіть у систему.", "Готово",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                DialogResult = true;
            }
            catch (InvalidOperationException ex) // логін зайнятий
            {
                MessageBox.Show(ex.Message, "Помилка реєстрації", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex) // порожні поля, некоректний email тощо
            {
                MessageBox.Show(ex.Message, "Перевірте дані", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
    }
}
