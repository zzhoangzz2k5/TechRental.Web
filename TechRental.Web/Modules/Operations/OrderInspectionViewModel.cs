namespace TechRental.Web.Modules.Operations;

public sealed class OrderInspectionViewModel
{
    public int OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public DateTime DueDate { get; set; }
    public decimal DepositAmount { get; set; }
    public decimal DefaultDamageFee { get; set; }
    public int LateDays { get; set; }
    public decimal DailyLateFee { get; set; }
    public decimal EstimatedLateFee { get; set; }
    public List<ChecklistRowViewModel> Checklist { get; set; } = [];
}
