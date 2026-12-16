# LNT Agent · MVP quản lý dữ liệu kho

Next.js cung cấp giao diện tiếng Việt tại `http://127.0.0.1:3080`. ASP.NET Core truy cập SQL Server LocalDB tại máy qua `Microsoft.Data.SqlClient`. Dữ liệu mẫu gồm sáu dòng vật tư thuộc ba phiếu kho và sáu phiếu trong bảng test `dbo.BV_PhieuThuBHYT`.

## Cấu trúc frontend

[app/page.tsx](frontend/app/page.tsx) kiểm tra trạng thái thiết lập và chuyển giữa màn hình cấu hình với vùng chat. Các component gọi hook để quản lý trạng thái. Hook sử dụng các hàm trong `api/` để giao tiếp với backend.

| Thư mục | Nội dung |
| --- | --- |
| [app](frontend/app) | Trang chính, layout và CSS toàn cục của Next.js. |
| [components](frontend/components) | Giao diện theo chức năng trong `chat`, `setup`, `knowledge`, `activity`, `history`. Các bảng và khung dùng chung nằm ở `shared`, các thành phần shadcn nằm ở `ui`. |
| [hooks](frontend/hooks) | Trạng thái, sự kiện và vòng đời của từng chức năng. |
| [api](frontend/api) | [client.ts](frontend/api/client.ts) gửi HTTP và xử lý lỗi. Các file còn lại định nghĩa endpoint, tham số, kiểu phản hồi và xử lý luồng dữ liệu. |
| [types](frontend/types) | Các kiểu TypeScript dùng chung cho cấu hình, chat, tài liệu và dữ liệu SQL. |
| [lib](frontend/lib) | Danh sách nhà cung cấp model, định dạng dữ liệu và tiện ích giao diện. |

Ví dụ, để sửa cách hiển thị câu trả lời, xem [chat-turn.tsx](frontend/components/chat/chat-turn.tsx). Để sửa cách ghép các đoạn văn bản đang nhận, xem [use-chat.ts](frontend/hooks/use-chat.ts) và [api/chat.ts](frontend/api/chat.ts).

## Cấu trúc backend

[Program.cs](backend/Program.cs) khởi tạo API cấu hình, MCP server và agent runtime. Khi thêm chức năng, chọn thư mục theo phần cần thay đổi.

| Thư mục | Nội dung |
| --- | --- |
| [Api](backend/Api) | Các nhóm endpoint, middleware và Swagger. Xem [AgentRuntime.cs](backend/Api/AgentRuntime.cs) để tìm nhóm API và [AgentConfiguration.cs](backend/Api/AgentConfiguration.cs) để xem API đọc và lưu cấu hình. |
| [Agent](backend/Agent) | Phân tích yêu cầu, đối chiếu quy trình, tạo bản xem trước và theo dõi hoạt động. |
| [Routing](backend/Routing) | `RouterAgent.cs` gọi LLM chọn Agent đang bật theo tên và mô tả nhiệm vụ. |
| [Models](backend/Models) | Các nhà cung cấp AI, xử lý streaming và đăng ký dịch vụ model. |
| [RAG](backend/RAG) | Trích xuất tài liệu, tạo embedding, lập chỉ mục, tìm đoạn liên quan và trả lời kèm nguồn. |
| [MCP](backend/MCP) | Máy chủ MCP, client và các công cụ SQL. |
| [Data](backend/Data) | Nguồn dữ liệu, lời gọi stored procedure, kiểu dữ liệu tra cứu và lịch sử. |
| [Configuration](backend/Configuration) | Kiểm tra và lưu cấu hình agent, đọc chuỗi kết nối từ Web.config. |
| [Infrastructure](backend/Infrastructure) | Đo thời gian và xử lý lỗi dùng chung. |

## Chạy trên Windows

Cần .NET 10 SDK, Node.js 20.9 trở lên, SQL Server Express LocalDB và `sqlcmd`. Chạy các lệnh từ thư mục dự án.

```powershell
SqlLocalDB create LntAgentMvp
SqlLocalDB start LntAgentMvp
sqlcmd -S '(localdb)\LntAgentMvp' -E -b -f 65001 -i database/setup.sql
sqlcmd -S '(localdb)\LntAgentMvp' -E -b -f 65001 -i database/knowledge.sql
```

`setup.sql` tạo DB mẫu `LntAgentMvp` và nạp dữ liệu khi tạo bảng lần đầu. `knowledge.sql` tạo DB riêng cho kho quy trình. Chạy lại cả hai script khi nâng cấp để cài hoặc cập nhật stored procedure. Các script giữ dữ liệu và lịch sử hiện có.

