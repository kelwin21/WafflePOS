using System;
using System.Collections.Generic;

namespace ArcangelPos.Models
{
    public class MeansOfPayment
    {
        public ulong Id { get; set; }
        public string Nombre { get; set; }
        public int Status { get; set; } // 1: Active, 0: Inactive
        public decimal ComisionPorcentaje { get; set; } = 0m; // Porcentaje adicional por comisión
        // Helper para la UI
        public decimal AmountToPay { get; set; }
    }

    public class PaymentAllocation : System.ComponentModel.INotifyPropertyChanged
    {
        public ulong MeanPaymentId { get; set; }
        
        private string _meanPaymentName;
        public string MeanPaymentName 
        { 
            get => _meanPaymentName; 
            set { _meanPaymentName = value; OnPropertyChanged(nameof(MeanPaymentName)); } 
        }

        private decimal _amount;
        public decimal Amount 
        { 
            get => _amount; 
            set { _amount = value; OnPropertyChanged(nameof(Amount)); OnPropertyChanged(nameof(SurchargeAmount)); OnPropertyChanged(nameof(TotalToChargeClient)); } 
        }

        private decimal _comisionPorcentaje;
        public decimal ComisionPorcentaje
        {
            get => _comisionPorcentaje;
            set { _comisionPorcentaje = value; OnPropertyChanged(nameof(ComisionPorcentaje)); OnPropertyChanged(nameof(SurchargeAmount)); OnPropertyChanged(nameof(TotalToChargeClient)); }
        }

        public decimal SurchargeAmount => Math.Round(Amount * (ComisionPorcentaje / 100m));
        public decimal TotalToChargeClient => Amount + SurchargeAmount;

        public bool IsNew { get; set; } = true;
        public string BonoCode { get; set; }
        public string BonoTipo { get; set; } // "PORCENTAJE" o "MONETARIO"
        public decimal BonoValor { get; set; }
        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(name));
    }
}
