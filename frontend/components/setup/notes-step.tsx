import { FileText, Trash2, Upload } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Textarea } from "@/components/ui/textarea";
import { type SetupForm } from "@/hooks/use-setup-form";

export function NotesStep({ form }: { form: SetupForm }) {
  const { draft, upload, removeNote, addNote, note, setNote, noteName, setNoteName, documentsSize } =
    form;
  return (
    <div className="setup-fields note-fields">
      <p className="field-hint">Thêm ghi chú ngắn tại đây. Tải tài liệu đầy đủ trong Kho quy trình.</p>
      <label className="upload-zone">
        <Upload size={20} />
        <span>Chọn tệp .txt hoặc .md</span>
        <Input type="file" aria-label="Tải tài liệu" accept=".txt,.md" multiple onChange={upload} />
      </label>
      {draft.documents.length > 0 && (
        <ul className="document-list">
          {draft.documents.map((document, index) => (
            <li key={index}>
              <FileText size={17} />
              <span>
                {document.name}
                <small>{document.text.length} ký tự</small>
              </span>
              <Button
                type="button"
                variant="ghost"
                size="icon"
                className="ml-auto"
                aria-label={`Bỏ ${document.name}`}
                onClick={() => removeNote(index)}
              >
                <Trash2 size={16} />
              </Button>
            </li>
          ))}
        </ul>
      )}
      <label className="note-name">
        Tên ghi chú
        <Input value={noteName} maxLength={120} onChange={(event) => setNoteName(event.target.value)} />
      </label>
      <label className="note-text">
        Nội dung ghi chú
        <Textarea
          rows={4}
          value={note}
          maxLength={3000}
          onChange={(event) => setNote(event.target.value)}
        />
      </label>
      <div className="note-controls">
        <Button type="button" variant="outline" disabled={!note.trim()} onClick={addNote}>
          Thêm ghi chú
        </Button>
        <span className="field-hint">{documentsSize.toLocaleString("vi-VN")} / 3.000 ký tự</span>
      </div>
    </div>
  );
}
