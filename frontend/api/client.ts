
export async function request(path: string, options?: RequestInit) {
  const response = await fetch(`/api${path}`, { cache: "no-store", ...options });
  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    throw new Error(problem?.detail ?? "Không thể kết nối với backend. Kiểm tra dịch vụ rồi thử lại.");
  }
  return response;
}
export async function api<T>(path: string, options?: RequestInit): Promise<T> {
  return (await request(path, options)).json();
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
