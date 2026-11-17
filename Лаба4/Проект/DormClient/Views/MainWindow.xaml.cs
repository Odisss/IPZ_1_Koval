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

        public MainWindow()
        {
            InitializeComponent();
            DataContext = _data;

            _roomsView = new CollectionViewSource { Source = _data.Rooms }.View;
            _roomsView.Filter = RoomFilter;
            RoomsGrid.ItemsSource = _roomsView;
            MyRequestsGrid.ItemsSource = _data.MyRequests;
            AllRequestsGrid.ItemsSource = _data.AllRequests;

            // Набір вкладок залежить від ролі
            bool warden = _data.CurrentUser.Role == UserRole.Warden;
            WardenTab.Visibility = warden ? Visibility.Visible : Visibility.Collapsed;
            MyRequestsTab.Visibility = warden ? Visibility.Collapsed : Visibility.Visible;
            ApplyButton.Visibility = warden ? Visibility.Collapsed : Visibility.Visible;
            MyGender.IsChecked = !warden;
            if (warden) Tabs.SelectedItem = WardenTab;

            Loaded += (s, e) => Refresh();
        }

        /// <summary>Завантажує актуальні дані з сервера.</summary>
        private void Refresh()
        {
            try
            {
                _data.RefreshAll();
                _roomsView.Refresh();
                StatusText.Text = "Дані оновлено з сервера о " + DateTime.Now.ToString("HH:mm:ss") +
                                  ". Кімнат у списку: " + RoomsGrid.Items.Count;
            }
            catch (ConnectionException ex)
            {
                StatusText.Text = "Немає з'єднання з сервером";
                MessageBox.Show(ex.Message, "Немає з'єднання", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                StatusText.Text = "Помилка оновлення: " + ex.Message;
            }
        }

        private void Refresh_Click(object sender, RoutedEventArgs e) { Refresh(); }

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
                if (StatusText != null) StatusText.Text = "Помилка фільтрації: " + ex.Message;
            }
        }

        private void ShowError(Exception ex, string title)
        {
            var icon = ex is ConnectionException ? MessageBoxImage.Error : MessageBoxImage.Warning;
            MessageBox.Show(ex.Message, title, MessageBoxButton.OK, icon);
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
                StatusText.Text = "Заявку №" + req.Id + " зареєстровано на сервері";
                MessageBox.Show("Заявку №" + req.Id + " подано. Статус: «На розгляді».", "Заявку подано",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                ShowError(ex, "Неможливо подати заявку");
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
            catch (Exception ex)
            {
                ShowError(ex, "Оплата");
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
                var id = req.Id;
                _data.Approve(req);
                StatusText.Text = "Заявку №" + id + " погоджено";
            }
            catch (Exception ex)
            {
                ShowError(ex, "Розгляд заявки");
            }
        }

        private void Reject_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var req = SelectedWardenRequest();
                var id = req.Id;
                var dlg = new RejectWindow { Owner = this };
                if (dlg.ShowDialog() != true) return;
                _data.Reject(req, dlg.Reason);
                StatusText.Text = "Заявку №" + id + " відхилено";
            }
            catch (Exception ex)
            {
                ShowError(ex, "Розгляд заявки");
            }
        }

        private void Logout_Click(object sender, RoutedEventArgs e)
        {
            _data.Logout();
            new LoginWindow().Show();
            Close();
        }
    }
}
