using System;
using System.Windows;
using System.Windows.Input;
using ArcangelPos.Models;
using ArcangelPos.Services;

namespace ArcangelPos.UI
{
    public partial class BonoValidationDialog : Window
    {
        private readonly BonoService _bonoService = new BonoService();
        public Bono ValidatedBono { get; private set; }

        public BonoValidationDialog()
        {
            InitializeComponent();
            CodeTextBox.Focus();
        }

        private void CodeTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                ValidateAndApply();
            }
        }

        private void Validate_Click(object sender, RoutedEventArgs e)
        {
            ValidateAndApply();
        }

        private async void ValidateAndApply()
        {
            string code = CodeTextBox.Text;
            if (string.IsNullOrWhiteSpace(code))
            {
                ValidationStatusText.Text = "Por favor ingrese un código.";
                return;
            }

            ValidationStatusText.Text = "Validando...";
            BtnValidate.IsEnabled = false;

            try
            {
                var bono = await _bonoService.GetByCodeAsync(code);
                if (bono == null)
                {
                    ValidationStatusText.Text = "El código de bono no existe.";
                    BtnValidate.IsEnabled = true;
                    return;
                }

                // Check status
                if (bono.Status == "USADO")
                {
                    ValidationStatusText.Text = "Este bono ya fue utilizado.";
                    BtnValidate.IsEnabled = true;
                    return;
                }
                if (bono.Status == "ANULADO")
                {
                    ValidationStatusText.Text = "Este bono ha sido anulado.";
                    BtnValidate.IsEnabled = true;
                    return;
                }
                if (bono.Status != "ACTIVO")
                {
                    ValidationStatusText.Text = $"Estado inválido del bono: {bono.Status}";
                    BtnValidate.IsEnabled = true;
                    return;
                }

                // Check dates
                var now = DateTime.Now;
                if (bono.FechaInicio.HasValue && bono.FechaInicio.Value > now)
                {
                    ValidationStatusText.Text = $"El bono no está activo todavía. Vigente desde: {bono.FechaInicio.Value:dd/MM/yyyy HH:mm}";
                    BtnValidate.IsEnabled = true;
                    return;
                }
                if (bono.FechaFin.HasValue && bono.FechaFin.Value < now)
                {
                    ValidationStatusText.Text = $"El bono ha expirado. Vencimiento: {bono.FechaFin.Value:dd/MM/yyyy HH:mm}";
                    BtnValidate.IsEnabled = true;
                    return;
                }

                // Valid!
                ValidatedBono = bono;
                DialogResult = true;
            }
            catch (Exception ex)
            {
                ValidationStatusText.Text = "Error de conexión: " + ex.Message;
                BtnValidate.IsEnabled = true;
            }
        }
    }
}
