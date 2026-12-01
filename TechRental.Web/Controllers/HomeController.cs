using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using TechRental.Web.Modules.Catalog;
using TechRental.Web.Models;

namespace TechRental.Web.Controllers;

public class HomeController : Controller
{
    private readonly ProductQueryService _productQueryService;

    public HomeController(ProductQueryService productQueryService)
    {
        _productQueryService = productQueryService;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = await _productQueryService.GetHomeAsync(cancellationToken);
        return View(model);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [HttpGet("chinh-sach-dat-coc")]
    public IActionResult DepositPolicy()
    {
        ViewData["Title"] = "Chính sách đặt cọc";
        ViewBag.Intro = "Mức cọc được hiển thị trong chi tiết thiết bị và bảng báo giá trước khi tạo đơn.";
        ViewBag.Sections = new[]
        {
            ("Trước khi nhận thiết bị", "Khách thanh toán khoản được ghi rõ trong đơn. Nhân viên chỉ bàn giao khi khoản phải thu ban đầu đã được xác nhận."),
            ("Khi trả thiết bị", "Nhân viên kiểm tra checklist, xác định phí trễ hoặc hư hỏng nếu có, sau đó ghi nhận khoản hoàn cọc thực tế."),
            ("Đối soát", "Trạng thái hoàn cọc trong TechRental là ghi nhận nghiệp vụ; tiền được chuyển qua phương thức đã thống nhất với cửa hàng.")
        };
        return View("Info");
    }

    [HttpGet("cau-hoi-thuong-gap")]
    public IActionResult Faq()
    {
        ViewData["Title"] = "Câu hỏi thường gặp";
        ViewBag.Intro = "Một số thông tin nhanh về quy trình thuê thiết bị tại TechRental.";
        ViewBag.Sections = new[]
        {
            ("Làm sao biết lịch còn trống?", "Chọn ngày nhận, ngày trả và số lượng ở trang thiết bị để kiểm tra lịch trước khi thêm vào giỏ."),
            ("Khi nào đơn được xác nhận?", "Cửa hàng kiểm tra thanh toán và lịch thiết bị rồi cập nhật trạng thái đơn trong khu vực quản trị."),
            ("Có thể gia hạn không?", "Gửi yêu cầu gia hạn trong mục Đơn thuê của tôi. Hệ thống kiểm tra lịch trùng trước khi cửa hàng duyệt."),
            ("Liên hệ cửa hàng ở đâu?", "Gửi email đến hello@techrental.vn để được hỗ trợ.")
        };
        return View("Info");
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
