import { useState, type ReactNode } from "react";
import { FolderArchive, CalendarClock, Inbox, Timer, Cookie, Volume2, Palette, Database, FileText, FileCode, Copy, Check, CheckCircle2 } from "lucide-react";
import { Badge, Btn, Card, PageHeader, Segmented, Toggle } from "./ui";

export type Theme = "system" | "light" | "dark";

function Row({ icon, title, desc, children }: { icon: ReactNode; title: string; desc?: ReactNode; children: ReactNode }) {
  return (
    <Card className="flex items-center gap-4 px-4 py-3.5">
      <span className="shrink-0 text-foreground">{icon}</span>
      <div className="min-w-0 flex-1"><div className="text-[13px] font-medium">{title}</div>{desc && <div className="text-[12px] text-muted-foreground">{desc}</div>}</div>
      <div className="shrink-0">{children}</div>
    </Card>
  );
}
function Section({ title, children }: { title: string; children: ReactNode }) {
  return <section className="mt-6"><h2 className="mb-2 text-[14px] font-semibold">{title}</h2><div className="space-y-1">{children}</div></section>;
}
function Num({ v, set, label }: { v: number; set: (n: number) => void; label: string }) {
  return <input aria-label={label} value={v} onChange={(e) => set(Number(e.target.value.replace(/\D/g, "")) || 0)} className="mono h-8 w-16 rounded-md border border-input bg-card px-2 text-right text-[13px] outline-hidden focus:border-b-2 focus:border-b-primary" />;
}
function PathCopy({ p }: { p: string }) {
  const [ok, setOk] = useState(false);
  return (
    <div className="flex items-center gap-2">
      <code className="mono rounded bg-secondary px-2 py-1 text-[12px]">{p}</code>
      <button type="button" aria-label={`Copiar ${p}`} onClick={() => { void navigator.clipboard?.writeText(p); setOk(true); setTimeout(() => setOk(false), 1200); }} className="rounded p-1.5 text-muted-foreground hover:bg-accent">{ok ? <Check size={14} /> : <Copy size={14} />}</button>
    </div>
  );
}

export function Config({ theme, setTheme }: { theme: Theme; setTheme: (t: Theme) => void }) {
  const [dias, setDias] = useState("30");
  const [incluir, setIncluir] = useState(true);
  const [min, setMin] = useState(3);
  const [max, setMax] = useState(7);
  const [cookie, setCookie] = useState(true);
  const [som, setSom] = useState(true);
  const [saved, setSaved] = useState(false);

  return (
    <div className="mx-auto max-w-[860px] pb-10">
      <PageHeader title="Configurações" />
      {saved && (
        <div className="flex items-center gap-2 rounded-lg border border-success/40 bg-success-soft px-4 py-2.5 text-[13px]">
          <CheckCircle2 size={16} className="text-success" /><span className="font-semibold">Configurações salvas</span><span className="text-muted-foreground">As alterações serão aplicadas no próximo lote.</span>
        </div>
      )}
      <Section title="Triagem Offline & Cache">
        <Row icon={<FolderArchive size={18} />} title="Base pública padrão" desc="Simples.zip ou .parquet da Receita Federal">
          <div className="flex items-center gap-2"><code className="mono text-[12px] text-muted-foreground">C:\DadosRFB\Simples.zip</code><Btn>Procurar</Btn></div>
        </Row>
        <Row icon={<CalendarClock size={18} />} title="Validade do cache local" desc="Após esse prazo a empresa volta para a fila do WebView2">
          <Segmented value={dias} onChange={setDias} options={[{ v: "30", l: "30 dias" }, { v: "60", l: "60 dias" }, { v: "90", l: "90 dias" }]} />
        </Row>
        <Row icon={<Inbox size={18} />} title="Incluir CNPJs não encontrados na base mensal na fila do WebView2" desc="Recomendado para empresas abertas após a data de corte">
          <Toggle on={incluir} onChange={setIncluir} label="Incluir não encontrados" />
        </Row>
      </Section>
      <Section title="Motor WebView2 & Anti-Bloqueio">
        <Row icon={<Timer size={18} />} title="Cadência entre consultas" desc="Pausa mínima e pausa máxima com jitter aleatório (segundos)">
          <div className="flex items-center gap-2 text-[12px] text-muted-foreground">Mín. <Num v={min} set={setMin} label="Pausa mínima" /> Máx. <Num v={max} set={setMax} label="Pausa máxima" /></div>
        </Row>
        <Row icon={<Cookie size={18} />} title="Limpeza automática de cookie entre consultas" desc={<>Remove <span className="mono">.AspNetCore.Mvc.CookieTempDataProvider</span> (previne HTTP 431)</>}>
          <Toggle on={cookie} onChange={setCookie} label="Limpeza de cookie" />
        </Row>
        <Row icon={<Volume2 size={18} />} title="Alerta sonoro discreto ao detectar hCaptcha" desc="Modo Copiloto">
          <Toggle on={som} onChange={setSom} label="Alerta sonoro" />
        </Row>
      </Section>
      <Section title="Aparência">
        <Row icon={<Palette size={18} />} title="Tema do aplicativo" desc="Escolha o tema exibido pelo Simnac">
          <Segmented value={theme} onChange={setTheme} options={[{ v: "system", l: "Padrão do Windows" }, { v: "light", l: "Claro" }, { v: "dark", l: "Escuro" }]} />
        </Row>
      </Section>
      <Section title="Armazenamento Local e Scripts Externos">
        <Row icon={<Database size={18} />} title="Banco SQLite"><PathCopy p="%LOCALAPPDATA%\Simnac\simnac.db" /></Row>
        <Row icon={<FileText size={18} />} title="Logs diários"><PathCopy p="%LOCALAPPDATA%\Simnac\logs\" /></Row>
        <Row icon={<FileCode size={18} />} title="Scripts externos desacoplados" desc={<Badge tone="success">Carregados em runtime</Badge>}>
          <div className="space-y-1"><PathCopy p="scripts\receita_simples.js" /><PathCopy p="scripts\selectors.json" /></div>
        </Row>
      </Section>
      <div className="mt-6 flex justify-end"><Btn variant="accent" onClick={() => { setSaved(true); setTimeout(() => setSaved(false), 3000); window.scrollTo({ top: 0 }); }}>Salvar Configurações</Btn></div>
    </div>
  );
}
