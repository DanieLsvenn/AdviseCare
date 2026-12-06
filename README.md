# AdviseCare
An app for a better advisor

## Cấu hình khi deploy (biến môi trường)

Không có secret nào nằm trong git. Mỗi phần có một file mẫu:

| Phần | File mẫu | File thật (đã gitignore) |
|---|---|---|
| API (.NET 8) | `AdviseCare_API/AdviseCare.API/.env.example` | `.env` cùng thư mục, hoặc biến môi trường của server |
| Web app (Next.js) | `AdviseCare_Webapp/advise-care/.env.example` | `.env.local` / `.env.production`, hoặc biến môi trường của nền tảng |

- API: biến môi trường ghi đè `appsettings.json`; `__` thay cho `:` (ví dụ `Jwt__Key`, `ConnectionStrings__DBDefault`). Khi deploy không cần `appsettings.json`. Nếu có file `.env` cạnh project/app đã publish, API tự nạp nó lúc khởi động (biến đã đặt sẵn trên server luôn được ưu tiên).
- `Encryption__MasterKeys__1` phải đúng khoá đã mã hoá dữ liệu sinh viên trong DB.
- `Cors__AllowedOrigins` và `Gmail__FrontendBaseUrl` phải là domain thật của web app.
- Đặt `ReverseProxy__Enabled=true` khi API chạy sau Nginx/IIS/load balancer lo HTTPS.
- Web app: `ADVISECARE_API_BASE_URL` chỉ đọc phía server (không có `NEXT_PUBLIC_`); `NEXT_PUBLIC_GOOGLE_CLIENT_ID` được nhúng lúc `pnpm build`, đổi thì phải build lại.
