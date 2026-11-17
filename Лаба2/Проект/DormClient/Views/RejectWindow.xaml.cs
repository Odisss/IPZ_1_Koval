using System;
using System.Windows;

namespace DormClient.Views
{
    public partial class RejectWindow : Window
    {
        public string Reason { get; private set; }

        public RejectWindow()
        {
            InitializeComponent();
            ReasonBox.Focus();
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(ReasonBox.Text))
                    throw new ArgumentException("Вкажіть причину відмови");
                Reason = ReasonBox.Text.Trim();
                DialogResult = true;
            }
            catch (ArgumentException ex)
            {
                MessageBox.Show(ex.Message, "Увага", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
    }
}
