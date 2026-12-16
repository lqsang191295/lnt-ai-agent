import { Checkbox } from "@/components/ui/checkbox";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { RadioGroup, RadioGroupItem } from "@/components/ui/radio-group";
import { providers } from "@/lib/models";
import { type SetupForm } from "@/hooks/use-setup-form";

export function ModelStep({ form }: { form: SetupForm }) {
  const { draft, busy, chooseProvider, changeModel, apiKey, canUseSavedKey, updateKey, provider } = form;
  return (
    <div className="setup-fields model-fields">
      <fieldset>
        <legend>Nhà cung cấp mô hình</legend>
        <RadioGroup
          className="provider-picker"
          value={draft.provider}
          disabled={busy}
          onValueChange={chooseProvider}
        >
          {providers.map((item) => (
            <Label
              htmlFor={`setup-provider-${item.id}`}
              className={draft.provider === item.id ? "provider selected" : "provider"}
              key={item.id}
            >
              <RadioGroupItem id={`setup-provider-${item.id}`} value={item.id} />
              <span>
                <strong>{item.name}</strong>
                <small>{item.detail}</small>
              </span>
            </Label>
          ))}
        </RadioGroup>
      </fieldset>
      <label className="model-name">
        Model mặc định
        <Input
          value={draft.model}
          onChange={(event) => changeModel({ model: event.target.value })}
          disabled={busy}
          maxLength={150}
        />
      </label>
      <label className="model-limit">
        Max Tokens
        <Input
          type="number"
          min={64}
          max={2048}
          value={draft.maxTokens || ""}
          onChange={(event) => changeModel({ maxTokens: Number(event.target.value) })}
          disabled={busy}
        />
      </label>
      <p className="field-hint">
        Bạn có thể đổi model trong chat và đặt giới hạn từ 64 đến 2.048 token mỗi lượt.
      </p>
      {draft.provider === "local" ? (
        <label>
          Địa chỉ model cục bộ
          <Input
            value={draft.localUrl}
            onChange={(event) => changeModel({ localUrl: event.target.value })}
            disabled={busy}
            placeholder="http://127.0.0.1:8091/"
          />
        </label>
      ) : (
        <>
          <label>
            API key{" "}
            <Input
              type="password"
              value={apiKey}
              autoComplete="off"
              maxLength={500}
              placeholder={
                canUseSavedKey ? "Đã lưu · chỉ nhập nếu muốn đổi" : "Nhập API key của nhà cung cấp"
              }
              onChange={(event) => updateKey(event.target.value)}
              disabled={busy}
            />
          </label>
          <Label htmlFor="cloud-consent" className="check-label">
            <Checkbox
              id="cloud-consent"
              checked={draft.cloudConsent}
              disabled={busy}
              onCheckedChange={(checked) => changeModel({ cloudConsent: checked === true })}
            />
            <span>
              Tôi cho phép gửi câu yêu cầu, prompt và tài liệu mẫu tới {provider.name}. Tôi sẽ chỉ dùng
              dữ liệu mẫu.
            </span>
          </Label>
        </>
      )}
    </div>
  );
}
