using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using DormClient.Models;
using DormClient.Services;

namespace DormClient.Views
{
    public partial class MainWindow : Window
    {
        private readonly DataService _data = DataService.Instance;
        private readonly ICollectionView _roomsView;
        private readonly ICollectionView _myRequestsView;

        public MainWindow()
        {
            InitializeComponent();
            DataContext = _data;

            _roomsView = new CollectionViewSource { Source = _data.Rooms }.View;
            _roomsView.Filter = RoomFilter;
            RoomsGrid.ItemsSource = _roomsView;

            _myRequestsView = new CollectionViewSource { Source = _data.Requests }.View;
            _myRequestsView.Filter = o => ((SettlementRequest)o).Student == _data.CurrentUser;
            MyRequestsGrid.ItemsSource = _myRequestsView;

            AllRequestsGrid.ItemsSource = _data.Requests;

            // Набір вкладок залежить від ролі
            bool warden = _data.CurrentUser.Role == UserRole.Warden;
            WardenTab.Visibility = warden ? Visibility.Visible : Visibility.Collapsed;
            MyRequestsTab.Visibility = warden ? Visibility.Collapsed : Visibility.Visible;
            ApplyButton.Visibility = warden ? Visibility.Collapsed : Visibility.Visible;
            MyGender.IsChecked = !warden;
            if (warden) Tabs.SelectedItem = WardenTab;
        }

        private bool RoomFilter(object o)
        {
            var room = (Room)o;
            if (OnlyFree?.IsChecked == true && room.FreeBeds <= 0) return false;
            if (MyGender?.IsChecked == true && room.Gender != _data.CurrentUser.Gender) return false;
            var dorm = (DormFilter?.SelectedItem as ComboBoxItem)?.Content as string;
            if (dorm != null && dorm != "Усі" && "№" + room.DormNumber != dorm) return false;
            return true;
        }

        private void Filter_Changed(object sender, RoutedEventArgs e)
        {
            try
            {
                _roomsView?.Refresh();
                if (_roomsView != null && StatusText != null)
                    StatusText.Text = "Знайдено кімнат: " + RoomsGrid.Items.Count;
            }
            catch (Exception ex)
            {
                StatusText.Text = "Помилка фільтрації: " + ex.Message;
            }
        }

        private void Apply_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var room = RoomsGrid.SelectedItem as Room;
                if (room == null) throw new InvalidOperationException("Спочатку оберіть кімнату в таблиці");

                var dlg = new ApplyWindow(room) { Owner = this };
                if (dlg.ShowDialog() != true) return;

                var req = _data.Apply(room, dlg.Benefits);
                _roomsView.Refresh();
                _myRequestsView.Refresh();
                StatusText.Text = "Заявку №" + req.Id + " зареєстровано";
                MessageBox.Show("Заявку №" + req.Id + " подано. Статус: «На розгляді».", "Заявку подано",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "Неможливо подати заявку", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Помилка: " + ex.Message, "Помилка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Pay_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var req = MyRequestsGrid.SelectedItem as SettlementRequest;
                if (req == null) throw new InvalidOperationException("Оберіть заявку");
                if (req.Status == RequestStatus.Pending)
                    throw new InvalidOperationException("Заявка на стадії розгляду");
                if (req.Status == RequestStatus.Rejected)
                    throw new InvalidOperationException("Заявку відхилено: " + req.RejectReason);
                if (req.Status == RequestStatus.Paid)
                    throw new InvalidOperationException("Заявку вже оплачено");

                var dlg = new PaymentWindow(req) { Owner = this };
                if (dlg.ShowDialog() == true)
                    StatusText.Text = "Оплату заявки №" + req.Id + " підтверджено";
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(ex.Message, "Оплата", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Помилка: " + ex.Message, "Помилка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private SettlementRequest SelectedWardenRequest()
        {
            var req = AllRequestsGrid.SelectedItem as SettlementRequest;
            if (req == null) throw new InvalidOperationException("Оберіть заявку в таблиці");
            return req;
        }

        private void Approve_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var req = SelectedWardenRequest();
                _data.Approve(req);
                StatusText.Text = "Заявку №" + req.Id + " погоджено";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Розгляд заявки", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void Reject_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var req = SelectedWardenRequest();
                var dlg = new RejectWindow { Owner = this };
                if (dlg.ShowDialog() != true) return;
                _data.Reject(req, dlg.Reason);
                StatusText.Text = "Заявку №" + req.Id + " відхилено";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Розгляд заявки", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void Logout_Click(object sender, RoutedEventArgs e)
        {
            new LoginWindow().Show();
            Close();
        }
    }
}
