# LNT Agent · MVP quản lý dữ liệu kho

Next.js cung cấp giao diện tiếng Việt tại `http://127.0.0.1:3080`. ASP.NET Core truy cập SQL Server LocalDB tại máy qua `Microsoft.Data.SqlClient`. Dữ liệu mẫu gồm sáu dòng vật tư thuộc ba phiếu `PN101`, `PN102` và `PN103`.

## Chạy trên Windows

Cần .NET 10 SDK, Node.js 20.9 trở lên, SQL Server Express LocalDB và `sqlcmd`. Chạy các lệnh từ thư mục dự án.

```powershell
SqlLocalDB create LntAgentMvp
SqlLocalDB start LntAgentMvp
sqlcmd -S '(localdb)\LntAgentMvp' -E -b -f 65001 -i database/setup.sql
```

Script tạo DB mẫu `LntAgentMvp` và nạp dữ liệu khi tạo bảng lần đầu. Có thể chạy lại để kiểm tra cài đặt mà giữ lịch sử và trạng thái hiện tại.

### Mô hình tiếng Việt cục bộ

MVP dùng Qwen3 1.7B với llama.cpp. Tải bản Windows CPU x64 của [llama.cpp](https://github.com/ggml-org/llama.cpp/releases) và tệp [Qwen3-1.7B-Q8_0.gguf](https://huggingface.co/Qwen/Qwen3-1.7B-GGUF). Trên máy phát triển hiện tại, hai thành phần đã được đặt trong `%LOCALAPPDATA%\LntAgentMvp\llm`. Mở một terminal và chạy dòng dưới đây. Nếu lưu ở thư mục khác, đổi hai đường dẫn tương ứng.

```powershell
$llmDir = Join-Path $env:LOCALAPPDATA 'LntAgentMvp\llm'
& (Join-Path $llmDir 'llama\llama-server.exe') -m (Join-Path $llmDir 'Qwen3-1.7B-Q8_0.gguf') --alias lnt-qwen --host 127.0.0.1 --port 8091 --ctx-size 2048 --parallel 1 --threads 4 --n-gpu-layers 0 --reasoning off --no-ui --cors-origins http://127.0.0.1:8091 --no-cors-credentials
```

Backend mặc định gọi `http://127.0.0.1:8091/` với tên mô hình `lnt-qwen`. Có thể đổi cổng và tên mô hình qua biến môi trường `Llm__BaseUrl` và `Llm__Model` trước khi chạy backend.

### API và giao diện

Mở hai terminal khác. Terminal thứ nhất chạy API.

```powershell
dotnet run --project backend/LntAgent.Api.csproj
```

Trên máy phát triển hiện tại, SDK .NET 10 đã được cài tại `%LOCALAPPDATA%\LntAgentMvp\dotnet`. Nếu lệnh `dotnet` mặc định trỏ tới SDK cũ, dùng lệnh dưới đây.

```powershell
& (Join-Path $env:LOCALAPPDATA 'LntAgentMvp\dotnet\dotnet.exe') run --project backend/LntAgent.Api.csproj
```

Terminal thứ hai chạy giao diện.

```powershell
cd frontend
npm ci
npm run dev
```

## Thử luồng xóa và khôi phục

1. Mở [Quản lý dữ liệu kho](http://127.0.0.1:3080) và nhập `Phiếu PN101 nhập nhầm, xóa giúp tôi nhé` hoặc `PN101`.
2. Chọn **Xem trước**. Nếu cả ba dòng mẫu còn trong kho, giao diện liệt kê ba dòng.
3. Kiểm tra danh sách và chọn **Xác nhận xóa 3 dòng**. Lượt xóa xuất hiện trong **Lịch sử thao tác**.
4. Chọn **Khôi phục dòng** cho một vật tư. Sau đó chọn **Khôi phục cả lượt** để trả lại các dòng còn lại.

Backend lấy đúng một mã phiếu xuất hiện trong câu nhập. Với câu tiếng Việt, mô hình cục bộ phân loại xem người dùng có yêu cầu xóa cả phiếu hay không. Mô hình chỉ nhận câu nhập và hướng dẫn phân loại. Bạn vẫn có thể nhập riêng mã phiếu để xem trước khi dịch vụ mô hình tạm dừng.

Phiên xem trước có hiệu lực trong năm phút. Khi xác nhận, backend đối chiếu danh sách dòng và phiên bản dữ liệu trước khi xóa thật. Lịch sử lưu giá trị các dòng tại thời điểm xóa, thời điểm, người vận hành và kết quả khôi phục. Nếu khóa dòng đã tồn tại trong kho, backend báo xung đột và hoàn tác cả thao tác khôi phục.

MVP dùng tài khoản vận hành cấu hình sẵn, mặc định hiển thị là **Người vận hành**. Có thể đặt biến môi trường PowerShell `$env:AuditActor = 'Tên muốn hiển thị'` trước khi khởi động backend. Cả API và giao diện lắng nghe trên `127.0.0.1` để chạy thử một người dùng tại máy.
