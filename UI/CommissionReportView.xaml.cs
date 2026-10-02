using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using ArcangelPos.Services;
using ArcangelPos.Models;

namespace ArcangelPos.UI
{
    public partial class CommissionReportView : UserControl
    {
        private readonly ReportService _reportService;
        private readonly CommissionService _commissionService;

        public CommissionReportView()
        {
            InitializeComponent();
            _reportService = new ReportService();
            _commissionService = new CommissionService();
            DateFrom.SelectedDate = DateTime.Today.AddDays(-30);
            DateTo.SelectedDate = DateTime.Today;
        }

        private async void BtnGenerate_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (DateFrom.SelectedDate == null || DateTo.SelectedDate == null) return;
                
                var setting = await _commissionService.GetSettingsAsync();
                DataGridCommissions.ItemsSource = await _reportService.GetCommissionReportAsync(
                    DateFrom.SelectedDate.Value, 
                    DateTo.SelectedDate.Value, setting);
            }
            catch (Exception ex)
            {
                LoggerService.LogError("Error al generar reporte de comisiones", ex);
                MessageBox.Show("Error al generar el reporte. Detalle registrado en logs.");
            }
        }

        private void BtnPrintGeneral_Click(object sender, RoutedEventArgs e)
        {
            if (DataGridCommissions.ItemsSource is IEnumerable<CommissionRecord> records)
            {
                new PrinterService().PrintCommissionGeneral(records, DateFrom.SelectedDate.Value, DateTo.SelectedDate.Value);
            }
        }

        private void BtnPrintDetailed_Click(object sender, RoutedEventArgs e)
        {
            if (DataGridCommissions.ItemsSource is IEnumerable<CommissionRecord> records)
            {
                new PrinterService().PrintCommissionDetailed(records, DateFrom.SelectedDate.Value, DateTo.SelectedDate.Value);
            }
        }
    }

    public class IntToVisibilityConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value != null && parameter != null)
            {
                if (value.ToString() == parameter.ToString())
                    return Visibility.Visible;
            }
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) => null;
    }
}
