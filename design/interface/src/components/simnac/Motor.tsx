import { useEffect, useState } from "react";
import { Play, Pause, FileText, FileSpreadsheet, ShieldAlert, Volume2, Lock, ChevronDown, Cookie, Timer, X, RotateCw } from "lucide-react";
import { Badge, Btn, Card, type Tone } from "./ui";
import { cn } from "@/lib/utils";

const feed: { c: string; n: string; b: string; t: Tone }[] = [
  { c: "07.452.118/0001-30", n: "BETA SERVICOS DE LOGISTICA LTDA", b: "Simples Padrão", t: "success" },
  { c: "11.908.334/0001-05", n: "COMERCIAL GAMA DISTRIBUIDORA EIRELI", b: "IBS/CBS Regular", t: "info" },
  { c: "23.611.470/0001-88", n: "DELTA TECNOLOGIA E SISTEMAS LTDA", b: "Simples Padrão", t: "success" },
  { c: "00.123.456/0001-99", n: "ALPHA INDUSTRIA E COMERCIO LTDA", b: "IBS/CBS Regular", t: "info" },
  { c: "31.204.889/0001-17", n: "EPSILON EMBALAGENS PLASTICAS LTDA", b: "Na Fila", t: "neutral" },
  { c: "05.778.002/0001-41", n: "ZETA CONFECCOES E MODA LTDA ME", b: "Na Fila", t: "neutral" },
  { c: "40.115.632/0001-09", n: "ETA METALURGICA DO VALE LTDA", b: "Na Fila", t: "neutral" },
  { c: "18.390.457/0001-72", n: "TETA ALIMENTOS ORGANICOS LTDA", b: "Na Fila", t: "neutral" },
];

