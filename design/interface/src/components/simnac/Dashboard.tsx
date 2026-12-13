import { RefreshCw, Plus, Database, TrendingDown, BadgeCheck, Globe, ExternalLink, FileSpreadsheet } from "lucide-react";
import { Badge, Btn, Card, PageHeader } from "./ui";

const kpis = [
  { icon: Database, label: "Empresas no Cache Local", value: "14.820", sub: "Base SQLite ativa • 30 dias" },
  { icon: TrendingDown, label: "Economia de Consultas Web", value: "84,6%", sub: "Evitadas via DuckDB + Cache" },
  { icon: BadgeCheck, label: "Simples com IBS/CBS Regular", value: "312", sub: "Geradores de crédito integral" },
  { icon: Globe, label: "Fila WebView2 Pendente", value: "184", sub: "Lote #42 pronto para execução" },
];
const funnel = [
  { l: "Entrada Importada", d: "Fornecedores_Dez2026.xlsx", v: "4.500 CNPJs", p: 100, pt: "100%", c: "bg-muted-foreground/40" },
  { l: "Camada 1 — Descartados Offline", d: "DuckDB / Simples.zip — Lucro Real, Presumido e MEI", v: "-2.980", p: 66.2, pt: "66,2%", c: "bg-chart-1" },
  { l: "Camada 2 — Atendidos pelo Cache Local", d: "SQLite válido", v: "-830", p: 18.4, pt: "18,4%", c: "bg-chart-3" },
  { l: "Camada 3 — Enviados ao Motor WebView2", d: "Consulta no portal da Receita", v: "690 CNPJs", p: 15.4, pt: "15,4%", c: "bg-primary" },
];
const dist = [
  { l: "Não Optantes", p: 58, c: "var(--chart-1)" },
  { l: "Simples Padrão", p: 24, c: "var(--chart-3)" },
  { l: "MEI", p: 11, c: "var(--chart-5)" },
  { l: "Simples + IBS/CBS Regular", p: 7, c: "var(--chart-2)" },
];
const lotes = [
  ["#42", "Fornecedores_Dez2026.xlsx", "12/12/2026", "4.500", "2.980", "830", "690", "Em execução"],
  ["#41", "Clientes_Nov2026.csv", "28/11/2026", "3.210", "2.140", "702", "368", "Concluído"],
  ["#40", "Fornecedores_Nov2026.xlsx", "14/11/2026", "4.870", "3.301", "915", "654", "Concluído"],
  ["#39", "Prestadores_Out2026.txt", "30/10/2026", "2.950", "1.880", "640", "430", "Concluído"],
  ["#38", "Fornecedores_Out2026.xlsx", "15/10/2026", "4.120", "2.705", "880", "535", "Com falhas"],
];

function Donut() {
  let acc = 0;
  const r = 52, C = 2 * Math.PI * r;
  return (
    <svg viewBox="0 0 140 140" className="h-36 w-36 -rotate-90">
      {dist.map((d) => {
        const len = (d.p / 100) * C;
        const el = <circle key={d.l} cx="70" cy="70" r={r} fill="none" stroke={d.c} strokeWidth="18" strokeDasharray={`${len - 1.5} ${C}`} strokeDashoffset={-acc} />;
        acc += len;
        return el;
      })}
    </svg>
  );
}

