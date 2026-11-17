using System.Windows;
using System.Windows.Threading;

namespace DormClient
{
    public partial class App : Application
    {
        // Глобальний обробник: жодна непередбачена помилка не "вбиває" програму
        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            MessageBox.Show("Сталася непередбачена помилка:\n" + e.Exception.Message,
                "Помилка", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        }
    }
}
