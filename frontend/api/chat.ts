import { type ModelChoice } from "@/types/setup";
import { type ReadResult } from "@/types/inventory";
import { type ActivityEntry, type Reply, type ChatRequest } from "@/types/chat";
import { request, api } from "@/api/client";

export const listModels = (signal: AbortSignal) => api<ModelChoice[]>("/chat/models", { signal });
export const readPage = (id: string, page: number) => api<ReadResult>(`/chat/${id}?page=${page}`);
export const getActivity = (signal: AbortSignal) => api<ActivityEntry[]>("/activity", { signal });

export async function streamChat(
  body: ChatRequest,
  onText: (text: string) => void,
  signal: AbortSignal,
  onAgent: (id: string, model: string) => void,
): Promise<Reply> {
  const response = await request("/chat", {
    method: "POST",
    headers: {
      "X-Lnt-Action": "inventory",
      "Content-Type": "application/json",
      Accept: "application/x-ndjson",
    },
    body: JSON.stringify(body),
    signal,
  });
  const agent = response.headers.get("X-Agent-Id");
  if (agent) onAgent(agent, response.headers.get("X-Agent-Model") ?? body.modelId);
  if (!response.headers.get("content-type")?.includes("application/x-ndjson")) {
    return (await response.json()) as Reply;
  }
  if (!response.body) throw new Error("Không nhận được nội dung từ model.");
  const reader = response.body.pipeThrough(new TextDecoderStream()).getReader();
  let buffer = "";
  let answer = "";
  try {
    while (true) {
      const { value, done } = await reader.read();
      if (done) throw new Error("Kết nối bị ngắt trước khi model trả lời xong.");
      buffer += value;
      const lines = buffer.split("\n");
      buffer = lines.pop()!;
      for (const line of lines) {
        if (!line.trim()) continue;
        const event = JSON.parse(line);
        if (event.error) throw new Error(event.error);
        if (event.delta) {
          answer += event.delta;
          onText(answer);
        }
        if (event.done)
          return {
            kind: "chat" as const,
            answer,
            continuationId: event.continuationId as string | null,
          };
      }
    }
  } finally {
    await reader.cancel().catch(() => {});
  }
}
