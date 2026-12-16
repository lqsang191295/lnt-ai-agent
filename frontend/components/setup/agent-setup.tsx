import { TeamStep } from "@/components/setup/team-step";
import { ArrowLeft, ArrowRight, Check, Layers3 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Card } from "@/components/ui/card";
import { Progress } from "@/components/ui/progress";
import { type Setup } from "@/types/setup";
import { steps } from "@/components/setup/steps";
import { useSetupForm } from "@/hooks/use-setup-form";
import { ModelStep } from "@/components/setup/model-step";
import { PromptStep } from "@/components/setup/prompt-step";
import { NotesStep } from "@/components/setup/notes-step";
import { SqlStep } from "@/components/setup/sql-step";
import { ReviewStep } from "@/components/setup/review-step";

export function AgentSetup({
  initial,
  onSaved,
  onCancel,
}: {
  initial: Setup;
  onSaved: (saved: Setup) => void;
  onCancel?: () => void;
}) {
  const form = useSetupForm(initial, onSaved);
  const { step, busy, changeStep, furthest, modelValid, advance, canAdvance } = form;
  const current = steps[step];
  return (
    <div className="app-shell setup-shell">
      <aside className="sidebar">
        <div className="brand">
          <span className="brand-icon">
            <Layers3 size={23} />
          </span>
          <span>
            LNT Agent<small>Công cụ nội bộ</small>
          </span>
        </div>
        <nav aria-label="Các bước cấu hình" className="step-nav">
          {steps.map(({ title, detail, icon: Icon }, index) => (
            <Button
              variant="ghost"
              key={title}
              type="button"
              aria-label={title}
              title={title}
              disabled={busy || index > furthest}
              aria-current={index === step ? "step" : undefined}
              onClick={() => changeStep(index)}
            >
              <span className="step-indicator">
                {index < furthest && index !== step ? (
                  <>
                    <Check className="max-[651px]:hidden" size={16} />
                    <Icon className="min-[651px]:hidden" size={16} />
                  </>
                ) : (
                  <Icon size={16} />
                )}
              </span>
              <span>
                {title}
                <small>{detail}</small>
              </span>
            </Button>
          ))}
        </nav>
        <div className="environment">
          <span className="status-dot" /> SQL Server test
        </div>
      </aside>
      <main>
        <div className="content setup-content">
          <header className="page-header">
            <div>
              <h1>{initial.ready ? "Cấu hình agent" : "Thiết lập agent"}</h1>
              <p>Kiểm tra mô hình và nguồn dữ liệu trước khi vận hành.</p>
            </div>
            {onCancel && (
              <div className="flex shrink-0 items-center gap-2">
                <Button type="button" variant="outline" disabled={busy} onClick={onCancel}>
                  Hủy chỉnh sửa
                </Button>
                <Button type="button" disabled={busy || !modelValid} onClick={() => advance(true)}>
                  Lưu
                </Button>
              </div>
            )}
          </header>
          <div className="setup-progress">
            <span>
              Bước {step + 1} / {steps.length}
            </span>
            <Progress
              className="flex-1"
              value={((step + 1) / steps.length) * 100}
              aria-label="Tiến độ thiết lập"
            />
          </div>
          <Card className="setup-card" role="region" aria-labelledby="setup-step">
            <div className="section-heading">
              <span className="section-icon">
                <current.icon size={21} />
              </span>
              <div>
                <h2 id="setup-step">{current.title}</h2>
                <p>{current.detail}</p>
              </div>
            </div>
            {step === 0 && <ModelStep form={form} />}
            {step === 1 && <PromptStep form={form} />}
            {step === 2 && <NotesStep form={form} />}
            {step === 3 && <SqlStep form={form} />}
            {step === 4 && <TeamStep form={form} />}
            {step === 5 && <ReviewStep form={form} />}
            <div className="setup-actions">
              <Button
                variant="outline"
                type="button"
                disabled={step === 0 || busy}
                onClick={() => changeStep(step - 1)}
              >
                <ArrowLeft size={16} /> Quay lại
              </Button>
              <Button type="button" disabled={!canAdvance || busy} onClick={() => advance(step === 5)}>
                {busy
                  ? "Đang kiểm tra…"
                  : step === 0 || step === 3
                    ? "Kiểm tra và tiếp tục"
                    : step === 5
                      ? "Lưu và vào app"
                      : "Tiếp tục"}
                {!busy && <ArrowRight size={16} />}
              </Button>
            </div>
          </Card>
        </div>
      </main>
    </div>
  );
}
