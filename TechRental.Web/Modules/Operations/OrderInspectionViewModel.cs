namespace TechRental.Web.Modules.Operations;

public sealed class OrderInspectionViewModel
{
    public int OrderId { get; set; }
    public string OrderCode { get; set; } = string.Empty;
    public DateTime DueDate { get; set; }
    public List<ChecklistRowViewModel> Checklist { get; set; } = [];
}