export function Motor() {
  const [captcha, setCaptcha] = useState(false);
  const [running, setRunning] = useState(true);
  const [wait, setWait] = useState(4.8);
  const [checked, setChecked] = useState(false);

  useEffect(() => {
    if (!running || captcha) return;
    const id = setInterval(() => setWait((w) => (w <= 0.2 ? 3 + Math.random() * 4 : w - 0.1)), 100);
    return () => clearInterval(id);
  }, [running, captcha]);

  const solve = () => { setChecked(true); setTimeout(() => { setCaptcha(false); setChecked(false); }, 1200); };
  const items = feed.map((f, i) => (captcha && i === 3 ? { ...f, b: "Aguardando Captcha", t: "warning" as Tone } : f));

  return (
    <div className="flex h-full flex-col">
      <Card className="flex flex-wrap items-center gap-2 px-3 py-2">
        <button type="button" className="flex h-8 items-center gap-2 rounded-md border border-input bg-card px-3 text-[13px]">
          <span className="mono">Lote #42 — Fornecedores_Dez2026.xlsx (184 pendentes)</span><ChevronDown size={14} />
        </button>
        <div className="mx-1 h-5 w-px bg-border" />
        <Btn variant="accent" onClick={() => setRunning(true)}><Play size={14} />Iniciar Fila</Btn>
        <Btn onClick={() => setRunning(false)}><Pause size={14} />Pausar</Btn>
        <Btn variant="ghost"><FileText size={14} />Exportar CSV</Btn>
        <Btn variant="ghost"><FileSpreadsheet size={14} />Exportar Excel (.xlsx)</Btn>
        <div className="ml-auto flex items-center gap-2">
          <span className="flex items-center gap-1 rounded-full bg-secondary px-2 py-1 text-[11px] text-muted-foreground"><Cookie size={12} />Cookie HTTP 431: Limpeza ativa</span>
          <span className="flex items-center gap-1 rounded-full bg-secondary px-2 py-1 text-[11px] text-muted-foreground"><Timer size={12} />Cadência: 3–7s (jitter)</span>
          <Btn className="border-dashed" onClick={() => { setCaptcha(!captcha); setChecked(false); }}>{captcha ? "Simular Fluxo Normal" : "Simular hCaptcha"}</Btn>
        </div>
      </Card>

      <div className="mt-3 px-1">
        <div className="flex items-baseline justify-between text-[13px]">
          <span><span className="mono font-semibold">506 / 690</span> <span className="mono text-muted-foreground">• 73,3%</span> <span className="ml-3 text-muted-foreground">CNPJ atual</span> <span className="mono font-semibold">00.123.456/0001-99</span></span>
          <span className={cn("text-[12px]", captcha ? "font-medium text-warning" : "text-muted-foreground")}>
            {captcha ? "hCaptcha detectado — aguardando validação manual" : running ? <>Aguardando <span className="mono">{wait.toFixed(1).replace(".", ",")}s</span> (cadência anti-bloqueio)...</> : "Fila pausada"}
          </span>
        </div>
        <div className="mt-1.5 h-1 rounded-full bg-muted"><div className={cn("h-1 rounded-full", captcha ? "bg-warning" : "bg-primary")} style={{ width: "73.3%" }} /></div>
      </div>

      {captcha && (
        <div className="mt-3 flex items-start gap-3 rounded-lg border border-warning/40 bg-warning-soft px-4 py-3">
          <ShieldAlert size={18} className="mt-0.5 shrink-0 text-warning" />
          <div className="min-w-0 flex-1 text-[13px]"><span className="font-semibold">Modo Copiloto: validação humana detectada</span><span className="ml-2">Resolva o hCaptcha diretamente no navegador abaixo. A fila retomará automaticamente assim que o resultado carregar.</span></div>
          <span className="flex shrink-0 items-center gap-1 text-[12px] text-muted-foreground"><Volume2 size={14} />Alerta sonoro emitido</span>
          <button type="button" aria-label="Fechar aviso" onClick={() => setCaptcha(false)} className="text-muted-foreground hover:text-foreground"><X size={16} /></button>
        </div>
      )}

      <div className="mt-3 grid min-h-0 flex-1 grid-cols-[7fr_3fr] gap-3">
        <Card className="flex min-h-[520px] flex-col overflow-hidden">
          <div className="flex items-center gap-2 border-b border-border bg-secondary px-3 py-1.5">
            <RotateCw size={13} className="text-muted-foreground" />
            <div className="flex min-w-0 flex-1 items-center gap-1.5 rounded border border-border bg-card px-2 py-1"><Lock size={11} className="shrink-0 text-muted-foreground" /><span className="mono truncate text-[11px] text-muted-foreground">http://www8.receita.fazenda.gov.br/SimplesNacional/aplicacoes.aspx?id=21</span></div>
            <Badge tone="info">WebView2 Nativo</Badge><Badge tone="neutral"><span className="mono">scripts/receita_simples.js v1.1</span></Badge>
          </div>
          <div className="flex-1 overflow-auto bg-[oklch(0.98_0_0)] p-6 text-[oklch(0.25_0_0)]">
            <div className="mx-auto max-w-[620px]">
              <div className="border-b-4 border-[oklch(0.45_0.12_150)] pb-2">
                <div className="text-[11px] font-semibold uppercase tracking-wide text-[oklch(0.45_0.12_150)]">Receita Federal • Simples Nacional</div>
                <div className="text-lg font-bold">Consulta Optantes</div>
              </div>
              {!captcha ? (
                <div className="mt-4 space-y-3 text-[13px]">
                  <div className="rounded border border-[oklch(0.88_0_0)] bg-[oklch(1_0_0)]">
                    <div className="bg-[oklch(0.93_0.02_150)] px-3 py-1.5 text-[12px] font-bold">Identificação do Contribuinte</div>
                    <div className="grid grid-cols-[140px_1fr] gap-y-1.5 p-3">
                      <span className="text-[oklch(0.5_0_0)]">CNPJ:</span><span className="mono font-semibold">00.123.456/0001-99</span>
                      <span className="text-[oklch(0.5_0_0)]">Nome Empresarial:</span><span className="font-semibold">ALPHA INDUSTRIA E COMERCIO LTDA</span>
                    </div>
                  </div>
                  <div className="rounded border border-[oklch(0.88_0_0)] bg-[oklch(1_0_0)]">
                    <div className="bg-[oklch(0.93_0.02_150)] px-3 py-1.5 text-[12px] font-bold">Situação Atual</div>
                    <div className="space-y-1.5 p-3">
                      <div>Situação no Simples Nacional: <b className="text-[oklch(0.45_0.12_150)]">Optante pelo Simples Nacional</b> desde <span className="mono">01/01/2019</span></div>
                      <div>Situação no SIMEI: <b>NÃO enquadrado no SIMEI</b></div>
                      <div>Regime de apuração IBS/CBS: <b className="text-[oklch(0.45_0.12_250)]">Optante pelo Regime Regular de IBS/CBS</b> desde <span className="mono">01/01/2027</span></div>
                    </div>
                  </div>
                  <div className="text-[11px] text-[oklch(0.55_0_0)]">Data da consulta: <span className="mono">13/12/2026 09:21:44</span></div>
                </div>
              ) : (
                <div className="mt-4 space-y-3 text-[13px]">
                  <label className="block">CNPJ:<div className="mono mt-1 w-64 rounded border border-[oklch(0.8_0_0)] bg-[oklch(1_0_0)] px-2 py-1.5">00.123.456/0001-99</div></label>
                  <div className="flex w-[300px] items-center justify-between rounded border border-[oklch(0.85_0_0)] bg-[oklch(0.97_0_0)] p-3 shadow-xs">
                    <button type="button" onClick={solve} className="flex items-center gap-3">
                      <span className={cn("flex h-7 w-7 items-center justify-center rounded border-2", checked ? "border-[oklch(0.6_0.15_150)]" : "border-[oklch(0.75_0_0)] bg-[oklch(1_0_0)]")}>{checked && <span className="text-[oklch(0.55_0.15_150)]">✓</span>}</span>
                      <span>Sou humano</span>
                    </button>
                    <div className="text-right text-[9px] leading-tight text-[oklch(0.55_0_0)]"><div className="text-[18px] font-black text-[oklch(0.6_0.12_200)]">h</div>hCaptcha<br />Privacidade - Termos</div>
                  </div>
                  <button type="button" className="rounded bg-[oklch(0.45_0.12_150)] px-4 py-1.5 font-semibold text-[oklch(1_0_0)] opacity-60">Consultar</button>
                </div>
              )}
            </div>
          </div>
        </Card>
        <Card className="flex flex-col overflow-hidden">
          <div className="flex items-center justify-between border-b border-border px-4 py-2.5"><h2 className="text-[14px] font-semibold">Fila ao Vivo</h2><span className="mono text-[12px] text-muted-foreground">184 pendentes</span></div>
          <ul className="flex-1 divide-y divide-border overflow-auto">
            {items.map((f, i) => (
              <li key={f.c} className={cn("px-4 py-2.5", i === 3 && "bg-info-soft")}>
                <div className="flex items-center justify-between gap-2"><span className="mono text-[12px] font-semibold">{f.c}</span><Badge tone={f.t}>{f.b}</Badge></div>
                <div className="mt-0.5 truncate text-[12px] text-muted-foreground">{f.n}</div>
              </li>
            ))}
          </ul>
        </Card>
      </div>
    </div>
  );
}
