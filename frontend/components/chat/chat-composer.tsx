import { Button } from "@/components/ui/button";
import { Textarea } from "@/components/ui/textarea";
import { ArrowUp, ChevronDown, LoaderCircle } from "lucide-react";
import { type Setup } from "@/types/setup";
import { type ChatState } from "@/hooks/use-chat";
import { ModelPicker } from "@/components/chat/model-picker";

export function ChatComposer({ chat, setup }: { chat: ChatState; setup: Setup }) {
  const { send, composer, value, setValue, model, setChosen, busy, turns } = chat;
  return (
    <div className="chat-bottom">
      <form className="chat-composer" onSubmit={send}>
        <Textarea
          ref={composer}
          value={value}
          onChange={(event) => setValue(event.target.value)}
          rows={2}
          aria-label="Nội dung yêu cầu"
          placeholder="Nhắn tin, hỏi quy trình hoặc tra cứu dữ liệu…"
          maxLength={1000}
          onKeyDown={(event) => {
            if (event.key === "Enter" && !event.shiftKey && !event.nativeEvent.isComposing) {
              event.preventDefault();
              void send();
            }
          }}
        />
        <div className="flex items-center justify-between gap-2">
          <div className="flex min-w-0 items-center gap-1">
            <ModelPicker
              key={setup.revision}
              setup={setup}
              model={model}
              disabled={Boolean(busy)}
              onChange={(next) => setChosen({ model: next, revision: setup.revision })}
            >
              <span className="truncate">{model.model}</span>
              <ChevronDown />
            </ModelPicker>
          </div>
          <Button
            type="submit"
            size="icon"
            aria-label="Gửi yêu cầu"
            disabled={Boolean(busy) || !value.trim()}
          >
            {busy && turns.some((turn) => turn.id === busy && !turn.reply) ? (
              <LoaderCircle className="animate-spin" />
            ) : (
              <ArrowUp />
            )}
          </Button>
        </div>
      </form>
    </div>
  );
}
