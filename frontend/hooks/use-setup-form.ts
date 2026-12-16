import { useState, type ChangeEvent } from "react";
import { toast } from "sonner";
import { type Provider, type Knowledge, type Setup } from "@/types/setup";
import { providers } from "@/lib/models";
import { errorText } from "@/api/client";
import { checkModelConnection, checkSqlConnection, saveSetup } from "@/api/setup";

export function useSetupForm(initial: Setup, onSaved: (saved: Setup) => void) {
  const [draft, setDraft] = useState(() => ({
    ...initial,
    maxTokens: initial.maxTokens ?? 1024,
    sqlSource: initial.sqlSources.some((source) => source.id === initial.sqlSource)
      ? initial.sqlSource
      : "default",
  }));
  const [step, setStep] = useState(0);
  const [furthest, setFurthest] = useState(initial.ready ? 5 : 0);
  const [key, setKey] = useState("");
  const [review, setReview] = useState(false);
  const [busy, setBusy] = useState(false);
  const [note, setNote] = useState("");
  const [noteName, setNoteName] = useState("");
  const documentsSize = draft.documents.reduce((sum, doc) => sum + doc.text.length, 0);

  const provider = providers.find((item) => item.id === draft.provider)!;
  const sql = draft.sqlSources.find((item) => item.id === draft.sqlSource)!;
  const canUseSavedKey =
    draft.provider !== "local" &&
    initial.ready &&
    initial.models.some((saved) => saved.provider === draft.provider);

  function changeModel(fields: Partial<Setup>) {
    setDraft((old) => ({ ...old, ...fields }));
    setFurthest(0);
    setReview(false);
  }

  function changeStep(next: number) {
    setStep(next);
  }

  function addDocuments(notes: Knowledge[]) {
    if (
      draft.documents.length + notes.length > 5 ||
      notes.some((doc) => !doc.text.trim()) ||
      documentsSize + notes.reduce((sum, doc) => sum + doc.text.length, 0) > 3000
    ) {
      toast.error("Thêm tối đa 5 ghi chú có nội dung, tổng cộng không quá 3.000 ký tự.");
      return false;
    }
    setDraft((old) => ({ ...old, documents: [...old.documents, ...notes] }));
    setReview(false);
    toast.success("Đã thêm ghi chú vào bản nháp.");
    return true;
  }

  async function upload(event: ChangeEvent<HTMLInputElement>) {
    const files = Array.from(event.target.files ?? []);
    event.target.value = "";
    if (files.length === 0) return;
    if (files.some((file) => !/\.(txt|md)$/i.test(file.name) || file.size > 12000)) {
      toast.error("Chọn tệp .txt hoặc .md có kích thước tối đa 12 KB.");
      return;
    }
    try {
      const notes = await Promise.all(
        files.map(async (file) => ({
          name: file.name.slice(0, 120),
          text: (await file.text()).trim(),
        })),
      );
      addDocuments(notes);
    } catch (error) {
      toast.error(errorText(error));
    }
  }

  async function advance(save = false) {
    if (save && (note.trim() || noteName.trim())) {
      changeStep(2);
      toast.error("Hãy thêm ghi chú đang soạn vào danh sách hoặc xóa nội dung nháp trước khi lưu.");
      return;
    }
    if (save && !draft.prompt.trim()) {
      changeStep(1);
      toast.error("System prompt không được để trống.");
      return;
    }
    setBusy(true);
    const data = { ...draft, apiKey: key, reviewConfirmed: initial.ready || review };
    try {
      const modelChanged =
        draft.provider !== initial.provider ||
        draft.model !== initial.model ||
        draft.localUrl !== initial.localUrl ||
        !!key.trim();
      const checkModel = save ? !initial.ready || modelChanged : step === 0;
      const checkSql = save ? !initial.ready || draft.sqlSource !== initial.sqlSource : step === 3;
      await Promise.all([
        checkModel && checkModelConnection(data),
        checkSql && checkSqlConnection(draft.sqlSource),
      ]);
      if (save) {
        onSaved(await saveSetup(data));
        toast.success("Đã lưu cấu hình agent.");
        return;
      }
      if (checkModel) toast.success("Đã kết nối với model.");
      if (checkSql) toast.success("Đã kết nối với SQL Server.");
      setFurthest(Math.max(furthest, step + 1));
      changeStep(step + 1);
    } catch (error) {
      const message = errorText(error);
      toast.error(save ? "Không thể lưu cấu hình" : "Kiểm tra kết nối thất bại", {
        description:
          message === "Kiểm tra prompt, tài liệu và xác nhận quy trình trước khi lưu." &&
          draft.prompt.length > 1500
            ? "Backend đang dùng giới hạn cũ. Hãy khởi động lại backend trong Visual Studio rồi bấm Lưu lại."
            : message,
        duration: 8000,
      });
    } finally {
      setBusy(false);
    }
  }

  const modelValid =
    Number.isInteger(draft.maxTokens) &&
    draft.maxTokens >= 64 &&
    draft.maxTokens <= 2048 &&
    !!draft.model.trim() &&
    (draft.provider === "local"
      ? !!draft.localUrl.trim()
      : draft.cloudConsent && (!!key.trim() || canUseSavedKey));
  const canAdvance =
    step === 0
      ? modelValid
      : step === 1
        ? !!draft.prompt.trim()
        : step === 2
          ? !note.trim()
          : step !== 5 || initial.ready || review;
  function chooseProvider(id: Provider) {
    const item = providers.find((provider) => provider.id === id)!;
    const previous = initial.models.find((saved) => saved.provider === id);
    setKey("");
    changeModel({ provider: id, model: previous?.model ?? item.model, cloudConsent: false });
  }
  function updateKey(value: string) {
    setKey(value);
    setFurthest(0);
    setReview(false);
  }
  function updatePrompt(prompt: string) {
    setDraft({ ...draft, prompt });
    setReview(false);
  }
  function updateSource(sqlSource: string) {
    setDraft({ ...draft, sqlSource });
    setFurthest(Math.min(furthest, 3));
    setReview(false);
  }
  function removeNote(index: number) {
    setDraft({ ...draft, documents: draft.documents.filter((_, item) => item !== index) });
    setReview(false);
  }
  function addNote() {
    if (addDocuments([{ name: noteName.trim() || "Ghi chú nghiệp vụ", text: note.trim() }])) {
      setNote("");
      setNoteName("");
    }
  }
  return {
    draft,
    step,
    furthest,
    apiKey: key,
    review,
    setReview,
    busy,
    note,
    setNote,
    noteName,
    setNoteName,
    documentsSize,
    provider,
    sql,
    canUseSavedKey,
    changeModel,
    changeStep,
    upload,
    advance,
    modelValid,
    canAdvance,
    chooseProvider,
    updateKey,
    updatePrompt,
    updateSource,
    updateTeam(team: Setup["team"]) {
      setDraft((old) => ({ ...old, team }));
      setReview(false);
    },
    removeNote,
    addNote,
    initial,
  };
}
export type SetupForm = ReturnType<typeof useSetupForm>;
