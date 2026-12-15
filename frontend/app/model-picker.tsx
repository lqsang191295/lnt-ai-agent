"use client";

import { useEffect, useState, type ReactNode } from "react";
import { Bot, Check } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, DialogTrigger } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { api } from "./api-client";
import type { Setup } from "./setup";

export const modelProviders = { local: "Local", openai: "OpenAI", gemini: "Gemini", anthropic: "Claude" };
type Provider = keyof typeof modelProviders;
export type ModelChoice = { id: string; provider: Provider; model: string };

export function ModelPicker({ setup, model, onChange, disabled, children }: {
  setup: Setup; model: ModelChoice; onChange: (model: ModelChoice) => void; disabled: boolean; children: ReactNode;
}) {
  const [open, setOpen] = useState(false);
  const [catalog, setCatalog] = useState<ModelChoice[]>(setup.models);
  const [provider, setProvider] = useState(model.provider);
  const [name, setName] = useState(model.model);
  const available = new Set<Provider>(["local", ...setup.models.map((item) => item.provider)]);
  const choices = catalog.filter((item) => item.provider === provider);
  const valid = /^[A-Za-z0-9][A-Za-z0-9._:/-]{0,149}$/.test(name.trim()) &&
    (provider !== "gemini" || !name.includes("/"));

  useEffect(() => {
    if (!open) return;
    const controller = new AbortController();
    api<ModelChoice[]>("/chat/models", { signal: controller.signal }).then(setCatalog).catch(() => {});
    return () => controller.abort();
  }, [open]);

  return <Dialog open={open} onOpenChange={(next) => {
    if (next) { setProvider(model.provider); setName(model.model); }
    setOpen(next);
  }}>
    <DialogTrigger asChild>
      <Button type="button" variant="ghost" size="sm" className="max-w-[80%] justify-start px-2"
        aria-label={`Chọn model, hiện tại ${model.model}`} disabled={disabled}>{children}</Button>
    </DialogTrigger>
    <DialogContent>
      <DialogHeader>
        <DialogTitle>Chọn model cho chat</DialogTitle>
        <DialogDescription>Chọn trong danh sách hoặc nhập model ID. Lựa chọn áp dụng cho các yêu cầu tiếp theo.</DialogDescription>
      </DialogHeader>
      <form className="grid gap-4" onSubmit={(event) => {
        event.preventDefault();
        event.stopPropagation();
        if (!valid) return;
        onChange({ id: `${provider}|${name.trim()}`, provider, model: name.trim() });
        setOpen(false);
      }}>
        <div className="grid gap-2">
          <Label htmlFor="chat-provider">Nhà cung cấp</Label>
          <Select value={provider} onValueChange={(next: Provider) => {
            setProvider(next);
            setName(catalog.find((model) => model.provider === next)?.model ?? "");
          }}>
            <SelectTrigger id="chat-provider" className="w-full"><SelectValue /></SelectTrigger>
            <SelectContent>
              {Object.entries(modelProviders).map(([id, label]) =>
                <SelectItem key={id} value={id} disabled={!available.has(id as Provider)}>
                  {label}{available.has(id as Provider) ? "" : " · chưa kết nối API"}
                </SelectItem>)}
            </SelectContent>
          </Select>
        </div>
        <div className="grid gap-2">
          <Label htmlFor="chat-model-id">Model ID</Label>
          <Input id="chat-model-id" value={name} onChange={(event) => setName(event.target.value)}
            placeholder="Nhập model ID" maxLength={150} autoComplete="off" />
          {choices.length > 0 && <div className="max-h-36 overflow-y-auto rounded-lg border p-1">
            {choices.map((item) => <Button type="button" variant="ghost" size="sm" key={item.id}
              onClick={() => setName(item.model)} className="w-full justify-start" aria-pressed={item.model === name}>
              <Bot /><span className="truncate">{item.model}</span>{item.model === name && <Check className="ml-auto" />}
            </Button>)}
          </div>}
        </div>
        <DialogFooter><Button type="submit" disabled={!valid}>Dùng model này</Button></DialogFooter>
      </form>
    </DialogContent>
  </Dialog>;
}
