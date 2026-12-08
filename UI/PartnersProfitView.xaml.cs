using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ArcangelPos.Models;
using ArcangelPos.Services;

namespace ArcangelPos.UI
{
    public partial class PartnersProfitView : UserControl
    {
        private readonly PartnerService _partnerService = new PartnerService();
        private List<Partner> _partners = new();
        private Partner? _editingPartner = null;

        public PartnersProfitView()
        {
            InitializeComponent();
            FromDatePicker.SelectedDate = DateTime.Today;
            ToDatePicker.SelectedDate = DateTime.Today;
            Loaded += async (_, __) => await RefreshAllAsync();
        }

        private async Task RefreshAllAsync()
        {
            _partners = (await _partnerService.GetPartnersAsync()).ToList();
            PartnersGrid.ItemsSource = _partners;

            decimal totalPct = _partners.Sum(p => p.Percentage);
            TxtTotalPercentage.Text = $"Total asignado: {totalPct:0.##}%";
            TxtTotalPercentage.Foreground = totalPct > 100 ? Brushes.Red : Brushes.DarkGreen;

            await CalculateProfitsAsync();
        }

        private async Task CalculateProfitsAsync()
        {
            DateTime from = FromDatePicker.SelectedDate ?? DateTime.Today;
            DateTime to = ToDatePicker.SelectedDate ?? DateTime.Today;
            if (to < from) to = from;

            var summary = await _partnerService.GetProfitSummaryAsync(from, to);

            TxtTotalSales.Text = $"$ {summary.TotalSales:N0}";
            TxtSalesCount.Text = $"{summary.SalesCount} ventas";
            TxtTotalCost.Text = $"$ {summary.TotalCost:N0}";
            TxtTotalReturns.Text = $"$ {summary.TotalReturns:N0}";
            TxtNetProfit.Text = $"$ {summary.NetProfit:N0}";

            var rows = _partners.Select(p => new PartnerProfitRow
            {
                PartnerName = p.Name,
                Percentage = p.Percentage,
                ProfitAmount = summary.NetProfit * (p.Percentage / 100m)
            }).ToList();

            ProfitDistributionGrid.ItemsSource = rows;
        }

        private async void PeriodToday_Click(object sender, RoutedEventArgs e)
        {
            FromDatePicker.SelectedDate = DateTime.Today;
            ToDatePicker.SelectedDate = DateTime.Today;
            await CalculateProfitsAsync();
        }

        private async void PeriodWeek_Click(object sender, RoutedEventArgs e)
        {
            var today = DateTime.Today;
            int diff = (7 + (today.DayOfWeek - DayOfWeek.Monday)) % 7;
            FromDatePicker.SelectedDate = today.AddDays(-diff);
            ToDatePicker.SelectedDate = today;
            await CalculateProfitsAsync();
        }

        private async void PeriodBiweekly_Click(object sender, RoutedEventArgs e)
        {
            var today = DateTime.Today;
            if (today.Day <= 15)
            {
                FromDatePicker.SelectedDate = new DateTime(today.Year, today.Month, 1);
                ToDatePicker.SelectedDate = new DateTime(today.Year, today.Month, 15);
            }
            else
            {
                FromDatePicker.SelectedDate = new DateTime(today.Year, today.Month, 16);
                ToDatePicker.SelectedDate = new DateTime(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month));
            }
            await CalculateProfitsAsync();
        }

        private async void PeriodMonth_Click(object sender, RoutedEventArgs e)
        {
            var today = DateTime.Today;
            FromDatePicker.SelectedDate = new DateTime(today.Year, today.Month, 1);
            ToDatePicker.SelectedDate = today;
            await CalculateProfitsAsync();
        }

        private async void Calculate_Click(object sender, RoutedEventArgs e)
        {
            await CalculateProfitsAsync();
        }

        private async void SavePartner_Click(object sender, RoutedEventArgs e)
        {
            string name = PartnerNameBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                MessageBox.Show("Ingrese el nombre del socio.");
                return;
            }

            if (!decimal.TryParse(PartnerPercentBox.Text.Trim(), out decimal pct) || pct <= 0 || pct > 100)
            {
                MessageBox.Show("Ingrese un porcentaje válido entre 0.01 y 100.");
                return;
            }

            var partner = _editingPartner ?? new Partner();
            partner.Name = name;
            partner.Percentage = pct;

            await _partnerService.SavePartnerAsync(partner);

            _editingPartner = null;
            PartnerNameBox.Text = "";
            PartnerPercentBox.Text = "";
            BtnSavePartner.Content = "AGREGAR";

            await RefreshAllAsync();
        }

        private void PartnersGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (PartnersGrid.SelectedItem is Partner p)
            {
                _editingPartner = p;
                PartnerNameBox.Text = p.Name;
                PartnerPercentBox.Text = p.Percentage.ToString("0.##");
                BtnSavePartner.Content = "ACTUALIZAR";
            }
        }

        private async void DeletePartner_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is Partner p)
            {
                if (MessageBox.Show($"¿Eliminar al socio '{p.Name}'?", "Confirmar", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    await _partnerService.DeletePartnerAsync(p.Id);
                    _editingPartner = null;
                    PartnerNameBox.Text = "";
                    PartnerPercentBox.Text = "";
                    BtnSavePartner.Content = "AGREGAR";
                    await RefreshAllAsync();
                }
            }
        }
    }
}
