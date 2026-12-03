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
            ("Trước khi nhận thiết bị", "Khách cần hoàn tất thanh toán khoản ban đầu trong vòng 60 phút kể từ lúc đặt lịch (quá hạn đơn sẽ tự động hủy để mở lại lịch). Nhân viên chỉ bàn giao khi khoản thanh toán đã được xác nhận."),
            ("Khi trả thiết bị", "Nhân viên kiểm tra checklist, xác định phí trễ hoặc hư hỏng nếu có, sau đó ghi nhận khoản hoàn cọc thực tế."),
            ("Phí trả trễ hạn", "Nếu trả sau ngày hết hạn, phí phạt trễ mỗi ngày bằng 150% giá thuê/ngày của từng thiết bị (tối thiểu 250.000đ/máy/ngày) nhân số ngày quá hạn."),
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
            ("Khi nào đơn được xác nhận?", "Đơn cần được thanh toán trong vòng 60 phút kể từ lúc đặt lịch (nếu quá 60 phút chưa thanh toán, hệ thống tự động hủy đơn). Sau khi thanh toán thành công, cửa hàng xác nhận đơn và gửi hợp đồng PDF A4."),
            ("Có thể gia hạn không?", "Gửi yêu cầu gia hạn trong mục Đơn thuê của tôi trước khi hết hạn. Hệ thống kiểm tra lịch trùng trước khi cửa hàng duyệt."),
            ("Nếu trả thiết bị quá hạn thì sao?", "Hệ thống tự động gửi email nhắc trước hạn 1 ngày, cảnh báo vào ngày hết hạn và báo phí phạt từng ngày (150% giá thuê/ngày, tối thiểu 250.000đ/máy/ngày) nếu tiếp tục trả muộn. Khách đang quá hạn hoặc còn nợ phạt tạm thời không thể đặt đơn mới."),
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
