import { useState } from "react";
import { FileUp, FolderArchive, Play, ArrowRight, Check, Loader2, Info } from "lucide-react";
import { Btn, Card, PageHeader, Toggle } from "./ui";
import { cn } from "@/lib/utils";

const steps = ["Normalizando CNPJs como texto", "Cruzando DuckDB (50M+ registros)", "Consultando Cache SQLite"];

export function Triagem({ go }: { go: () => void }) {
  const [dias, setDias] = useState(30);
  const [enviar, setEnviar] = useState(true);
  const [step, setStep] = useState(-1);
  const [done, setDone] = useState(false);
  const running = step >= 0 && !done;

  const run = () => {
    setDone(false); setStep(0);
    [700, 1400].forEach((t, i) => setTimeout(() => setStep(i + 1), t));
    setTimeout(() => { setStep(3); setDone(true); }, 2100);
  };

  const res = [
    { l: "Válidos", v: "4.462" }, { l: "Duplicados removidos", v: "31" }, { l: "Inválidos", v: "7" },
    { l: "Descartados Offline", v: "2.980" }, { l: "Reaproveitados do Cache", v: "830" }, { l: "Fila Final WebView2", v: "690", hi: true },
  ];

  return (
    <div className="max-w-[1100px]">
      <PageHeader title="Importação e Triagem Offline"
        subtitle={<>Cruza o lote contra a base pública <span className="mono">Simples.zip</span> (&gt;50 milhões de linhas) via DuckDB e reaproveita consultas válidas do cache SQLite antes de enviar ao portal.</>} />
      <Card className="p-5">
        <h2 className="text-[15px] font-semibold">Seleção de Arquivos</h2>
        <div className="mt-3 grid grid-cols-2 gap-3">
          <div className="rounded-lg border border-dashed border-input bg-secondary p-4">
            <div className="text-[12px] font-medium text-muted-foreground">Arquivo do Lote (.csv, .txt, .xlsx)</div>
            <div className="mt-2 flex items-center gap-3">
              <FileUp className="shrink-0 text-primary" size={28} />
              <div className="min-w-0 flex-1"><div className="mono truncate text-[13px] font-semibold">Fornecedores_Dez2026.xlsx</div><div className="mono text-[12px] text-muted-foreground">4.500 linhas • arraste outro arquivo aqui</div></div>
              <Btn>Selecionar Lote</Btn>
            </div>
          </div>
          <div className="rounded-lg border border-border bg-secondary p-4">
            <div className="text-[12px] font-medium text-muted-foreground">Base Pública da Receita (Simples.zip ou .parquet)</div>
            <div className="mt-2 flex items-center gap-3">
              <FolderArchive className="shrink-0 text-primary" size={28} />
              <div className="min-w-0 flex-1"><div className="mono truncate text-[13px] font-semibold">C:\DadosRFB\Simples.zip</div><div className="mono text-[12px] text-muted-foreground">299 MB • Cache extraído pronto</div></div>
              <Btn>Selecionar Base</Btn>
            </div>
          </div>
        </div>
      </Card>
      <Card className="mt-3 p-5">
        <h2 className="text-[15px] font-semibold">Regras de Triagem</h2>
        <div className="mt-3 divide-y divide-border">
          <div className="flex items-center justify-between py-3">
            <div><div className="text-[13px] font-medium">Validade do Cache Local (dias)</div><div className="text-[12px] text-muted-foreground">Consultas mais antigas voltam para a fila do WebView2</div></div>
            <div className="flex items-center gap-2">
              {[30, 60, 90].map((d) => <button key={d} type="button" onClick={() => setDias(d)} className={cn("mono rounded border px-2 py-1 text-[12px]", dias === d ? "border-primary bg-info-soft text-primary" : "border-border hover:bg-accent")}>{d}d</button>)}
              <div className="flex h-8 items-center rounded-md border border-input bg-card">
                <input aria-label="Validade em dias" className="mono w-14 bg-transparent px-2 text-[13px] outline-hidden" value={dias} onChange={(e) => setDias(Number(e.target.value.replace(/\D/g, "")) || 0)} />
                <button type="button" className="px-2 text-muted-foreground hover:text-foreground" onClick={() => setDias(dias + 1)}>+</button>
                <button type="button" className="px-2 text-muted-foreground hover:text-foreground" onClick={() => setDias(Math.max(1, dias - 1))}>−</button>
              </div>
            </div>
          </div>
          <div className="flex items-center justify-between py-3">
            <div><div className="text-[13px] font-medium">Enviar CNPJs não encontrados na base mensal para o WebView2</div><div className="text-[12px] italic text-muted-foreground">Cobre empresas recém-abertas após a data de corte mensal da Receita</div></div>
            <Toggle on={enviar} onChange={setEnviar} label="Enviar não encontrados" />
          </div>
        </div>
        <div className="mt-3 flex items-center gap-4">
          <Btn variant="accent" onClick={run} disabled={running}>{running ? <Loader2 size={14} className="animate-spin" /> : <Play size={14} />}Executar Triagem Offline</Btn>
          {step >= 0 && (
            <ol className="flex items-center gap-3 text-[12px]">
              {steps.map((s, i) => (
                <li key={s} className={cn("flex items-center gap-1.5", i < step ? "text-success" : i === step ? "text-primary" : "text-muted-foreground")}>
                  {i < step ? <Check size={13} /> : i === step ? <Loader2 size={13} className="animate-spin" /> : <span className="h-3 w-3 rounded-full border border-current" />}
                  {i + 1}. {s}{i < 2 && <span className="ml-2 text-muted-foreground">→</span>}
                </li>
              ))}
            </ol>
          )}
        </div>
        {running && <div className="mt-3 h-1 overflow-hidden rounded bg-muted"><div className="anim-indet h-1 w-1/3 rounded bg-primary" /></div>}
      </Card>
      <Card className="mt-3 p-5">
        <div className="flex items-center justify-between">
          <h2 className="text-[15px] font-semibold">Resultado da Triagem</h2>
          <span className="text-[12px] text-muted-foreground">{done ? <>Concluída em <span className="mono font-semibold text-foreground">3,4 segundos</span></> : "Execute a triagem para ver o resultado"}</span>
        </div>
        <div className={cn("mt-3 grid grid-cols-6 gap-2 transition-opacity", !done && "opacity-40")}>
          {res.map((r) => (
            <div key={r.l} className={cn("rounded-md border p-3", r.hi ? "border-primary bg-info-soft" : "border-border bg-secondary")}>
              <div className="text-[11px] text-muted-foreground">{r.l}</div>
              <div className={cn("mono mt-1 text-xl font-semibold", r.hi && "text-primary")}>{done ? r.v : "—"}</div>
            </div>
          ))}
        </div>
        <div className="mt-4 flex items-center justify-between">
          <span className="flex items-center gap-1.5 text-[12px] text-muted-foreground"><Info size={13} />Cache: {dias} dias • {enviar ? "Não encontrados incluídos na fila" : "Não encontrados ignorados"}</span>
          <Btn variant="accent" disabled={!done} onClick={go}>Ir para Motor WebView2 <ArrowRight size={14} /></Btn>
        </div>
      </Card>
    </div>
  );
}
