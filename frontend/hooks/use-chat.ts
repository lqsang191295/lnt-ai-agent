import { useState, useEffect, useRef, type FormEvent } from "react";
import { toast } from "sonner";
import { type Setup, type ModelChoice } from "@/types/setup";
import { type Preview } from "@/types/inventory";
import { type ChatRead, type Turn } from "@/types/chat";
import { targetName } from "@/lib/format";
import { errorText } from "@/api/client";
import { readPage, streamChat } from "@/api/chat";
import { confirmPreview, cancelPreview } from "@/api/inventory";

export function useChat(
  setup: Setup,
  busy: string | null,
  setBusy: (value: string | null) => void,
  onDeleted: () => Promise<void>,
) {
  const [value, setValue] = useState("");
  const [chosen, setChosen] = useState<{
    model: ModelChoice;
    revision: string | null;
  }>();
  const model = chosen?.revision === setup.revision && chosen ? chosen.model : setup.models[0];
  const [turns, setTurns] = useState<Turn[]>([]);
  const viewport = useRef<HTMLDivElement>(null);
  const latestTurn = useRef<HTMLElement>(null);
  const composer = useRef<HTMLTextAreaElement>(null);
  const activeChat = useRef<AbortController | null>(null);
  useEffect(() => () => activeChat.current?.abort(), []);

  useEffect(() => {
    const scroller = viewport.current?.querySelector<HTMLElement>("[data-slot=scroll-area-viewport]");
    if (scroller && latestTurn.current) {
      const top = latestTurn.current.getBoundingClientRect().top - scroller.getBoundingClientRect().top;
      scroller.scrollTop += top - 16;
    }
  }, [turns.length]);
  function patchTurn(id: string, patch: Partial<Turn>) {
    setTurns((prior) => prior.map((turn) => (turn.id === id ? { ...turn, ...patch } : turn)));
  }

  async function send(event?: FormEvent) {
    event?.preventDefault();
    const request = value.trim();
    if (!request || busy) return;
    const id = crypto.randomUUID();
    const turn = { id, request, model };
    setTurns((prior) => [...prior, turn]);
    setValue("");
    await respond(turn);
  }

  async function respond(turn: Turn) {
    if (busy || activeChat.current) return;
    const { id, request, model } = turn;
    const previous = turn.reply?.kind === "chat" ? turn.reply : undefined;
    const prefix = previous?.answer ?? "";
    const controller = new AbortController();
    activeChat.current = controller;
    setBusy(id);
    patchTurn(id, { error: "" });
    let partial = "";
    const scroller = viewport.current?.querySelector<HTMLElement>("[data-slot=scroll-area-viewport]");
    try {
      const reply = await streamChat(
        {
          request,
          modelId: model.id,
          continuationId: previous?.continuationId,
        },
        (text) => {
          partial = text;
          const follow =
            scroller && scroller.scrollHeight - scroller.scrollTop - scroller.clientHeight < 80;
          patchTurn(id, { reply: { kind: "chat", answer: prefix + text } });
          if (follow)
            requestAnimationFrame(() => {
              scroller.scrollTop = scroller.scrollHeight;
            });
        },
        controller.signal,
        (agentId, actualModel) => {
          const agent = setup.team?.agents.find((a) => a.id === agentId);
          patchTurn(id, { agentLabel: [agent?.name ?? agentId, ...actualModel.split("|")].join(" · ") });
        },
      );
      patchTurn(id, {
        reply: reply.kind === "chat" ? { ...reply, answer: prefix + reply.answer } : reply,
      });
    } catch (error) {
      if (partial || previous) patchTurn(id, { error: errorText(error) });
      else patchTurn(id, { reply: { kind: "error", text: errorText(error) } });
    } finally {
      activeChat.current = null;
      setBusy(null);
    }
  }

  async function paginate(turn: Turn, reply: ChatRead, page: number) {
    setBusy(turn.id);
    patchTurn(turn.id, { error: "" });
    try {
      const result = await readPage(reply.id, page);
      patchTurn(turn.id, { reply: { ...reply, result } });
    } catch (error) {
      patchTurn(turn.id, { error: errorText(error) });
    } finally {
      setBusy(null);
    }
  }

  async function finishPreview(turn: Turn, preview: Preview, confirm: boolean) {
    setBusy(turn.id);
    patchTurn(turn.id, { error: "" });
    try {
      if (confirm) {
        const result = await confirmPreview(preview.previewId);
        patchTurn(turn.id, {
          reply: {
            kind: "notice",
            text: `Đã xóa ${result.deletedCount} dòng của ${targetName(preview)}. Bạn có thể khôi phục trong Lịch sử thao tác.`,
          },
        });
        toast.success(`Đã xóa ${result.deletedCount} dòng.`);
        await onDeleted();
      } else {
        await cancelPreview(preview.previewId);
        toast.info("Đã hủy bản xem trước.");
        patchTurn(turn.id, {
          reply: { kind: "notice", text: "Đã hủy bản xem trước." },
        });
      }
    } catch (error) {
      patchTurn(turn.id, { error: errorText(error) });
    } finally {
      setBusy(null);
    }
  }
  function suggest(text: string) {
    setValue(text);
    composer.current?.focus();
  }
  return {
    value,
    setValue,
    model,
    setChosen,
    turns,
    viewport,
    latestTurn,
    composer,
    send,
    respond,
    paginate,
    finishPreview,
    suggest,
    busy,
  };
}
export type ChatState = ReturnType<typeof useChat>;