export function Dashboard({ go }: { go: (s: "triagem" | "motor") => void }) {
  return (
    <div>
      <PageHeader title="Dashboard" subtitle="Base local sincronizada • Simples.zip de 01/12/2026 • Última atualização há 12 min"
        actions={<><Btn><RefreshCw size={14} />Atualizar</Btn><Btn variant="accent" onClick={() => go("triagem")}><Plus size={14} />Novo Lote</Btn></>} />
      <div className="grid grid-cols-4 gap-3">
        {kpis.map((k) => (
          <Card key={k.label} className="p-4">
            <div className="flex items-center gap-2 text-[12px] text-muted-foreground"><k.icon size={14} className="text-primary" />{k.label}</div>
            <div className="mono mt-2 text-[28px] font-semibold leading-none">{k.value}</div>
            <div className="mt-2 text-[12px] text-muted-foreground">{k.sub}</div>
          </Card>
        ))}
      </div>
      <div className="mt-3 grid grid-cols-[3fr_2fr] gap-3">
        <Card className="p-5">
          <div className="flex items-baseline justify-between">
            <h2 className="text-[15px] font-semibold">Funil da Arquitetura em 3 Camadas</h2>
            <span className="mono text-[12px] text-muted-foreground">Último lote — Fornecedores_Dez2026.xlsx</span>
          </div>
          <div className="mt-4 space-y-3.5">
            {funnel.map((f) => (
              <div key={f.l}>
                <div className="flex items-baseline justify-between text-[13px]">
                  <span className="font-medium">{f.l} <span className="ml-1 text-[12px] font-normal text-muted-foreground">{f.d}</span></span>
                  <span className="mono font-semibold">{f.v} <span className="ml-1 text-muted-foreground">({f.pt})</span></span>
                </div>
                <div className="mt-1.5 h-2 rounded-full bg-muted"><div className={`h-2 rounded-full ${f.c}`} style={{ width: `${f.p}%` }} /></div>
              </div>
            ))}
          </div>
        </Card>
        <Card className="p-5">
          <h2 className="text-[15px] font-semibold">Distribuição Tributária Consolidada</h2>
          <div className="mt-3 flex items-center gap-5">
            <div className="relative shrink-0"><Donut />
              <div className="absolute inset-0 flex flex-col items-center justify-center"><span className="mono text-lg font-semibold">14.820</span><span className="text-[11px] text-muted-foreground">empresas</span></div>
            </div>
            <ul className="min-w-0 flex-1 space-y-2.5 text-[13px]">
              {dist.map((d) => (
                <li key={d.l} className="flex items-center gap-2"><span className="h-2.5 w-2.5 shrink-0 rounded-sm" style={{ background: d.c }} /><span className="min-w-0 flex-1 truncate">{d.l}</span><span className="mono font-semibold">{d.p}%</span></li>
              ))}
            </ul>
          </div>
        </Card>
      </div>
      <Card className="mt-3 overflow-hidden">
        <div className="border-b border-border px-5 py-3"><h2 className="text-[15px] font-semibold">Histórico Recente de Lotes</h2></div>
        <table className="w-full text-[13px]">
          <thead className="bg-secondary text-left text-[12px] text-muted-foreground">
            <tr>{["Lote", "Arquivo Origem", "Data", "Importados", "Descartados Offline", "Cache", "Fila Web", "Status", ""].map((h) => <th key={h} className="px-4 py-2 font-medium">{h}</th>)}</tr>
          </thead>
          <tbody>
            {lotes.map((r) => (
              <tr key={r[0]} className="border-t border-border hover:bg-secondary">
                <td className="mono px-4 py-2 font-semibold">{r[0]}</td>
                <td className="mono px-4 py-2">{r[1]}</td>
                <td className="mono px-4 py-2 text-muted-foreground">{r[2]}</td>
                {r.slice(3, 7).map((c, i) => <td key={i} className="mono px-4 py-2">{c}</td>)}
                <td className="px-4 py-2"><Badge tone={r[7] === "Concluído" ? "success" : r[7] === "Em execução" ? "info" : "danger"}>{r[7]}</Badge></td>
                <td className="px-4 py-2"><div className="flex justify-end gap-1">
                  <Btn variant="ghost" className="h-7 px-2" onClick={() => go("motor")}><ExternalLink size={13} />Abrir Fila</Btn>
                  <Btn variant="ghost" className="h-7 px-2"><FileSpreadsheet size={13} />Exportar Excel</Btn>
                </div></td>
              </tr>
            ))}
          </tbody>
        </table>
      </Card>
    </div>
  );
}
