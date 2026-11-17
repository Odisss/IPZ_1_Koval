using System;
using System.Windows;
using DormClient.Models;
using DormClient.Services;

namespace DormClient.Views
{
    public partial class PaymentWindow : Window
    {
        private readonly SettlementRequest _request;

        public PaymentWindow(SettlementRequest request)
        {
            InitializeComponent();
            _request = request;
            DataContext = request; // кількість місяців і сума прив'язані до заявки
        }

        private void Confirm_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                DataService.Instance.ConfirmPayment(_request, ReceiptBox.Text);
                MessageBox.Show("Оплату підтверджено. Ордер на поселення буде сформовано.", "Готово",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                DialogResult = true;
            }
            catch (FormatException ex)
            {
                MessageBox.Show(ex.Message, "Некоректна квитанція", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Помилка оплати", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
