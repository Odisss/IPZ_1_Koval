using System;
using System.Windows;
using System.Windows.Controls;
using DormClient.Models;

namespace DormClient.Views
{
    public partial class ApplyWindow : Window
    {
        public string Benefits { get; private set; }

        public ApplyWindow(Room room)
        {
            InitializeComponent();
            DataContext = room;
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var item = BenefitBox.SelectedItem as ComboBoxItem;
                if (item == null) throw new InvalidOperationException("Оберіть пільгову категорію");
                Benefits = (string)item.Content == "Немає" ? "" : (string)item.Content;
                DialogResult = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Перевірте дані", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
    }
}