### Chuỗi kết nối SQL Server

Sửa mục `<connectionStrings>` trong [backend/Web.config](backend/Web.config). Mục `Mvp` dùng cho SQL Server test, lịch sử xóa và khôi phục. Mục `Knowledge` dùng cho kho tài liệu RAG. Để thêm nguồn vào bước **SQL Server · MCP**, thêm mục có tên dạng `SqlTestSources:BenhVienTest` và chạy `database/setup.sql` trên nguồn đó. Nguồn test cần database `LntAgentMvp`.

Với chuỗi kết nối có mật khẩu, đặt các mục cần ghi đè trong `backend/Web.Local.config` với cùng cấu trúc XML. Git bỏ qua tệp này. Các biến môi trường hiện có như `ConnectionStrings__Mvp`, `ConnectionStrings__Knowledge` và `SqlTestSources__BenhVienTest` vẫn có thể ghi đè cấu hình tệp. Khởi động lại backend sau khi chỉnh.

### Mô hình tiếng Việt cục bộ

Nếu đã cài Qwen và llama.cpp ở đường dẫn mặc định, mở `run-model.cmd` ở thư mục dự án và giữ cửa sổ chạy trong lúc dùng model. Đợi [trạng thái Qwen](http://127.0.0.1:8091/health) báo `ok` rồi lưu cấu hình. Khi chạy backend bằng F5, bạn vẫn cần mở Qwen riêng.

MVP dùng Qwen3 1.7B với llama.cpp. Tải bản Windows CPU x64 của [llama.cpp](https://github.com/ggml-org/llama.cpp/releases) và tệp [Qwen3-1.7B-Q8_0.gguf](https://huggingface.co/Qwen/Qwen3-1.7B-GGUF). Trên máy phát triển hiện tại, hai thành phần đã được đặt trong `%LOCALAPPDATA%\LntAgentMvp\llm`. Mở một terminal và chạy dòng dưới đây. Nếu lưu ở thư mục khác, đổi hai đường dẫn tương ứng.

```powershell
$llmDir = Join-Path $env:LOCALAPPDATA 'LntAgentMvp\llm'
& (Join-Path $llmDir 'llama\llama-server.exe') -m (Join-Path $llmDir 'Qwen3-1.7B-Q8_0.gguf') --alias lnt-qwen --host 127.0.0.1 --port 8091 --ctx-size 4096 --parallel 1 --threads 4 --n-gpu-layers 0 --reasoning off --no-ui --cors-origins http://127.0.0.1:8091 --no-cors-credentials
```

Màn hình thiết lập mặc định điền `http://127.0.0.1:8091/` và `lnt-qwen`. Có thể chọn model cục bộ tương thích OpenAI Chat Completions hoặc nhập API key và model ID của OpenAI, Gemini hay Anthropic.

### Đo thời gian xử lý

Chat trực tiếp dùng `POST /api/chat` với `Accept: application/x-ndjson`. Mỗi dòng chứa `delta`, kết thúc bằng `done` và `continuationId` nếu chạm giới hạn. Khi đã bắt đầu truyền, lỗi được gửi bằng dòng `error`. Khi viết tiếp, gửi lại câu hỏi và model ban đầu kèm `continuationId`. Backend giữ câu hỏi và tối đa 1.800 ký tự cuối trong RAM tối đa 20 phút. Đổi cấu hình hoặc khởi động lại backend sẽ làm phiên này hết hiệu lực. Kết quả từ kho quy trình và công cụ SQL vẫn dùng JSON đầy đủ.

Trong Cấu hình → Mô hình, Max Tokens mặc định là 1.024 cho mỗi lượt chat trực tiếp. Log `model.chat` ghi `firstTokenMs` kể từ lúc bắt đầu gọi model trả lời, chưa tính thời gian phân loại. `finishReason` cho biết model dừng bình thường hay đã chạm giới hạn.

Backend ghi mỗi bước vào `%LOCALAPPDATA%\LntAgentMvp\logs\timing-yyyy-MM-dd.jsonl` theo ngày UTC. Mỗi yêu cầu có một `traceId` tương ứng với header `X-Trace-Id`. Dòng `total` đã bao gồm các bước con. Hai lượt kiểm tra model và SQL khi lưu chạy song song, mỗi lượt có mã riêng.

```powershell
$log = Join-Path $env:LOCALAPPDATA "LntAgentMvp\logs\timing-$([DateTime]::UtcNow.ToString('yyyy-MM-dd')).jsonl"
Get-Content $log -Tail 20 -Wait | ForEach-Object { $_ | ConvertFrom-Json } | Format-Table traceId,stage,status,elapsedMs,promptMs,generationMs,otherMs
```

`elapsedMs` là thời gian backend đo được. Nếu model trả số liệu, `promptMs` là thời gian đọc đầu vào, `generationMs` là thời gian sinh câu trả lời. Phần còn lại `otherMs` có thể bao gồm chờ đến lượt, truyền dữ liệu và xử lý HTTP. Khi bị hủy hoặc hết giờ, model có thể chưa gửi số liệu. File chỉ ghi thông tin đo lường, không ghi nội dung chat. Các file cũ được giữ lại cho đến khi bạn xóa.

### API và giao diện

Để chạy API trên Windows, mở `run-backend.cmd` bằng File Explorer hoặc chạy lệnh dưới đây trong PowerShell từ thư mục dự án.

```powershell
.\run-backend.cmd
```

Script ưu tiên SDK .NET 10 đã cài tại `%LOCALAPPDATA%\LntAgentMvp\dotnet`. Script và Visual Studio cùng khởi động ba dịch vụ trên loopback.

| Cổng | Dịch vụ |
| --- | --- |
| 5080 | API đọc và lưu cấu hình. [Swagger cấu hình](http://127.0.0.1:5080/swagger) |
| 5083 | Agent Runtime xử lý chat, tra quy trình RAG, gọi model và gọi MCP. [Swagger Agent Runtime](http://127.0.0.1:5083/swagger) |
| 5084 | SQL MCP Server thực hiện thao tác trên SQL Server qua stored procedure. Chỉ runtime biết khóa truy cập của phiên chạy. |

Để mở và debug, dùng **Open a project or solution** trong Visual Studio 2026 và chọn `LntAgent.slnx` ở thư mục gốc. Nếu Visual Studio báo thiếu thành phần, mở **Visual Studio Installer → Modify**, chọn **ASP.NET and web development** và kiểm tra **.NET 10 SDK**. Có thể dùng **Import configuration** trong Installer để chọn `.vsconfig` của dự án. [Yêu cầu phiên bản .NET và Visual Studio](https://learn.microsoft.com/en-us/dotnet/core/install/windows#net-versions-and-visual-studio)

Mở terminal khác để chạy giao diện.

```powershell
cd frontend
npm ci
npm run dev
```

## Thử luồng xóa và khôi phục

Mở [Swagger Agent Runtime](http://127.0.0.1:5083/swagger), chọn **Try it out** ở `POST /api/chat` để tra cứu một phiếu mẫu. Swagger điền sẵn header `X-Lnt-Action` với giá trị `inventory` cho các lệnh POST.

```json
{ "request": "Xem thông tin phiếu kho PN101" }
```

Trong chat, nhập câu lệnh tiếng Việt như `Lấy toàn bộ dữ liệu của bảng InventoryLine có số lượng ít nhất 20`. Chat tự phân biệt yêu cầu tra cứu và xóa. Cột và điều kiện đã áp dụng được hiển thị cùng kết quả, 50 dòng mỗi trang. Model nhận tên bảng, cột, câu yêu cầu và ngữ cảnh đã cấu hình. Các dòng kết quả được trả trực tiếp từ backend đến giao diện. Yêu cầu xóa luôn hiện bản xem trước và nút xác nhận riêng.

Bộ chọn model trong ô chat liệt kê các model đã cấu hình và các model mà dịch vụ cục bộ cung cấp. Bạn cũng có thể nhập trực tiếp model ID để dùng trong chat. Với model online, nhà cung cấp cần được kết nối API một lần, sau đó các model dùng chung thông tin kết nối của nhà cung cấp đó. Model trong **Cấu hình agent** là lựa chọn mặc định khi mở app.

Mặc định có thể tra cứu `dbo.InventoryLine` và `dbo.BV_PhieuThuBHYT`. Để mở thêm bảng test, DBA thêm tên schema và tên bảng vào `dbo.AgentReadableTable` trên nguồn đó. Sau đó thêm tên đầy đủ vào biến `AgentReadTables` (danh sách phân cách bằng dấu phẩy) và khởi động lại backend. Bảng cần có khóa chính để phân trang. Procedure tra cứu kiểm tra bảng và cột rồi truyền giá trị lọc qua tham số.

Lần đầu vào app, hoàn thành sáu bước **Mô hình**, **System prompt**, **Ghi chú nghiệp vụ** (tùy chọn), **SQL Server · MCP**, **Đội Agent** và **Kiểm tra và lưu**. API lưu JSON dạng văn bản tại `LntAgentKnowledge.dbo.AgentConfiguration.SettingsJson`, bao gồm API key đã lưu. Khi nâng cấp, chạy `database/knowledge.sql` rồi khởi động lại ứng dụng trên máy cũ để chuyển cấu hình đã mã hóa sang JSON. Bản cũ cần khóa trong `%LOCALAPPDATA%\LntAgentMvp\setup\keys` cho lần chuyển đổi đầu tiên. Khi chọn model online, câu nhập, prompt và ghi chú được gửi tới nhà cung cấp đã chọn. Câu có kết quả RAG nội bộ yêu cầu model Local.

Bước SQL Server cho phép chọn và kiểm tra nguồn test qua công cụ MCP tích hợp. MCP gọi stored procedure để đọc dữ liệu. Khi người dùng xác nhận, stored procedure kiểm tra phiên bản dòng, ghi lịch sử và xóa trong cùng một giao dịch SQL. Khôi phục cũng dùng stored procedure với giao dịch riêng.

Để thử xóa, trước hết lập chỉ mục một quy trình **test** nêu rõ trường hợp được phép xóa, bảng, điều kiện và yêu cầu xác nhận. Runtime tra RAG trước khi model chọn công cụ. Agent chỉ đưa bản xem trước khi model trích được nguồn hỗ trợ. Công cụ xóa thật chỉ được gọi từ thao tác xác nhận trên giao diện.

1. Mở [Chat dữ liệu](http://127.0.0.1:3080) và nhập `Xóa phiếu trong bảng BV_PhieuThuBHYT nếu GioiTinh = N'Nữ' và Ngay >= '14/12/2026' và Ngay <= '15/12/2026'`.
2. Chọn **Gửi yêu cầu**. Nếu dữ liệu mẫu đã được nạp, bản xem trước liệt kê ba phiếu `BHYT-102`, `BHYT-104` và `BHYT-105`.
3. Kiểm tra danh sách và chọn **Xác nhận xóa 3 dòng**. Lượt xóa xuất hiện trong **Lịch sử thao tác**.
4. Chọn **Khôi phục dòng** cho một phiếu. Sau đó chọn **Khôi phục cả lượt** để trả lại các dòng còn lại.

Với bảng `BV_PhieuThuBHYT`, có thể lọc `GioiTinh` bằng `=` và lọc `Ngay` bằng `=`, `>=`, `<=`, `>`, `<` hoặc “từ ngày … đến ngày …” (dạng `Ngày từ 14/12/2026 đến 15/12/2026`). Nối điều kiện bằng `AND`, `&` hoặc “và”. Bộ lọc theo ngày tính hết ngày đối với `<=` và hỗ trợ `dd/MM/yyyy` hoặc `yyyy-MM-dd`. Backend dùng truy vấn tham số cho các cột này và hiển thị bộ lọc đã áp dụng. Để thử theo mã phiếu kho, nhập `PN101` hoặc mô tả như “Phiếu PN101 nhập nhầm, xóa giúp tôi nhé”.

**Hoạt động agent** hiển thị các mốc đọc yêu cầu, đọc qua MCP, chờ xác nhận và kết quả trong phiên backend hiện tại.

## Phân loại câu hỏi

Trong **Cấu hình → Đội Agent**, chọn Router để sửa prompt phân loại hoặc chỉ định model. Chọn một Agent để sửa tên, nhiệm vụ, prompt bổ sung, model và quyền. Ví dụ, thêm Agent Nhân sự với mô tả “Phụ trách nghỉ phép, hợp đồng lao động và tuyển dụng”, chọn **Phân quyền → Chỉ tài liệu được chọn**, đánh dấu các quy trình nhân sự rồi lưu. Mô tả cụ thể giúp Router phân biệt các nhiệm vụ gần nhau.

- `POST /api/chat` nhận `request`, `modelId` và `continuationId` tùy chọn. Router dùng prompt riêng, câu hỏi, tên và mô tả các Agent đang bật. Mỗi câu mới cần thêm một lượt LLM. Khi Router chọn `clarify`, ứng dụng hỏi lại. Viết tiếp dùng Agent và model của phiên cũ.
- Mặc định có Chat, Quy trình và Dữ liệu. Cấu hình `Team` nằm trong JSON chung ở SQL Server. Backend tự bổ sung đội mặc định khi đọc cấu hình cũ. Chạy `database/knowledge.sql` để cập nhật thủ tục `AgentKnowledgeReadPassages` trên máy khác trước khi nâng cấp.
- Agent nhận System prompt chung và prompt riêng. Không cấp RAG hoặc MCP thì Agent trò chuyện trực tiếp. RAG giới hạn theo mã tài liệu trước khi xếp hạng. Ghi chú nghiệp vụ là ngữ cảnh chung, không chịu bộ lọc tài liệu. Dùng Local cho tài liệu nội bộ.
- Cấp MCP yêu cầu chọn nguồn RAG. Agent đọc cấu trúc bảng và chỉ được gọi các công cụ đã cấp để đọc, đếm hoặc xem trước xóa. Khi thiếu căn cứ từ quy trình, Agent vẫn có thể đọc hoặc đếm, nhưng không được tạo bản xem trước xóa. LLM không được tự xác nhận xóa hoặc khôi phục.
- Mặc định Router và Agent theo model trong chat. Khi ghim model online, cần đồng ý gửi yêu cầu ra ngoài kể cả khi đang chat bằng Local. Router online sẽ nhận cả tên và mô tả nhiệm vụ. Không nhập dữ liệu bệnh nhân vào dịch vụ ngoài.
- Xem Agent và model trên câu trả lời, các bước trong **Hoạt động agent** và thời gian phân loại tại `model.route` trong log.

## Tra cứu quy trình bằng RAG

1. Khởi động model chat cục bộ và chạy `run-embedding.cmd` ở một terminal khác. Script dùng [BGE-M3 GGUF](https://huggingface.co/gpustack/bge-m3-GGUF) với tệp `bge-m3-Q4_K_M.gguf` trong `%LOCALAPPDATA%\LntAgentMvp\llm`.
2. Mở **Kho quy trình**, tải PDF có văn bản, DOCX, TXT hoặc Markdown tối đa 8 MB. Bấm **Xử lý tài liệu** và đợi trạng thái **Sẵn sàng**.
3. Chọn model chat **Local** và hỏi trực tiếp về quy trình trong tài liệu. Bấm vào nguồn để xem đoạn đã dùng và tải tệp gốc.
4. Dùng **Phiên bản mới** khi quy trình thay đổi. Backend giữ phiên bản đang tra cứu cho đến khi phiên bản mới được lập chỉ mục thành công.

SQL Server lưu tệp gốc, mã băm, phiên bản, vị trí của đoạn, trạng thái và vector trong database `LntAgentKnowledge`. Cùng nội dung và cấu hình embedding thì dùng lại vector đã lưu. Backend cache vector câu hỏi tối đa 10 phút. Mỗi lần trả lời lấy lại các đoạn từ phiên bản tài liệu hiện hành. Để đổi máy SQL Server của kho quy trình, chỉnh kết nối `Knowledge` và chạy `database/knowledge.sql` trên máy đó.

Để dùng **Ollama** làm dịch vụ embedding, tải bằng `ollama pull bge-m3`, rồi đặt ba biến dưới đây trong terminal chạy backend. Model chat có thể tiếp tục dùng llama.cpp hoặc đổi sang Ollama qua cấu hình model cục bộ.

```powershell
$env:Knowledge__EmbeddingProtocol = 'ollama'
$env:Knowledge__EmbeddingUrl = 'http://127.0.0.1:11434/'
$env:Knowledge__EmbeddingModel = 'bge-m3'
.\run-backend.cmd
```

Khi đổi dịch vụ hoặc tên model embedding, bấm **Kiểm tra chỉ mục** để lập chỉ mục lại các tài liệu đang dùng. Chỉ mục được chọn theo cấu hình embedding hiện tại. PDF scan cần OCR trước khi tải. Kho quy trình cung cấp đoạn trích cho model chat cục bộ.

Để dùng model chat từ **Ollama**, chạy model trong Ollama rồi lưu địa chỉ `http://127.0.0.1:11434/` và tên model trong **Cấu hình agent → Mô hình → Local**. Với model từ **Hugging Face**, chọn bản GGUF tương thích với llama.cpp và chạy như ví dụ Qwen ở trên. Bộ chọn trong chat đọc danh sách model do dịch vụ cục bộ công bố.

Phiên xem trước có hiệu lực trong năm phút. Khi xác nhận, backend đối chiếu danh sách dòng và phiên bản dữ liệu trước khi xóa thật. Lịch sử lưu giá trị các dòng tại thời điểm xóa, thời điểm, người vận hành và kết quả khôi phục. Nếu khóa dòng đã tồn tại trong kho, backend báo xung đột và hoàn tác cả thao tác khôi phục.

MVP dùng tài khoản vận hành cấu hình sẵn, mặc định hiển thị là **Người vận hành**. Có thể đặt biến môi trường PowerShell `$env:AuditActor = 'Tên muốn hiển thị'` trước khi khởi động backend. Cả API và giao diện lắng nghe trên `127.0.0.1` để chạy thử một người dùng tại máy.
