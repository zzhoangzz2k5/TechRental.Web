# TechRental.Web

**Sơ đồ kỹ thuật và hướng dẫn lần theo code:** [Bộ tài liệu kiến trúc TechRental](../docs/architecture/README.md) — gồm kiến trúc, Use Case, ERD, Activity, Sequence, State Machine, sơ đồ lớp và cách xem dữ liệu trong SQL Server.

ASP.NET Core MVC / .NET 8 application for renting cameras, lenses, drones, laptops, gimbals, and projectors. Open `TechRental.sln` in Visual Studio 2022 and set `TechRental.Web` as the startup project.

## First local run

1. Install the .NET 8 SDK and SQL Server LocalDB (Visual Studio Installer → Data storage and processing → SQL Server Express LocalDB).
2. The app uses `(localdb)\\MSSQLLocalDB` by default and applies checked-in EF migrations on startup. For another SQL Server, set `ConnectionStrings:DefaultConnection` with User Secrets.
3. Before the first run, open a terminal in the `TechRental.Web` folder and configure a local Admin login:

   ```powershell
   dotnet user-secrets set "AdminBootstrap:Email" "admin@localhost"
   dotnet user-secrets set "AdminBootstrap:Password" "ChangeThis-LocalOnly-2026"
   ```

   Replace the sample password with a strong local password. The app creates the Admin account only when both values exist. Empty values create the three roles but no Admin login.
4. Press F5. Visit `/quan-tri` to open the Admin/Staff dashboard. At `/quan-tri/nhan-vien`, an Admin can create Staff accounts and assign Admin/Staff/Customer roles to existing accounts. Public signup creates Customer accounts. After changing an account role, ask that user to sign out and back in so the new role claims take effect.

## Integrations

Keep integration credentials in User Secrets or environment variables, never in source control. Run these commands from the `TechRental.Web` folder:

```powershell
dotnet user-secrets set "VnPay:TmnCode" "YOUR_SANDBOX_TMN_CODE"
dotnet user-secrets set "VnPay:HashSecret" "YOUR_SANDBOX_HASH_SECRET"
dotnet user-secrets set "Momo:PartnerCode" "YOUR_MOMO_TEST_PARTNER_CODE"
dotnet user-secrets set "Momo:AccessKey" "YOUR_MOMO_TEST_ACCESS_KEY"
dotnet user-secrets set "Momo:SecretKey" "YOUR_MOMO_TEST_SECRET_KEY"
# Optional when testing through a secure tunnel (use its public HTTPS origin)
dotnet user-secrets set "Momo:PublicBaseUrl" "https://your-public-tunnel.example"
dotnet user-secrets set "VnPay:PublicBaseUrl" "https://your-public-tunnel.example"
dotnet user-secrets set "VietQr:BankBin" "YOUR_BANK_BIN"
dotnet user-secrets set "VietQr:AccountNumber" "YOUR_ACCOUNT_NUMBER"
dotnet user-secrets set "Smtp:Host" "smtp.example.test"
dotnet user-secrets set "Smtp:UserName" "YOUR_SMTP_USER"
dotnet user-secrets set "Smtp:Password" "YOUR_SMTP_PASSWORD"
dotnet user-secrets set "Smtp:FromEmail" "noreply@example.test"
```

VietQR is generated locally; staff reconcile incoming transfers from the Admin order page. Refund and penalty entries are recorded by staff when the external transfer/payment is completed. VNPay and MoMo use Sandbox credentials; callbacks need publicly reachable HTTPS addresses for end-to-end testing. For local development, expose the app with a secure tunnel and set both `PublicBaseUrl` values to its public HTTPS origin. The Visa option routes through VNPay using its international-card method (`INTCARD`); activation depends on the merchant account/provider setup. Never collect or store card numbers in this application.

## Implemented areas

- Identity roles (Admin, Staff, Customer), KYC profile and required phone/CCCD checks before checkout.
- Product catalog, search, availability lookup, accessory details, and reviews after completed rentals.
- Session cart, date-based availability, tier pricing, coupons, two deposit options, order history, and extension requests.
- VNPay and MoMo callback signature/amount checks, VietQR generation, counter payment reconciliation, refunds and penalties. Extension payments offer VNPay, bank QR, MoMo Sandbox and international card through VNPay.
- Admin/Staff dashboard, overdue list, order handling, remaining balance collection, accessory/equipment handover and return checklist, damage/late fee settlement, A4 printable agreement, and return email reminders.
- Admin product/category, maintenance quantity, Staff account, and coupon management.

## Configuration note

`appsettings.json` contains local defaults and empty integration credential fields. Do not commit real credentials. If you use non-LocalDB SQL Server, configure a development database connection before launch.
