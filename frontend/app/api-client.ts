export async function api<T>(path: string, options?: RequestInit): Promise<T> {
  const response = await fetch(`/api${path}`, { cache: "no-store", ...options });
  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    throw new Error(problem?.detail ?? "Không thể kết nối với backend. Kiểm tra dịch vụ rồi thử lại.");
  }
  return response.json();
}

export function post<T>(path: string, body?: object) {
  return api<T>(path, {
    method: "POST",
    headers: { "X-Lnt-Action": "inventory", "Content-Type": "application/json" },
    body: body ? JSON.stringify(body) : undefined,
  });
}

export function errorText(error: unknown) {
  return error instanceof Error ? error.message : "Thao tác chưa hoàn tất. Hãy thử lại.";
}

export async function streamChat<T>(body: object, onText: (text: string) => void, signal: AbortSignal) {
  const response = await fetch("/api/chat", {
    method: "POST",
    headers: { "X-Lnt-Action": "inventory", "Content-Type": "application/json", Accept: "application/x-ndjson" },
    body: JSON.stringify(body),
    signal,
  });
  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    throw new Error(problem?.detail ?? "Không thể kết nối với agent.");
  }
  if (!response.headers.get("content-type")?.includes("application/x-ndjson")) {
    return (await response.json()) as T;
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
        if (event.done) return { kind: "chat" as const, answer, continuationId: event.continuationId as string | null };
      }
    }
  } finally {
    await reader.cancel().catch(() => {});
  }
}
