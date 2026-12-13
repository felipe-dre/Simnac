import { createFileRoute } from "@tanstack/react-router";
import { useEffect, useState } from "react";
import { LayoutDashboard, Filter, Globe, Database, Settings, Menu, Minus, Square, X, Moon, Sun } from "lucide-react";
import { cn } from "@/lib/utils";
import { Dashboard } from "@/components/simnac/Dashboard";
import { Triagem } from "@/components/simnac/Triagem";
import { Motor } from "@/components/simnac/Motor";
import { Cache } from "@/components/simnac/Cache";
import { Config, type Theme } from "@/components/simnac/Config";

export const Route = createFileRoute("/")({
  head: () => ({
    meta: [
      { title: "Simnac — Simples Nacional e IBS/CBS em lote" },
      { name: "description", content: "Protótipo do Simnac: consulta em lote do Simples Nacional e do Regime Regular de IBS/CBS." },
      { property: "og:title", content: "Simnac — Simples Nacional e IBS/CBS em lote" },
      { property: "og:description", content: "Protótipo do Simnac: consulta em lote do Simples Nacional e do Regime Regular de IBS/CBS." },
      { property: "og:type", content: "website" },
      { name: "twitter:card", content: "summary_large_image" },
    ],
  }),
  component: Index,
});

type Screen = "dashboard" | "triagem" | "motor" | "cache" | "config";
const nav: { id: Screen; label: string; icon: typeof Globe; badge?: string }[] = [
  { id: "dashboard", label: "Dashboard", icon: LayoutDashboard },
  { id: "triagem", label: "Triagem Offline", icon: Filter },
  { id: "motor", label: "Motor WebView2", icon: Globe, badge: "184" },
  { id: "cache", label: "Cache Local", icon: Database },
];

function Logo() {
  return <svg viewBox="0 0 16 16" className="h-4 w-4"><rect width="16" height="16" rx="3.5" fill="var(--primary)" /><path d="M11 5.2C10.3 4.5 9.3 4.2 8.2 4.2c-1.6 0-2.8.8-2.8 2.1 0 2.8 5.4 1.6 5.4 4.2 0 1.2-1.2 2-2.9 2-1.2 0-2.3-.4-3-1.2" stroke="var(--primary-foreground)" strokeWidth="1.5" fill="none" strokeLinecap="round" /></svg>;
}

function NavItem({ active, compact, onClick, icon: Icon, label, badge }: { active: boolean; compact: boolean; onClick: () => void; icon: typeof Globe; label: string; badge?: string }) {
  return (
    <button type="button" title={label} onClick={onClick}
      className={cn("relative flex h-9 w-full items-center gap-3 rounded-md px-3 text-[13px] transition-colors", active ? "bg-sidebar-accent font-medium" : "hover:bg-sidebar-accent/60")}>
      {active && <span className="absolute left-0 top-1/2 h-4 w-[3px] -translate-y-1/2 rounded-full bg-primary" />}
      <Icon size={16} className="shrink-0" />
      {!compact && <span className="flex-1 truncate text-left">{label}</span>}
      {badge && (compact ? <span className="absolute right-1.5 top-1.5 h-2 w-2 rounded-full bg-primary" /> : <span className="mono rounded-full bg-primary px-1.5 text-[11px] font-semibold text-primary-foreground">{badge}</span>)}
    </button>
  );
}

function Index() {
  const [screen, setScreen] = useState<Screen>("dashboard");
  const [compact, setCompact] = useState(false);
  const [theme, setTheme] = useState<Theme>("light");
  const [sysDark, setSysDark] = useState(false);

  useEffect(() => {
    const m = window.matchMedia("(prefers-color-scheme: dark)");
    setSysDark(m.matches);
    const h = (e: MediaQueryListEvent) => setSysDark(e.matches);
    m.addEventListener("change", h);
    return () => m.removeEventListener("change", h);
  }, []);
  const dark = theme === "dark" || (theme === "system" && sysDark);

  return (
    <div className={cn("flex h-screen flex-col overflow-hidden bg-background text-foreground", dark && "dark")}>
      <div className="flex h-9 shrink-0 select-none items-center bg-titlebar text-[12px]">
        <div className="flex items-center gap-2.5 pl-3"><Logo /><span>Simnac</span></div>
        <div className="ml-auto flex h-full items-center">
          <button type="button" aria-label={dark ? "Tema claro" : "Tema escuro"} onClick={() => setTheme(dark ? "light" : "dark")} className="flex h-full w-11 items-center justify-center hover:bg-accent">{dark ? <Sun size={14} /> : <Moon size={14} />}</button>
          <span className="flex h-full w-[46px] items-center justify-center hover:bg-accent"><Minus size={14} /></span>
          <span className="flex h-full w-[46px] items-center justify-center hover:bg-accent"><Square size={11} /></span>
          <span className="flex h-full w-[46px] items-center justify-center hover:bg-destructive hover:text-destructive-foreground"><X size={15} /></span>
        </div>
      </div>
      <div className="flex min-h-0 flex-1">
        <aside className={cn("flex shrink-0 flex-col bg-sidebar px-1.5 pb-2 transition-[width]", compact ? "w-12" : "w-60")}>
          <button type="button" aria-label="Recolher menu" onClick={() => setCompact(!compact)} className="mb-1 flex h-9 w-9 items-center justify-center rounded-md hover:bg-sidebar-accent"><Menu size={16} /></button>
          <nav className="space-y-0.5">{nav.map((n) => <NavItem key={n.id} {...n} compact={compact} active={screen === n.id} onClick={() => setScreen(n.id)} />)}</nav>
          <div className="mt-auto space-y-2">
            <NavItem icon={Settings} label="Configurações" compact={compact} active={screen === "config"} onClick={() => setScreen("config")} />
            {!compact && (
              <div className="border-t border-sidebar-border px-3 pt-2 text-[11px] text-muted-foreground">
                <div className="flex items-center gap-1.5"><span className="h-2 w-2 rounded-full bg-success" />SQLite + DuckDB prontos</div>
                <div className="mono mt-0.5 pl-3.5">v1.0 Unpackaged</div>
              </div>
            )}
          </div>
        </aside>
        <main className="min-w-0 flex-1 overflow-auto rounded-tl-lg border-l border-t border-border bg-background p-6" style={{ background: "color-mix(in oklab, var(--background) 92%, var(--card))" }}>
          {screen === "dashboard" && <Dashboard go={setScreen} />}
          {screen === "triagem" && <Triagem go={() => setScreen("motor")} />}
          {screen === "motor" && <Motor />}
          {screen === "cache" && <Cache />}
          {screen === "config" && <Config theme={theme} setTheme={setTheme} />}
        </main>
      </div>
    </div>
  );
}
