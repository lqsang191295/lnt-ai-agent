import { useState, useEffect } from "react";
import { type Provider, type Setup, type ModelChoice } from "@/types/setup";
import { listModels } from "@/api/chat";

export function useModelPicker(setup: Setup, model: ModelChoice) {
  const [open, setOpen] = useState(false);
  const [catalog, setCatalog] = useState<ModelChoice[]>(setup.models);
  const [provider, setProvider] = useState(model.provider);
  const [name, setName] = useState(model.model);
  const available = new Set<Provider>(["local", ...setup.models.map((item) => item.provider)]);
  const choices = catalog.filter((item) => item.provider === provider);
  const valid =
    /^[A-Za-z0-9][A-Za-z0-9._:/-]{0,149}$/.test(name.trim()) &&
    (provider !== "gemini" || !name.includes("/"));

  useEffect(() => {
    if (!open) return;
    const controller = new AbortController();
    listModels(controller.signal)
      .then(setCatalog)
      .catch(() => {});
    return () => controller.abort();
  }, [open]);
  function toggle(next: boolean) {
    if (next) {
      setProvider(model.provider);
      setName(model.model);
    }
    setOpen(next);
  }
  function chooseProvider(next: Provider) {
    setProvider(next);
    setName(catalog.find((item) => item.provider === next)?.model ?? "");
  }
  return { open, toggle, provider, chooseProvider, name, setName, available, choices, valid };
}
