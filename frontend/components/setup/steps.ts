import { Bot, Database, FileText, Settings2, ShieldCheck, Network } from "lucide-react";

export const steps = [
  { title: "Mô hình", detail: "Chọn dịch vụ xử lý yêu cầu", icon: Bot },
  { title: "System prompt", detail: "Đặt vai trò và quy ước nghiệp vụ", icon: Settings2 },
  { title: "Ghi chú nghiệp vụ", detail: "Bổ sung ngữ cảnh ngắn cho agent", icon: FileText },
  { title: "SQL Server · MCP", detail: "Kiểm tra công cụ đọc dữ liệu", icon: Database },
  { title: "Đội Agent", detail: "Phân công nhiệm vụ và cấp quyền", icon: Network },
  { title: "Kiểm tra và lưu", detail: "Xác nhận quy trình vận hành", icon: ShieldCheck },
];
