using System;

namespace ArcangelPos.Models
{
    public class Partner
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Percentage { get; set; }
        public bool Active { get; set; } = true;
        public DateTime CreatedAt { get; set; }

        public string FormattedPercentage => $"{Percentage:0.##}%";
    }

    public class ProfitSummary
    {
        public decimal TotalSales { get; set; }
        public decimal TotalCost { get; set; }
        public decimal TotalReturns { get; set; }
        public int SalesCount { get; set; }
        public decimal NetProfit => TotalSales - TotalCost - TotalReturns;
    }

    public class PartnerProfitRow
    {
        public string PartnerName { get; set; } = string.Empty;
        public decimal Percentage { get; set; }
        public decimal ProfitAmount { get; set; }
        public string FormattedPercentage => $"{Percentage:0.##}%";
        public string FormattedProfit => $"$ {ProfitAmount:N0}";
    }
}
