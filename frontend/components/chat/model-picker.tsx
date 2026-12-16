import { Bot, Check } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { type ReactNode } from "react";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  DialogTrigger,
} from "@/components/ui/dialog";
import { type Provider, type Setup, type ModelChoice } from "@/types/setup";
import { modelProviders } from "@/lib/models";
import { useModelPicker } from "@/hooks/use-model-picker";

export function ModelPicker({
  setup,
  model,
  onChange,
  disabled,
  children,
}: {
  setup: Setup;
  model: ModelChoice;
  onChange: (model: ModelChoice) => void;
  disabled: boolean;
  children: ReactNode;
}) {
  const { open, toggle, provider, chooseProvider, name, setName, available, choices, valid } =
    useModelPicker(setup, model);
  return (
    <Dialog open={open} onOpenChange={toggle}>
      <DialogTrigger asChild>
        <Button
          type="button"
          variant="ghost"
          size="sm"
          className="max-w-[80%] justify-start px-2"
          aria-label={`Chọn model, hiện tại ${model.model}`}
          disabled={disabled}
        >
          {children}
        </Button>
      </DialogTrigger>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Chọn model cho chat</DialogTitle>
          <DialogDescription>
            Chọn trong danh sách hoặc nhập model ID. Lựa chọn áp dụng cho các yêu cầu tiếp theo.
          </DialogDescription>
        </DialogHeader>
        <form
          className="grid gap-4"
          onSubmit={(event) => {
            event.preventDefault();
            event.stopPropagation();
            if (!valid) return;
            onChange({ id: `${provider}|${name.trim()}`, provider, model: name.trim() });
            toggle(false);
          }}
        >
          <div className="grid gap-2">
            <Label htmlFor="chat-provider">Nhà cung cấp</Label>
            <Select value={provider} onValueChange={chooseProvider}>
              <SelectTrigger id="chat-provider" className="w-full">
                <SelectValue />
              </SelectTrigger>
              <SelectContent>
                {Object.entries(modelProviders).map(([id, label]) => (
                  <SelectItem key={id} value={id} disabled={!available.has(id as Provider)}>
                    {label}
                    {available.has(id as Provider) ? "" : " · chưa kết nối API"}
                  </SelectItem>
                ))}
              </SelectContent>
            </Select>
          </div>
          <div className="grid gap-2">
            <Label htmlFor="chat-model-id">Model ID</Label>
            <Input
              id="chat-model-id"
              value={name}
              onChange={(event) => setName(event.target.value)}
              placeholder="Nhập model ID"
              maxLength={150}
              autoComplete="off"
            />
            {choices.length > 0 && (
              <div className="max-h-36 overflow-y-auto rounded-lg border p-1">
                {choices.map((item) => (
                  <Button
                    type="button"
                    variant="ghost"
                    size="sm"
                    key={item.id}
                    onClick={() => setName(item.model)}
                    className="w-full justify-start"
                    aria-pressed={item.model === name}
                  >
                    <Bot />
                    <span className="truncate">{item.model}</span>
                    {item.model === name && <Check className="ml-auto" />}
                  </Button>
                ))}
              </div>
            )}
          </div>
          <DialogFooter>
            <Button type="submit" disabled={!valid}>
              Dùng model này
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
