import { useState, type ChangeEvent, useEffect, useRef } from "react";
import { toast } from "sonner";
import { type KnowledgeFile, type Library } from "@/types/knowledge";
import { errorText } from "@/api/client";
import { getLibrary, uploadDocument, indexDocument, removeDocument } from "@/api/knowledge";

export function useKnowledge() {
  const [open, setOpen] = useState(false);
  const [library, setLibrary] = useState<Library>();
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  const [remove, setRemove] = useState<KnowledgeFile>();
  const fileInput = useRef<HTMLInputElement>(null);
  const replacement = useRef<string | null>(null);

  useEffect(() => {
    if (!open) return;
    const controller = new AbortController();
    let pending = false;
    async function refresh() {
      if (pending) return;
      pending = true;
      try {
        setLibrary(await getLibrary(controller.signal));
      } catch (error) {
        if (!controller.signal.aborted) setError(errorText(error));
      } finally {
        pending = false;
      }
    }
    void refresh();
    const timer = setInterval(refresh, 2000);
    return () => {
      controller.abort();
      clearInterval(timer);
    };
  }, [open]);

  function selectFile(documentId: string | null) {
    replacement.current = documentId;
    fileInput.current?.click();
  }

  async function update(action: () => Promise<void>, message: string) {
    setBusy(true);
    setError("");
    try {
      await action();
      toast.success(message);
      setLibrary(await getLibrary());
    } catch (error) {
      toast.error(errorText(error));
    } finally {
      setBusy(false);
    }
  }

  function upload(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0];
    event.target.value = "";
    if (!file) return;
    if (file.size > 8 * 1024 * 1024) {
      toast.error("Tệp vượt quá 8 MB. Hãy tách tài liệu rồi tải lại.");
      return;
    }
    const documentId = replacement.current;
    void update(() => uploadDocument(file, documentId), "Đã tải tài liệu lên.");
  }
  function index(versionId: string) {
    return update(() => indexDocument(versionId), "Đã gửi yêu cầu xử lý tài liệu.");
  }
  function confirmRemove() {
    if (!remove) return;
    const id = remove.id;
    setRemove(undefined);
    void update(() => removeDocument(id), "Đã gỡ tài liệu.");
  }
  function toggle(next: boolean) {
    if (next) setError("");
    setOpen(next);
  }
  return {
    open,
    toggle,
    library,
    error,
    busy,
    remove,
    setRemove,
    fileInput,
    selectFile,
    upload,
    index,
    confirmRemove,
  };
}
