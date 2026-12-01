namespace TechRental.Web.Modules.Operations;

public sealed class RentalPolicyOptions
{
    public decimal LateFeePerProductPerDay { get; set; } = 250000m;
    public decimal DefaultDamageFee { get; set; } = 500000m;
}
