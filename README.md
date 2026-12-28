# Attendance Hub — MVP Phase 1

Ứng dụng quản lý thiết bị và dữ liệu chấm công: ASP.NET Core (.NET 10) + PostgreSQL 16 + React/TypeScript.
Đặc tả: [docs/Attendance-MVP-Implementation-Plan.md](docs/Attendance-MVP-Implementation-Plan.md). Prototype giao diện: [docs/Attendance-MVP.html](docs/Attendance-MVP.html).

> **Phần giả lập.** "Đồng bộ thủ công" đọc log thật với loại máy **ZKTeco** (xem [Kết nối máy ZKTeco](#kết-nối-máy-zkteco)). Các loại máy khác vẫn sinh 4 bản ghi mẫu trong backend và không mở kết nối mạng.
> Lịch chạy chỉ được lưu lại, không có scheduler hay background worker. Chưa có đăng nhập, mọi thao tác ghi nhận dưới tên `admin@example.test`.
> Chỉ chạy local với dữ liệu giả, không đưa ra Internet.

## Yêu cầu

.NET SDK 10, Node.js 22.12 trở lên, Docker Desktop.

## Cài đặt lần đầu

Các lệnh viết cho PowerShell, chạy từ thư mục gốc.

**1. PostgreSQL** (chỉ mở ở `127.0.0.1:5433`)

```powershell
Copy-Item .env.example .env     # sau đó đổi POSTGRES_PASSWORD trong .env
docker compose up -d
```

Mật khẩu chỉ có hiệu lực khi volume được tạo lần đầu. Đổi `.env` về sau không đổi mật khẩu của database đã có.

**2. Backend**

```powershell
cd backend
dotnet tool restore
dotnet user-secrets --project Attendance.API set "ConnectionStrings:DefaultConnection" "Host=127.0.0.1;Port=5433;Database=attendance_db;Username=attendance_user;Password=MAT_KHAU_TRONG_ENV"
dotnet ef database update --project Attendance.API
dotnet run --project Attendance.API -- --seed-demo
```

Dùng `127.0.0.1` thay vì `localhost`: trên Windows, `localhost` thử IPv6 trước và làm mỗi kết nối mới chậm khoảng 2 giây.

**3. Frontend**

```powershell
cd frontend
npm ci
```

API mặc định là `http://localhost:5000/api`. Muốn đổi thì copy `.env.example` thành `.env.local` rồi sửa `VITE_API_BASE_URL`.

## Chạy hằng ngày

```powershell
docker compose up -d
dotnet run --project backend/Attendance.API     # terminal 1
npm --prefix frontend run dev                    # terminal 2
```

| Dịch vụ | Địa chỉ |
|---|---|
| Giao diện | http://localhost:5173 |
| API | http://localhost:5000/api |
| Swagger UI | http://localhost:5000/swagger |
| Health | http://localhost:5000/health |

## Dữ liệu mẫu

`--seed-demo` chỉ chạy ở môi trường Development. Lệnh tạo 27 thiết bị, 21 lịch sử và 68 bản ghi chấm công.
Chạy lại không nhân đôi và không ghi đè: khi đã có thiết bị hoặc lịch sử, lệnh chỉ bổ sung danh mục còn thiếu.

CSV để thử import nằm ở [docs/samples](docs/samples): `attendance-valid.csv`, `attendance-mixed.csv` (đủ dòng đúng, trùng, lỗi), `attendance-missing-column.csv`.

**Xóa sạch và tạo lại dữ liệu dev** (mất toàn bộ dữ liệu trong `attendance_db`, không hoàn tác được):

```powershell
cd backend
dotnet ef database drop --project Attendance.API     # có hỏi xác nhận
dotnet ef database update --project Attendance.API
dotnet run --project Attendance.API -- --seed-demo
```

`docker compose down` giữ nguyên dữ liệu; `docker compose down -v` xóa cả database.

## Kết nối máy ZKTeco

Backend kết nối TCP tới IP và cổng (mặc định 4370) của thiết bị đã khai báo, tải **toàn bộ** log. Chọn ngày hoặc nhập mã chấm công nếu chỉ muốn lấy một phần. Mỗi lần chấm là một bản ghi; đồng bộ lại chỉ thêm bản ghi chưa có. Chỉ đọc: không xóa log, không đổi cài đặt, không khóa máy.

- **Mật khẩu** là comm key dạng số của máy, để trống nếu máy không đặt. Chỉ dùng cho lần kết nối đó, không lưu và không ghi log.
- **Giờ trên máy** được coi là giờ Việt Nam.
- Giao thức không lọc được theo ngày, nên lần nào cũng tải hết log rồi mới lọc. Giới hạn 45 giây. Bảng xem trước chỉ hiện 1.000 bản ghi mới nhất.
- Bản ghi có ngày không tồn tại hoặc thiếu mã người dùng bị bỏ qua và ghi cảnh báo vào log của API.
- Firmware cũ dùng bản ghi 8 byte chưa được hỗ trợ và báo `DEVICE_PROTOCOL_ERROR`.
- Adapter đã thử với simulator, **chưa thử với máy thật**.

Thử không cần phần cứng: chạy [zkteco-simulator-app](https://github.com/samananias/zkteco-simulator-app) với `ZK_TIME_ZONE=Asia/Ho_Chi_Minh`, rồi tạo thiết bị loại ZKTeco, IP `127.0.0.1`, cổng `4370`.
Simulator (bản `7d561ff`) có ba giới hạn: để `ZK_COMM_KEY=0`, giữ `ZK_READ_MODE=direct`, và không quá 1.638 log. Ba phần này được kiểm bằng máy giả trong `Attendance.Tests/FakeZkDevice.cs`.

## Kiểm thử

Dừng API đang chạy trước khi build hoặc test, vì Windows khóa file DLL đang dùng.

```powershell
dotnet test backend                       # tích hợp, chạy trên PostgreSQL thật
npm --prefix frontend run lint
npm --prefix frontend test                # unit
npm --prefix frontend run build
npm --prefix frontend run e2e             # Playwright, dùng Microsoft Edge có sẵn
```

- Test backend tạo database `attendance_test_<guid>` cho từng lớp test rồi tự xóa. Đổi server bằng biến `TEST_CONNECTION_STRING`.
- E2E xóa và tạo lại database riêng `attendance_e2e`, chạy ở cổng 5001 và 5174. Dùng Chrome: đặt `E2E_BROWSER=chrome`.
- Cả hai không đụng tới `attendance_db`.

## Migration

```powershell
cd backend
dotnet ef migrations add TenMigration --project Attendance.API --output-dir Migrations
dotnet ef database update --project Attendance.API
```

Unique index `(ip_address, port)` được khai báo tay trong `InitialCreate`, vì EF Core không cho đặt unique index trên kiểu `inet`. Đừng xóa khi sửa migration.

## Các quyết định khi triển khai

- **Endpoint thống kê bổ sung:** `GET /api/devices/stats`, `/api/sync-configurations/stats`, `/api/attendance-records/stats` phục vụ các ô số liệu có trong prototype.
- **Bỏ nút "Khôi phục dữ liệu demo"** của prototype: đặc tả không có API này, và nút đó sẽ xóa dữ liệu thật trong database.
- **Lịch sử theo thiết bị:** thêm bộ lọc máy chấm công, dùng tham số `deviceId` có sẵn trong hợp đồng API.
- **Lần chạy dự kiến** luôn trống vì chưa có scheduler.
- **Bật tất cả** bỏ qua máy ngừng áp dụng và máy chưa có lịch, rồi báo số lượng bỏ qua.
- **Xem trước** (đồng bộ thủ công, import) giữ trong bộ nhớ backend 15 phút. Khởi động lại API thì phải xem trước lại.
- **Ngày hợp lệ** khi import và lọc: từ năm 1970.

## Hạn chế đã biết

- Khóa chống trùng là (thiết bị, mã chấm công, thời điểm, lần thứ mấy trong cùng giây). Các lượt chấm trùng giây trên máy đều được lưu; import CSV vẫn coi dòng trùng là một.
- Cặp IP/cổng là duy nhất toàn hệ thống, chưa hỗ trợ nhiều mạng LAN trùng dải IP.
- Bộ nhớ xem trước chỉ đúng khi chạy một instance API.
