from pathlib import Path
from math import atan2, cos, sin, pi
from PIL import Image, ImageDraw, ImageFont
from docx import Document
from docx.shared import Inches, Pt, RGBColor
from docx.enum.section import WD_ORIENT
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.oxml import OxmlElement
from docx.oxml.ns import qn

ROOT = Path(__file__).resolve().parent
OUT = ROOT / "_book_assets"
OUT.mkdir(exist_ok=True)
DOCX_PATH = ROOT / "TechRental_SoDoHoatDong_VI.docx"
PDF_PATH = ROOT / "TechRental_SoDoHoatDong_VI.pdf"

W, H = 1920, 1180
NAVY = "#12243E"
NAVY2 = "#203956"
TEAL = "#08AFC0"
TEAL_D = "#087E8B"
MINT = "#E7F8F8"
BLUE = "#EAF2FC"
BLUE_D = "#4C88C7"
GOLD = "#FFF3D7"
GOLD_D = "#D89112"
RED = "#FCE9E7"
RED_D = "#C9564D"
GREEN = "#E6F5EC"
GREEN_D = "#2A9870"
INK = "#203047"
MUTED = "#607087"
LINE = "#9BAAB9"
WHITE = "#FFFFFF"
BG = "#F7FAFD"

FONT_REG = r"C:\Windows\Fonts\segoeui.ttf"
FONT_BOLD = r"C:\Windows\Fonts\segoeuib.ttf"
if not Path(FONT_REG).exists():
    FONT_REG = r"C:\Windows\Fonts\arial.ttf"
    FONT_BOLD = r"C:\Windows\Fonts\arialbd.ttf"

def font(size, bold=False):
    path = FONT_BOLD if bold else FONT_REG
    return ImageFont.truetype(path, size=size)

def color(value):
    return value

def canvas(title, subtitle):
    im = Image.new("RGB", (W, H), BG)
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((26, 22, W-26, 125), radius=24, fill=NAVY)
    d.text((58, 39), title, fill=WHITE, font=font(38, True))
    d.text((60, 88), subtitle, fill="#C5D5E8", font=font(21))
    d.text((W-370, 55), "TECHRENTAL  /  SƠ ĐỒ KỸ THUẬT", fill="#75E1E4", font=font(17, True))
    return im, d

def text_lines(draw, text, max_width, fnt):
    lines = []
    for para in str(text).split("\n"):
        if not para:
            lines.append("")
            continue
        words = para.split(" ")
        line = ""
        for word in words:
            test = word if not line else line + " " + word
            if draw.textbbox((0, 0), test, font=fnt)[2] <= max_width or not line:
                line = test
            else:
                lines.append(line)
                line = word
        lines.append(line)
    return lines

