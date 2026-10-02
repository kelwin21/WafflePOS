using System;
using System.Collections.Generic;

namespace ArcangelPos.Models
{
    public class Reservation : System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        
        private bool _isSelected;
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected != value)
                {
                    _isSelected = value;
                    PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(IsSelected)));
                }
            }
        }

        public ulong Id { get; set; }
        public DateTime? DateVencimiento { get; set; } // Nullable para evitar 0001-01-01
        public int IdCliente { get; set; }
        public string PrecioTotal { get; set; }
        public string Descuento { get; set; }
        public int IdPago { get; set; }
        public int IdUsuario { get; set; }
        public int IdStore { get; set; }
        public string Observacion { get; set; }
        public DateTime? CreatedAt { get; set; }
        
        // Joined details
        public string ClientName { get; set; }
        public string ClientPhone { get; set; }
        public string ClientDocument { get; set; }
        
        public List<ReservedProduct> Products { get; set; } = new List<ReservedProduct>();

        public int RemainingDays
        {
            get
            {
                if (!DateVencimiento.HasValue) return 0;
                var diff = DateVencimiento.Value.Date - DateTime.Today;
                return (int)diff.TotalDays;
            }
        }

        public string RemainingDaysText
        {
            get
            {
                int days = RemainingDays;
                if (days < 0) return $"Vencido ({Math.Abs(days)}d)";
                if (days == 0) return "Vence hoy";
                return $"{days} días";
            }
        }
    }

    public class ReservedProduct
    {
        public ulong Id { get; set; }
        public int IdReservation { get; set; }
        public ulong IdProduct { get; set; }
        public int Cantidad { get; set; }
        public int Precio { get; set; }
        
        public string ProductName { get; set; }
        public int Subtotal => Precio * Cantidad;
    }
}
