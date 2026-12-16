import { Textarea } from "@/components/ui/textarea";
import { type SetupForm } from "@/hooks/use-setup-form";

export function PromptStep({ form }: { form: SetupForm }) {
  const { draft, busy, updatePrompt } = form;
  return (
    <div className="setup-fields prompt-fields">
      <Textarea
        aria-label="System prompt"
        value={draft.prompt}
        disabled={busy}
        onChange={(event) => updatePrompt(event.target.value)}
      />
      <p className="field-hint">
        {draft.prompt.length.toLocaleString("vi-VN")} ký tự · Prompt và hội thoại cần vừa với cửa sổ ngữ
        cảnh của model.
      </p>
    </div>
  );
}