def draw_box(draw, x, y, w, h, title, body="", fill=WHITE, stroke=TEAL, title_size=25, body_size=20, radius=18, accent=None):
    draw.rounded_rectangle((x, y, x+w, y+h), radius=radius, fill=fill, outline=stroke, width=3)
    if accent:
        draw.rounded_rectangle((x, y, x+11, y+h), radius=5, fill=accent)
    title_font = font(title_size, True)
    body_font = font(body_size)
    lines = text_lines(draw, title, w-34, title_font)
    if body:
        lines += text_lines(draw, body, w-34, body_font)
    line_heights = [draw.textbbox((0, 0), line or "Ag", font=(title_font if i < len(text_lines(draw, title, w-34, title_font)) else body_font))[3] + 5 for i, line in enumerate(lines)]
    title_count = len(text_lines(draw, title, w-34, title_font))
    needed = sum((draw.textbbox((0,0), ln or "Ag", font=title_font if i < title_count else body_font)[3]+5) for i, ln in enumerate(lines))
    yy = y + max(12, (h-needed)//2)
    for i, line in enumerate(lines):
        fnt = title_font if i < title_count else body_font
        fillc = NAVY if i < title_count else MUTED
        bb = draw.textbbox((0,0), line or "Ag", font=fnt)
        draw.text((x+(w-(bb[2]-bb[0]))/2, yy), line, font=fnt, fill=fillc)
        yy += bb[3]-bb[1]+5

def draw_ellipse(draw, cx, cy, rx, ry, text, fill=WHITE, stroke=TEAL, size=22):
    draw.ellipse((cx-rx, cy-ry, cx+rx, cy+ry), fill=fill, outline=stroke, width=3)
    fnt=font(size, True)
    lines=text_lines(draw,text,rx*1.75,fnt)
    heights=[draw.textbbox((0,0),t or "Ag",font=fnt)[3]+3 for t in lines]
    yy=cy-sum(heights)/2
    for line,lh in zip(lines,heights):
        bb=draw.textbbox((0,0),line or "Ag",font=fnt)
        draw.text((cx-(bb[2]-bb[0])/2, yy),line,font=fnt,fill=NAVY)
        yy += lh

def arrow(draw, points, label=None, label_pos=None, stroke=LINE, width=5, dash=False):
    if dash:
        for a,b in zip(points,points[1:]):
            x1,y1=a; x2,y2=b
            dist=((x2-x1)**2+(y2-y1)**2)**0.5
            if dist==0: continue
            ux=(x2-x1)/dist; uy=(y2-y1)/dist
            pos=0
            while pos<dist-12:
                end=min(pos+15,dist-12)
                draw.line((x1+ux*pos,y1+uy*pos,x1+ux*end,y1+uy*end),fill=stroke,width=width)
                pos=end+10
    else:
        draw.line(points, fill=stroke, width=width, joint="curve")
    x1,y1=points[-2]; x2,y2=points[-1]
    ang=atan2(y2-y1,x2-x1); size=17
    p1=(x2-size*cos(ang-pi/6),y2-size*sin(ang-pi/6))
    p2=(x2-size*cos(ang+pi/6),y2-size*sin(ang+pi/6))
    draw.polygon([(x2,y2),p1,p2],fill=stroke)
    if label:
        lx,ly=label_pos or ((x1+x2)/2,(y1+y2)/2)
        fnt=font(17,True); bb=draw.textbbox((0,0),label,font=fnt)
        draw.rounded_rectangle((lx-6,ly-3,lx+(bb[2]-bb[0])+7,ly+(bb[3]-bb[1])+4),radius=5,fill=BG)
        draw.text((lx,ly),label,font=fnt,fill=MUTED)

def save(im, filename):
    p=OUT/filename
    im.save(p,quality=95)
    return p

def diagram_context():
    im,d=canvas("Bối cảnh hệ thống TechRental","Ai sử dụng ứng dụng, dữ liệu nào được lưu và hệ thống nào được gọi bên ngoài")
    # Edges are behind nodes.
    arrow(d,[(400,350),(690,500)],"Đặt thuê / theo dõi",(465,390),stroke=TEAL_D)
    arrow(d,[(400,620),(690,590)],"Xử lý tại cửa hàng",(440,580),stroke=BLUE_D)
    arrow(d,[(400,900),(690,690)],"Quản trị",(470,805),stroke=GOLD_D)
    arrow(d,[(1190,510),(1500,300)],"EF Core",(1270,380),stroke=BLUE_D)
    arrow(d,[(1190,570),(1500,560)],"Yêu cầu / callback",(1260,530),stroke=TEAL_D)
    arrow(d,[(1190,630),(1500,820)],"Sinh QR / đối soát",(1260,740),stroke=GOLD_D)
    arrow(d,[(940,720),(940,910)],"Email đơn và nhắc hạn",(965,800),stroke=GREEN_D)
    draw_box(d,690,390,500,350,"TechRental.Web","ASP.NET Core MVC .NET 8\nIdentity • Session • EF Core",fill=WHITE,stroke=TEAL,title_size=36,body_size=25,accent=TEAL)
    draw_box(d,75,250,325,190,"Khách thuê","Catalog • đặt đơn\nThanh toán • gia hạn",fill=MINT,stroke=TEAL,title_size=28,body_size=22)
    draw_box(d,75,525,325,190,"Nhân viên","Đối soát • bàn giao\nNhận trả • quyết toán",fill=BLUE,stroke=BLUE_D,title_size=28,body_size=22)
    draw_box(d,75,800,325,190,"Quản trị viên","Kho • nhân sự\nMã giảm giá • báo cáo",fill=GOLD,stroke=GOLD_D,title_size=28,body_size=22)
    draw_box(d,1500,205,340,185,"SQL Server / LocalDB","TechRentalDb\nEF migrations",fill=BLUE,stroke=BLUE_D,title_size=27,body_size=21)
    draw_box(d,1500,465,340,185,"Cổng thanh toán","VNPay • Visa qua VNPay\nMoMo và callback",fill=MINT,stroke=TEAL,title_size=27,body_size=21)
    draw_box(d,1500,725,340,185,"Ngân hàng / VietQR","QR sinh trong ứng dụng\nNhân viên đối soát",fill=GOLD,stroke=GOLD_D,title_size=27,body_size=21)
    draw_box(d,690,910,500,150,"SMTP","Email xác nhận đơn và nhắc hạn trả",fill=GREEN,stroke=GREEN_D,title_size=27,body_size=21)
    return save(im,"01_context.png")

def diagram_components():
    im,d=canvas("Kiến trúc thành phần","Các lớp trong cùng một project MVC và hướng dữ liệu giữa chúng")
    # Layer containers.
    d.rounded_rectangle((70,165,1845,405),radius=24,fill="#EEF4FA",outline="#C9D6E3",width=2)
    d.rounded_rectangle((70,445,1845,740),radius=24,fill="#E9F8F8",outline="#B8E5E6",width=2)
    d.rounded_rectangle((70,780,1845,1070),radius=24,fill="#F2F5F8",outline="#D1DAE4",width=2)
    d.text((100,180),"GIAO DIỆN VÀ HTTP",font=font(22,True),fill=TEAL_D)
    d.text((100,460),"NGHIỆP VỤ / MODULES",font=font(22,True),fill=TEAL_D)
    d.text((100,795),"DOMAIN VÀ LƯU TRỮ",font=font(22,True),fill=BLUE_D)
    # Edges first.
    arrow(d,[(360,300),(520,300)],"request",(405,265),stroke=TEAL_D)
    arrow(d,[(850,300),(1010,300)],"gọi action",(865,265),stroke=TEAL_D)
    arrow(d,[(1180,365),(1180,475)],"",stroke=TEAL_D)
    arrow(d,[(830,585),(1010,585)],"gọi service",(845,550),stroke=TEAL_D)
    arrow(d,[(1330,585),(1500,585)],"dùng domain",(1350,550),stroke=TEAL_D)
    arrow(d,[(1500,680),(1340,880)],"EF Core",(1400,775),stroke=BLUE_D)
    arrow(d,[(1050,920),(870,920)],"ghi/đọc",(880,885),stroke=BLUE_D)
    # Nodes.
    draw_box(d,120,245,250,120,"Razor Views","Views/*",fill=WHITE,stroke=TEAL,title_size=27,body_size=20)
    draw_box(d,520,245,330,120,"Controllers","Auth • Catalog • Booking\nPayment • Operations",fill=WHITE,stroke=TEAL,title_size=27,body_size=19)
    draw_box(d,1010,245,330,120,"ViewModels","Form input và dữ liệu\nđưa ra màn hình",fill=WHITE,stroke=TEAL,title_size=27,body_size=20)
    draw_box(d,420,505,410,175,"Services","Order / Pricing / Availability\nPayment / Refund / Extension\nKYC / Dashboard",fill=WHITE,stroke=TEAL,title_size=31,body_size=21)
    draw_box(d,1010,505,320,175,"Tích hợp","VNPay • MoMo • VietQR\nSMTP • ASP.NET Identity",fill=WHITE,stroke=TEAL,title_size=29,body_size=21)
    draw_box(d,1500,505,270,175,"Domain","Entities • Enums\nquy tắc trạng thái",fill=WHITE,stroke=TEAL,title_size=29,body_size=21)
    draw_box(d,1050,850,290,145,"ApplicationDbContext","EF Core mapping\nIdentity + DbSets",fill=WHITE,stroke=BLUE_D,title_size=25,body_size=19)
    draw_box(d,520,850,350,145,"SQL Server / LocalDB","Entity tables + Identity\nEF migrations",fill=WHITE,stroke=BLUE_D,title_size=26,body_size=19)
    draw_box(d,1450,850,320,145,"Session + Hosted Service","Giỏ tạm thời\nnhắc hạn thuê nền",fill=WHITE,stroke=BLUE_D,title_size=24,body_size=19)
    return save(im,"02_components.png")

def diagram_usecase():
    im,d=canvas("Use Case theo vai trò","Hành động chính của Khách thuê, Nhân viên và Quản trị viên")
    d.rounded_rectangle((420,165,1840,1080),radius=28,fill=WHITE,outline="#B7C9D8",width=4)
    d.text((465,185),"PHẠM VI ỨNG DỤNG TECHRENTAL",font=font(23,True),fill=TEAL_D)
    # use cases in two columns
    cases=[(720,320,"Tìm thiết bị và\nkiểm tra lịch"),(1180,320,"Tạo đơn thuê,\nchọn cọc/coupon"),
           (720,520,"Thanh toán và\ntheo dõi đơn"),(1180,520,"Gửi yêu cầu\ngia hạn"),
           (720,720,"Bàn giao / nhận trả\nthiết bị"),(1180,720,"Đối soát và\nhoàn cọc"),
           (720,920,"Quản lý kho,\ndanh mục, bảo trì"),(1180,920,"Quản lý vai trò,\ncoupon, báo cáo")]
    # Actors as boxes for clarity.
    draw_box(d,65,330,260,150,"Khách thuê","Customer",fill=MINT,stroke=TEAL,title_size=28,body_size=21)
    draw_box(d,65,620,260,150,"Nhân viên","Staff",fill=BLUE,stroke=BLUE_D,title_size=28,body_size=21)
    draw_box(d,65,900,260,150,"Quản trị viên","Admin",fill=GOLD,stroke=GOLD_D,title_size=28,body_size=21)
    # actor associations behind shapes
    for pts in [[(325,400),(500,320)],[(325,405),(900,320)],[(325,410),(500,520)],[(325,415),(900,520)],
                [(325,690),(500,720)],[(325,690),(900,720)],[(325,700),(500,920)],[(325,700),(900,920)],
                [(325,960),(500,920)],[(325,960),(900,920)]]:
        arrow(d,pts,stroke="#B3C1CE",width=3)
    for cx,cy,txt in cases:
        draw_ellipse(d,cx,cy,190,76,txt,fill="#F8FCFE",stroke=TEAL,size=23)
    # compact external gateway labels
    draw_box(d,1480,275,280,110,"Cổng thanh toán","VNPay / MoMo",fill=GOLD,stroke=GOLD_D,title_size=24,body_size=18)
    arrow(d,[(1480,330),(1370,520)],"callback",(1400,395),stroke=GOLD_D,width=3,dash=True)
    return save(im,"03_usecases.png")

def diagram_erd():
    im,d=canvas("ERD - thực thể và quan hệ","Các bảng nghiệp vụ chính; AspNetUsers là Identity user mở rộng")
    # Entity cards in five columns.
    cards={
      "ApplicationUser":(55,210,310,190,["Id (PK)","Email, FullName", "Phone, CCCD"]),
      "Coupon":(55,790,310,190,["Id (PK)","Code (unique)","Discount, dates, active"]),
      "Category":(420,210,310,150,["Id (PK)","Name (unique)"]),
      "Product":(420,500,310,230,["Id (PK)","CategoryId (FK)","Name, Model", "Price/day, Deposit", "Total/Maintenance qty"]),
      "ProductAccessory":(420,850,310,170,["Id (PK)","ProductId (FK)","Name, Quantity"]),
      "RentalOrder":(795,210,330,260,["Id (PK), OrderCode", "UserId (FK)","CouponId (FK, nullable)","Dates, Status", "Totals, Deposit, Refund"]),
      "RentalOrderDetail":(795,565,330,220,["Id (PK)","RentalOrderId (FK)","ProductId (FK)","Quantity, price snapshot", "RentalDays, LineTotal"]),
      "OrderAccessoryChecklist":(795,880,330,170,["Id (PK)","RentalOrderDetailId (FK)","Expected / handed / returned", "DamageFee, note"]),
      "PaymentTransaction":(1200,210,320,230,["Id (PK)","RentalOrderId (FK)","Amount, Method, Type", "Status, references", "Created / completed"]),
      "RentalExtensionRequest":(1200,575,320,200,["Id (PK)","RentalOrderId (FK)","RequestedEndDate", "QuotedAmount, Status", "Requested / decided"]),
      "Review":(1580,210,290,195,["Id (PK)","ProductId (FK)","UserId (FK)","Rating, Comment", "Unique User + Product"]),
    }
    # Relationship lines first, endpoints point toward dependent entity.
    rels=[((365,305),(420,285),"1 : N"),((575,360),(575,500),"1 : N"),((575,730),(575,850),"1 : N"),
          ((365,305),(795,310),"1 : N"),((365,880),(795,385),"0..1 : N"),
          ((730,610),(795,665),"1 : N"),((960,470),(960,565),"1 : N"),((1125,320),(1200,320),"1 : N"),
          ((1125,385),(1200,660),"1 : N"),((730,570),(1580,300),"1 : N"),((365,300),(1580,340),"1 : N")]
    for a,b,lbl in rels:
        arrow(d,[a,b],stroke="#6E879D",width=3)
        mx=(a[0]+b[0])/2; my=(a[1]+b[1])/2
        d.rounded_rectangle((mx-5,my-5,mx+95,my+25),radius=5,fill=BG)
        d.text((mx,my),lbl,font=font(15,True),fill=MUTED)
    for name,(x,y,w,h,fields) in cards.items():
        d.rounded_rectangle((x,y,x+w,y+h),radius=14,fill=WHITE,outline=TEAL,width=3)
        d.rounded_rectangle((x,y,x+w,y+47),radius=12,fill=NAVY)
        d.rectangle((x,y+28,x+w,y+47),fill=NAVY)
        f=font(21,True); bb=d.textbbox((0,0),name,font=f)
        d.text((x+(w-(bb[2]-bb[0]))/2,y+8),name,font=f,fill=WHITE)
        yy=y+58
        for field in fields:
            d.text((x+15,yy),field,font=font(17),fill=INK); yy+=29
    d.rounded_rectangle((50,1080,1870,1140),radius=12,fill=BLUE)
    d.text((72,1096),"FK = khóa ngoại     •     1:N = một bản ghi bên trái liên kết nhiều bản ghi bên phải     •     Review không trỏ trực tiếp đến Order; ReviewService kiểm tra lịch sử thuê",font=font(18,True),fill=NAVY)
    return save(im,"04_erd.png")

def diagram_booking():
    im,d=canvas("Activity - đặt thuê và thanh toán","Kiểm tra ở giao diện giúp hướng dẫn; server vẫn kiểm tra lịch và điều kiện trước khi tạo đơn")
    # 3-column flow with decision/loop
    nodes={
      "a":(80,210,430,130,"1. Chọn thiết bị và\nkhoảng ngày",MINT,TEAL),
      "b":(745,210,430,130,"2. AvailabilityService\ntính số lượng còn",BLUE,BLUE_D),
      "c":(1410,210,430,130,"3. Còn đủ thiết bị?",GOLD,GOLD_D),
      "d":(1410,430,430,130,"Chọn ngày khác hoặc\ngiảm số lượng",RED,RED_D),
      "e":(745,430,430,130,"4. Thêm vào giỏ\nSession",MINT,TEAL),
      "f":(80,430,430,130,"5. Đăng nhập, hoàn tất\nđiện thoại và CCCD",BLUE,BLUE_D),
      "g":(80,650,430,130,"Hồ sơ KYC đủ?",GOLD,GOLD_D),
      "h":(80,875,430,130,"Cập nhật hồ sơ\nrồi kiểm tra lại",RED,RED_D),
      "i":(745,650,430,130,"6. Báo giá: giá thuê,\nđặt cọc, coupon",BLUE,BLUE_D),
      "j":(1410,650,430,130,"7. Server kiểm tra lịch;\ntạo Order + Payment Pending",MINT,TEAL),
      "k":(1410,875,430,130,"8. Chọn phương thức\nthanh toán",GOLD,GOLD_D),
      "l":(745,875,430,130,"9. Callback cổng hoặc\nnhân viên đối soát",BLUE,BLUE_D),
      "m":(80,1050,430,90,"10. Đơn Confirmed",GREEN,GREEN_D),
    }
    arrows=[([(510,275),(745,275)],"",None),([(1175,275),(1410,275)],"",None),
      ([(1625,340),(1625,430)],"Không",(1640,370)), ([(1410,495),(1190,495),(1190,340)],"chọn lại",(1220,455)),
      ([(1410,275),(1250,275),(1250,495),(1175,495)],"Có",(1260,300)),
      ([(745,495),(510,495)],"",None), ([(295,560),(295,650)],"",None),
      ([(295,780),(295,875)],"Không",(310,815)), ([(510,940),(630,940),(630,495),(745,495)],"Cập nhật",(545,900)),
      ([(510,715),(745,715)],"Có",(580,680)), ([(1175,715),(1410,715)],"",None),
      ([(1625,780),(1625,875)],"",None), ([(1410,940),(1175,940)],"",None),
      ([(745,940),(510,940)],"Đã trả/đã đối soát",(535,970)),
      ([(295,1005),(295,1050)],"",None)]
    for pts,label,pos in arrows: arrow(d,pts,label,pos,stroke=LINE,width=4)
    for _,(x,y,w,h,title,fill,stroke) in nodes.items(): draw_box(d,x,y,w,h,title,fill=fill,stroke=stroke,title_size=23,body_size=19)
    return save(im,"05_activity_booking.png")

def diagram_return():
    im,d=canvas("Activity - bàn giao, nhận trả và hoàn cọc","Trạng thái thiết bị đã trả tách biệt với trạng thái quyết toán tiền")
    nodes={
      "a":(75,210,420,130,"1. Đơn Confirmed;\nkiểm tra khoản phải thu",BLUE,BLUE_D),
      "b":(750,210,420,130,"2. Đã thu đủ trước\nbàn giao?",GOLD,GOLD_D),
      "c":(1430,210,420,130,"3. Staff kiểm tra\nchecklist bàn giao",MINT,TEAL),
      "d":(1430,440,420,130,"Hoàn tất checklist;\nđơn chuyển Renting",GREEN,GREEN_D),
      "e":(750,440,420,130,"Khách sử dụng thiết bị\nđến hạn trả",BLUE,BLUE_D),
      "f":(75,440,420,130,"Staff nhập số lượng trả,\ntình trạng, phí hỏng/mất",BLUE,BLUE_D),
      "g":(75,680,420,130,"Checklist hợp lệ?",GOLD,GOLD_D),
      "h":(750,680,420,130,"Tính phí trễ + hư hỏng;\ntính tiền hoàn và phí dư",MINT,TEAL),
      "i":(1430,680,420,130,"Đơn Returned; tạo\nRefund/Penalty Pending",GOLD,GOLD_D),
      "j":(1430,920,420,130,"Nhân viên thực hiện\nhoàn tiền/thu phí",BLUE,BLUE_D),
      "k":(750,920,420,130,"Ghi nhận giao dịch;\ncòn khoản Pending?",GOLD,GOLD_D),
      "l":(75,920,420,130,"Không còn khoản treo:\nđơn Completed; được review",GREEN,GREEN_D),
      "m":(750,1080,420,70,"Cập nhật checklist /\nhoàn tất khoản còn lại",RED,RED_D),
    }
    for pts,label,pos in [
      ([(495,275),(750,275)],"",None), ([(1170,275),(1430,275)],"Có",(1220,240)),
      ([(960,340),(960,440)],"Chưa: ghi nhận tiền",(975,375)), ([(1430,505),(1170,505)],"",None),
      ([(750,505),(495,505)],"",None), ([(285,570),(285,680)],"",None),
      ([(495,745),(750,745)],"Có",(570,710)), ([(285,810),(285,920)],"Không: sửa checklist",(300,850)),
      ([(1170,745),(1430,745)],"",None), ([(1640,810),(1640,920)],"",None),
      ([(1430,985),(1170,985)],"",None), ([(750,985),(495,985)],"Không",(560,950)),
      ([(960,1050),(960,1080)],"Còn pending",(975,1055)), ([(1170,1115),(1640,1115),(1640,1050)],"thực hiện rồi ghi nhận",(1310,1080))]:
        arrow(d,pts,label,pos,stroke=LINE,width=4)
    for _,(x,y,w,h,title,fill,stroke) in nodes.items(): draw_box(d,x,y,w,h,title,fill=fill,stroke=stroke,title_size=22,body_size=18)
    return save(im,"06_activity_return.png")

def diagram_extension():
    im,d=canvas("Activity - yêu cầu gia hạn","Hệ thống kiểm tra lịch hai lần: khi khách gửi và ngay trước khi Staff/Admin duyệt")
    nodes={
      "a":(70,230,400,140,"1. Khách chọn ngày trả mới\ntrên đơn đang Renting",MINT,TEAL),
      "b":(550,230,400,140,"2. Ngày mới sau hạn cũ,\ntối đa 30 ngày?",GOLD,GOLD_D),
      "c":(1030,230,400,140,"3. Đã có request\nPending khác?",GOLD,GOLD_D),
      "d":(1510,230,340,140,"4. Kiểm tra lịch\ntừng thiết bị",BLUE,BLUE_D),
      "e":(1510,500,340,140,"Lịch còn đủ?",GOLD,GOLD_D),
      "f":(1030,500,400,140,"5. Lưu request Pending\nvà giá gia hạn",MINT,TEAL),
      "g":(550,500,400,140,"6. Staff/Admin\nxem và quyết định",BLUE,BLUE_D),
      "h":(70,500,400,140,"Báo lỗi điều kiện\nhoặc lịch bận",RED,RED_D),
      "i":(550,790,400,140,"Từ chối: lưu note,\nrequest Rejected",RED,RED_D),
      "j":(1030,790,400,140,"Duyệt: Serializable,\nkiểm tra lịch lần nữa",BLUE,BLUE_D),
      "k":(1510,790,340,140,"Còn lịch trống?",GOLD,GOLD_D),
      "l":(1030,1030,400,110,"Cập nhật hạn trả / tổng tiền;\ntạo Payment Extension Pending",GREEN,GREEN_D),
      "m":(1510,1030,340,110,"Khách chọn phương thức;\ntrả tiền / đối soát",MINT,TEAL),
    }
    connections=[([(470,300),(550,300)],"",None), ([(950,300),(1030,300)],"Đúng",(970,265)),
      ([(1430,300),(1510,300)],"Không",(1440,265)), ([(750,370),(750,500)],"Sai",(770,420)),
      ([(1230,370),(1230,500)],"Không",(1250,420)), ([(1680,370),(1680,500)],"",None),
      ([(1510,570),(1430,570)],"Có",(1450,535)), ([(1510,570),(1475,570),(1475,450),(900,450),(900,370)],"Không",(1320,435)),
      ([(1030,570),(950,570)],"",None), ([(750,640),(750,790)],"Từ chối",(765,700)),
      ([(950,570),(1030,570),(1030,790)],"Duyệt",(975,670)),
      ([(1430,860),(1510,860)],"",None), ([(1680,930),(1680,1030)],"Có",(1700,970)),
      ([(1510,860),(1460,860),(1460,1085),(1430,1085)],"Không: báo lỗi",(1470,960)),
      ([(1030,860),(950,860),(950,1085),(1030,1085)],"Lịch đổi: báo lỗi",(760,1025)),
      ([(1430,1085),(1510,1085)],"",None)]
    for pts,label,pos in connections: arrow(d,pts,label,pos,stroke=LINE,width=4)
    for _,(x,y,w,h,title,fill,stroke) in nodes.items(): draw_box(d,x,y,w,h,title,fill=fill,stroke=stroke,title_size=21,body_size=18)
    return save(im,"07_activity_extension.png")

def sequence_base(title, subtitle, participants):
    im,d=canvas(title,subtitle)
    xs=[135,410,685,960,1235,1510,1785][:len(participants)]
    for x,name in zip(xs,participants):
        draw_box(d,x-115,165,230,95,name,fill=WHITE,stroke=TEAL,title_size=19,body_size=18)
        d.line((x,260,x,1080),fill="#B6C4D1",width=3)
        for yy in range(270,1080,25): d.ellipse((x-3,yy,x+3,yy+3),fill="#B6C4D1")
    return im,d,xs

def message(draw,xs,row,src,dst,label,kind="solid"):
    y=310+row*72
    x1,x2=xs[src],xs[dst]
    if src == dst:
        # Render a compact self-call loop and put its label in the open lane.
        loop_x = x1 + 42
        draw.line((x1,y,loop_x,y),fill=TEAL_D,width=4)
        draw.line((loop_x,y,loop_x,y+25),fill=TEAL_D,width=4)
        draw.line((loop_x,y+25,x1,y+25),fill=TEAL_D,width=4)
        draw.polygon([(x1,y+25),(x1+11,y+19),(x1+11,y+31)],fill=TEAL_D)
        f=font(16,True)
        draw.text((x1+54,y-20),label,font=f,fill=INK)
        return
    if kind=="return":
        arrow(draw,[(x1,y),(x2,y)],stroke=BLUE_D,width=3,dash=True)
    else:
        arrow(draw,[(x1,y),(x2,y)],stroke=TEAL_D,width=4)
    mid=(x1+x2)/2
    f=font(17,True); lines=text_lines(draw,label,abs(x2-x1)-25,f)
    for i,line in enumerate(lines):
        bb=draw.textbbox((0,0),line,font=f)
        draw.rounded_rectangle((mid-(bb[2]-bb[0])/2-4,y-30+i*22,mid+(bb[2]-bb[0])/2+4,y-10+i*22),radius=3,fill=BG)
        draw.text((mid-(bb[2]-bb[0])/2,y-29+i*22),line,font=f,fill=INK)

def diagram_sequence_payment():
    im,d,xs=sequence_base("Sequence - đặt đơn và thanh toán","Các lời gọi quan trọng từ form checkout đến callback; tiền QR/Cash được đối soát riêng",["Khách thuê","BookingController","OrderService","Availability / Pricing","SQL / DbContext","PaymentController","VNPay / MoMo"])
    rows=[(0,1,"POST checkout"),(1,2,"CreateAsync(user, model)"),(2,3,"CheckAsync + Calculate"),(3,4,"Đọc lịch, giá, coupon"),(2,4,"Lưu Order, Details, Checklist, Payments"),(0,5,"GET /thanh-toan/bat-dau"),(5,6,"Tạo URL thanh toán"),(6,0,"Chuyển sang cổng thanh toán"),(6,5,"Return / IPN callback"),(5,4,"Kiểm chữ ký, số tiền, reference; cập nhật Payment"),(5,0,"Kết quả / redirect")]
    for i,(a,b,txt) in enumerate(rows): message(d,xs,i,a,b,txt,"return" if i in (7,10) else "solid")
    return save(im,"08_sequence_payment.png")

def diagram_sequence_return():
    im,d,xs=sequence_base("Sequence - nhận trả và hoàn cọc","Admin/Staff ghi checklist rồi xác nhận giao dịch sau khi thực hiện hoàn/thu tiền",["Staff","Return.cshtml","OrderProcessController","RefundService","SQL / DbContext","Khách thuê"])
    rows=[(0,1,"Nhập số lượng, tình trạng, phí"),(1,2,"POST /{id}/nhan-tra"),(2,3,"RecordReturnAsync(order, staff, checklist)"),(3,4,"Đọc Order + Details + Checklist + Payments"),(3,3,"Tính phí trễ/hỏng; tính refund"),(3,4,"Lưu Returned + payment Pending"),(2,1,"Hiện kết quả và chuyển trang"),(0,2,"POST xác nhận đã hoàn cọc / quyết toán"),(2,3,"RecordDepositRefundAsync / SettleAsync"),(3,4,"Payment Succeeded; có thể Order Completed"),(2,0,"Thông báo kết quả")]
    for i,(a,b,txt) in enumerate(rows): message(d,xs,i,a,b,txt,"return" if i in (6,10) else "solid")
    return save(im,"09_sequence_return.png")

def diagram_states():
    im,d=canvas("State Machine - trạng thái nghiệp vụ","Trạng thái Order, Payment và ExtensionRequest độc lập nhau")
    panels=[(55,185,580,900,"ORDER STATUS"),(670,185,580,900,"PAYMENT STATUS"),(1285,185,580,900,"EXTENSION REQUEST")]
    for x,y,w,h,title in panels:
        d.rounded_rectangle((x,y,x+w,y+h),radius=24,fill=WHITE,outline="#C8D5E1",width=3)
        d.text((x+28,y+25),title,font=font(24,True),fill=TEAL_D)
    def state(x,y,label,fill=BLUE,stroke=BLUE_D,w=230): draw_box(d,x-w/2,y-43,w,86,label,fill=fill,stroke=stroke,title_size=22)
    # Order vertical flow
    state(345,315,"Pending",GOLD,GOLD_D); state(345,485,"Confirmed",BLUE,BLUE_D)
    state(345,655,"Renting",MINT,TEAL); state(345,825,"Returned",GOLD,GOLD_D); state(345,1010,"Completed",GREEN,GREEN_D)
    arrow(d,[(345,358),(345,442)],"payment success / staff confirms",(360,390),stroke=LINE,width=3)
    arrow(d,[(345,528),(345,612)],"handover checklist",(360,560),stroke=LINE,width=3)
    arrow(d,[(345,698),(345,782)],"staff receives return",(360,730),stroke=LINE,width=3)
    arrow(d,[(345,868),(345,967)],"all refund/penalty settled",(360,910),stroke=LINE,width=3)
    d.text((95,1080),"Returned = thiết bị đã về; Completed = quyết toán xong",font=font(16,True),fill=MUTED)
    # Payment vertical flow
    state(960,365,"Pending",GOLD,GOLD_D); state(825,625,"Succeeded",GREEN,GREEN_D); state(1095,625,"Failed",RED,RED_D)
    arrow(d,[(900,405),(850,575)],"callback / quầy",(850,480),stroke=GREEN_D,width=3)
    arrow(d,[(1020,405),(1070,575)],"gateway failure",(1010,480),stroke=RED_D,width=3)
    arrow(d,[(1095,670),(1095,835)],"retry resets to Pending",(1110,740),stroke=BLUE_D,width=3)
    state(960,930,"PaymentType",MINT,TEAL,w=270)
    d.text((725,1000),"RentalAndDeposit • RemainingBalance • Extension",font=font(16,True),fill=MUTED)
    d.text((760,1030),"Refund • Penalty     |     Method: VNPay, Visa, MoMo, VietQR, Cash",font=font(15),fill=MUTED)
    # Extension states
    state(1575,420,"Pending",GOLD,GOLD_D); state(1450,700,"Approved",GREEN,GREEN_D); state(1700,700,"Rejected",RED,RED_D)
    arrow(d,[(1535,460),(1475,655)],"staff approves",(1460,535),stroke=GREEN_D,width=3)
    arrow(d,[(1615,460),(1675,655)],"staff rejects",(1615,535),stroke=RED_D,width=3)
    state(1575,940,"Extension Payment",BLUE,BLUE_D,w=300)
    arrow(d,[(1450,743),(1450,880),(1575,880),(1575,895)],"creates Pending payment",(1455,835),stroke=BLUE_D,width=3)
    d.text((1320,1040),"Request Approved không đồng nghĩa khoản tiền đã trả",font=font(16,True),fill=MUTED)
    return save(im,"10_state_machines.png")

def diagram_code_map():
    im,d=canvas("Bản đồ code - lần từ màn hình đến database","Ví dụ: thao tác nhận trả thiết bị, một luồng đi qua các file nào")
    nodes=[
      (70,240,300,170,"1. Razor View","Views/OrderProcess/\nReturn.cshtml",MINT,TEAL),
      (430,240,330,170,"2. Controller","Modules/Operations/\nOrderProcessController.cs",BLUE,BLUE_D),
      (820,240,330,170,"3. Service nghiệp vụ","Modules/Operations/\nRefundService.cs",MINT,TEAL),
      (1210,240,300,170,"4. Entity model","RentalOrder • Checklist\nPaymentTransaction",GOLD,GOLD_D),
      (1570,240,280,170,"5. Data access","Data/\nApplicationDbContext.cs",BLUE,BLUE_D),
    ]
    for i in range(len(nodes)-1): arrow(d,[(nodes[i][0]+nodes[i][2],325),(nodes[i+1][0],325)],"gọi / cập nhật",(nodes[i][0]+nodes[i][2]+12,285),stroke=TEAL_D,width=4)
    for x,y,w,h,t,b,fill,stroke in nodes: draw_box(d,x,y,w,h,t,b,fill=fill,stroke=stroke,title_size=21,body_size=17)
    arrow(d,[(1710,410),(1710,620)],"SaveChangesAsync",(1725,500),stroke=BLUE_D,width=4)
    draw_box(d,1450,620,400,170,"6. SQL Server","RentalOrders\nRentalOrderDetails\nOrderAccessoryChecklists\nPaymentTransactions",fill=WHITE,stroke=BLUE_D,title_size=27,body_size=19)
    arrow(d,[(1450,705),(1160,705),(1160,535),(590,535),(590,410)],"đọc lại dữ liệu cho Details.cshtml",(850,510),stroke=GREEN_D,width=4)
    draw_box(d,70,620,390,170,"Quy tắc trong Service","Đơn phải Renting\nChecklist đủ và hợp lệ\nTính phí trễ, hỏng/mất\nTạo refund/penalty pending",fill=GOLD,stroke=GOLD_D,title_size=25,body_size=18)
    arrow(d,[(400,410),(320,620)],"input đã kiểm tra",(330,505),stroke=GOLD_D,width=4)
    draw_box(d,520,820,900,180,"Cách tự lần một chức năng khác","Tìm asp-action trong .cshtml → tìm action trong Controller → xem Service được inject/gọi → xem Entity/DbSet trong ApplicationDbContext → xem View nào nhận kết quả.",fill=WHITE,stroke=TEAL,title_size=28,body_size=22)
    return save(im,"11_code_map.png")

DIAGRAMS=[
    ("01_context.png","Bối cảnh hệ thống","Khách, nhân viên và Admin dùng cùng ứng dụng MVC. SQL Server lưu trạng thái; cổng VNPay/MoMo trả callback; VietQR cần nhân viên đối soát."),
    ("02_components.png","Các lớp trong ứng dụng","Modules là thư mục logic trong một project. Controller điều phối, Service giữ quy tắc nghiệp vụ, DbContext lưu entity."),
    ("03_usecases.png","Use Case và quyền","Customer xử lý hành trình thuê; Staff xử lý tại quầy và giao nhận; Admin có thêm quyền cấu hình kho và tài khoản."),
    ("04_erd.png","ERD dữ liệu","Order giữ dòng thiết bị, checklist, giao dịch và gia hạn. Review liên kết User/Product; dịch vụ kiểm tra lịch sử thuê trước khi cho đánh giá."),
    ("05_activity_booking.png","Activity đặt thuê","Server xác minh hồ sơ, lịch, giá và coupon trước khi lưu đơn; thanh toán cổng và đối soát thủ công có nhánh riêng."),
    ("06_activity_return.png","Activity nhận trả và hoàn cọc","Đã trả thiết bị và đã quyết toán là hai mốc khác nhau; Order chỉ Completed sau khi hết Refund/Penalty pending."),
    ("07_activity_extension.png","Activity gia hạn","Khoảng gia hạn được kiểm tra khi gửi và kiểm tra lại ngay trước khi duyệt để tránh trùng lịch."),
    ("08_sequence_payment.png","Sequence đặt đơn và thanh toán","BookingController gọi OrderService, Availability/Pricing, lưu SQL; PaymentController xử lý kết nối và callback gateway."),
    ("09_sequence_return.png","Sequence nhận trả","OrderProcessController gọi RefundService, lưu checklist và giao dịch; nhân viên xác nhận sau khi hoàn/thu tiền ngoài hệ thống."),
    ("10_state_machines.png","State Machine","Order, Payment và ExtensionRequest có trạng thái độc lập; request duyệt không làm payment tự thành công."),
    ("11_code_map.png","Bản đồ code","Ví dụ lần từ form nhận trả xuống Service và SQL; phần này dùng được để tự truy vết các chức năng khác."),
]

def make_doc():
    doc=Document()
    sec=doc.sections[0]
    sec.orientation=WD_ORIENT.LANDSCAPE
    sec.page_width=Inches(11.69); sec.page_height=Inches(8.27)
    sec.top_margin=Inches(.52); sec.bottom_margin=Inches(.48)
    sec.left_margin=Inches(.50); sec.right_margin=Inches(.50)
    # Fonts and headings.
    normal=doc.styles["Normal"]; normal.font.name="Arial"; normal.font.size=Pt(10); normal.font.color.rgb=RGBColor(32,48,71)
    normal._element.rPr.rFonts.set(qn("w:eastAsia"),"Arial")
    normal.paragraph_format.space_after=Pt(5)
    for stylename,size,col in [("Title",30,NAVY),("Heading 1",20,NAVY),("Heading 2",15,TEAL_D)]:
        st=doc.styles[stylename]; st.font.name="Arial"; st.font.size=Pt(size); st.font.bold=True
        st.font.color.rgb=RGBColor.from_string(col.replace("#","")); st._element.rPr.rFonts.set(qn("w:eastAsia"),"Arial")
    header=sec.header.paragraphs[0]; header.text="TECHRENTAL  |  SƠ ĐỒ KỸ THUẬT VÀ HƯỚNG DẪN HOẠT ĐỘNG"
    header.alignment=WD_ALIGN_PARAGRAPH.RIGHT
    for r in header.runs: r.font.name="Arial"; r.font.size=Pt(8); r.font.color.rgb=RGBColor(92,112,135)
    footer=sec.footer.paragraphs[0]; footer.alignment=WD_ALIGN_PARAGRAPH.CENTER
    r=footer.add_run("Tài liệu theo mã nguồn TechRental.Web  •  01/12/2026  •  Trang ")
    r.font.name="Arial"; r.font.size=Pt(8); r.font.color.rgb=RGBColor(92,112,135)
    fld=OxmlElement("w:fldSimple"); fld.set(qn("w:instr"),"PAGE"); footer._p.append(fld)
    # Cover.
    p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER; p.paragraph_format.space_before=Pt(95)
    rr=p.add_run("TECHRENTAL"); rr.bold=True; rr.font.name="Arial"; rr.font.size=Pt(18); rr.font.color.rgb=RGBColor(8,175,192)
    p=doc.add_paragraph(style="Title"); p.alignment=WD_ALIGN_PARAGRAPH.CENTER
    p.add_run("Sơ đồ hệ thống và\nhướng dẫn hoạt động")
    p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER
    rr=p.add_run("Tài liệu kỹ thuật cho Customer, Staff, Admin và người phát triển"); rr.font.size=Pt(16); rr.font.color.rgb=RGBColor(96,112,135)
    p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER; p.paragraph_format.space_before=Pt(24)
    rr=p.add_run("ASP.NET Core MVC  •  .NET 8  •  EF Core  •  SQL Server"); rr.font.size=Pt(12); rr.bold=True
    p=doc.add_paragraph(); p.alignment=WD_ALIGN_PARAGRAPH.CENTER; p.paragraph_format.space_before=Pt(125)
    rr=p.add_run("Phiên bản theo mã nguồn hiện tại, ngày 01/12/2026"); rr.font.size=Pt(10); rr.font.color.rgb=RGBColor(96,112,135)
    doc.add_page_break()
    # How to use.
    doc.add_heading("Cách đọc tài liệu",level=1)
    doc.add_paragraph("Mỗi trang tiếp theo có một sơ đồ lớn kèm giải thích ngắn và các file nguồn liên quan. Đọc theo thứ tự từ kiến trúc → dữ liệu → quy trình → code để hiểu hệ thống từ ngoài vào trong.")
    for title,body in [("Kiến trúc", "Ứng dụng là một project MVC. Các thư mục Modules phân chia chức năng về mặt logic; chúng không chạy như các dịch vụ độc lập."),
                       ("Dữ liệu", "Entity và quan hệ được ánh xạ bởi ApplicationDbContext. Quy tắc trạng thái và kiểm tra lịch phần lớn nằm trong các Service."),
                       ("Thanh toán", "Callback cổng thanh toán cần hợp lệ mới cập nhật giao dịch. Cash/VietQR và hoàn cọc cần nhân viên đối soát hoặc ghi nhận."),
                       ("Trạng thái", "Returned nghĩa là thiết bị đã được nhận lại. Completed nghĩa là quy trình quyết toán Refund/Penalty đã xong."),
                       ("Cách xem hình", "Trong Word dùng chế độ Print Layout hoặc phóng to trang. PDF phù hợp xem/in ngang; hình được nhúng độ phân giải cao.")]:
        p=doc.add_paragraph(); p.paragraph_format.left_indent=Inches(.15)
        rr=p.add_run(title+": "); rr.bold=True; rr.font.color.rgb=RGBColor(8,126,139)
        p.add_run(body)
    doc.add_heading("Danh sách sơ đồ",level=2)
    for i,(fname,title,desc) in enumerate(DIAGRAMS,1):
        p=doc.add_paragraph(style="List Number"); p.add_run(title)
    doc.add_page_break()
    source_map={
      "01_context.png":"Nguồn: Program.cs, DbInitializer.cs, PaymentController.cs, ReturnReminderBackgroundService.cs.",
      "02_components.png":"Nguồn: Program.cs, Modules/*, Domain/Entities/*, Data/ApplicationDbContext.cs.",
      "03_usecases.png":"Nguồn: Authorize attributes trong AuthController, BookingController, OrderProcessController và các Admin controller.",
      "04_erd.png":"Nguồn: Domain/Entities/* và cấu hình quan hệ trong Data/ApplicationDbContext.cs.",
      "05_activity_booking.png":"Nguồn: BookingController, OrderService, AvailabilityService, PricingService, PaymentController.",
      "06_activity_return.png":"Nguồn: OrderProcessController, RefundService, OrderProcessService, MyOrders.cshtml.",
      "07_activity_extension.png":"Nguồn: BookingController.RequestExtension, ExtendRentalService, OrderProcessController.DecideExtension.",
      "08_sequence_payment.png":"Nguồn: BookingController, OrderService, PaymentController, VnPayService, MomoService, CashPaymentService.",
      "09_sequence_return.png":"Nguồn: OrderProcessController, RefundService, PaymentTransaction, RentalOrder.",
      "10_state_machines.png":"Nguồn: Domain/Enums/OrderStatus.cs, PaymentStatus.cs, PaymentType.cs, ExtensionRequestStatus.cs.",
      "11_code_map.png":"Ví dụ nhận trả: Views/OrderProcess/Return.cshtml → OrderProcessController → RefundService → ApplicationDbContext.",
    }
    for idx,(fname,title,desc) in enumerate(DIAGRAMS,1):
        p=doc.add_paragraph(style="Heading 1"); p.paragraph_format.keep_with_next=True
        p.add_run(f"{idx}. {title}")
        p=doc.add_paragraph(desc); p.paragraph_format.keep_with_next=True
        p.paragraph_format.space_after=Pt(5)
        image_p=doc.add_paragraph(); image_p.alignment=WD_ALIGN_PARAGRAPH.CENTER; image_p.paragraph_format.space_after=Pt(3)
        image_p.add_run().add_picture(str(OUT/fname),width=Inches(10.55))
        cap=doc.add_paragraph(); cap.alignment=WD_ALIGN_PARAGRAPH.CENTER; cap.paragraph_format.space_before=Pt(1); cap.paragraph_format.space_after=Pt(0)
        rr=cap.add_run(source_map[fname]); rr.italic=True; rr.font.size=Pt(8); rr.font.color.rgb=RGBColor(96,112,135)
        if idx<len(DIAGRAMS): doc.add_page_break()
    # Additional practical trace guide.
    doc.add_page_break()
    doc.add_heading("Tự lần một chức năng trong source code",level=1)
    steps=[
      ("1. Tìm nút/form", "Trong Views, tìm asp-action, asp-controller hoặc form method. Đây là nơi người dùng bắt đầu request."),
      ("2. Tìm route/action", "Mở Controller được gọi; xem Route, HttpGet/HttpPost, Authorize và ValidateAntiForgeryToken."),
      ("3. Tìm quy tắc nghiệp vụ", "Theo lời gọi Service từ action. Quy tắc giá, lịch, trạng thái, tiền và quyền sở hữu thường ở đây."),
      ("4. Tìm entity và quan hệ", "Xem Domain/Entities và Domain/Enums; sau đó xem DbSet/FK/index trong ApplicationDbContext."),
      ("5. Tìm nơi lưu dữ liệu", "SaveChangesAsync ghi thay đổi. Migration mô tả schema SQL; DbInitializer áp migrations lúc app khởi động."),
      ("6. Tìm màn hình sau khi lưu", "Theo RedirectToAction hoặc View(...) để biết dữ liệu được tải lại và render ở đâu."),
    ]
    for title,body in steps:
        p=doc.add_paragraph(style="List Number"); r=p.add_run(title+" "); r.bold=True; p.add_run(body)
    doc.add_heading("Đọc quan hệ SQL",level=2)
    doc.add_paragraph("TechRentalDb chứa bảng nghiệp vụ như Products, Categories, RentalOrders, RentalOrderDetails, PaymentTransactions, RentalExtensionRequests, OrderAccessoryChecklists và Reviews; Identity dùng thêm AspNetUsers, AspNetRoles, AspNetUserRoles.")
    doc.add_paragraph("Trong SSMS, chọn TechRentalDb → New Query. JOIN RentalOrders với RentalOrderDetails rồi Products để xem thiết bị theo đơn; JOIN RentalOrders với PaymentTransactions để xem loại, phương thức, số tiền và trạng thái giao dịch. Hãy sửa dữ liệu qua ứng dụng/Identity Manager; không ghi password trực tiếp vào AspNetUsers vì đó là password hash.")
    doc.add_heading("Ghi chú thiết kế",level=2)
    doc.add_paragraph("Các sơ đồ phản ánh source hiện tại, không thay thế migration hay quy tắc validation. Một vài trạng thái enum như Cancelled/Refunded có định nghĩa nhưng chưa có action nghiệp vụ chủ động chuyển trạng thái trong luồng thường dùng. Hoàn tiền trong hệ thống là thao tác ghi nhận sau khi nhân viên đã thực hiện hoàn tiền thật.")
    doc.save(DOCX_PATH)

def main():
    diagram_context(); diagram_components(); diagram_usecase(); diagram_erd()
    diagram_booking(); diagram_return(); diagram_extension()
    diagram_sequence_payment(); diagram_sequence_return(); diagram_states(); diagram_code_map()
    make_doc()
    print(DOCX_PATH)

if __name__=="__main__": main()

