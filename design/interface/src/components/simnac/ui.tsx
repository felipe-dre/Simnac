import type { ReactNode } from "react";
import { cn } from "@/lib/utils";

export function Card({ className, children }: { className?: string; children: ReactNode }) {
  return <div className={cn("rounded-lg border border-border bg-card", className)}>{children}</div>;
}

export function Btn({
  children, onClick, variant = "secondary", className, disabled,
}: { children: ReactNode; onClick?: () => void; variant?: "accent" | "secondary" | "ghost"; className?: string; disabled?: boolean }) {
  const v = {
    accent: "bg-primary text-primary-foreground border-primary hover:opacity-90",
    secondary: "bg-card text-foreground border-border hover:bg-accent",
    ghost: "border-transparent text-foreground hover:bg-accent",
  }[variant];
  return (
    <button type="button" disabled={disabled} onClick={onClick}
      className={cn("inline-flex h-8 shrink-0 items-center gap-1.5 whitespace-nowrap rounded-md border px-3 text-[13px] font-medium transition-colors disabled:opacity-50", v, className)}>
      {children}
    </button>
  );
}

export type Tone = "success" | "info" | "warning" | "danger" | "neutral";
export function Badge({ tone, children }: { tone: Tone; children: ReactNode }) {
  const t = {
    success: "bg-success-soft text-success",
    info: "bg-info-soft text-primary",
    warning: "bg-warning-soft text-warning",
    danger: "bg-danger-soft text-destructive",
    neutral: "bg-neutral-soft text-muted-foreground",
  }[tone];
  return <span className={cn("inline-flex items-center whitespace-nowrap rounded px-1.5 py-0.5 text-[11px] font-semibold", t)}>{children}</span>;
}

export function Toggle({ on, onChange, label }: { on: boolean; onChange: (v: boolean) => void; label: string }) {
  return (
    <button type="button" role="switch" aria-checked={on} aria-label={label} onClick={() => onChange(!on)}
      className="flex items-center gap-2 text-[13px]">
      <span className="w-12 text-right text-muted-foreground">{on ? "Ativado" : "Desativado"}</span>
      <span className={cn("relative h-5 w-10 rounded-full border transition-colors", on ? "border-primary bg-primary" : "border-muted-foreground bg-transparent")}>
        <span className={cn("absolute top-1/2 h-3 w-3 -translate-y-1/2 rounded-full transition-all", on ? "left-[22px] bg-primary-foreground" : "left-[3px] bg-muted-foreground")} />
      </span>
    </button>
  );
}

export function PageHeader({ title, subtitle, actions }: { title: string; subtitle?: ReactNode; actions?: ReactNode }) {
  return (
    <div className="mb-5 flex items-end justify-between gap-4">
      <div className="min-w-0">
        <h1 className="text-[26px] font-semibold tracking-tight">{title}</h1>
        {subtitle && <p className="mt-0.5 text-[13px] text-muted-foreground">{subtitle}</p>}
      </div>
      {actions && <div className="flex shrink-0 gap-2">{actions}</div>}
    </div>
  );
}

export function Segmented<T extends string>({ value, options, onChange }: { value: T; options: { v: T; l: string }[]; onChange: (v: T) => void }) {
  return (
    <div className="inline-flex rounded-md border border-border bg-secondary p-0.5">
      {options.map((o) => (
        <button key={o.v} type="button" onClick={() => onChange(o.v)}
          className={cn("rounded px-3 py-1 text-[12px] font-medium", value === o.v ? "bg-card text-foreground shadow-xs" : "text-muted-foreground hover:text-foreground")}>
          {o.l}
        </button>
      ))}
    </div>
  );
}
