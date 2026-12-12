
# PARCEL TRACKING SYSTEM

## 1. Giới thiệu

Hệ thống theo dõi bưu gửi là ứng dụng quản lý và theo dõi hành trình bưu gửi qua nhiều điểm xử lý.

## 2. Công nghệ sử dụng

- C#
- .NET 10
- ASP.NET Core Minimal API
- RabbitMQ (dự kiến tích hợp)
- SQL Server (dự kiến tích hợp)
- Docker (dự kiến triển khai)
- Entity Framework Core 10
- Microsoft.EntityFrameworkCore.SqlServer

## 3. Chức năng

- Tạo bưu gửi và sinh mã theo dõi.
- Tra cứu thông tin bưu gửi.
- Cập nhật trạng thái và vị trí.
- Lưu lịch sử hành trình.
- Tra cứu toàn bộ lịch sử vận chuyển.

## 4. Các trạng thái

- Created
- InTransit
- AtHub
- Delivered
- Failed

## 5. API

| Method | Endpoint | Chức năng |
|---|---|---|
| POST | /shipments | Tạo bưu gửi |
| GET | /shipments/{trackingCode} | Tra cứu |
| POST | /shipments/{trackingCode}/events | Cập nhật trạng thái |
| GET | /shipments/{trackingCode}/history | Xem lịch sử |

## 6. Chạy ứng dụng

```powershell
dotnet run --project .\src\Tracking.Api\Tracking.Api.csproj
```

## 7. Tiến độ

- [x] Khởi tạo Tracking API
- [x] Tạo API bưu gửi
- [x] Tra cứu bưu gửi
- [x] Cập nhật trạng thái
- [x] Xem lịch sử
- [ ] Tích hợp SQL Server
- [ ] Tích hợp RabbitMQ
- [ ] Xây dựng Notification Service
- [ ] Docker Compose
