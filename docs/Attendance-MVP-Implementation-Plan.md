# ATTENDANCE HUB — MVP IMPLEMENTATION PLAN

**Phiên bản:** 1.0  
**Phạm vi:** Phase 1 — Quản lý thiết bị và dữ liệu chấm công  
**Tài liệu tham chiếu:** `Attendance-MVP.html` (prototype được cung cấp cùng tài liệu này).

> Tài liệu dành cho developer/AI coding agent triển khai một ứng dụng hoàn chỉnh có Backend, Frontend và PostgreSQL thật. Prototype là nguồn tham chiếu cho các màn hình, trường hiển thị và thao tác. Không cần thiết kế lại giao diện. Những quy tắc nghiệp vụ và kỹ thuật dưới đây được ưu tiên khi chuyển prototype thành ứng dụng chạy thật.

---

## 1. Mục tiêu và giới hạn

### 1.1. Mục tiêu

Xây dựng một MVP quản lý chấm công độc lập với 5 module:

1. Quản lý thiết bị chấm công.
2. Quản lý đồng bộ.
3. Đồng bộ thủ công.
4. Lịch sử đồng bộ.
5. Quản lý dữ liệu chấm vân tay (lịch sử sự kiện chấm công).

Hệ thống phải có API thật, database thật; thao tác CRUD, truy vấn, cấu hình và import dữ liệu lưu được vào PostgreSQL. Riêng giao tiếp với máy chấm công chỉ được mô phỏng. Không dùng LocalStorage làm nguồn nghiệp vụ chính như prototype.

### 1.2. Ngoài phạm vi Phase 1

- Không kết nối máy Ronald Jack hoặc thiết bị vật lý khác; không tích hợp SDK, TCP/IP, Cloud API của hãng.
- Không thực thi lịch đồng bộ tự động, không có scheduler/background worker.
- Không khởi động lại hoặc gửi lệnh điều khiển tới thiết bị thật.
- Không thu thập, lưu trữ hoặc truyền mẫu sinh trắc học (fingerprint template). Dữ liệu chấm vân tay trong MVP là **attendance event/log**, không phải mẫu vân tay.
- Không quản lý hồ sơ nhân viên, đăng ký vân tay, đơn điều chuyển công tác, ca làm, tính công hoặc tính lương.
- Chưa có login, SSO hoặc RBAC thực tế; dùng một người thực hiện giả lập `admin@example.test` do BE cung cấp. Chỉ chạy môi trường development/local với dữ liệu giả; không public Internet.
- Không triển khai microservices, Redis, Kafka, RabbitMQ, Kubernetes.
- Không dựng thêm module ngoài 5 module nêu trên; các danh mục dùng seed data và API lookup.

### 1.3. Các quyết định MVP (có thể điều chỉnh ở Phase sau)

- Một thiết bị có tối đa một đơn vị sử dụng và một địa điểm đặt máy. Một đơn vị/địa điểm có thể có nhiều thiết bị.
- Thiết bị có một cấu hình đồng bộ, tự sinh khi tạo thiết bị.
- Chỉ dùng định dạng CSV UTF-8 để import/export (Excel mở được), theo prototype. XLSX là phần mở rộng nếu được yêu cầu.
- Lịch chạy lưu dưới dạng chuỗi cấu hình dễ đọc như prototype, chưa cần parser Cron hoặc tính lần chạy tiếp theo. Không giả định lịch tự chạy.
- Định danh thiết bị sử dụng ID nội bộ bất biến; số máy là mã nghiệp vụ duy nhất. Không dùng IP làm ID.
- Tạm coi (device_id, attendance_code, event_time) là khóa chống trùng. Cần đánh giá lại khi thiết bị thật cung cấp event ID.
- Cột tổng số bản ghi ở quản lý đồng bộ được hiểu là số bản ghi đã xử lý trong phiên gần nhất, không phải tổng tích lũy.
- Ảnh tham chiếu quản lý đồng bộ có 10 cột nhưng chỉ quan sát rõ 8 cột; dùng hai cột đề xuất trong prototype là trạng thái lịch và lần chạy dự kiến.

## 2. Công nghệ và kiến trúc

| Thành phần | Lựa chọn |
|---|---|
| Backend | ASP.NET Core Web API, C#, .NET 10 (đề xuất; có thể dùng .NET 8 nếu môi trường yêu cầu tương thích) |
| ORM | EF Core, Npgsql EF Core Provider; chọn major tương thích phiên bản .NET/EF Core |
| Database | PostgreSQL 16 chạy bằng Docker Compose |
| Frontend | ReactJS + TypeScript + Vite |
| Routing | React Router |
| Component library | Ant Design (tham chiếu prototype, không thay đổi phạm vi nghiệp vụ) |
| Gọi API | Axios + TanStack Query |
| Test Backend | xUnit, integration test trên PostgreSQL test riêng |
| Test Frontend | Vitest; Playwright cho luồng end-to-end nếu môi trường hỗ trợ |
| Tài liệu API | OpenAPI; Swagger UI hoặc giao diện OpenAPI tương thích |

Kiến trúc: một backend monolith theo layered architecture, một frontend SPA; không tạo thêm service triển khai độc lập.

```mermaid
flowchart TD
    FE["ReactJS SPA"] -->|REST JSON / multipart| API["ASP.NET Core API"]
    API --> SVC["Business Services"]
    SVC --> DATA["EF Core / AppDbContext"]
    DATA --> PG[("PostgreSQL - Docker")]
    SVC --> INT["IAttendanceDeviceReader"]
    INT --> MOCK["MockAttendanceDeviceReader"]
```

Mock service chỉ tạo dữ liệu mô phỏng cục bộ trong BE, tuyệt đối không gọi mạng tới IP người dùng nhập. Sau này implement adapter thực tế mà không đổi hợp đồng API chính.

## 3. Repository và quy ước

