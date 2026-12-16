import { type Library } from "@/types/knowledge";
import { request, api } from "@/api/client";

export const getLibrary = (signal?: AbortSignal) => api<Library>("/knowledge", { signal });
export const documentUrl = (versionId: string) => `/api/knowledge/files/${versionId}`;
async function mutate(path: string, body?: FormData) {
  await request(`/knowledge${path}`, { method: "POST", headers: { "X-Lnt-Action": "inventory" }, body });
}
export function uploadDocument(file: File, documentId: string | null) {
  const form = new FormData();
  form.set("file", file);
  if (documentId) form.set("documentId", documentId);
  return mutate("/upload", form);
}
export const indexDocument = (versionId: string) => mutate(`/versions/${versionId}/index`);
export const removeDocument = (id: string) => mutate(`/${id}/remove`);
