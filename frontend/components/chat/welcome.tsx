import { Database, ArrowDownLeft } from "lucide-react";
import { Button } from "@/components/ui/button";
import { type ChatState } from "@/hooks/use-chat";

const suggestions = [
  {
    title: "Hỏi quy trình bệnh viện",
    text: "Quy trình bàn giao ca có những bước nào?",
  },
  {
    title: "Tra cứu phiếu BHYT",
    text: "Lấy các phiếu trong BV_PhieuThuBHYT có giới tính nữ từ ngày 14/12/2026 đến ngày 15/12/2026",
  },
  {
    title: "Tìm vật tư trong kho",
    text: "Lấy dữ liệu bảng InventoryLine có số lượng ít nhất 20",
  },
  {
    title: "Xem trước một lượt xóa",
    text: "Xóa phiếu trong bảng BV_PhieuThuBHYT nếu GioiTinh = N'Nữ' và Ngay >= '14/12/2026' và Ngay <= '15/12/2026'",
  },
];
export function Welcome({ chat }: { chat: ChatState }) {
  const { suggest } = chat;
  return (
    <section className="chat-welcome">
      <span className="chat-welcome-mark">
        <Database size={27} strokeWidth={1.75} />
      </span>
      <h1>Bạn muốn xem dữ liệu nào?</h1>
      <p>Hỏi quy trình bệnh viện hoặc tra cứu SQL Server test.</p>
      <div className="mt-5 flex flex-wrap justify-center gap-2">
        {suggestions.map((sample) => (
          <Button
            key={sample.title}
            variant="outline"
            size="sm"
            onClick={() => suggest(sample.text)}
          >
            {sample.title}
            <ArrowDownLeft />
          </Button>
        ))}
      </div>
    </section>
  );
}