```text
attendance-hub/
├── backend/
│   ├── Attendance.sln
│   ├── Attendance.API/
│   │   ├── Controllers/
│   │   ├── DTOs/
│   │   │   ├── Devices/
│   │   │   ├── SyncConfigurations/
│   │   │   ├── ManualSync/
│   │   │   ├── SyncHistories/
│   │   │   ├── AttendanceRecords/
│   │   │   └── Common/
│   │   ├── Entities/
│   │   ├── Enums/
│   │   ├── Data/
│   │   │   ├── AppDbContext.cs
│   │   │   ├── Configurations/
│   │   │   └── Seeders/
│   │   ├── Repositories/             # truy vấn đặc thù, không bắt buộc generic repository
│   │   ├── Services/
│   │   │   ├── Interfaces/
│   │   │   └── Implementations/
│   │   ├── Integrations/AttendanceDevices/
│   │   ├── Exceptions/
│   │   ├── Middlewares/
│   │   ├── Migrations/
│   │   ├── Program.cs
│   │   └── appsettings.json
│   └── Attendance.Tests/
├── frontend/
│   ├── src/
│   │   ├── layouts/
│   │   ├── components/
│   │   ├── features/
│   │   │   ├── devices/
│   │   │   ├── sync-management/
│   │   │   ├── manual-sync/
│   │   │   ├── sync-history/
│   │   │   └── attendance-records/
│   │   ├── routes/
│   │   ├── services/apiClient.ts
│   │   ├── types/
│   │   └── App.tsx
│   ├── .env.example
│   └── package.json
├── docs/
│   ├── Attendance-MVP.html
│   └── Attendance-MVP-Implementation-Plan.md
├── docker-compose.yml
├── .env.example
├── .gitignore
└── README.md
```

