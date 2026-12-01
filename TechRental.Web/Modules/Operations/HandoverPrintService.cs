using Microsoft.EntityFrameworkCore;
using TechRental.Web.Data;

namespace TechRental.Web.Modules.Operations;

public sealed class HandoverPrintService
{
    private readonly ApplicationDbContext _db;

    public HandoverPrintService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<HandoverDocumentViewModel?> GetDocumentAsync(int orderId, CancellationToken cancellationToken = default)
    {
        var order = await _db.RentalOrders.AsNoTracking()
            .Include(item => item.User)
            .Include(item => item.Details).ThenInclude(detail => detail.Product)
            .Include(item => item.Details).ThenInclude(detail => detail.AccessoryChecklists)
            .SingleOrDefaultAsync(item => item.Id == orderId, cancellationToken);
        if (order is null) return null;

        return new HandoverDocumentViewModel
        {
            OrderCode = order.OrderCode,
            CustomerName = order.User.FullName,
            Email = order.User.Email ?? string.Empty,
            PhoneNumber = order.User.PhoneNumber ?? string.Empty,
            IdentityCardNumber = order.User.IdentityCardNumber ?? string.Empty,
            Address = order.User.Address ?? string.Empty,
            StartDate = order.StartDate,
            EndDate = order.EndDate,
            RentalTotal = order.TotalAmount,
            DepositAmount = order.DepositAmount,
            BookingFeeAmount = order.BookingFeeAmount,
            HandedOverAtUtc = order.HandedOverAtUtc,
            Checklist = order.Details.SelectMany(detail => detail.AccessoryChecklists.Select(item => new HandoverAccessoryViewModel
            {
                ProductName = detail.Product.Name,
                ItemName = item.AccessoryName,
                ExpectedQuantity = item.ExpectedQuantity,
                HandedOverQuantity = item.HandedOverQuantity,
                ReturnedQuantity = item.ReturnedQuantity,
                DamageFee = item.DamageFee,
                ReturnConditionNote = item.ReturnConditionNote
            })).ToList(),
            Lines = order.Details.Select(detail => new HandoverDocumentLineViewModel
            {
                ProductName = detail.Product.Name,
                Model = detail.Product.Model,
                Quantity = detail.Quantity,
                UnitPricePerDay = detail.UnitPricePerDay,
                LineTotal = detail.LineTotal,
                RentalDays = detail.RentalDays,
                Accessories = string.Join(", ", detail.AccessoryChecklists
                    .Where(item => !item.AccessoryName.StartsWith("Thiết bị: ", StringComparison.Ordinal))
                    .Select(item => $"{item.AccessoryName} ×{item.ExpectedQuantity}"))
            }).ToList()
        };
    }
}