Quy ước:
- C#: PascalCase cho class/property/method, async I/O, CancellationToken cho request.
- JSON và TypeScript: camelCase; database snake_case, cấu hình mapping nhất quán.
- API DTO tách entity, không trả trực tiếp navigation property, không nhận ID/audit field từ client khi tạo.
- Controller xử lý HTTP; service xử lý rule và transaction; EF Core/repository truy vấn. Không bắt buộc thêm CQRS/MediatR, BaseRepository hay nhiều project layer.
- ID nghiệp vụ kiểu bigint identity (C# long). Trong MVP seed và ID sinh nhỏ, an toàn trong giới hạn số nguyên JavaScript; nếu hệ thống vượt Number.MAX_SAFE_INTEGER phải đổi hợp đồng JSON ID sang string.
- Tất cả timestamp lưu PostgreSQL timestamptz, UTC; API trả ISO 8601 UTC. Ngày giờ hiển thị và lọc nghiệp vụ theo Asia/Ho_Chi_Minh; nhận ngày dạng YYYY-MM-DD và thời gian HH:mm:ss.

## 4. Thiết kế cơ sở dữ liệu

### 4.1. Sơ đồ quan hệ

```mermaid
erDiagram
    ORGANIZATIONS o|--o{ DEVICES : uses
    LOCATIONS o|--o{ DEVICES : locates
    DEVICE_TYPES ||--o{ DEVICES : classifies
    DEVICES ||--|| SYNC_CONFIGURATIONS : configures
    DEVICES o|--o{ SYNC_HISTORIES : processed
    DEVICES ||--o{ ATTENDANCE_RECORDS : records
    SYNC_HISTORIES o|--o{ ATTENDANCE_RECORDS : creates
```

7 bảng chính. Ràng buộc được thực thi tại database và service, không chỉ tại FE.

### 4.2. Bảng danh mục

**organizations**

| Cột | Kiểu | Ràng buộc |
|---|---|---|
| id | bigint | PK, identity |
| code | varchar(50) | NOT NULL, UNIQUE |
| name | varchar(255) | NOT NULL |
| is_active | boolean | NOT NULL, default true |

**locations**

| Cột | Kiểu | Ràng buộc |
|---|---|---|
| id | bigint | PK, identity |
| code | varchar(50) | NOT NULL, UNIQUE |
| name | varchar(255) | NOT NULL |
| address | varchar(500) | NULL |
| is_active | boolean | NOT NULL, default true |

**device_types**

| Cột | Kiểu | Ràng buộc |
|---|---|---|
| id | bigint | PK, identity |
| code | varchar(50) | NOT NULL, UNIQUE |
| name | varchar(100) | NOT NULL |
| description | text | NULL |

Seed danh mục bằng mã ổn định: DV001 (Đơn vị A), DV002 (Đơn vị B), DV007 (Đơn vị G), DV008 (CNTT); HN01, HP01, DN01, HN02; RONALD_JACK, ZKTECO, BIOSTAR. Loại máy chỉ là metadata; không đồng nghĩa đã hỗ trợ giao tiếp thật.

### 4.3. devices

| Cột | Kiểu | Ràng buộc / mô tả |
|---|---|---|
| id | bigint | PK, identity |
| device_number | integer | NOT NULL, UNIQUE, > 0 |
| device_name | varchar(255) | NOT NULL |
| ip_address | inet | NOT NULL, địa chỉ host IPv4/IPv6, không nhận CIDR |
| port | integer | NOT NULL, CHECK 1..65535, default 4370 |
| device_type_id | bigint | FK device_types, NOT NULL |
| location_id | bigint | FK locations, NULL |
| organization_id | bigint | FK organizations, NULL |
| status | smallint | NOT NULL, default 1 (Active) |
| note | text | NULL |
| serial_number | varchar(100) | NULL |
| created_at | timestamptz | NOT NULL |
| updated_at | timestamptz | NULL |

UNIQUE (ip_address, port) trong phạm vi môi trường mạng chung giả định của MVP. Cho phép hai máy cùng IP nếu khác port. Chuẩn hóa IP bằng .NET IPAddress, không cho ký tự CIDR/zone. Map kiểu inet bằng Npgsql và kiểm tra round-trip IPv4/IPv6. Khi triển khai nhiều LAN trùng IP private, bổ sung network/site scope cho khóa endpoint.

### 4.4. sync_configurations

| Cột | Kiểu | Ràng buộc / mô tả |
|---|---|---|
| id | bigint | PK, identity |
| device_id | bigint | FK devices, NOT NULL, UNIQUE |
| is_enabled | boolean | NOT NULL, default false |
| schedule | varchar(255) | NULL, chuỗi lịch cấu hình, không thực thi |
| last_connected_at | timestamptz | NULL, chỉ cập nhật khi kết nối giả lập thành công |
| last_connection_info | text | NULL, ví dụ [DEMO][MANUAL_SYNC] |
| next_sync_at | timestamptz | NULL, luôn null với cấu hình mới/chỉnh sửa (chưa có scheduler) |
| created_at | timestamptz | NOT NULL |
| updated_at | timestamptz | NULL |

Không nhân bản dữ liệu IP, port, tên thiết bị hoặc tổng số bản ghi sang bảng này. Kết quả gần nhất truy vấn từ sync_histories.

### 4.5. sync_histories

| Cột | Kiểu | Ràng buộc / mô tả |
|---|---|---|
| id | bigint | PK, identity |
| device_id | bigint | FK devices, NULL nếu import nhiều máy hoặc nguồn không xác định |
| source_name | varchar(255) | NOT NULL, tên máy/nguồn tại thời điểm xử lý |
| status | smallint | NOT NULL |
| message | text | NOT NULL |
| total_records | integer | NOT NULL, >= 0 |
| success_records | integer | NOT NULL, >= 0 |
| failed_records | integer | NOT NULL, >= 0 |
| skipped_records | integer | NOT NULL, >= 0 |
| started_at | timestamptz | NOT NULL |
| completed_at | timestamptz | NOT NULL, >= started_at |
| sync_type | smallint | NOT NULL |
| executed_by | varchar(255) | NOT NULL |
| is_simulated | boolean | NOT NULL, true đối với mock/seed; false đối với import CSV thật |
| operation_id | uuid | NOT NULL, UNIQUE; idempotency key của lần xác nhận |

CHECK total_records = success_records + failed_records + skipped_records. Một lịch sử có thể không sinh bản ghi nào. Không sửa/xóa lịch sử thông qua API MVP. Nếu import nhiều thiết bị, lịch sử có device_id = null, source_name = Import CSV; truy vết từng máy từ attendance_records. Danh sách quản lý đồng bộ chỉ xét các lịch sử gắn trực tiếp với device_id và có sync_type Auto/Manual, không coi import là kết nối phần cứng.

### 4.6. attendance_records

| Cột | Kiểu | Ràng buộc / mô tả |
|---|---|---|
| id | bigint | PK, identity |
| attendance_code | varchar(50) | NOT NULL; chuỗi, giữ số 0 ở đầu |
| device_id | bigint | FK devices, NOT NULL |
| event_time | timestamptz | NOT NULL, thời điểm chấm công UTC |
| import_status | smallint | NOT NULL, mặc định Imported khi ghi thành công |
| imported_by | varchar(255) | NOT NULL |
| imported_at | timestamptz | NOT NULL |
| sync_history_id | bigint | FK sync_histories, NULL cho dữ liệu độc lập cũ; thao tác MVP luôn có |
| source | smallint | NOT NULL: Demo/Auto/Manual/Import |
| created_at | timestamptz | NOT NULL |

Ngày và giờ chấm công tách từ event_time theo múi giờ Việt Nam khi trả DTO. Mã lỗi/record không hợp lệ được trả trong kết quả preview, không nhập vào attendance_records. Không có cột ảnh hoặc dữ liệu template vân tay.

UNIQUE (device_id, attendance_code, event_time).

### 4.7. Enum dùng trong BE

| Enum | Giá trị |
|---|---|
| DeviceStatus | 0 = Inactive, 1 = Active |
| SyncStatus | 1 = Success, 2 = Partial, 3 = Failed |
| SyncType | 1 = Auto, 2 = Manual, 3 = Import |
| ImportStatus | 0 = Pending, 1 = Imported (MVP chỉ insert Imported) |
| AttendanceSource | 0 = Demo, 1 = Auto, 2 = Manual, 3 = Import |

API serialize enum thành string ổn định (ví dụ Active, Success, Manual); validate giá trị ngoài định nghĩa. Trạng thái None/chưa đồng bộ là giá trị dẫn xuất ở DTO khi chưa có lịch sử, không lưu vào sync_histories. Chưa có trạng thái Running vì MVP xử lý đồng bộ theo request.

### 4.8. Index, tính toàn vẹn và migration

- Unique index devices(device_number), devices(ip_address, port), sync_configurations(device_id), sync_histories(operation_id).
- Unique index attendance_records(device_id, attendance_code, event_time).
- Index attendance_records(attendance_code, event_time DESC), attendance_records(device_id, event_time DESC), attendance_records(event_time DESC), attendance_records(sync_history_id).
- Index sync_histories(device_id, completed_at DESC), sync_histories(completed_at DESC).
- FK bắt buộc dùng RESTRICT với attendance_records/sync_histories để tránh xóa dữ liệu chấm công. Cho phép cascade từ devices xuống sync_configurations vì cấu hình phụ thuộc hoàn toàn và chỉ xóa được máy chưa phát sinh lịch sử/bản ghi.
- Tạo EF Core migration InitialCreate và seed development độc lập, idempotent. Không dùng EnsureCreated cùng migrations.
- Seed chỉ chạy theo lệnh hoặc tùy chọn môi trường Development, không tự động sinh lại sau khi người dùng xóa hết dữ liệu.
- Không sử dụng thông tin nội bộ, IP công ty hoặc email thật từ ảnh.

## 5. Nghiệp vụ và màn hình

Thực hiện đúng các màn hình trong prototype; dưới đây mô tả logic, dữ liệu và hợp đồng xử lý, không phải đặc tả giao diện.

### 5.1. Quản lý thiết bị

Routes:
- /devices
- /devices/new
- /devices/:id
- /devices/:id/edit
- /devices/:id/delete

Danh sách: số máy, tên thiết bị, địa chỉ IP, cổng mạng, loại thiết bị, địa điểm đặt máy, đơn vị sử dụng, trạng thái máy, ghi chú. Serial và audit hiển thị ở chi tiết/form theo prototype.

Chức năng:
- Tìm kiếm số máy/tên/IP; lọc theo loại, trạng thái, đơn vị và địa điểm.
- Phân trang và sắp xếp ở BE.
- Tạo/sửa/xem/xóa, xuất CSV theo tập kết quả lọc (không chỉ trang hiện tại).
- Ẩn/hiện cột là preference phía FE, có thể lưu LocalStorage.

Validation:
- Số máy > 0, duy nhất; tên sau trim không rỗng; IP hợp lệ; port 1..65535; cặp IP/port duy nhất; giá trị FK tồn tại.
- Tạo thiết bị và cấu hình mặc định (is_enabled = false) cùng transaction.
- Chuyển Inactive đồng thời tắt cấu hình đồng bộ và xóa next_sync_at; không xóa lịch sử.
- Xóa vật lý chỉ khi không có attendance_records hoặc sync_histories liên quan. Nếu có, trả 409 DEVICE_IN_USE, hướng người dùng ngừng áp dụng. Kiểm tra FK để bảo vệ trước race condition.
- Không tự động đưa thiết bị Active sang trạng thái đã kết nối.

### 5.2. Quản lý đồng bộ

Routes: /sync-management, /sync-management/:id, /sync-management/:id/edit. Route :id là deviceId (theo prototype), API chi tiết cũng nhận deviceId.

Danh sách:
- Tên thiết bị, IP, port.
- Tổng số bản ghi (total_records phiên Auto/Manual gần nhất; 0 nếu chưa có).
- Trạng thái kết quả gần nhất (None/Success/Partial/Failed).
- Lần kết nối gần nhất (timestamp và nội dung).
- Lần đồng bộ gần nhất.
- Lịch chạy.
- Trạng thái lịch bật/tắt.
- Lần chạy dự kiến (null nếu chưa xác định).

Chức năng:
- Xem và chỉnh sửa cấu hình; lọc tên/IP, trạng thái kết quả, bật/tắt.
- Bật cấu hình chỉ khi thiết bị Active và lịch không rỗng; tạm dừng luôn được phép.
- Tạm dừng tất cả/cấu hình lại hàng loạt: cập nhật trong transaction; bật chỉ các thiết bị Active có lịch hợp lệ; trả số lượng cập nhật/bỏ qua.
- Không có bất kỳ worker hoặc job thực thi lịch nào. is_enabled chỉ là metadata, không ảnh hưởng quyền truy xuất thủ công của thiết bị Active.
- Latest history: order by completed_at DESC, id DESC; query projection, tránh N+1.

### 5.3. Đồng bộ thủ công — mock only

Route: /manual-sync.

Input:
- deviceId (tùy chọn để chọn máy đã khai báo), deviceType hoặc deviceTypeId, IP, port.
- password (nếu prototype hiển thị): không sử dụng, không gửi về API, không lưu hoặc log.
- attendanceCode không bắt buộc; fromDate, toDate bắt buộc, fromDate <= toDate. Giới hạn khoảng truy vấn mock tối đa 31 ngày.

Output preview:
- Thời gian, IP, port, serial, deviceUserId, recordDate, recordTime.
- Đây chỉ là dữ liệu truy xuất tạm, **chưa tạo attendance_records**.

Flow:
1. Người dùng chọn hoặc nhập IP/port/type của thiết bị đã khai báo.
2. POST connect: kiểm tra match máy Active (deviceId nếu dùng phải khớp endpoint/type); không thử kết nối mạng.
3. Mock reader tạo 4 bản ghi xác định theo fromDate, giờ 08:15/11:30/14:00/17:35; mã nhập hoặc NV1001/NV1002. Chỉ là mẫu trong khoảng ngày, không tuyên bố đã lấy toàn bộ log thật. Kết quả cùng input phải có khóa sự kiện giống nhau.
4. BE cập nhật last_connected_at/last_connection_info = [DEMO][MANUAL_SYNC], tạo preview token, trả rows và isSimulated=true. Không tạo sync_history ở bước này.
5. Người dùng xác nhận đồng bộ: gửi previewId, BE lấy dữ liệu server đã preview, kiểm tra token còn hạn và thiết bị vẫn Active/endpoint không đổi.
6. Tạo sync_history và insert bản ghi mới trong cùng transaction, bỏ qua trùng lặp; trả historyId và các số đếm.
7. Điều hướng đến lịch sử chi tiết, xem bản ghi liên quan.

Nút khởi động lại máy: disabled, không có endpoint điều khiển. Khi thay đổi form phải hủy preview cũ phía FE. Nếu request connect thất bại, xóa preview trước đó.

### 5.4. Lịch sử đồng bộ

Routes: /sync-history, /sync-history/:id.

Danh sách có 8 cột: ID, tên thiết bị/nguồn, trạng thái, nội dung, tổng số bản ghi, ngày đồng bộ, thời gian đồng bộ, nguồn dữ liệu. Chi tiết thêm success/failed/skipped, thời gian bắt đầu/kết thúc, người thực hiện, isSimulated, danh sách bản ghi tương ứng.

- Mặc định sắp xếp mới nhất trước; lọc từ ngày/đến ngày, nguồn, tên/máy và trạng thái.
- Nhật ký chỉ đọc (không CRUD tùy ý).
- Quy tắc xác định kết quả:
  - Failed = failedRecords > 0 và successRecords + skippedRecords = 0.
  - Partial = failedRecords > 0 và có ít nhất một dòng hợp lệ/thành công/bỏ qua do trùng.
  - Success = failedRecords = 0 (kể cả toàn bộ dòng bị bỏ qua vì trùng); message phải nêu rõ số bỏ qua.
- Lỗi hệ thống (DB inaccessible/transaction rollback) không báo đã lưu thành công; trả HTTP lỗi, log an toàn. Không cố ghi history thành công trong transaction đã rollback.

### 5.5. Dữ liệu chấm vân tay

Routes: /attendance-records, /attendance-records/:id, /attendance-records/import.

7 cột: mã chấm công, ngày, giờ, thiết bị, trạng thái import, người import, thời gian import.

- Truy vấn, lọc mã chấm công, khoảng ngày, thiết bị và trạng thái.
- Không sửa/xóa lịch sử chấm công tùy ý. Nguồn tạo bản ghi: import CSV hoặc xác nhận mock.
- Phân trang/sắp xếp ở BE; không tải hàng triệu bản ghi vào FE.
- Detail có liên kết máy và lịch sử nguồn.

**CSV import**

Header bắt buộc, không phân biệt hoa thường sau trim:
```csv
attendance_code,date,time,device_number
NV0001,2026-12-25,08:15:00,101
NV0001,2026-12-25,17:35:00,101
NV0002,2026-12-25,08:30:00,102
```

- File UTF-8/BOM, dấu phẩy, hỗ trợ quy tắc quote CSV (dùng parser CSV đáng tin cậy thay vì Split(',')). Giới hạn 2 MB và 10.000 dòng dữ liệu/preview.
- Header thiếu, file hỏng hoặc không có dòng: 400/422 và không tạo phiên.
- Kiểm tra mã không rỗng và <=50 ký tự; không chuyển mã sang số. Date/time hợp lệ nghiêm ngặt; device_number là số máy đã tồn tại. Cho phép import dữ liệu lịch sử của thiết bị Inactive.
- Ghép date + time theo Asia/Ho_Chi_Minh, lưu UTC. Không ép business log phải nằm trong ngày hiện tại.
- Phân loại từng dòng valid/error/duplicate; trùng trong file hoặc DB được bỏ qua. Giữ rowNumber và nguyên nhân lỗi.
- Preview trả tổng dòng, danh sách dòng hợp lệ (có phân trang nếu cần), số lỗi/bỏ qua và previewId; không ghi log/database attendance tại bước này.
- Cho phép xác nhận khi có ít nhất một dòng hợp lệ mới; lỗi được ghi nhận trong lịch sử tổng hợp. File toàn lỗi/toàn trùng: hiển thị kết quả preview và không cho xác nhận (theo prototype).
- Khi commit, kiểm tra lại device tồn tại và unique index; lỗi dữ liệu phát sinh sau preview được tính vào failed/skipped phù hợp. Tạo một sync_history cho batch và các attendance_records hợp lệ, cùng transaction. Nếu lỗi hệ thống bất ngờ, rollback toàn bộ.
- Xuất/template CSV: UTF-8 BOM, escape quote/newline và vô hiệu hóa công thức spreadsheet trong các cột văn bản người dùng nhập (ví dụ bắt đầu =,+,-,@).

## 6. Hợp đồng API

Base URL development: http://localhost:5000/api.
GET danh sách trả PagedResult; lỗi dùng ProblemDetails. Không có dữ liệu trả 200 + items rỗng.

### 6.1. Endpoint

| Method | Endpoint | Kết quả |
|---|---|---|
| GET | /api/devices | Danh sách (filter, sort, pagination) |
| GET | /api/devices/{id} | Chi tiết |
| POST | /api/devices | Tạo, 201 + Location |
| PUT | /api/devices/{id} | Cập nhật, 200 |
| DELETE | /api/devices/{id} | Xóa, 204 hoặc 409 |
| GET | /api/devices/export | CSV theo bộ lọc |
| GET | /api/sync-configurations | Danh sách kết hợp devices + latest history |
| GET | /api/sync-configurations/{deviceId} | Chi tiết cấu hình |
| PUT | /api/sync-configurations/{deviceId} | Sửa schedule/isEnabled |
| PATCH | /api/sync-configurations/{deviceId}/status | Bật/tắt 1 máy |
| PATCH | /api/sync-configurations/status | Bật/tắt hàng loạt |
| POST | /api/manual-sync/connect | Kiểm tra và preview mock |
| POST | /api/manual-sync/execute | Xác nhận lưu mock, trả historyId |
| GET | /api/sync-histories | Danh sách lịch sử |
| GET | /api/sync-histories/{id} | Chi tiết lịch sử |
| GET | /api/sync-histories/{id}/records | Các attendance record của phiên, phân trang |
| GET | /api/attendance-records | Danh sách dữ liệu chấm công |
| GET | /api/attendance-records/{id} | Chi tiết |
| GET | /api/attendance-records/import/template | File CSV mẫu |
| POST | /api/attendance-records/import/preview | multipart/form-data, field file |
| POST | /api/attendance-records/import/commit | Xác nhận import |
| GET | /api/organizations | Lookup |
| GET | /api/locations | Lookup |
| GET | /api/device-types | Lookup |
| GET | /health | Kiểm tra ứng dụng và kết nối DB |

Các route tĩnh như export/status/import phải được khai báo rõ, tránh đụng route động. Có thể đặt constraint {id:long}/{deviceId:long}. Tên route trong URL FE không cần giống URL API.

### 6.2. Pagination và filtering

```http
GET /api/devices?q=MCC&status=Active&deviceTypeId=1&organizationId=2&locationId=1&pageNumber=1&pageSize=20&sortBy=deviceName&sortDirection=asc
```

```json
{
  "items": [],
  "pageNumber": 1,
  "pageSize": 20,
  "totalRecords": 0,
  "totalPages": 0
}
```

Ví dụ trên minh họa response khi không có kết quả; với page hợp lệ và dữ liệu phù hợp, items chứa các DTO thực tế.

- pageNumber mặc định 1, pageSize mặc định 20; tối đa 100.
- Query params cho history: q, deviceId, fromDate, toDate, status, syncType.
- Query params cho attendance: q (mã chấm công), deviceId, fromDate, toDate, importStatus.
- Sync configuration: q, syncStatus, isEnabled.
- sortBy theo allowlist riêng từng endpoint; sortDirection asc/desc. Luôn thêm id làm tie-breaker.
- Date range inclusive theo local calendar, query UTC half-open [startOfFrom, startOfDayAfterTo).
- Sử dụng AsNoTracking, Select projection, CountAsync, Skip/Take, parameterized query. Không lấy toàn bộ kết quả về memory rồi mới lọc/phân trang.
- Nếu kết quả rỗng totalPages=0. FE vẫn giữ trang 1. Nếu xóa làm mất trang cuối, FE lùi về trang hợp lệ.

### 6.3. Device DTO

Create/Update request (PUT full replacement các field nghiệp vụ):
```json
{
  "deviceNumber": 101,
  "deviceName": "MCC cổng A",
  "ipAddress": "192.168.1.10",
  "port": 4370,
  "deviceTypeId": 1,
  "organizationId": 1,
  "locationId": 1,
  "status": "Active",
  "note": "Thiết bị demo",
  "serialNumber": "DEMO-RJ-0001"
}
```

Response bổ sung id, deviceTypeName, organizationCode, organizationName, locationCode, locationName, createdAt, updatedAt. Các FK nullable trả null.

### 6.4. Sync configuration DTO

Update request:
```json
{"schedule":"Hằng ngày lúc 09:00", "isEnabled":true}
```

PATCH status (cả single và bulk):
```json
{"isEnabled":false}
```

Response list item:
```json
{
  "deviceId": 1,
  "deviceName": "MCC cổng A",
  "ipAddress": "192.168.1.10",
  "port": 4370,
  "totalRecords": 4,
  "syncStatus": "Success",
  "lastConnectedAt": "2026-12-25T02:00:00Z",
  "lastConnectionInfo": "[DEMO][MANUAL_SYNC]",
  "lastSyncAt": "2026-12-25T02:01:00Z",
  "schedule": "Hằng ngày lúc 09:00",
  "isEnabled": true,
  "nextSyncAt": null
}
```

### 6.5. Manual connect / preview / execute

Request:
```json
{
  "deviceId": 1,
  "deviceTypeId": 1,
  "ipAddress": "192.168.1.10",
  "port": 4370,
  "attendanceCode": "NV0001",
  "fromDate": "2026-12-25",
  "toDate": "2026-12-25"
}
```

Preview (ví dụ rút gọn, implementation sinh đủ 4 dòng):
```json
{
  "previewId": "6fb938d8-c439-4f9b-a7c8-3c31b0e58885",
  "isSimulated": true,
  "expiresAt": "2026-12-25T03:15:00Z",
  "totalRecords": 4,
  "items": [
    {
      "deviceId": 1,
      "eventTime": "2026-12-25T01:15:00Z",
      "ipAddress": "192.168.1.10",
      "port": 4370,
      "serialNumber": "DEMO-RJ-0001",
      "deviceUserId": "NV0001",
      "recordDate": "2026-12-25",
      "recordTime": "08:15:00"
    }
  ]
}
```

Execute và import commit dùng cùng dạng request:
```json
{"previewId":"6fb938d8-c439-4f9b-a7c8-3c31b0e58885"}
```

Response kết quả:
```json
{
  "historyId": 22,
  "status": "Success",
  "totalRecords": 4,
  "successRecords": 3,
  "failedRecords": 0,
  "skippedRecords": 1,
  "isSimulated": true,
  "message": "Thành công: 3 · Lỗi: 0 · Bỏ qua: 1"
}
```

Import preview dùng multipart với file. Response gồm previewId, expiresAt, totalRecords, validRecords, failedRecords, skippedRecords, items (rowNumber, attendanceCode, deviceId/deviceNumber, eventTime, status, errorMessage). Để giới hạn payload, trả tối đa 200 dòng mẫu, có trường previewTruncated; thống kê bao gồm toàn file. Commit xử lý toàn bộ batch hợp lệ đã preview, không chỉ 200 dòng.

### 6.6. History và attendance response

History item:
```json
{
  "id": 22, "deviceId": 1, "sourceName": "MCC cổng A",
  "status": "Success", "message": "Thành công: 4 · Lỗi: 0 · Bỏ qua: 0",
  "totalRecords": 4, "successRecords": 4, "failedRecords": 0,
  "skippedRecords": 0, "startedAt": "2026-12-25T02:00:00Z",
  "completedAt": "2026-12-25T02:01:00Z", "syncType": "Manual",
  "executedBy": "admin@example.test", "isSimulated": true
}
```

Attendance item:
```json
{
  "id": 1, "attendanceCode": "NV0001", "deviceId": 1,
  "deviceName": "MCC cổng A", "eventTime": "2026-12-25T01:15:00Z",
  "recordDate": "2026-12-25", "recordTime": "08:15:00",
  "importStatus": "Imported", "importedBy": "admin@example.test",
  "importedAt": "2026-12-25T02:01:00Z", "syncHistoryId": 22,
  "source": "Manual"
}
```

### 6.7. Error contract

```json
{
  "type": "about:blank",
  "title": "Thiết bị đã có dữ liệu",
  "status": 409,
  "detail": "Không thể xóa thiết bị vì có bản ghi chấm công hoặc lịch sử đồng bộ.",
  "code": "DEVICE_IN_USE",
  "traceId": "..."
}
```

- 400: validation request, query sai.
- 404: ID không tồn tại.
- 409: số máy/endpoint trùng, thiết bị bị khóa xóa, preview không còn phù hợp.
- 410: preview đã hết hạn hoặc không tồn tại (khi không có kết quả commit trước đó).
- 413: file vượt size.
- 422: file không đúng cấu trúc hoặc batch không có dòng hợp lệ để commit.
- 500/503: lỗi hệ thống/DB, không trả stack trace/connection string.
- Validation lỗi từng field dùng ValidationProblemDetails.errors và mã lỗi business ổn định.

## 7. Các service và transaction quan trọng

### 7.1. Service boundaries

- DeviceService: CRUD, validation, tạo cấu hình, khóa xóa, export.
- SyncConfigurationService: query hợp nhất các cột, cập nhật single/bulk.
- ManualSyncService: validate device, mock reader, lập preview, xác nhận.
- AttendanceImportService: parse, validate, preview CSV, commit.
- AttendancePersistenceService: xử lý batch chung cho manual và import, chống trùng, history, transaction/idempotency.
- SyncHistoryService / AttendanceRecordService: read-only queries.

Interface đề xuất (pseudo C#):
```csharp
public interface IAttendanceDeviceReader
{
    Task<IReadOnlyList<DeviceAttendanceEvent>> ReadAsync(
        DeviceConnectionInfo connection,
        AttendanceReadFilter filter,
        CancellationToken cancellationToken);
}
```

Đăng ký MockAttendanceDeviceReader qua DI duy nhất trong Phase 1. Không cài SDK, socket, HttpClient gọi IP thiết bị.

### 7.2. Preview và idempotency

- Dùng IMemoryCache (single instance local) giữ preview batch bất biến theo UUID, TTL 15 phút và giới hạn kích thước/số lượng cache. Không lưu password, file thô hoặc credential.
- PreviewId đồng thời là operation_id để bảo vệ double submit/retry.
- Commit: kiểm tra trước xem operation_id đã có history hay chưa; nếu có, kiểm tra sync_type khớp endpoint rồi trả kết quả đã lưu; nếu khác loại, trả 409. Nếu chưa có, xác thực token loại Manual/Import, hạn token và thiết bị liên quan.
- Không chấp nhận items/count do client gửi khi commit, chỉ đọc batch đã được BE validate.
- Dùng transaction tại PostgreSQL. Reserve/insert history với operation_id unique trước, nhận ID, insert rows với ON CONFLICT (device_id, attendance_code, event_time) DO NOTHING và thống kê rows thực sự insert; cập nhật count/message cuối cùng trước commit. History và attendance lưu hoặc rollback cùng nhau.
- Hai request cùng previewId: khóa/unique constraint phối hợp; nếu operation_id conflict thì rollback request thứ hai và đọc history đã commit. Không dựa riêng nút disabled FE.
- Trùng giữa hai batch khác nhau được xử lý bởi unique index; không dùng SELECT rồi INSERT thiếu xử lý race condition.
- Khi commit thành công có thể xóa dữ liệu preview khỏi cache; history operation_id vẫn giữ kết quả. Nếu restart API trước commit thì user preview lại. Không có Redis hay bảng staging riêng trong MVP.

## 8. Tích hợp Frontend

- Đọc prototype trước khi code và giữ nguyên các field/chức năng, không tự bổ sung module hoặc thay đổi luồng nghiệp vụ.
- Tạo 5 nhóm route, dùng các route chi tiết/tạo/sửa/xóa/import như mục 5. Default route / redirect sang /devices.
- React Router điều hướng; query string lưu q/filter/page/sort; direct URL/reload/back hoạt động.
- Axios baseURL từ VITE_API_BASE_URL, timeout phù hợp file import; interceptor chuẩn hóa ProblemDetails; không có token giả.
- TanStack Query query key gồm module và bộ lọc. Sau mutation invalidate dữ liệu liên quan (devices, sync-configurations, sync-histories, attendance-records và stats nếu có).
- Các bảng dùng server-side pagination; validate form phía FE để hỗ trợ người dùng nhưng BE là nguồn kiểm tra cuối.
- Chuyển toàn bộ dữ liệu mock/localStorage nghiệp vụ của prototype sang API. LocalStorage chỉ lưu tùy chọn không nhạy cảm (ví dụ cột ẩn/hiện).
- Import file preview qua FormData; xác nhận gửi previewId; trạng thái loading/disabled/error rõ. Khi lỗi giữ input không nhạy cảm để sửa.
- Không hard-code danh mục, thiết bị, kết quả đồng bộ hoặc số lượng bản ghi trong FE; lấy API. Thông báo rõ mock/manual và scheduler chưa chạy.
- Không cần mô tả lại visual design, màu sắc hoặc layout; sử dụng file prototype đi kèm làm reference.

## 9. Docker và chạy dự án local

### 9.1. docker-compose.yml

```yaml
services:
  postgres:
    image: postgres:16
    container_name: attendance-postgres
    restart: unless-stopped
    environment:
      POSTGRES_DB: attendance_db
      POSTGRES_USER: attendance_user
      POSTGRES_PASSWORD: ${POSTGRES_PASSWORD:?Set POSTGRES_PASSWORD in .env}
    ports:
      - "127.0.0.1:5433:5432"
    volumes:
      - attendance_postgres_data:/var/lib/postgresql/data
    healthcheck:
      test: ["CMD-SHELL", "pg_isready -U attendance_user -d attendance_db"]
      interval: 5s
      timeout: 3s
      retries: 12

volumes:
  attendance_postgres_data:
```

Root .env.example:
```dotenv
POSTGRES_PASSWORD=change_this_local_password
```

Copy .env.example thành .env và thay password local. Thêm .env, .env.local, bin/, obj/, node_modules/, dist/ vào .gitignore (giữ .env.example). Mật khẩu trong compose cần trùng với User Secrets của BE.

### 9.2. Khởi tạo và chạy

Yêu cầu: .NET SDK phù hợp, Node.js/npm tương thích Vite, Docker Desktop/Docker Compose.

Từ root repository:
```bash
docker compose up -d
docker compose ps
```

Từ backend/Attendance.API (sau khi project được implement):
```bash
dotnet restore
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5433;Database=attendance_db;Username=attendance_user;Password=YOUR_LOCAL_PASSWORD"
dotnet tool restore
dotnet ef database update
dotnet run --urls http://localhost:5000
```

- Repository phải có local tool manifest chứa dotnet-ef major tương thích EF Core và migration committed.
- Chạy BE bằng Development environment (Windows PowerShell: `$env:ASPNETCORE_ENVIRONMENT="Development"`; Bash: `export ASPNETCORE_ENVIRONMENT=Development`). Chỉ bind localhost, giữ OpenAPI ở Development.
- Seed: implement một lệnh `dotnet run -- --seed-demo` ở API project. Lệnh seed chạy trong Development, đọc cấu hình DB/User Secrets, tạo dữ liệu idempotent, thoát khi thành công; yêu cầu migration đã chạy.
- CORS chỉ cho origin http://localhost:5173 (development).

Frontend .env.example:
```dotenv
VITE_API_BASE_URL=http://localhost:5000/api
```

Từ frontend:
```bash
npm ci
npm run dev -- --host localhost --port 5173
```

| Dịch vụ | Địa chỉ |
|---|---|
| Frontend | http://localhost:5173 |
| API | http://localhost:5000/api |
| Health | http://localhost:5000/health |
| OpenAPI UI | http://localhost:5000/swagger (nếu cấu hình Swagger UI) |
| PostgreSQL | localhost:5433 |

Chỉ Docker hóa PostgreSQL ở MVP. FE/BE chạy local để dễ debug. Không yêu cầu container hóa cả app, chỉ cần Docker volume giữ data khi restart. `docker compose down` không xóa volume; không chạy `down -v` nếu chưa được xác nhận vì sẽ xóa DB.

## 10. Seed data

- Danh mục như mục 4.2.
- Tối thiểu 27 máy (đủ hơn một trang với pageSize 20); mã 101..127; địa chỉ private giả lập, các port 4370..4372.
- Có Active, Inactive, máy chưa phát sinh log, máy có bản ghi bị khóa xóa, hai máy cùng IP khác port.
- Mỗi máy có cấu hình, một số bật/tắt và chưa có lịch.
- Ít nhất 21 lịch sử với Success/Partial/Failed, Auto/Manual/Import; chỉ là fixture seed, không có auto job thật. Tất cả đánh dấu is_simulated=true cho dữ liệu lịch sử mẫu.
- Ít nhất 60 attendance records có mã chấm công dạng chuỗi; gắn đúng máy và history; tổng history nhất quán với record đã insert. Có dữ liệu nhiều ngày và nhiều đơn vị.
- Tạo CSV mẫu để test đúng/trùng/lỗi.
- Seed không trùng PK/unique, chạy lần hai không nhân đôi, không overwrite dữ liệu nghiệp vụ người dùng. Không dùng thông tin thật.

## 11. Implementation checklist

Thực hiện lần lượt, mỗi phase build/test trước khi sang phase tiếp. Không dừng lại ở mock frontend.

### Phase A — Project foundation
- [ ] Tạo solution .NET và ReactJS/TypeScript Vite, cấu trúc repository như trên.
- [ ] Docker Compose PostgreSQL, health check DB, .env.example + User Secrets.
- [ ] EF Core entities/configuration, migration, constraints/index, seed demo.
- [ ] DI, ProblemDetails middleware, JSON enum, UTC/date conventions, OpenAPI, CORS.
- [ ] Shared API client, route skeleton đúng 5 module.

### Phase B — Quản lý thiết bị
- [ ] Lookup APIs, Device CRUD, search/filter/sort/pagination, export CSV.
- [ ] Tạo cấu hình tự động, khóa xóa, chuyển Inactive tắt lịch.
- [ ] React tích hợp các trang thiết bị theo prototype; không dùng dữ liệu giả cố định.
- [ ] Test tạo/sửa/xóa, duplicate, FK, lọc, phân trang.

### Phase C — Quản lý đồng bộ
- [ ] Query projection latest history, update schedule, single/bulk status.
- [ ] FE tích hợp danh sách/chi tiết/chỉnh sửa.
- [ ] Test thiết bị Inactive, lịch rỗng, chưa có history, không có worker.

### Phase D — Lịch sử và dữ liệu chấm công
- [ ] Query APIs 2 module, detail và relation navigation.
- [ ] FE hiển thị toàn bộ field, filter date, pagination.
- [ ] Batch persistence service, operation_id, xử lý duplicate/transaction.
- [ ] CSV template/preview/commit, upload, validate, preview và thống kê.
- [ ] Test file lỗi, dữ liệu trùng, partial, idempotency và rollback.

### Phase E — Đồng bộ thủ công giả lập
- [ ] Device reader interface + mock implementation.
- [ ] Connect và execute APIs, cache preview 15 phút, không lưu password.
- [ ] FE form kết nối, preview, xác nhận, điều hướng history, nút restart disabled.
- [ ] Test hợp lệ/không hợp lệ, preview hết hạn, thay đổi thiết bị, double submit, không gọi mạng thật.

### Phase F — Hoàn thiện
- [ ] Kiểm tra 5 module E2E sử dụng chung PostgreSQL.
- [ ] Chạy build, lint, test và kiểm tra direct routes/reload.
- [ ] Restart API/PostgreSQL container, xác minh dữ liệu vẫn tồn tại.
- [ ] README hướng dẫn setup/run/migration/seed; ghi rõ các chức năng mock.
- [ ] Không phát sinh các tính năng ngoài phạm vi.

## 12. Test cases và tiêu chí nghiệm thu

| ID | Test case | Kết quả mong đợi |
|---|---|---|
| TC01 | Tạo máy có đầy đủ field hợp lệ | 201; máy và cấu hình mới lưu thật |
| TC02 | Tạo/sửa số máy hoặc endpoint trùng | 409; bản gốc không đổi |
| TC03 | IP/port/foreign key không hợp lệ | 400; không ghi dữ liệu |
| TC04 | Hai máy cùng IP khác port | Được phép |
| TC05 | Sửa máy, reload hoặc restart | ID bất biến, dữ liệu đã sửa còn |
| TC06 | Xóa máy chưa có history/log | 204; cấu hình phụ thuộc bị xóa |
| TC07 | Xóa máy đã có log/history | 409; không xóa bất kỳ dữ liệu nào |
| TC08 | Ngừng áp dụng thiết bị có lịch bật | is_enabled=false, lịch sử còn |
| TC09 | Bật lịch cho máy Inactive hoặc lịch rỗng | Từ chối; không tự chạy job |
| TC10 | Cập nhật lịch máy Active | Lưu DB, last_sync_at không tự đổi |
| TC11 | Tìm kiếm, filter, sort, page | Kết quả đúng, totalRecords từ DB |
| TC12 | Connect mock với thiết bị hợp lệ | Preview 4 dòng, isSimulated=true, chưa có attendance/history mới |
| TC13 | Connect sai IP/port/type hoặc máy Inactive | Lỗi, không gọi thiết bị thật |
| TC14 | Xác nhận mock | History + log cùng transaction, truy vết được |
| TC15 | Gửi lại cùng previewId hoặc submit đồng thời | Cùng historyId, không ghi lịch sử/dữ liệu nhân đôi |
| TC16 | Preview hết hạn/chỉnh endpoint sau preview | Không lưu, yêu cầu preview lại |
| TC17 | CSV có dòng hợp lệ, lỗi, trùng | Preview đúng; commit chỉ ghi hợp lệ; tổng = success+fail+skip |
| TC18 | Import lại cùng dữ liệu | Preview toàn trùng, không tăng record |
| TC19 | File quá lớn/header thiếu/ngày giờ sai | Lỗi rõ, không nhập sai dữ liệu |
| TC20 | Mã chấm công 000123 | Giữ nguyên số 0 đầu |
| TC21 | Sự kiện 00:00 hoặc 23:59:59 giờ Việt Nam | Ngày, giờ trả đúng; filter inclusive |
| TC22 | Lỗi DB trong commit | Rollback, không có attendance/history mồ côi |
| TC23 | Mở route chi tiết trực tiếp, reload, ID sai | Tải theo ID; không phụ thuộc dòng vừa chọn |
| TC24 | Xuất CSV có dấu phẩy/quote/ký tự công thức | CSV hợp lệ, không thực thi công thức độc hại |
| TC25 | Restart PostgreSQL với volume | Dữ liệu đã lưu vẫn tồn tại |
| TC26 | Kiểm tra cấu hình kết nối giả lập | Không TCP/HTTP tới IP máy; không lưu password; không scheduler |
| TC27 | Seed chạy lần hai | Không sinh trùng hoặc reset dữ liệu người dùng |

Tiêu chí hoàn thành MVP:
- Build BE/FE thành công; migration tạo DB mới được.
- Người dùng thao tác xuyên suốt 5 module từ giao diện, API thực thi và dữ liệu PostgreSQL thay đổi đúng.
- Validation nghiệp vụ thực thi ở backend/database, không chỉ UI.
- Test quan trọng về CRUD, import, mock, history, idempotency, rollback và date/time đạt.
- Các màn hình tương ứng với prototype, đủ field, không cần thiết kế lại.
- README mô tả đúng cách startup và reset dữ liệu test an toàn. Không tuyên bố đã tích hợp phần cứng.

## 13. Chỉ dẫn dành cho AI coding agent

1. Đọc toàn bộ tài liệu này và file prototype được cung cấp; đối chiếu từng field và luồng thao tác.
2. Nếu repository đã có source, đọc cấu trúc và giữ công nghệ/convention hiện tại nếu tương thích. Nếu repository trống, khởi tạo theo mục 3.
3. Triển khai tuần tự theo checklist. Ưu tiên code đơn giản, chạy được local, có type/validation/transaction. Không tạo abstractions nặng chỉ để theo pattern.
4. Mọi dữ liệu nghiệp vụ cuối cùng được đọc/ghi qua API thật; không copy LocalStorage mock sang bản production.
5. Không thực hiện kết nối thiết bị thật, fingerprint template hoặc scheduler. Không truy cập dịch vụ bên ngoài bằng mật khẩu/IP nhập.
6. Chỉ dùng synthetic seed. Không commit secret hoặc file dữ liệu cá nhân.
7. Sau mỗi phase chạy build/test phù hợp và sửa lỗi. Nếu môi trường không hỗ trợ bước nào, báo rõ chưa kiểm thử; không khẳng định pass.
8. Sau khi hoàn thành bàn giao source code, migration, docker-compose, README setup, kết quả test và danh sách giả định/hạn chế. Chưa cần deploy production.

**Kết quả cuối:** một ứng dụng MVP với 5 module, API .NET thật, ReactJS thật, PostgreSQL chạy Docker và dữ liệu đồng bộ giả lập có thể kiểm chứng từ đầu đến cuối.
